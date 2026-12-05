using UnityEngine;
using UnityEngine.InputSystem;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Survival;

namespace EcoElectry.Unity.Player
{
    [DisallowMultipleComponent, RequireComponent(typeof(CharacterController))]
    public sealed class HorrorCorridorExplorer : MonoBehaviour
    {
        [SerializeField] private InputActionAsset controls;
        [SerializeField] private Camera view;
        [SerializeField, Tooltip("Modelo especial para esta instancia. Vacío usa el catálogo compartido.")]
        private GameObject bodyPrefab;
        [SerializeField] private Light flashlight;
        [SerializeField] private string flashlightBinding = "<Keyboard>/f";
        [SerializeField] private bool flashlightStartsOn = true;
        [SerializeField, Range(0f, 1f)] private float flashlightFlickerDepth = 0.88f;
        [SerializeField] private Vector2 flashlightFlickerInterval = new Vector2(4f, 9f);
        [SerializeField] private Key brightnessMenuKey = Key.B;
        [SerializeField] private string brightnessPreferenceKey = "";
        [SerializeField] private string grainPreferenceKey = "";
        [SerializeField, Min(0.1f)] private float walkSpeed = 1.7f;
        [SerializeField, Min(1f)] private float sprintMultiplier = 1.5f;
        [SerializeField, Range(0f, 1f)] private float terrainFootAdjustment = 1f;
        [SerializeField, Range(0f, .04f)] private float stepLeadCorrection = .012f;
        [SerializeField, Min(0.01f)] private float accelerationTime = 0.16f;
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.12f;
        [SerializeField, Min(0.1f)] private float eyeHeight = 1.65f;
        [SerializeField, Min(0.1f)] private float stepLength = 0.72f;
        [SerializeField, Min(0.1f)] private float jumpHeight = 0.64f;

        private const float JumpAnticipation = .13f;
        private const float JumpBuffer = .15f;
        private const float JumpGroundGrace = .09f;
        private const float GroundStickSpeed = 2f;
        private const float TerminalFallSpeed = 28f;
        private const float SprintDuration = 5f;
        private const float CampaignFastSprintSpeed = 4.30f;
        private const float CampaignFastCameraStrength = 1.70f;

        private CharacterController body;
        private InputAction move;
        private InputAction look;
        private InputAction sprint;
        private InputAction jump;
        private InputAction toggleLight;
        private CorridorBrightness brightness;
        private CorridorFlicker flashlightFlicker;
        private SurvivalScene survival;
        private HorrorPrologue prologue;
        private float flashlightIntensity;
        private float flashlightAimDistance, flashlightFarTime;
        private Transform flashlightMount;
        private Pose flashlightMountPose;
        private Vector3 velocity;
        private float fallSpeed;
        private float jumpBuffer, jumpWindup, airTime, jumpGroundGrace;
        private bool jumped, jumpContactThisFrame;
        private float pitch;
        private float stepDistance;
        private AudioSource footsteps;
        private AudioSource jumpContacts;
        private AudioClip[] concreteSteps;
        private AudioClip concreteLanding, concreteHeavyLanding;
        private int stepSoundIndex;
        private AudioSource schoolAmbience;
        private bool sprintLatched;
        private bool fastSprintRequested;
        private float sprintRemaining = SprintDuration;
        private float sprintRecoveryDelay, sprintMotion, sprintPhase;
        private float sprintWalkPace;
        private bool sprintExhausted, runningNow, fastRunningNow, schoolAmbienceMuted;
        private float fearBreathWeight;
        private AudioSource playerBreath;
        private FirstPersonBody presentation;
        private LocomotionLabView locomotionLab;
        private float dressing, dressingCrouch;
        private Vector3 groundVelocity;
        private Vector3 walkIntent;
        private Transform eyes;
        private Vector3 cameraMotion, cameraMotionVelocity, cameraGaitAngles;
        private RaycastHit[] cameraHits;
        private readonly RaycastHit[] paceHits = new RaycastHit[8];
        private readonly RaycastHit[] aimHits = new RaycastHit[16];
        private bool thirdPerson;
        private float cameraDistance = -1f;
        internal Transform Eyes => eyes != null ? eyes : view.transform;
        internal Ray AimRay => new(Eyes.position, Eyes.forward);
        internal bool CanChangePerspective => isActiveAndEnabled && presentation != null && view.isActiveAndEnabled;
        internal bool IsThirdPerson => thirdPerson;
        internal float RegularSprintSpeed => walkSpeed * sprintMultiplier;
        internal float PlanarSpeed => groundVelocity.magnitude;
        internal bool IsUsingSurvivalMenu => survival?.BlocksExplorerInput == true;
        internal bool PrologueControlsRestricted => prologue != null && prologue.isActiveAndEnabled;
        internal float WalkingIntensity => Mathf.Clamp01(groundVelocity.magnitude / Mathf.Max(.1f, walkSpeed));
        private bool IsPrologueOpening => PrologueControlsRestricted && prologue.IsOpening;
        internal bool CanReach => isActiveAndEnabled && view != null && view.isActiveAndEnabled && Time.timeScale > 0f &&
            Cursor.lockState == CursorLockMode.Locked && !IsImageMenuOpen && !IsUsingSurvivalMenu && !IsPrologueOpening;
        internal bool IsImageMenuOpen => brightness?.IsOpen == true;
        private int imageMenuClosedFrame = -1;
        internal bool ClosedImageMenuThisFrame => imageMenuClosedFrame == Time.frameCount;
        internal Camera WorkshopView => view;
        internal bool OnWorkshopLadder { get; set; }

        internal void SetWorkshopCamera(bool mounted)
        {
            if (brightness != null) brightness.WorkshopCamera = mounted;
        }

        internal bool TryAimHit(Ray ray, float reach, QueryTriggerInteraction triggers, out RaycastHit bestHit)
        {
            int count = Physics.RaycastNonAlloc(ray, aimHits, reach, Physics.DefaultRaycastLayers, triggers);
            RaycastHit[] hits = aimHits;
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(ray, reach, Physics.DefaultRaycastLayers, triggers);
                count = hits.Length;
            }

            bestHit = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance >= nearest || hit.collider.transform.IsChildOf(transform)) continue;
                nearest = hit.distance;
                bestHit = hit;
            }
            return bestHit.collider != null;
        }

        internal void ResetMovement()
        {
            velocity = Vector3.zero;
            groundVelocity = Vector3.zero;
            walkIntent = Vector3.zero;
            presentation?.Reset();
            fallSpeed = 0f;
            jumpBuffer = jumpWindup = airTime = jumpGroundGrace = 0f;
            jumped = jumpContactThisFrame = false;
            pitch = 0f;
            cameraDistance = -1f;
            cameraMotion = cameraMotionVelocity = cameraGaitAngles = Vector3.zero;
            flashlightAimDistance = flashlightFarTime = 0f;
            stepDistance = 0f;
            sprintLatched = false;
            fastSprintRequested = false;
            sprintRemaining = SprintDuration;
            sprintRecoveryDelay = sprintMotion = sprintPhase = 0f;
            sprintExhausted = runningNow = fastRunningNow = false;
            ApplyView();
        }

        private void Awake()
        {
            locomotionLab = GetComponent<LocomotionLabView>();
            body = GetComponent<CharacterController>();
            survival = GetComponent<SurvivalScene>();
            prologue = GetComponent<HorrorPrologue>();
            move = controls?.FindAction("Player/Move")?.Clone();
            look = controls?.FindAction("Player/Look")?.Clone();
            if (move == null || look == null || view == null || flashlight == null)
            {
                Debug.LogError("El prototipo de pasillos requiere cámara, linterna y las acciones Player/Move y Player/Look.", this);
                enabled = false;
                return;
            }

            var footEmitter = new GameObject("Pisadas del jugador");
            footEmitter.transform.SetParent(transform, false);
            footsteps = GameplayAudio.AddSource(footEmitter, 6f);
            var jumpEmitter = new GameObject("Impulso y aterrizaje");
            jumpEmitter.transform.SetParent(transform, false);
            jumpContacts = GameplayAudio.AddSource(jumpEmitter, 7f);
            var audio = GameplayAudio.Shared;
            AudioClip breath = FirstPersonAvatar.Load()?.UsesFemalePrefab == true
                ? audio?.femaleSprintBreath : audio?.maleSprintBreath;
            ConfigureBreathing(breath);
            concreteSteps = Resources.LoadAll<AudioClip>("Pisadas/Concreto");
            concreteLanding = Resources.Load<AudioClip>("Pisadas/Impactos/Aterrizaje_Concreto_Suave");
            concreteHeavyLanding = Resources.Load<AudioClip>("Pisadas/Impactos/Aterrizaje_Concreto_Fuerte");
            sprint = controls.FindAction("Player/Sprint")?.Clone();
            if (sprint != null && locomotionLab == null)
            {
                for (int i = 0; i < sprint.bindings.Count; i++)
                {
                    switch (sprint.bindings[i].path)
                    {
                        case "<Keyboard>/leftShift": sprint.ApplyBindingOverride(i, "<Keyboard>/leftCtrl"); break;
                        case "<Keyboard>/rightShift": sprint.ApplyBindingOverride(i, "<Keyboard>/rightCtrl"); break;
                    }
                }
            }
            jump = controls.FindAction("Player/Jump")?.Clone() ??
                new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            toggleLight = new InputAction("Flashlight", InputActionType.Button, flashlightBinding);
            brightness = new CorridorBrightness(view, flashlight, brightnessPreferenceKey, grainPreferenceKey);
            flashlightIntensity = flashlight.intensity;
            flashlightMount = flashlight.transform.parent;
            flashlightMountPose = new Pose(flashlight.transform.localPosition, flashlight.transform.localRotation);
            flashlightFlicker = new CorridorFlicker(flashlightFlickerInterval, Time.time);
            flashlight.enabled = flashlightStartsOn;
            eyes = new GameObject("Punto de vista del jugador").transform;
            eyes.SetParent(view.transform.parent, false);
            ApplyView();
            GameObject prefab = bodyPrefab != null ? bodyPrefab : FirstPersonAvatar.Load()?.Prefab;
            presentation = FirstPersonBody.Create(transform, body, eyes, prefab);
            if (presentation != null) gameObject.AddComponent<FirstPersonBodyDriver>();
        }

        private void OnEnable()
        {
            if (view && flashlight) Rendering.SchoolAtmosphereFeature.Bind(view, flashlight);
            move?.Enable();
            if (schoolAmbience != null)
            {
                if (!schoolAmbienceMuted) schoolAmbience.Play();
            }
            else if (gameObject.scene.name is "Level01" or "Level02")
                schoolAmbience = GameplayAudio.Loop(transform, GameplayAudio.Shared?.schoolHall, .15f);
            look?.Enable();
            sprint?.Enable();
            jump?.Enable();
            toggleLight?.Enable();
            flashlightFlicker?.Restart(Time.time);
            if (UnityEngine.Application.isFocused) SetCursorLocked(true);
        }

        private void OnDisable()
        {
            Rendering.SchoolAtmosphereFeature.Unbind(view, flashlight);
            move?.Disable();
            look?.Disable();
            sprint?.Disable();
            jump?.Disable();
            toggleLight?.Disable();
            brightness?.Close();
            if (footsteps != null) footsteps.Stop();
            if (jumpContacts != null) jumpContacts.Stop();
            if (schoolAmbience != null) schoolAmbience.Stop();
            StopBreathing();
            runningNow = fastRunningNow = false;
            sprintMotion = 0f;
            stepDistance = 0f;
            if (flashlightFlicker != null && flashlight != null) flashlight.intensity = flashlightIntensity;
            velocity = Vector3.zero;
            groundVelocity = Vector3.zero;
            walkIntent = Vector3.zero;
            RestoreFirstPerson();
            presentation?.Release();
            cameraMotion = cameraMotionVelocity = cameraGaitAngles = Vector3.zero;
            fallSpeed = 0f;
            jumpBuffer = jumpWindup = airTime = jumpGroundGrace = 0f;
            jumped = jumpContactThisFrame = false;
            sprintLatched = false;
            SetCursorLocked(false);
        }

        private void OnDestroy()
        {
            move?.Dispose();
            look?.Dispose();
            sprint?.Dispose();
            jump?.Dispose();
            toggleLight?.Dispose();
            presentation?.Dispose();
            if (eyes != null) Destroy(eyes.gameObject);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) SetCursorLocked(false);
        }

        internal static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void Update()
        {
            runningNow = fastRunningNow = false;
            walkIntent = Vector3.zero;
            jumpContactThisFrame = false;
            if (IsPrologueOpening || IsUsingSurvivalMenu || locomotionLab?.IsTuning == true || dressing > .001f && !OnWorkshopLadder)
            {
                velocity = Vector3.zero;
                groundVelocity = Vector3.zero;
                jumpBuffer = jumpWindup = jumpGroundGrace = 0f;
                return;
            }
            if (Time.deltaTime <= 0f) return;

            var keyboard = Keyboard.current;
            bool escapePressed = keyboard?.escapeKey.wasPressedThisFrame == true;
            bool brightnessPressed = brightness != null && brightnessMenuKey != Key.None &&
                keyboard?[brightnessMenuKey].wasPressedThisFrame == true;

            if (brightness?.IsOpen == true)
            {
                if (brightnessPressed || escapePressed)
                {
                    brightness.Close();
                    imageMenuClosedFrame = Time.frameCount;
                    SetCursorLocked(true);
                }
                return;
            }

            if (brightnessPressed)
            {
                brightness.Open();
                velocity = Vector3.zero;
                groundVelocity = Vector3.zero;
                jumpBuffer = jumpWindup = 0f;
                SetCursorLocked(false);
                return;
            }

            if (escapePressed && survival?.UsesPauseMenu != true) SetCursorLocked(false);
            else if (Mouse.current?.leftButton.wasPressedThisFrame == true) SetCursorLocked(true);
            if (!PrologueControlsRestricted && toggleLight.WasPressedThisFrame())
            {
                if (survival != null && survival.IsReady) survival.ToggleFlashlight();
                else PresentBeam(!flashlight.enabled);
            }

            Vector2 delta = look.ReadValue<Vector2>();
            if (look.activeControl?.device is Gamepad)
                delta *= 110f * Time.deltaTime * GamePreferences.Read(GamePreferences.Controller, 1f);
            else if (Cursor.lockState == CursorLockMode.Locked)
                delta *= mouseSensitivity * GamePreferences.Read(GamePreferences.Mouse, 1f);
            else delta = Vector2.zero;
            if (GamePreferences.Read(GamePreferences.Invert, 0) != 0) delta.y = -delta.y;
            transform.Rotate(0f, delta.x, 0f);
            pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            if (OnWorkshopLadder) return;
            bool canSprint = !PrologueControlsRestricted;
            bool toggle = canSprint && GamePreferences.Read(GamePreferences.Sprint, 0) != 0;
            if (toggle && sprint?.WasPressedThisFrame() == true) sprintLatched = !sprintLatched;
            if (jump.WasPressedThisFrame()) jumpBuffer = JumpBuffer;
            fastSprintRequested = canSprint && keyboard != null && (locomotionLab != null
                ? keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed
                : keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            Walk(move.ReadValue<Vector2>(), Time.deltaTime,
                canSprint && (toggle ? sprintLatched : sprint?.IsPressed() == true));
        }

        private void Walk(Vector2 input, float dt, bool sprinting)
        {
            input = Vector2.ClampMagnitude(input, 1f);
            // Allow forward and forward-diagonal sprint, including analog input.
            if (!sprinting && !fastSprintRequested && sprintRemaining >= 1f) sprintExhausted = false;
            bool canRun = !sprintExhausted && sprintRemaining > 0f;
            bool fastSprint = canRun && fastSprintRequested && input.y > .96f && Mathf.Abs(input.x) < .16f;
            sprinting = canRun && (fastSprint || sprinting && input.y > .1f && input.y >= Mathf.Abs(input.x) * .98f);
            float strafe = Mathf.InverseLerp(.70f, 1f, Mathf.Abs(input.normalized.x));
            float diagonal = Mathf.Abs(input.normalized.x * input.normalized.y) * 2f;
            // Set a sustainable pace for the whole step. The collider must keep advancing
            // between contacts instead of speeding up and braking with each ankle.
            sprintWalkPace = walkSpeed * Mathf.Lerp(1f, .45f, strafe) * Mathf.Lerp(1f, .70f, diagonal) *
                Mathf.Lerp(1f, .88f, -input.y);
            float speed = sprintWalkPace * (sprinting ? sprintMultiplier : 1f);
            if (fastSprint) speed = locomotionLab?.FastSprintSpeed ?? CampaignFastSprintSpeed;
            float recoverySpeed = presentation?.LandingMovementScale ?? 1f;
            Vector3 direction = transform.TransformDirection(new Vector3(input.x, 0f, input.y));
            if (sprinting && body.isGrounded && HasStairTreads(direction.normalized))
            {
                speed = Mathf.Min(speed, walkSpeed * .96f);
                fastSprint = false;
                sprinting = false;
            }
            Vector3 target = direction * (speed * recoverySpeed);
            walkIntent = target;
            bool wasGrounded = body.isGrounded && !jumped;
            presentation?.SetGaitOptions(sprinting, fastSprint, sprintMultiplier * walkSpeed,
                terrainFootAdjustment, stepLeadCorrection);
            Vector3 previousVelocity = velocity;
            jumpContactThisFrame = false;
            // Air input steers the launch momentum. Releasing the keys preserves it.
            if (wasGrounded || input.sqrMagnitude > .001f)
                velocity = Vector3.MoveTowards(velocity, target,
                    speed * dt * (wasGrounded ? 1f : .43f) / accelerationTime);
            float gravity = Mathf.Min(-.01f, Physics.gravity.y);
            bool launching = ResolveJump(wasGrounded && recoverySpeed > .64f, dt, out float anticipation);
            if (launching) fallSpeed = Mathf.Sqrt(-2f * gravity * jumpHeight);
            bool groundedMove = wasGrounded && !launching;
            float verticalSpeed = groundedMove ? -GroundStickSpeed : fallSpeed;
            float descentTime = jumped ? Mathf.Clamp(dt - fallSpeed / -gravity, 0f, dt) : 0f;
            // Preserve takeoff and use a slightly stronger pull during the jump's descent.
            float extraGravity = gravity * .22f;
            float baseFallSpeed = Mathf.Max(-TerminalFallSpeed, fallSpeed + gravity * dt);
            float nextFallSpeed = groundedMove ? 0f : Mathf.Max(-TerminalFallSpeed, baseFallSpeed + extraGravity * descentTime);
            float verticalDistance = groundedMove ? verticalSpeed * dt :
                ((fallSpeed + baseFallSpeed) * dt + (nextFallSpeed - baseFallSpeed) * descentTime) * .5f;
            Vector3 displacement = (previousVelocity + velocity) * (.5f * dt);
            if (groundedMove && presentation != null && terrainFootAdjustment > 0f)
                displacement += presentation.TerrainSteering(direction, dt);

            Vector3 before = transform.position;
            CollisionFlags contacts = body.Move(displacement + Vector3.up * verticalDistance);
            Vector3 actual = transform.position - before;
            fallSpeed = (contacts & CollisionFlags.Above) != 0 && nextFallSpeed > 0f ? 0f : nextFallSpeed;
            bool onGround = (contacts & CollisionFlags.Below) != 0 && verticalDistance <= 0f;
            if (launching && actual.y > .0001f)
            {
                jumped = jumpContactThisFrame = true;
                stepDistance = 0f;
                PlayJumpContact(0f, true, actual);
            }

            float impact = 0f;
            if (onGround)
            {
                if (jumped || airTime >= .12f)
                {
                    float contactGravity = gravity + (descentTime > 0f ? extraGravity : 0f);
                    float impactVelocity = Mathf.Sqrt(Mathf.Max(0f, verticalSpeed * verticalSpeed +
                        2f * contactGravity * Mathf.Min(0f, actual.y)));
                    impact = Mathf.Min(Mathf.Max(0f, -fallSpeed), impactVelocity);
                    stepDistance = 0f;
                    jumpContactThisFrame = true;
                    if (jumped || impact > 2f) PlayJumpContact(impact, false, Vector3.zero);
                }
                jumped = false;
                airTime = 0f;
                fallSpeed = 0f;
            }
            else
            {
                airTime += dt;
                if (groundedMove) fallSpeed = gravity * dt;
            }
            bool leavingLedge = airTime >= .06f && fallSpeed < -.45f;
            presentation?.SetVerticalMotion(anticipation, jumped || leavingLedge, fallSpeed, impact);

            actual.y = 0f;
            groundVelocity = actual / dt;
            runningNow = sprinting && groundVelocity.sqrMagnitude > .09f;
            fastRunningNow = runningNow && fastSprint;
            UpdateSprintEnergy(dt);
            if (presentation == null && onGround && !jumpContactThisFrame)
                UpdateUnriggedFootsteps(actual.magnitude, sprinting && speed > walkSpeed);
        }

        private void UpdateSprintEnergy(float dt)
        {
            if (runningNow)
            {
                sprintRecoveryDelay = .85f;
                sprintRemaining = Mathf.Max(0f, sprintRemaining - dt);
                if (sprintRemaining <= 0f)
                {
                    sprintExhausted = true;
                    sprintLatched = false;
                }
                return;
            }
            sprintRecoveryDelay -= dt;
            if (sprintRecoveryDelay <= 0f) sprintRemaining = Mathf.Min(SprintDuration, sprintRemaining + dt * 1.25f);
        }

        private void UpdateSprintPresentation()
        {
            bool presenting = !fieldCinematic && !IsUsingSurvivalMenu && !IsImageMenuOpen;
            bool active = runningNow && presenting;
            float dt = Time.unscaledDeltaTime;
            if (presentation == null && (active || sprintMotion > .001f))
                sprintPhase = Mathf.Repeat(sprintPhase + dt * (2f * Mathf.PI / .56f), 2f * Mathf.PI);
            else sprintPhase = 0f;
            float swing = active ? (fastRunningNow ? 1f : .25f) : 0f;
            sprintMotion = Mathf.MoveTowards(sprintMotion, swing, dt * 5f);

            if (playerBreath == null) return;
            float exertion = active ? Mathf.InverseLerp(1.5f, 0f, sprintRemaining) : 0f;
            float runningVolume = active ? Mathf.Lerp(.115f, .15f, exertion) : 0f;
            if (locomotionLab == null)
            {
                float staminaUsed = 1f - sprintRemaining / SprintDuration;
                exertion = Mathf.SmoothStep(0f, 1f, staminaUsed);
                runningVolume = .15f * exertion;
            }
            float fearVolume = Mathf.Lerp(.027f, .034f, exertion);
            float volume = presenting ? Mathf.Lerp(runningVolume, fearVolume, fearBreathWeight) : 0f;
            playerBreath.pitch = Mathf.MoveTowards(playerBreath.pitch, 1f + .08f * exertion, dt * .35f);
            playerBreath.volume = Mathf.MoveTowards(playerBreath.volume, volume, dt * .32f);
            if (volume > .001f && !playerBreath.isPlaying) playerBreath.Play();
            else if (volume <= .001f && playerBreath.volume <= .001f && playerBreath.isPlaying) playerBreath.Stop();
        }

        private Vector3 SprintLampAngles()
        {
            if (MaintenanceUi.ReducedMotion || sprintMotion <= 0f) return Vector3.zero;
            float side = presentation?.RunningLampSway ?? Mathf.Sin(sprintPhase);
            return new Vector3(4.5f * (1f - side * side), 13f * side, 0f) * sprintMotion;
        }

        internal void ConfigureBreathing(AudioClip clip)
        {
            if (clip == null || playerBreath != null && playerBreath.clip == clip) return;
            if (playerBreath == null)
            {
                playerBreath = GameplayAudio.AddSource(view.gameObject, 0f);
                playerBreath.loop = true;
            }
            StopBreathing();
            playerBreath.clip = clip;
        }

        private void StopBreathing()
        {
            if (playerBreath == null) return;
            playerBreath.Stop();
            playerBreath.volume = 0f;
            playerBreath.pitch = 1f;
        }

        internal void SetFieldFearAudio(float tension, bool lostSanity)
        {
            fearBreathWeight = tension;
            if (lostSanity && !schoolAmbienceMuted)
            {
                schoolAmbienceMuted = true;
                schoolAmbience?.Stop();
            }
        }

        private bool ResolveJump(bool supported, float dt, out float anticipation)
        {
            anticipation = 0f;
            jumpGroundGrace = supported ? JumpGroundGrace : Mathf.Max(0f, jumpGroundGrace - dt);
            if (!jumped && jumpBuffer > 0f && jumpWindup <= 0f && jumpGroundGrace > 0f)
            {
                jumpWindup = supported ? JumpAnticipation : dt;
                jumpBuffer = 0f;
            }
            jumpBuffer = Mathf.Max(0f, jumpBuffer - dt);
            if (jumpWindup <= 0f) return false;
            if (jumpGroundGrace <= 0f)
            {
                jumpWindup = 0f;
                return false;
            }
            jumpWindup = Mathf.Max(0f, jumpWindup - dt);
            anticipation = supported ? Mathf.SmoothStep(0f, 1f, 1f - jumpWindup / JumpAnticipation) : 0f;
            if (jumpWindup > 0f) return false;
            jumpGroundGrace = 0f;
            return true;
        }

        private bool HasStairTreads(Vector3 direction)
        {
            Bounds bounds = body.bounds;
            Vector3 origin = new(bounds.center.x, bounds.min.y + .49f, bounds.center.z);
            float previous = origin.y - .49f;
            for (int sample = 0; sample < 3; sample++)
            {
                int count = Physics.RaycastNonAlloc(origin + direction * (.27f * sample), Vector3.down,
                    paceHits, 1.04f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float nearest = float.PositiveInfinity;
                float height = previous;
                bool flat = false;
                for (int i = 0; i < count; i++)
                {
                    RaycastHit hit = paceHits[i];
                    if (hit.distance >= nearest || hit.normal.y < .65f || hit.transform.IsChildOf(transform)) continue;
                    nearest = hit.distance;
                    height = hit.point.y;
                    flat = hit.normal.y > .996f;
                }
                float change = Mathf.Abs(height - previous);
                if (sample > 0 && flat && change >= .105f && change <= body.stepOffset + .025f) return true;
                previous = height;
            }
            return false;
        }

        private void UpdateUnriggedFootsteps(float distance, bool sprinting)
        {
            if (distance <= 0f) return;
            stepDistance += distance;
            float stride = stepLength * (sprinting ? .94f : 1f);
            if (stepDistance < stride) return;
            stepDistance %= stride;

            Bounds capsule = body.bounds;
            PlayFootfall(new Vector3(capsule.center.x, capsule.min.y, capsule.center.z), sprinting ? 1f : .35f);
        }

        private void PlayFootfall(Vector3 contact, float strength)
        {
            if (concreteSteps.Length == 0 || footsteps == null) return;
            footsteps.transform.position = contact + Vector3.up * .06f;
            footsteps.pitch = Mathf.Lerp(.96f, 1.04f, strength) * Random.Range(.97f, 1.03f);
            footsteps.PlayOneShot(concreteSteps[stepSoundIndex], Mathf.Lerp(.25f, .39f, strength));
            stepSoundIndex = (stepSoundIndex + 1) % concreteSteps.Length;
        }

        private void PlayJumpContact(float impact, bool takeoff, Vector3 offsetFromContact)
        {
            AudioClip clip = takeoff
                ? concreteSteps.Length > 0 ? concreteSteps[stepSoundIndex] : null
                : impact >= 6.8f && concreteHeavyLanding != null ? concreteHeavyLanding : concreteLanding;
            if (clip == null || jumpContacts == null) return;
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 7.8f, impact));
            Bounds capsule = body.bounds;
            jumpContacts.transform.position = new Vector3(capsule.center.x, capsule.min.y + .06f, capsule.center.z) -
                offsetFromContact;
            jumpContacts.pitch = takeoff ? 1.04f : Mathf.Lerp(1.06f, .94f, weight);
            jumpContacts.PlayOneShot(clip, takeoff ? .20f : Mathf.Lerp(.30f, .75f, weight));
        }

        private void LateUpdate()
        {
            UpdateSprintPresentation();
            if (presentation == null) ApplyView();
            if (presentation?.LampEmitter == null && flashlight.transform.parent == flashlightMount && !fieldCinematic)
                flashlight.transform.localRotation = flashlightMountPose.rotation * Quaternion.Euler(SprintLampAngles());
            if (flashlight.enabled)
                flashlight.intensity = flashlightIntensity * (1f - flashlightFlickerDepth * flashlightFlicker.Sample(Time.time));
        }

        public void FocusHand(Transform anchor, Vector3 point)
        {
            if (CanReach) presentation?.Focus(anchor, point);
        }

        public void InteractWithHand(System.Action action)
        {
            if (presentation == null) action();
            else if (CanReach) presentation.Interact(action);
        }

        internal void FollowProp(Transform prop, HandGripKind kind = HandGripKind.Cassette, Transform surface = null) =>
            presentation?.FollowProp(prop, kind, surface);

        internal Transform PropGrip => presentation?.PropGrip;

        internal Levels.IWorkshopProtection WorkshopProtection() => presentation?.WorkshopProtection();
        internal Vector3 WorkshopCuffCenter(bool right, float offset) =>
            presentation?.WorkshopCuffCenter(right, offset) ?? transform.position;
        internal Vector3 WorkshopPinchCenter(bool right) =>
            presentation?.WorkshopPinchCenter(right) ?? transform.position;
        internal void PresentMirrorBody(bool reflecting) => presentation?.SetThirdPerson(reflecting || IsThirdPerson);
        internal void MountWorkshopDevice(GameObject source, bool helmet) => presentation?.MountWorkshopDevice(source, helmet);
        internal float WorkshopEyeHeight => eyeHeight;
        internal void SetWorkshopPose(float weight,float crouch,Vector3? left,Vector3? right,
            Levels.WorkshopHandPose? leftDetail = null, Levels.WorkshopHandPose? rightDetail = null)
        {
            dressing = weight;
            dressingCrouch = crouch;
            presentation?.SetWorkshopPose(weight,crouch,left,right,leftDetail,rightDetail);
        }

        internal void CarryProp(Transform surface) => presentation?.CarryProp(surface);

        internal void MoveOnWorkshopLadder(Vector3 position) => body.Move(position - transform.position);

        internal void SetFieldFatigue(Vector3 pose) => fieldFatigue = pose;
        private Vector3 fieldFatigue;
        private bool fieldCinematic;

        internal void BeginFieldFall()
        {
            RestoreFirstPerson();
            fieldCinematic = true;
            schoolAmbience?.Stop();
            StopBreathing();
            presentation?.BeginFieldFall();
        }

        internal void ShowFieldCaptureBody(bool visible) => presentation?.ShowFieldCaptureBody(visible);
        internal Vector3 FieldCaptureLegCenter => presentation?.FieldCaptureLegCenter ?? transform.position;

        internal Vector3 PoseFieldCapture(Vector3 center,Vector3 direction,float floor,float effort,float elapsed) =>
            presentation != null ? presentation.PoseFieldCapture(center,direction,floor,effort,elapsed) : center;

        internal void SetPracticeGrip(HandGripKind kind, Transform surface = null) => presentation?.SetPracticeGrip(kind, surface);

        internal void ShowHeldItem(GameObject model) => presentation?.HoldItem(model, flashlight: false);
        internal void EquipWorkshopTool(GameObject model) => presentation?.HoldItem(model, flashlight: false, persistent: true);

        internal void EquipFlashlight(GameObject model)
        {
            if (presentation == null) return;
            if (model == null)
            {
                flashlight.transform.SetParent(flashlightMount, false);
                PresentBeam(false);
            }
            presentation.HoldItem(model, flashlight: true);
            flashlightAimDistance = flashlightFarTime = 0f;
            Transform lens = presentation.LampEmitter;
            this.flashlight.transform.SetParent(lens != null ? lens : flashlightMount, false);
            this.flashlight.transform.SetLocalPositionAndRotation(lens != null ? Vector3.zero : flashlightMountPose.position,
                lens != null ? Quaternion.identity : flashlightMountPose.rotation);
            presentation.SetLampLit(this.flashlight.enabled, this.flashlight.color);
        }

        internal void PresentBody()
        {
            if (fieldCinematic || !isActiveAndEnabled || view == null || !view.isActiveAndEnabled) return;
            bool canAnimate = survival?.BlocksExplorerInput != true && !IsImageMenuOpen;
            if (presentation != null)
                presentation.FatiguePose = PrologueControlsRestricted ? prologue.FatiguePose : fieldFatigue;
            if (presentation?.LampEmitter != null)
                presentation.LampAimPoint = FlashlightAimPoint();
            presentation?.Tick(canAnimate ? groundVelocity : Vector3.zero, canAnimate ? walkIntent : Vector3.zero,
                runningNow ? sprintWalkPace : walkSpeed, CanReach, body.isGrounded, Time.deltaTime);
            if (presentation == null) return;
            if (canAnimate && presentation.TakeFootfall(out Vector3 contact, out float strength) && !jumpContactThisFrame)
                PlayFootfall(contact, strength);
            if (MaintenanceUi.ReducedMotion)
                cameraMotion = cameraMotionVelocity = cameraGaitAngles = Vector3.zero;
            else
            {
                float cameraStrength = fastRunningNow ? locomotionLab?.FastCameraStrength ?? CampaignFastCameraStrength : 1f;
                cameraMotion = Vector3.SmoothDamp(cameraMotion, presentation.BodyCameraOffset * cameraStrength,
                    ref cameraMotionVelocity, runningNow ? .075f : .11f, .28f, Time.deltaTime);
                cameraGaitAngles = Vector3.Lerp(cameraGaitAngles,
                    canAnimate ? presentation.RunningViewAngles * cameraStrength : Vector3.zero,
                    1f - Mathf.Exp(-18f * Time.deltaTime));
            }
            ApplyView();
        }

        private Vector3 AimPoint(float range)
        {
            Ray ray = AimRay;
            return ray.GetPoint(AimDistance(ray, range));
        }

        private float AimDistance(Ray ray, float range)
        {
            if (TryAimHit(ray, range, QueryTriggerInteraction.Ignore, out RaycastHit hit))
                return Mathf.Max(hit.distance, .62f);
            return range;
        }

        private Vector3 FlashlightAimPoint()
        {
            Ray ray = AimRay;
            Vector3 runAngles = SprintLampAngles();
            if (runAngles != Vector3.zero)
                ray.direction = Eyes.rotation * Quaternion.Euler(runAngles) * Vector3.forward;
            float distance = AimDistance(ray, flashlight.range);
            if (flashlightAimDistance == 0f)
                flashlightAimDistance = distance;
            else
            {
                // A ray can graze a table edge on alternating frames. Keep the near focus
                // briefly while continuing to follow the player's aim direction.
                flashlightFarTime = distance > flashlightAimDistance + .60f ? flashlightFarTime + Time.deltaTime : 0f;
                if (distance <= flashlightAimDistance + .60f || flashlightFarTime >= .10f)
                    flashlightAimDistance = Mathf.Lerp(flashlightAimDistance, distance, 1f - Mathf.Exp(-Time.deltaTime * 14f));
            }
            return ray.GetPoint(flashlightAimDistance);
        }

        private void RestoreFirstPerson()
        {
            if (!thirdPerson) return;
            thirdPerson = false;
            presentation?.SetThirdPerson(false);
            ApplyView();
        }

        internal void TogglePerspective()
        {
            if (!CanChangePerspective) return;
            if (thirdPerson)
            {
                RestoreFirstPerson();
                return;
            }

            thirdPerson = true;
            cameraDistance = -1f;
            ApplyView();
        }

        internal void PresentBeam(bool enabled)
        {
            enabled &= !fieldCinematic;
            if (flashlight == null || flashlight.enabled == enabled) return;
            flashlight.enabled = enabled;
            flashlight.intensity = flashlightIntensity;
            flashlightFlicker.Restart(Time.time);
            presentation?.SetLampLit(enabled, flashlight.color);
        }

        internal bool FlashlightReaches(Vector3 target, float radius)
        {
            if (flashlight == null || !flashlight.isActiveAndEnabled) return false;
            Vector3 source = flashlight.transform.position;
            Vector3 offset = target - source;
            float distance = offset.magnitude;
            if (distance < .001f || distance - radius > flashlight.range) return false;
            Vector3 direction = offset / distance;
            float halfAngle = flashlight.spotAngle * .5f * Mathf.Deg2Rad +
                Mathf.Atan2(radius,distance);
            return Vector3.Dot(flashlight.transform.forward,direction) >= Mathf.Cos(halfAngle) &&
                !TryAimHit(new Ray(source,direction),Mathf.Max(0f,distance - radius),
                    QueryTriggerInteraction.Ignore,out _);
        }

        internal Vector2 AimScreenPoint()
        {
            Vector2 center = view.pixelRect.center;
            if (thirdPerson)
            {
                Vector3 projected = view.WorldToScreenPoint(AimPoint(8f));
                if (projected.z > 0f && view.pixelRect.Contains(projected)) center = projected;
            }
            return center;
        }

        private void OnGUI()
        {
            if (brightness?.IsOpen == true) brightness.Draw(brightnessMenuKey.ToString());
            if (Event.current.type != EventType.Repaint || !CanReach) return;
            Vector2 center = AimScreenPoint();
            center = new Vector2(Mathf.Round(center.x), Mathf.Round(Screen.height - center.y));
            float scale = Mathf.Clamp(Screen.height / 720f, 1f, 2f);
            if (sprintRemaining < SprintDuration)
            {
                var gauge = new Rect((Screen.width - 136 * scale) * .5f, Screen.height - 87 * scale, 136 * scale, 6 * scale);
                MaintenanceUi.Paint(gauge, new Color(.04f,.05f,.055f,.86f));
                MaintenanceUi.Paint(new Rect(gauge.x + 1, gauge.y + 1,
                    (gauge.width - 2) * sprintRemaining / SprintDuration, gauge.height - 2), MaintenanceUi.Brass);
            }
            Color old = GUI.color;
            GUI.color = new Color(.09f, .10f, .085f, .78f);
            GUI.DrawTexture(new Rect(center.x - 4 * scale, center.y - scale, 8 * scale, 2 * scale), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(center.x - scale, center.y - 4 * scale, 2 * scale, 8 * scale), Texture2D.whiteTexture);
            GUI.color = new Color(.91f, .88f, .78f, .91f);
            GUI.DrawTexture(new Rect(center.x - 3 * scale, center.y - .5f * scale, 6 * scale, scale), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(center.x - .5f * scale, center.y - 3 * scale, scale, 6 * scale), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void ApplyView()
        {
            Vector3 offset = MaintenanceUi.ReducedMotion ? Vector3.zero : cameraMotion;
            Vector3 gaitAngles = !thirdPerson && !MaintenanceUi.ReducedMotion ? cameraGaitAngles : Vector3.zero;
            if (presentation != null)
                offset.z = Mathf.Lerp(.11f, .245f, thirdPerson ? 0f :
                    Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 73f, pitch)));
            float height = eyeHeight + offset.y;
            height -= dressingCrouch * .34f;

            // Keep the entire near plane inside the collision capsule, even facing a jamb side-on.
            float halfSegment = Mathf.Max(0f, body.height * 0.5f - body.radius);
            float capDistance = Mathf.Max(0f, Mathf.Abs(height - body.center.y) - halfSegment);
            float halfPlane = Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * 0.5f);
            float planeRadius = view.nearClipPlane * Mathf.Sqrt(1f + halfPlane * halfPlane * (1f + view.aspect * view.aspect));
            float safeRadius = Mathf.Max(0f, body.radius - body.skinWidth - planeRadius);
            float clearance = Mathf.Sqrt(Mathf.Max(0f, safeRadius * safeRadius - capDistance * capDistance));
            Quaternion rotation = Quaternion.Euler(Mathf.Clamp(pitch + dressingCrouch * 25f +
                gaitAngles.x,-85f,86f),gaitAngles.y,0f);
            Vector3 horizontal = new(offset.x, 0f, offset.z);
            if (horizontal.sqrMagnitude > clearance * clearance)
                horizontal = FitEyeOffset(horizontal, height, rotation, halfSegment, halfPlane, clearance);
            eyes.SetLocalPositionAndRotation(Vector3.up * height + horizontal, rotation);
            if (!thirdPerson)
            {
                float fatigueRoll = !MaintenanceUi.ReducedMotion && !IsImageMenuOpen
                    ? (PrologueControlsRestricted ? prologue.FatiguePose.z : fieldFatigue.z) * .32f : 0f;
                view.transform.SetPositionAndRotation(eyes.position,
                    eyes.rotation * Quaternion.Euler(0f, 0f, fatigueRoll + gaitAngles.z));
                return;
            }

            ApplyChaseView();
        }

        private Vector3 FitEyeOffset(Vector3 offset, float height, Quaternion rotation, float halfSegment,
            float halfPlane, float conservativeLimit)
        {
            float near = view.nearClipPlane;
            float halfHeight = near * halfPlane;
            float halfWidth = halfHeight * view.aspect;
            float radius = Mathf.Max(0f, body.radius - body.skinWidth);
            Vector3 fromCenter = Vector3.up * height - body.center;
            Vector3 axis = offset.normalized;
            float limit = FitCapsulePoint(fromCenter, axis, radius, halfSegment);
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = new((i & 1) == 0 ? -halfWidth : halfWidth, (i & 2) == 0 ? -halfHeight : halfHeight, near);
                limit = Mathf.Min(limit, FitCapsulePoint(fromCenter + rotation * corner, axis, radius, halfSegment));
            }
            return Vector3.ClampMagnitude(offset, Mathf.Max(conservativeLimit, limit));
        }

        private static float FitCapsulePoint(Vector3 fromCenter, Vector3 axis, float radius, float halfSegment)
        {
            fromCenter.y -= Mathf.Clamp(fromCenter.y, -halfSegment, halfSegment);
            float along = Vector3.Dot(fromCenter, axis);
            float remaining = radius * radius - (fromCenter.sqrMagnitude - along * along);
            return Mathf.Max(0f, Mathf.Sqrt(Mathf.Max(0f, remaining)) - along);
        }

        private void ApplyChaseView()
        {
            Vector3 pivot = eyes.position - transform.up * .20f;
            Quaternion orbit = transform.rotation * Quaternion.Euler(Mathf.Clamp(pitch, -32f, 50f), 0f, 0f);
            Vector3 follow = orbit * new Vector3(.34f, .53f, -2.70f);
            Vector3 direction = follow.normalized;
            float available = follow.magnitude;
            cameraHits ??= new RaycastHit[16];
            int count = Physics.SphereCastNonAlloc(pivot, .18f, direction, cameraHits, available,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (cameraHits[i].collider.transform.IsChildOf(transform)) continue;
                available = Mathf.Min(available, Mathf.Max(0f, cameraHits[i].distance - .06f));
            }

            cameraDistance = cameraDistance < 0f || available < cameraDistance || MaintenanceUi.ReducedMotion
                ? available
                : Mathf.Lerp(cameraDistance, available, 1f - Mathf.Exp(-11f * Time.unscaledDeltaTime));
            Vector3 position = pivot + direction * cameraDistance;
            // Fall back to the eye pose when geometry leaves no room behind the avatar.
            bool outside = cameraDistance > .78f;
            presentation.SetThirdPerson(outside);
            if (!outside)
            {
                view.transform.SetPositionAndRotation(eyes.position, eyes.rotation);
                return;
            }

            Vector3 target = pivot + orbit * new Vector3(.12f, -.39f, .70f);
            view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position, transform.up));
        }
    }
}
