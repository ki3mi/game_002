using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;

namespace EcoElectry.Unity.Levels
{
    internal sealed class IntroductionVhs
    {
        private enum State { OnBench, Reaching, PickingUp, Holding, Aligning, Inserting, Playing }

        private const float Reach = 2.25f;
        private const float GripRange = .80f;
        // Approach the right edge from behind it. Socket up is the back of the hand, so the thumb
        // lies over the label and the other fingers can support the cassette from underneath.
        private static readonly Quaternion GripRotation = Quaternion.LookRotation(new Vector3(-.34f, 0f, 1f), Vector3.right);
        private static readonly Vector3 GripOffset = new Vector3(.151f, .004f, -.069f) + GripRotation * Vector3.up * .008f;
        private static readonly Quaternion HoldTilt = Quaternion.Euler(-42f, -12f, -11f);
        private readonly Transform cassette;
        private readonly Transform deck;
        private readonly Transform shell;
        private readonly Transform label;
        private readonly Transform title;
        private readonly Transform flap;
        private readonly Transform benchGrip;
        private readonly Renderer screen;
        private readonly BoxCollider pickupTarget;
        private readonly Vector3 slot;
        private readonly VideoPlayer video;
        private readonly Renderer picture;
        private readonly Material pictureMaterial;
        private readonly RenderTexture videoTexture;
        private State state;
        private Transform tape, tapeGrip;
        private Pose start;
        private float elapsed;
        private string prompt;
        private bool pausedForMenu, pausedByViewer, playbackFailed;
        internal bool Finished { get; private set; }
        internal bool Screening => state == State.Playing && !Finished;
        internal VideoPlayer Player => video;
        internal bool PausedByViewer => pausedByViewer;

        internal bool TryGetTutorialTarget(out Vector3 position, out string target, out string step)
        {
            position = default;
            target = step = null;
            switch (state)
            {
                case State.OnBench:
                    position = shell.position + Vector3.up * 0.16f;
                    target = "Cinta · Encargo 01";
                    step = "Mira la cinta de la mesa y pulsa E para recogerla.";
                    return true;
                case State.Holding:
                    position = deck.TransformPoint(slot + Vector3.up * 0.18f);
                    target = "Ranura del reproductor";
                    step = "Mira la videocasetera y pulsa E para insertar la cinta.";
                    return true;
                case State.Playing when !Finished:
                    position = screen.transform.position + Vector3.up * 0.36f;
                    target = "Televisor";
                    step = "Mira el encargo. El tutorial continúa cuando termine el video.";
                    return true;
                default:
                    return false;
            }
        }

        internal static IntroductionVhs Create(Transform work, VideoClip clip)
        {
            if (work == null || clip == null) return null;
            Transform cassette = work.Find("Cinta VHS del encargo");
            Transform deck = work.Find("Videocasetera VHS");
            Renderer screen = work.Find("Televisor CRT/Vidrio oscuro")?.GetComponent<Renderer>();
            Transform casing = cassette?.Find("Carcasa de cinta");
            Transform label = cassette?.Find("Etiqueta");
            Transform title = cassette?.Find("Identificación de la cinta");
            Renderer chassis = deck?.Find("Chasis")?.GetComponent<Renderer>();
            Renderer tray = deck?.Find("Bandeja de cinta")?.GetComponent<Renderer>();
            if (casing == null || label == null || title == null || chassis == null || tray == null || screen == null)
                return null;
            return new IntroductionVhs(cassette, deck, casing, label, title, chassis, tray, screen, clip);
        }

        private IntroductionVhs(Transform cassette, Transform deck, Transform shell, Transform label,
            Transform title, Renderer chassis, Renderer tray, Renderer screen, VideoClip clip)
        {
            this.cassette = cassette;
            this.deck = deck;
            this.shell = shell;
            this.label = label;
            this.title = title;
            this.screen = screen;

            slot = tray.transform.localPosition;
            flap = PrepareDeck(chassis, tray);
            pickupTarget = cassette.gameObject.AddComponent<BoxCollider>();
            pickupTarget.center = shell.localPosition;
            pickupTarget.size = shell.localScale + new Vector3(0.025f, 0.018f, 0.025f);
            benchGrip = CreateGrip(cassette, shell.localPosition);

            videoTexture = new RenderTexture(650, 440, 0, RenderTextureFormat.ARGB32) { name = "Imagen del CRT" };
            videoTexture.Create();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = videoTexture;
            GL.Clear(false, true, Color.black);
            RenderTexture.active = previous;

            GameObject display = GameObject.CreatePrimitive(PrimitiveType.Quad);
            display.name = "Imagen VHS";
            display.transform.SetParent(screen.transform, false);
            display.transform.localPosition = new Vector3(0f, 0f, -0.535f);
            display.GetComponent<Collider>().enabled = false;
            picture = display.GetComponent<Renderer>();
            picture.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            picture.receiveShadows = false;
            picture.enabled = false;
            Shader shader = Resources.Load<Shader>("Level00/WorkshopCRT") ?? Shader.Find("Universal Render Pipeline/Unlit");
            pictureMaterial = new Material(shader);
            pictureMaterial.mainTexture = videoTexture;
            picture.sharedMaterial = pictureMaterial;

            video = display.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.clip = clip;
            video.renderMode = VideoRenderMode.RenderTexture;
            video.targetTexture = videoTexture;
            video.aspectRatio = VideoAspectRatio.FitInside;
            video.waitForFirstFrame = true;
            video.audioOutputMode = VideoAudioOutputMode.None;
            video.prepareCompleted += OnVideoPrepared;
            video.errorReceived += OnVideoError;
            video.loopPointReached += OnVideoEnded;
        }

        internal void Tick(Camera view, bool canInteract, Player.HorrorCorridorExplorer explorer)
        {
            if (view == null) return;
            Transform eyes = explorer != null ? explorer.Eyes : view.transform;
            if (Screening)
            {
                UpdatePlaybackControl(eyes,canInteract,explorer);
                return;
            }
            Transform hand = explorer?.PropGrip;
            if (state == State.Reaching)
            {
                if (hand == null || !WithinGripRange(explorer, benchGrip.position))
                {
                    state = State.OnBench;
                    return;
                }
                explorer.FollowProp(benchGrip, surface: shell);
                float approach = Advance(.85f);
                if (elapsed >= .16f && Vector3.Distance(hand.position, benchGrip.position) <= .105f)
                    PickUp(hand);
                else if (approach >= 1f)
                    state = State.OnBench;
                return;
            }

            if (state == State.PickingUp)
            {
                float t = Advance(.34f);
                if (hand != null)
                {
                    explorer.CarryProp(tape);
                    float eased = Mathf.SmoothStep(0f, 1f, t);
                    Quaternion heldRotation = Quaternion.Inverse(GripRotation);
                    tape.SetLocalPositionAndRotation(Vector3.Lerp(start.position, -(heldRotation * GripOffset), eased),
                        Quaternion.Slerp(start.rotation, heldRotation, eased));
                }
                else MoveTape(start, HeldPose(view, eyes), t, Vector3.up * .09f);
                if (t >= 1f) state = State.Holding;
                return;
            }

            if (state == State.Aligning)
            {
                if (hand != null && !WithinGripRange(explorer, SlotPose(0f).position))
                {
                    BeginCarry(hand);
                    return;
                }
                float t = Advance(.44f);
                MoveTape(start, SlotPose(-.135f), t, Vector3.up * .058f);
                explorer?.FollowProp(tapeGrip, surface: tape);
                if (t >= 1f) Begin(State.Inserting);
                return;
            }

            if (state == State.Inserting)
            {
                float t = Advance(.48f);
                MoveTape(start, SlotPose(0.103f), t, Vector3.zero);
                if (t < .70f) explorer?.FollowProp(tapeGrip, surface: tape);
                float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.04f, 0.30f, t));
                float close = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.80f, 1f, t));
                flap.localRotation = Quaternion.Euler(-82f * open * (1f - close), 0f, 0f);
                if (t >= 1f) StartPlayback();
                return;
            }

            if (state == State.Holding)
            {
                if (hand != null) explorer.CarryProp(tape);
                else
                {
                    Pose held = HeldPose(view, eyes);
                    tape.SetPositionAndRotation(held.position, held.rotation);
                }
            }

            if (!canInteract || explorer?.CanReach == false || state == State.Playing ||
                !TryAimHit(eyes, explorer, out RaycastHit hit))
            {
                HidePrompt();
                return;
            }

            bool take = state == State.OnBench && hit.collider == pickupTarget;
            bool insert = state == State.Holding && hit.transform.IsChildOf(deck) &&
                deck.InverseTransformPoint(eyes.position).z < slot.z;
            if (!take && !insert)
            {
                HidePrompt();
                return;
            }

            Vector3 target = take ? benchGrip.position : SlotPose(0f).position;
            if (hand != null && !WithinGripRange(explorer, target))
            {
                prompt = take ? "Acércate para recoger la cinta VHS" : "Acércate a la ranura para insertar la cinta";
                return;
            }
            prompt = take ? "E  Recoger cinta VHS" : "E  Insertar cinta VHS";
            if (take && explorer?.IsThirdPerson == false) explorer.FollowProp(benchGrip, surface: shell);
            if (Keyboard.current?.eKey.wasPressedThisFrame != true) return;
            HidePrompt();
            if (take)
            {
                if (hand == null) PickUp(null);
                else
                {
                    elapsed = 0f;
                    state = State.Reaching;
                }
            }
            else
            {
                tape.SetParent(deck, true);
                Begin(State.Aligning);
            }
        }

        internal void DrawPrompt()
        {
            if (prompt != null) Bootstrap.MaintenanceUi.DrawAction(prompt);
        }

        internal void HidePrompt() => prompt = null;

        private void UpdatePlaybackControl(Transform eyes,bool canInteract,Player.HorrorCorridorExplorer explorer)
        {
            HidePrompt();
            if (!canInteract || video == null || !video.isPrepared || pausedForMenu || explorer?.CanReach == false ||
                !TryAimHit(eyes,explorer,out RaycastHit hit) ||
                !(hit.transform.IsChildOf(deck) || hit.transform.IsChildOf(screen.transform.parent))) return;
            prompt = pausedByViewer ? "E  Reanudar VHS" : "E  Pausar VHS";
            if (Keyboard.current?.eKey.wasPressedThisFrame != true) return;
            pausedByViewer = !pausedByViewer;
            if (pausedByViewer)
            {
                video.Pause();
            }
            else OnVideoPrepared(video);
        }

        internal void Dispose()
        {
            if (video != null)
            {
                video.prepareCompleted -= OnVideoPrepared;
                video.errorReceived -= OnVideoError;
                video.loopPointReached -= OnVideoEnded;
                video.Stop();
            }
            if (videoTexture != null)
            {
                videoTexture.Release();
                Object.Destroy(videoTexture);
            }
            if (pictureMaterial != null) Object.Destroy(pictureMaterial);
        }

        private void PickUp(Transform hand)
        {
            tape = new GameObject("Casete VHS · Encargo 01").transform;
            tape.SetParent(cassette, false);
            tape.SetPositionAndRotation(shell.position, cassette.rotation);
            Transform geometry = new GameObject("Geometría de la cinta").transform;
            geometry.SetParent(tape, false);
            geometry.localPosition = -shell.localPosition;
            tapeGrip = CreateGrip(tape, Vector3.zero);
            // Use the original dimensions and materials with a fresh cube mesh. The authored cubes can be
            // static-batched into the scenery, so their in-scene sharedMesh is not safe to move.
            CopyCube(shell, geometry);
            CopyCube(label, geometry);
            CopyLabel(title, geometry);
            shell.gameObject.SetActive(false);
            label.gameObject.SetActive(false);
            title.gameObject.SetActive(false);

            pickupTarget.enabled = false;
            if (video != null) video.Prepare();
            GameplayAudio.Play(cassette, GameplayAudio.Shared?.partPickup, .58f, 4f);
            BeginCarry(hand);
        }

        private void BeginCarry(Transform hand)
        {
            if (hand == null)
            {
                Begin(State.PickingUp);
                return;
            }
            tape.SetParent(hand, true);
            start = new Pose(tape.localPosition, tape.localRotation);
            elapsed = 0f;
            state = State.PickingUp;
        }

        private static Transform CreateGrip(Transform parent, Vector3 pivot)
        {
            Transform grip = new GameObject("Contacto de la mano con el VHS").transform;
            grip.SetParent(parent, false);
            grip.SetLocalPositionAndRotation(pivot + GripOffset, GripRotation);
            return grip;
        }

        private static bool WithinGripRange(Player.HorrorCorridorExplorer explorer, Vector3 target) =>
            Vector3.ProjectOnPlane(target - explorer.transform.position, explorer.transform.up).sqrMagnitude <=
            GripRange * GripRange;

        private static bool TryAimHit(Transform eyes, Player.HorrorCorridorExplorer explorer, out RaycastHit hit)
        {
            var ray = new Ray(eyes.position, eyes.forward);
            return explorer != null
                ? explorer.TryAimHit(ray, Reach, QueryTriggerInteraction.Ignore, out hit)
                : Physics.Raycast(ray, out hit, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void Begin(State next)
        {
            start = new Pose(tape.position, tape.rotation);
            elapsed = 0f;
            state = next;
            if (next == State.Inserting) GameplayAudio.Play(deck, GameplayAudio.Shared?.vhsInsert, .72f, 5f);
        }

        private static Pose HeldPose(Camera view, Transform eyes)
        {
            Vector3 cameraLocal = view.transform.InverseTransformPoint(view.ViewportToWorldPoint(new Vector3(.67f, .24f, .69f)));
            return new Pose(eyes.TransformPoint(cameraLocal), eyes.rotation * HoldTilt);
        }

        private Pose SlotPose(float depth) =>
            new(deck.TransformPoint(slot + Vector3.forward * depth), deck.rotation);

        private float Advance(float duration)
        {
            elapsed += Time.deltaTime;
            return Mathf.Clamp01(elapsed / duration);
        }

        private void MoveTape(Pose from, Pose to, float t, Vector3 arc)
        {
            float eased = Mathf.SmoothStep(0f, 1f, t);
            Vector3 point = Vector3.Lerp(from.position, to.position, eased) + arc * (4f * eased * (1f - eased));
            tape.SetPositionAndRotation(point, Quaternion.Slerp(from.rotation, to.rotation, eased));
        }

        private void StartPlayback()
        {
            state = State.Playing;
            tape.SetParent(deck, true);
            if (video == null || playbackFailed) Finished = true;
            else if (video.isPrepared) OnVideoPrepared(video);
        }

        private void OnVideoPrepared(VideoPlayer player)
        {
            if (state != State.Playing || pausedForMenu || pausedByViewer || Finished) return;
            picture.enabled = true;
        }

        private void OnVideoError(VideoPlayer player, string message)
        {
            playbackFailed = true;
            if (state == State.Playing) Finished = true;
            Debug.LogError("No se pudo reproducir el video del VHS: " + message, screen);
        }

        private void OnVideoEnded(VideoPlayer player) => player.Pause();

        internal void FinishGuided()
        {
            Finished = true;
            video.Pause();
            HidePrompt();
        }

        internal void SetMenuPaused(bool paused)
        {
            if (video == null) return;
            pausedForMenu = paused;
            if (paused)
            {
                if (video.isPlaying) video.Pause();
            }
            else if (video.isPrepared) OnVideoPrepared(video);
        }

        internal void JumpToTutorial(bool afterVideo)
        {
            HidePrompt();
            playbackFailed = pausedForMenu = pausedByViewer = false;
            if (video != null) video.Stop();
            if (picture != null) picture.enabled = false;
            if (tape != null)
            {
                tape.gameObject.SetActive(false);
                Object.Destroy(tape.gameObject);
                tape = null;
                tapeGrip = null;
            }
            flap.localRotation = Quaternion.identity;
            shell.gameObject.SetActive(!afterVideo);
            label.gameObject.SetActive(!afterVideo);
            title.gameObject.SetActive(!afterVideo);
            pickupTarget.enabled = !afterVideo;
            state = afterVideo ? State.Playing : State.OnBench;
            Finished = afterVideo;
        }

        private Transform PrepareDeck(Renderer chassis, Renderer tray)
        {
            Material body = chassis.sharedMaterial;
            // Keep the original collider for aiming. The visible shell has a cavity the tape can enter.
            Block("Base VHS", deck, new Vector3(0f, 0.030f, 0f), new Vector3(0.63f, 0.060f, 0.43f), body);
            Block("Tapa VHS", deck, new Vector3(0f, 0.124f, 0f), new Vector3(0.63f, 0.020f, 0.43f), body);
            Block("Lado izquierdo VHS", deck, new Vector3(-0.2765f, 0.087f, 0f), new Vector3(0.077f, 0.054f, 0.43f), body);
            Block("Lado derecho VHS", deck, new Vector3(0.1785f, 0.087f, 0f), new Vector3(0.273f, 0.054f, 0.43f), body);
            Block("Fondo de la ranura", deck, new Vector3(-0.098f, 0.087f, 0.116f), new Vector3(0.28f, 0.054f, 0.198f), body);

            Transform hinge = new GameObject("Bisagra de la ranura").transform;
            hinge.SetParent(deck, false);
            hinge.localPosition = slot + Vector3.up * 0.0245f;
            Block("Tapa de la ranura", hinge, Vector3.down * 0.0245f, tray.transform.localScale, tray.sharedMaterial);
            chassis.enabled = false;
            tray.enabled = false;
            return hinge;
        }

        private static void Block(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = position;
            block.transform.localScale = size;
            block.GetComponent<Collider>().enabled = false;
            block.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void CopyCube(Transform source, Transform parent)
        {
            GameObject copy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            copy.name = source.name;
            copy.transform.SetParent(parent, false);
            copy.transform.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            copy.transform.localScale = source.localScale;
            copy.GetComponent<Collider>().enabled = false;
            copy.GetComponent<Renderer>().sharedMaterial = source.GetComponent<Renderer>().sharedMaterial;
        }

        private static void CopyLabel(Transform source, Transform parent)
        {
            var copy = new GameObject(source.name);
            copy.transform.SetParent(parent, false);
            copy.transform.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            copy.transform.localScale = source.localScale;
            if (source.TryGetComponent(out TextMesh original))
            {
                TextMesh text = copy.AddComponent<TextMesh>();
                text.font = original.font;
                text.fontSize = original.fontSize;
                text.fontStyle = original.fontStyle;
                text.text = original.text;
                text.characterSize = original.characterSize;
                text.anchor = original.anchor;
                text.alignment = original.alignment;
                text.color = original.color;
                var renderer = copy.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = source.GetComponent<Renderer>().sharedMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                if (source.TryGetComponent<Player.CorridorSignText>(out _))
                    copy.AddComponent<Player.CorridorSignText>();
            }

            foreach (Transform child in source) CopyLabel(child, copy.transform);
        }
    }
}
