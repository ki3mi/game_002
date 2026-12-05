using System.Linq;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Levels;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace EcoElectry.Unity.Player
{
    [DefaultExecutionOrder(10)]
    [DisallowMultipleComponent, RequireComponent(typeof(HorrorCorridorExplorer))]
    public sealed class HorrorPrologue : MonoBehaviour
    {
        private static readonly Vector3 Corner = new(0f, 0f, 12.2f);
        private static readonly Vector3 ClassroomEntrance = new(8.2f, 0f, 12.2f);
        private const float CornerRadius = 2.35f;
        private const float RevealTime = .18f;
        private const float DarkenTime = .065f;
        private const float HiddenTime = .07f;
        private const float CloseUpTime = 1.44f;
        private const float TelevisionTime = .66f;
        private const float BlackoutTime = 2.6f;
        private const float AnomalyScale = 1.8f;
        private const float CloseUpDistance = 1.02f;
        // The hard impact in Prologo_Puertazo.wav peaks 0.33 s into the recording.
        private const double DoorImpactOffset = .33;
        private const double OpeningFade = .65;
        private const float BreathCeiling = .19f;
        private const float DoorLatchTime = .24f;
        private const float DoorSignalTime = .42f;

        [SerializeField] private Camera view;
        [SerializeField] private GameObject anomalyPrefab;
        [SerializeField] private AudioClip sting;
        [SerializeField] private AudioClip revealCue;
        [SerializeField] private AudioClip struggle;
        [SerializeField] private AudioClip doorSlam;
        [SerializeField] private AudioClip heartbeat;
        [SerializeField] private AudioClip femaleBreath;
        [SerializeField] private AudioClip maleBreath;
        [SerializeField] private AudioClip doorHiss;
        [SerializeField] private Transform entranceHinge;
        [SerializeField] private Transform[] drawers = System.Array.Empty<Transform>();
        [SerializeField] private Transform classroomKey, escapeDoor;
        [SerializeField] private Light exitLight;
        [SerializeField] private Material fluorescentTube;
        [SerializeField] private Material unlitTube;
        [SerializeField] private Vector3 apparitionPosition = new(7.55f, .04f, 12.2f);
        [SerializeField] private string introductionScene;

        private HorrorCorridorExplorer explorer;
        private CorridorSignalGlitch signal;
        private FilmGrain grain;
        private float baseGrainIntensity, baseGrainResponse;
        private ColorAdjustments grading;
        private float revealExposure;
        private AudioSource ambience;
        private AudioSource impact;
        private AudioSource revealAudio;
        private AudioSource struggleAudio, doorAudio, heartbeatAudio, breathAudio;
        private double bodySoundsStart, doorStartsAt, openingFadeAt;
        private Quaternion closedEntrance;
        private float ambienceVolume;
        private float fatigueWeight, fatiguePhase;
        internal Vector3 FatiguePose { get; private set; }
        private IntroductionWaypoint guide;
        private Image blackout;
        private Vector3 localGaze;
        private float guideStartsAt;
        private Renderer[] exitTubes;
        private float exitLightIntensity;
        private bool tubesLit;
        private AudioSource exitAudio;
        private AudioSource fluorescentHum;
        private CorridorFlicker exitFlicker;
        private float cutLampAt = float.PositiveInfinity;
        private RouteStep route;
        private bool lookedAway;
        private Vector3[] shutDrawerPositions;
        private bool[] openDrawers;
        private bool hasKey;
        private float doorRejectionAt = float.PositiveInfinity;
        private float doorSignalEndsAt;
        private string interactionPrompt;
        private bool reducedMotion;
        private Transform apparition;
        private Quaternion revealCameraRotation;
        private Light apparitionLight;
        private ScareShot shot;
        private float elapsed;
        private int introductionIndex;
        private AsyncOperation introductionLoad;

        internal bool IsOpening { get; private set; }

        private enum RouteStep { Corner, Classroom, Search, WrongKey }
        private enum ScareShot { Reveal, Darken, Hidden, CloseUp, Television, Blackout, Loading }

        private void Start()
        {
            explorer = GetComponent<HorrorCorridorExplorer>();
            introductionIndex = SceneUtility.GetBuildIndexByScenePath(introductionScene);
            if (view == null || anomalyPrefab == null || introductionIndex < 0)
            {
                Debug.LogError("El prólogo requiere cámara, prefab de anomalía y una introducción registrada en la compilación.", this);
                enabled = false;
                return;
            }

            Transform gaze = anomalyPrefab.transform.Find("Punto de mirada");
            localGaze = gaze != null ? gaze.localPosition * AnomalyScale : Vector3.up * 1.45f;
            signal = view.GetComponent<CorridorSignalGlitch>();
            ambience = view.GetComponent<AudioSource>();
            if (sting != null)
            {
                impact = gameObject.AddComponent<AudioSource>();
                impact.playOnAwake = false;
                impact.clip = sting;
            }
            if (revealCue != null)
            {
                revealAudio = gameObject.AddComponent<AudioSource>();
                revealAudio.playOnAwake = false;
                revealAudio.clip = revealCue;
            }
            Volume volume = view.GetComponentInChildren<Volume>();
            if (volume != null)
            {
                volume.profile.TryGet(out grain);
                volume.profile.TryGet(out grading);
                if (grain != null)
                {
                    baseGrainIntensity = grain.intensity.value;
                    baseGrainResponse = grain.response.value;
                }
            }
            var canvas = MaintenanceUi.CanvasFor(transform, "Guía del prólogo", 20);
            guide = new IntroductionWaypoint(canvas, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            blackout = MaintenanceUi.Tint(MaintenanceUi.Fill(canvas, "Corte a negro"), Color.black);
            shutDrawerPositions = drawers.Select(drawer => drawer.localPosition).ToArray();
            openDrawers = new bool[drawers.Length];
            BeginOpening();
            PrepareExitLight();
        }

        private void BeginOpening()
        {
            IsOpening = true;
            SetBlackout(1f);
            reducedMotion = MaintenanceUi.ReducedMotion;
            if (ambience != null)
            {
                ambienceVolume = ambience.volume;
                ambience.volume = 0f;
            }

            double start = AudioSettings.dspTime + .12;
            bodySoundsStart = start;
            struggleAudio = PlayOpeningSound("Estruendos del prólogo", view.transform, struggle, .84f, start);
            doorStartsAt = start + (struggle != null ? (double)struggle.samples / struggle.frequency : 0);
            doorAudio = PlayOpeningSound("Cierre de la puerta de entrada", entranceHinge != null ? entranceHinge.parent : transform,
                doorSlam, reducedMotion ? .48f : .88f, doorStartsAt, range: 8f);
            heartbeatAudio = PlayOpeningSound("Pulso interno", view.transform, heartbeat, .34f, start, loop: true);
            AudioClip breath = FirstPersonAvatar.Load()?.UsesFemalePrefab == true ? femaleBreath : maleBreath;
            breathAudio = PlayOpeningSound("Respiración del jugador", view.transform, breath, 0f, start, loop: true);
            openingFadeAt = doorStartsAt + (doorSlam != null ? DoorImpactOffset + .16 : 0);
            if (entranceHinge != null) closedEntrance = entranceHinge.localRotation;
        }

        private static AudioSource PlayOpeningSound(string label, Transform anchor, AudioClip clip, float gain,
            double start, bool loop = false, float range = 0f)
        {
            if (clip == null) return null;
            var emitter = new GameObject(label);
            emitter.transform.SetParent(anchor, false);
            AudioSource source = GameplayAudio.AddSource(emitter, range);
            source.clip = clip;
            source.volume = gain;
            source.loop = loop;
            if (loop) source.priority = 36;
            if (range > 0f) source.minDistance = 2f;
            source.PlayScheduled(start);
            return source;
        }

        private void AdvanceOpening()
        {
            double now = AudioSettings.dspTime;
            if (entranceHinge != null)
            {
                float close = Mathf.Clamp01((float)((now - doorStartsAt) / DoorImpactOffset));
                entranceHinge.localRotation = closedEntrance * Quaternion.Euler(0f, -24f * (1f - close * close), 0f);
            }
            float fade = Mathf.SmoothStep(0f, 1f, (float)((now - openingFadeAt) / OpeningFade));
            SetBlackout(1f - fade);
            if (ambience != null) ambience.volume = ambienceVolume * .56f * fade;
            if (fade < 1f) return;
            IsOpening = false;
            guideStartsAt = Time.unscaledTime + 2f;
            if (UnityEngine.Application.isFocused) HorrorCorridorExplorer.SetCursorLocked(true);
        }

        private void UpdateBodySounds()
        {
            double now = AudioSettings.dspTime;
            double seconds = now - bodySoundsStart;
            float playWeight = Mathf.SmoothStep(0f, 1f, (float)((now - openingFadeAt) / OpeningFade));
            float fadeIn = Mathf.SmoothStep(0f, 1f, (float)(seconds / 3.5));
            if (breathAudio != null)
                breathAudio.volume = Mathf.Lerp(.14f, BreathCeiling, playWeight) * fadeIn;
            if (heartbeatAudio != null)
                heartbeatAudio.volume = Mathf.Lerp(.34f, .41f, playWeight);

            if (seconds < .4 || AudioListener.pause) return;
            if (breathAudio != null && !breathAudio.isPlaying) breathAudio.Play();
            if (heartbeatAudio != null && !heartbeatAudio.isPlaying) heartbeatAudio.Play();
        }

        private void UpdateFatigue(float seconds, float moving)
        {
            fatigueWeight = Mathf.Lerp(fatigueWeight, moving, 1f - Mathf.Exp(-3.2f * seconds));
            fatiguePhase += seconds * Mathf.Lerp(2.8f, 4.6f, fatigueWeight);
            float breathing = Mathf.Sin(fatiguePhase);
            float sway = Mathf.Sin(fatiguePhase * .57f + Mathf.Sin(fatiguePhase * .19f) * .45f);
            float movement = MaintenanceUi.ReducedMotion ? .32f : 1f;
            float visible = Mathf.SmoothStep(0f, 1f, (float)(AudioSettings.dspTime - openingFadeAt - OpeningFade) / 1.1f);
            FatiguePose = new Vector3(
                (3.7f + 2.6f * fatigueWeight + breathing * .95f) * Mathf.Lerp(.75f, 1f, movement),
                sway * (1f + 1f * fatigueWeight) * movement,
                sway * (1.5f + 2.0f * fatigueWeight) * movement) * visible;
        }

        private void StopBodySounds()
        {
            if (heartbeatAudio != null) heartbeatAudio.Stop();
            if (breathAudio != null) breathAudio.Stop();
            FatiguePose = Vector3.zero;
        }

        private void OnDisable()
        {
            StopBodySounds();
            if (struggleAudio != null) struggleAudio.Stop();
            if (doorAudio != null) doorAudio.Stop();
            if (revealAudio != null) revealAudio.Stop();
            if (impact != null) impact.Stop();
            ResetDoorSignal();
            if (blackout != null) SetBlackout(0f);
            if (IsOpening && ambience != null) ambience.volume = ambienceVolume;
            if (entranceHinge != null && IsOpening) entranceHinge.localRotation = closedEntrance;
            IsOpening = false;
        }

        private void PrepareExitLight()
        {
            if (exitLight == null || fluorescentTube == null || unlitTube == null) return;
            var housing = exitLight.transform.parent;
            exitTubes = housing.GetComponentsInChildren<Renderer>().Where(piece => piece.name == "Tubo").ToArray();
            exitLightIntensity = exitLight.intensity;
            exitFlicker = new CorridorFlicker(new Vector2(1.6f, 3.6f), Time.unscaledTime);
            exitAudio = exitLight.GetComponent<AudioSource>();
            fluorescentHum = GameplayAudio.Loop(exitLight.transform, GameplayAudio.Shared?.fluorescentHum, .55f, 10f);
            SetExitLight(exitLightIntensity, true);
        }

        private void UpdateExitLight(float now)
        {
            if (exitFlicker == null || !exitLight.enabled) return;
            bool reduced = MaintenanceUi.ReducedMotion;
            if (now >= cutLampAt)
            {
                SetExitLight(0f, false);
                exitLight.enabled = false;
                if (fluorescentHum != null) fluorescentHum.Stop();
                if (exitTubes.Length > 0) exitTubes[0].gameObject.SetActive(false);
                if (exitTubes.Length > 1) exitTubes[1].transform.localRotation *= Quaternion.Euler(0f, 0f, 8f);
                return;
            }

            if (float.IsPositiveInfinity(cutLampAt) && route != RouteStep.Corner && transform.position.x > .85f)
            {
                cutLampAt = now + .12f;
                SetExitLight(exitLightIntensity * (reduced ? .42f : 1.38f), true);
                if (exitAudio != null && exitAudio.clip != null)
                    exitAudio.PlayOneShot(exitAudio.clip, reduced ? .32f : .92f);
                return;
            }

            if (!float.IsPositiveInfinity(cutLampAt)) return;
            float flicker = exitFlicker.Sample(now);
            bool on = reduced || flicker < .47f;
            SetExitLight(exitLightIntensity * (reduced ? .84f : on ? Mathf.Lerp(1f, .29f, flicker) : .024f), on);
        }

        private void SetExitLight(float intensity, bool lit)
        {
            exitLight.intensity = intensity;
            if (fluorescentHum != null) fluorescentHum.volume = lit ? .55f : .06f;
            if (tubesLit == lit) return;
            tubesLit = lit;
            foreach (Renderer tube in exitTubes)
                tube.sharedMaterial = lit ? fluorescentTube : unlitTube;
        }

        private void LateUpdate()
        {
            interactionPrompt = null;
            if (shot == ScareShot.Loading) return;
            if (apparition == null) UpdateBodySounds();
            if (IsOpening)
            {
                AdvanceOpening();
                return;
            }
            UpdateExitLight(Time.unscaledTime);
            if (apparition != null)
            {
                AdvanceScare(Time.unscaledDeltaTime);
                return;
            }

            UpdateFatigue(Time.deltaTime, explorer.IsImageMenuOpen || explorer.IsUsingSurvivalMenu ? 0f : explorer.WalkingIntensity);
            if (explorer.IsImageMenuOpen || explorer.IsUsingSurvivalMenu)
            {
                guide.Hide();
                return;
            }

            if (route == RouteStep.Corner && Reached(Corner, CornerRadius)) route = RouteStep.Classroom;
            if (route == RouteStep.Classroom && transform.position.x > ClassroomEntrance.x + .25f &&
                Mathf.Abs(transform.position.z - ClassroomEntrance.z) < .95f)
            {
                guide.Hide();
                route = RouteStep.Search;
            }

            if (route == RouteStep.Search || route == RouteStep.WrongKey)
            {
                UpdateDoorSignal(Time.unscaledTime);
                guide.ShowInstruction(route == RouteStep.WrongKey ? "Esa no es la llave." :
                    hasKey ? "Prueba la llave en la puerta de salida" : "Busca la llave para abrir la puerta");
                UpdateEscapeObjects();
                if (route == RouteStep.WrongKey)
                {
                    Vector3 towardApparition = apparitionPosition + localGaze - view.transform.position;
                    lookedAway |= Vector3.Dot(view.transform.forward, towardApparition.normalized) < .48f;
                    if (lookedAway && CanSeeApparition()) ShowApparition();
                }
                return;
            }

            if (GamePreferences.Read(GamePreferences.Guidance, 1) == 0)
            {
                guide.Hide();
                return;
            }

            if (route == RouteStep.Corner)
            {
                if (Time.unscaledTime >= guideStartsAt)
                    guide.ShowMarker(view, Corner + Vector3.up * 1.15f, "Investigar", .48f);
            }
            else guide.ShowMarker(view, ClassroomEntrance + Vector3.up * 1.15f, "Entra al aula");
        }

        private bool Reached(Vector3 position, float radius) =>
            Vector3.ProjectOnPlane(position - transform.position, Vector3.up).sqrMagnitude <= radius * radius;

        private void UpdateEscapeObjects()
        {
            for (int i = 0; i < drawers.Length; i++)
            {
                Vector3 target = shutDrawerPositions[i] + Vector3.back * (openDrawers[i] ? .39f : 0f);
                drawers[i].localPosition = Vector3.MoveTowards(drawers[i].localPosition, target, Time.deltaTime * 1.45f);
            }
            if (!explorer.CanReach || !explorer.TryAimHit(explorer.AimRay, 2.25f, QueryTriggerInteraction.Collide, out RaycastHit hit))
                return;

            if (!hasKey && classroomKey != null && openDrawers.Length > 0 && openDrawers[0] && hit.transform.IsChildOf(classroomKey))
                Offer("Recoger llave", hit, CollectKey);
            else if (escapeDoor != null && hit.transform.IsChildOf(escapeDoor))
            {
                if (route == RouteStep.Search && float.IsPositiveInfinity(doorRejectionAt))
                    Offer(hasKey ? "Probar la llave" : "Comprobar la puerta", hit, TryEscapeDoor);
            }
            else
                for (int index = 0; index < drawers.Length; index++)
                    if (hit.transform.IsChildOf(drawers[index]))
                    {
                        int drawer = index;
                        if (drawer == 0 && openDrawers[drawer] && !hasKey && classroomKey != null)
                            Offer("Recoger llave", hit, CollectKey);
                        else
                            Offer(openDrawers[drawer] ? "Cerrar cajón" : "Abrir cajón", hit, () => SetDrawer(drawer));
                        break;
                    }
        }

        private void Offer(string action, RaycastHit hit, System.Action interact)
        {
            interactionPrompt = "[E]  " + action;
            explorer.FocusHand(hit.transform, hit.point);
            if (Keyboard.current?.eKey.wasPressedThisFrame == true)
                explorer.InteractWithHand(() =>
                {
                    if (hit.collider != null && Vector3.Distance(explorer.Eyes.position, hit.collider.ClosestPoint(explorer.Eyes.position)) < 2.55f)
                        interact();
                });
        }

        private void SetDrawer(int index)
        {
            openDrawers[index] = !openDrawers[index];
            if (index == 0 && classroomKey != null && !hasKey) classroomKey.gameObject.SetActive(openDrawers[index]);
            GameplayAudio.Play(drawers[index], GameplayAudio.Shared?.door, .22f, 4f);
        }

        private void CollectKey()
        {
            if (hasKey || !openDrawers[0]) return;
            hasKey = true;
            explorer.ShowHeldItem(classroomKey.gameObject);
            classroomKey.gameObject.SetActive(false);
            GameplayAudio.Play(transform, GameplayAudio.Shared?.partPickup, .55f);
        }

        private void TryEscapeDoor()
        {
            if (route != RouteStep.Search || !float.IsPositiveInfinity(doorRejectionAt)) return;
            AudioClip latch = GameplayAudio.Shared?.door;
            GameplayAudio.Play(escapeDoor, latch, .32f, 5f);
            if (hasKey) doorRejectionAt = Time.unscaledTime + (latch != null ? latch.length : DoorLatchTime);
        }

        private void UpdateDoorSignal(float now)
        {
            if (now >= doorRejectionAt)
            {
                doorRejectionAt = float.PositiveInfinity;
                route = RouteStep.WrongKey;
                lookedAway = true;
                doorSignalEndsAt = now + DoorSignalTime;
                GameplayAudio.Play(escapeDoor, doorHiss, .12f, 5f);
            }

            if (doorSignalEndsAt <= 0f) return;
            if (now >= doorSignalEndsAt)
            {
                ResetDoorSignal();
                return;
            }

            float strength = Mathf.SmoothStep(0f, 1f, (doorSignalEndsAt - now) / DoorSignalTime);
            ApplyScareSignal(strength * .86f, strength * .9f);
            if (!reducedMotion && grain != null)
                grain.intensity.Override(Mathf.Lerp(baseGrainIntensity, 1f, strength));
        }

        private void ResetDoorSignal()
        {
            doorSignalEndsAt = 0f;
            if (signal != null)
            {
                signal.ScareInterference = 0f;
                signal.DarkSpecks = 0f;
                signal.TelevisionSnow = 0f;
            }
            if (grain != null)
            {
                grain.intensity.Override(baseGrainIntensity);
                grain.response.Override(baseGrainResponse);
            }
        }

        private void OnGUI()
        {
            if (interactionPrompt != null && apparition == null) MaintenanceUi.DrawAction(interactionPrompt);
        }

        private bool CanSeeApparition()
        {
            Vector3 target = apparitionPosition + localGaze;
            Vector3 point = view.WorldToViewportPoint(target);
            if (point.z < 1f || point.x < .23f || point.x > .77f || point.y < .20f || point.y > .80f)
                return false;

            return !Physics.Linecast(view.transform.position, target, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void ShowApparition()
        {
            ResetDoorSignal();
            StopBodySounds();
            Vector3 towardCamera = Vector3.ProjectOnPlane(view.transform.position - apparitionPosition, Vector3.up);
            apparition = Instantiate(anomalyPrefab, apparitionPosition, Quaternion.LookRotation(towardCamera)).transform;
            apparition.localScale *= AnomalyScale;
            reducedMotion = MaintenanceUi.ReducedMotion;
            revealCameraRotation = view.transform.localRotation;
            explorer.enabled = false;
            HorrorCorridorExplorer.SetCursorLocked(true);
            guide.Hide();
            explorer.PresentBeam(false);
            LightApparition();
            if (ambience != null) ambience.volume *= .24f;
            ApplyScareSignal(1f, 1f);
            if (revealAudio != null)
            {
                revealAudio.time = Mathf.Min(.48f, revealAudio.clip.length * .25f);
                revealAudio.volume = reducedMotion ? .13f : .28f;
                revealAudio.Play();
            }
            if (grading != null) revealExposure = grading.postExposure.value;
        }

        private void LightApparition()
        {
            var surface = new MaterialPropertyBlock();
            foreach (Renderer renderer in apparition.GetComponentsInChildren<Renderer>())
            {
                renderer.GetPropertyBlock(surface);
                surface.SetFloat("_Smoothness", .06f);
                surface.SetFloat("_Metallic", 0f);
                renderer.SetPropertyBlock(surface);
            }

            var key = new GameObject("Luz lateral de la aparición").AddComponent<Light>();
            apparitionLight = key;
            key.transform.SetParent(apparition, false);
            key.transform.localPosition = new Vector3(.38f, 1.02f, .89f);
            key.transform.localRotation = Quaternion.LookRotation(localGaze / AnomalyScale - key.transform.localPosition);
            key.type = LightType.Spot;
            key.color = new Color(.84f, .92f, 1f);
            key.intensity = 2.6f;
            key.range = 3.7f;
            key.spotAngle = 58f;
            key.innerSpotAngle = 40f;
            key.bounceIntensity = 0f;
        }

        private void AdvanceScare(float seconds)
        {
            elapsed += seconds;
            switch (shot)
            {
                case ScareShot.Reveal:
                    if (!reducedMotion)
                        view.transform.localRotation = revealCameraRotation * Quaternion.Euler(
                            Mathf.Sin(elapsed * 61f) * .38f, Mathf.Sin(elapsed * 47f) * .56f,
                            Mathf.Sin(elapsed * 76f) * .32f);
                    if (elapsed >= RevealTime) BeginShot(ScareShot.Darken);
                    break;
                case ScareShot.Darken:
                    float darkness = Mathf.SmoothStep(0f, 1f, elapsed / DarkenTime);
                    if (revealAudio != null) revealAudio.volume = (reducedMotion ? .13f : .28f) * (1f - darkness);
                    if (grading != null) grading.postExposure.Override(revealExposure - darkness * 1.2f);
                    SetBlackout(darkness);
                    if (elapsed >= DarkenTime) BeginShot(ScareShot.Hidden);
                    break;
                case ScareShot.Hidden when elapsed >= HiddenTime:
                    if (revealAudio != null) revealAudio.Stop();
                    if (!reducedMotion) BringApparitionClose();
                    apparitionLight.intensity = 3.7f;
                    if (grading != null) grading.postExposure.Override(revealExposure - .72f);
                    ApplyScareSignal(1f, .92f);
                    if (impact != null)
                    {
                        impact.volume = reducedMotion ? .43f : 1f;
                        impact.Play();
                    }
                    SetBlackout(0f);
                    BeginShot(ScareShot.CloseUp);
                    break;
                case ScareShot.CloseUp:
                    float settling = Mathf.Clamp01(elapsed / CloseUpTime);
                    float lift = settling * settling * (3f - 2f * settling);
                    if (grading != null)
                        grading.postExposure.Override(Mathf.Lerp(revealExposure - .72f, revealExposure - .42f, lift));
                    if (apparitionLight != null) apparitionLight.intensity = Mathf.Lerp(3.7f, 2.8f, lift);
                    ApplyScareSignal(Mathf.Lerp(1f, .91f, settling), Mathf.Lerp(1f, .84f, settling));
                    if (elapsed >= CloseUpTime)
                    {
                        if (ambience != null) ambience.Stop();
                        introductionLoad = SceneManager.LoadSceneAsync(introductionIndex, LoadSceneMode.Single);
                        introductionLoad.allowSceneActivation = false;
                        if (signal != null) signal.TelevisionSnow = reducedMotion ? .5f : 1f;
                        else SetBlackout(1f);
                        BeginShot(ScareShot.Television);
                    }
                    break;
                case ScareShot.Television when elapsed >= TelevisionTime:
                    SetBlackout(1f);
                    if (signal != null) signal.TelevisionSnow = 0f;
                    BeginShot(ScareShot.Blackout);
                    break;
                case ScareShot.Blackout when elapsed >= BlackoutTime && introductionLoad.progress >= .9f:
                    BeginShot(ScareShot.Loading);
                    introductionLoad.allowSceneActivation = true;
                    break;
            }
        }

        private void ApplyScareSignal(float interference, float darkSpecks = 0f)
        {
            if (signal != null)
            {
                signal.ScareInterference = reducedMotion ? .14f : interference;
                signal.DarkSpecks = reducedMotion ? 0f : darkSpecks;
            }
            if (!reducedMotion && grain != null)
            {
                grain.intensity.Override(1f);
                grain.response.Override(.22f);
            }
        }

        private void BringApparitionClose()
        {
            view.transform.localRotation = revealCameraRotation;
            Vector3 gaze = view.transform.position + view.transform.forward * CloseUpDistance;
            Vector3 towardPlayer = Vector3.ProjectOnPlane(view.transform.position - gaze, Vector3.up);
            Quaternion facing = Quaternion.LookRotation(towardPlayer);
            apparition.SetPositionAndRotation(gaze - facing * localGaze, facing);
        }

        private void SetBlackout(float opacity)
        {
            blackout.color = new Color(0f, 0f, 0f, opacity);
            blackout.gameObject.SetActive(opacity > 0f);
        }

        private void BeginShot(ScareShot next)
        {
            shot = next;
            elapsed = 0f;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.DrawWireSphere(Corner, CornerRadius);
            Gizmos.DrawWireSphere(apparitionPosition + Vector3.up, .45f);
        }

    }
}
