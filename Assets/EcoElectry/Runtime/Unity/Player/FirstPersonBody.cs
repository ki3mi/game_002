using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoElectry.Unity.Player
{
    [DefaultExecutionOrder(90)]
    internal sealed class FirstPersonBodyDriver : MonoBehaviour
    {
        private HorrorCorridorExplorer explorer;

        private void Awake() => explorer = GetComponent<HorrorCorridorExplorer>();

        private void LateUpdate() => explorer.PresentBody();
    }

    internal sealed partial class FirstPersonBody
    {
        private static readonly Quaternion ModelForward = Quaternion.Euler(0f, 180f, 0f);
        private static readonly int LeftShoulder = Shader.PropertyToID("_BodyLeftShoulder");
        private static readonly int RightShoulder = Shader.PropertyToID("_BodyRightShoulder");
        private static readonly int LeftElbow = Shader.PropertyToID("_BodyLeftElbow");
        private static readonly int RightElbow = Shader.PropertyToID("_BodyRightElbow");
        private static readonly int LeftWrist = Shader.PropertyToID("_BodyLeftWrist");
        private static readonly int RightWrist = Shader.PropertyToID("_BodyRightWrist");
        private static readonly int BodyForward = Shader.PropertyToID("_BodyForward");
        private static readonly int BodyLining = Shader.PropertyToID("_BodyLining");
        // Half-extents of the larger shoe and work boot from the two playable rigs.
        private const float BootHalfWidth = .073f;
        private const float BootHalfLength = .154f;
        private const float BootCenter = .054f;
        private const float ToeOut = 2.5f;
        private const float AnkleYawLimit = 39f;
        private sealed class Foot
        {
            internal ProceduralLimb limb;
            internal Vector3 offset;
            internal Vector3 start, landing, position;
            internal Vector3 crossingRoute, stepDirection;
            internal float clearance;
            internal Quaternion rotation, takeoffRotation, landingRotation;
            internal float progress, duration, heelLift, heelSettle, swingRate, lastPlan;
            internal bool swinging, recovering, openingFromRest, turnPlacement;
        }

        private sealed class Hand
        {
            internal ProceduralLimb limb;
            internal Transform[] fingers;
            internal Quaternion[] rests;
            internal Vector3[] curlAxes;
            internal Vector3 thumbOppositionAxis;
            internal float palmLength;
            internal float swingAngle, swingVelocity;
            internal readonly Vector3[] distalTips = new Vector3[5];
            internal readonly Vector3[] splayAxes = new Vector3[5];
            internal readonly GripContact gripContact = new();
            internal float elbowFlex = 10f, elbowVelocity, wristLag, wristVelocity;
        }

        private readonly Transform player, camera, model, hips, chest;
        private readonly CharacterController capsule;
        private readonly Transform flashlightSocket, carrySocket;
        private readonly float propShoulderHeight;
        private readonly Vector3 hipsRest;
        private readonly Quaternion chestRest, hipsRotationRest;
        private readonly Quaternion chestFacing;
        private readonly Foot leftFoot, rightFoot;
        private readonly Hand leftHand, rightHand;
        private readonly IProceduralGripLimits gripLimits;
        private readonly float elbowDamping, armGravityInfluence;
        private readonly float armVariationSeed;
        private readonly RaycastHit[] groundHits = new RaycastHit[12];
        private readonly Collider[] ankleHits = new Collider[8];
        private readonly List<(SkinnedMeshRenderer Skin, Mesh Full, Mesh Cropped, Material[] Original, Material[] Near)> bodyMeshes = new();
        private readonly Dictionary<Material, Material> ditherMaterials = new();
        private readonly List<(SkinnedMeshRenderer Skin, bool WasHidden)> headRenderers = new();
        private GameObject workshopCamera;
        private float dressingWeight, dressingCrouch;
        private Vector3? dressingLeft, dressingRight;
        private Levels.WorkshopHandPose? dressingLeftDetail, dressingRightDetail;
        private bool handsBusyDressing;
        private readonly MaterialPropertyBlock firstPersonProperties = new();
        private Mesh liningMesh;
        private Material liningMaterial;
        private readonly List<MeshRenderer> bodyLinings = new();
        private Quaternion stanceRotation = Quaternion.identity;
        private GameObject lamp, carried;
        private GameObject workshopTool;
        internal Transform LampEmitter { get; private set; }
        internal Vector3 LampAimPoint { private get; set; }
        private Vector3 lampAimDirection;
        private Material lampLensMaterial;
        private Transform propContact, propContactSurface, carriedSurface;
        private HandGripKind propContactGrip;
        private Transform reachAnchor;
        private Vector3 reachLocal, reachPoint, handTarget, handDirection, previousPosition, bodyDisplacement;
        private Action onContact;
        private Foot lastLanded, swing, nextDirectionalFoot;
        private int stepSide;
        private bool sideStep, firstDirectionalStep;
        private Vector3 lateralGaitDirection;
        private float travelSincePlant;
        private float doubleSupport, torsoYaw, groundGrace, transferReserve;
        private bool movingLastFrame;
        private Vector3 balanceOffset, reachOffset;
        private readonly Vector3 restEye;
        private float pelvisDrop, feetYaw, bodyYaw;
        private float previousFacing, turnRate, signedTurnRate, turnRecovery;
        private float gait, run, reachWeight, propHoldWeight, grip, bend, armPhase, contactTime, gestureUntil, carriedUntil;
        private float armPhaseVelocity;
        private float armTravel;
        private float thirdPersonCarry;
        private Vector3 handBack;
        private float fastRun, normalSprintSpeed, terrainAdjustment, leadCorrection, uphillStride;
        private bool wantsRun, wantsFastRun;
        private float jumpAnticipation, verticalSpeed, airWeight, airborneTime, landingTime, landingStrength;
        private float hardLanding, landingBrace;
        private bool airborne, ledgeAirborne;
        private int focusFrame = -1, propFrame = -1, carryFrame = -1;
        private bool groundedPose, hasHandTarget, thirdPerson;
        private Vector3 footfallPosition;
        private float footfallStrength, travelSinceFootfall;

        private FirstPersonBody(Transform player, CharacterController capsule, Transform eyes, Animator avatar)
        {
            this.player = player;
            camera = eyes;
            this.capsule = capsule;
            model = avatar.transform;
            hips = avatar.GetBoneTransform(HumanBodyBones.Hips);
            chest = avatar.GetBoneTransform(HumanBodyBones.Chest);
            previousFacing = bodyYaw = player.eulerAngles.y;
            hipsRest = hips.localPosition;
            hipsRotationRest = hips.localRotation;
            chestRest = chest.localRotation;
            chestFacing = Quaternion.Inverse(chest.rotation) * player.rotation;
            spine = avatar.GetBoneTransform(HumanBodyBones.Spine);
            upperChest = avatar.GetBoneTransform(HumanBodyBones.UpperChest);
            neck = avatar.GetBoneTransform(HumanBodyBones.Neck);
            head = avatar.GetBoneTransform(HumanBodyBones.Head);
            spineRest = spine != null ? spine.localRotation : Quaternion.identity;
            upperChestRest = upperChest != null ? upperChest.localRotation : Quaternion.identity;
            neckRest = neck != null ? neck.localRotation : Quaternion.identity;
            headRest = head != null ? head.localRotation : Quaternion.identity;
            neckFacing = neck != null ? Quaternion.Inverse(player.rotation) * neck.rotation : Quaternion.identity;
            headFacing = head != null ? Quaternion.Inverse(player.rotation) * head.rotation : Quaternion.identity;
            leftFoot = MakeFoot(avatar, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            rightFoot = MakeFoot(avatar, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            foreach (var component in avatar.GetComponents<MonoBehaviour>())
            {
                if (component is IProceduralLegLimits limits)
                    limits.DelegarPiernas(hips, leftFoot.limb.Upper, rightFoot.limb.Upper);
                if (component is IProceduralGripLimits digits)
                    gripLimits = digits;
            }
            leftHand = MakeHand(avatar, true);
            rightHand = MakeHand(avatar, false);
            var armDynamics = avatar.GetComponent<PlayerArmDynamics>();
            elbowDamping = armDynamics != null ? armDynamics.ElbowDamping : 4.8f;
            armGravityInfluence = armDynamics != null ? armDynamics.GravityInfluence : .72f;
            armVariationSeed = (model.GetEntityId().GetHashCode() & 1023) * .127f;
            flashlightSocket = GripSocket(leftHand, "Agarre de linterna");
            carrySocket = GripSocket(rightHand, "Agarre de objeto");
            propShoulderHeight = player.InverseTransformPoint(rightHand.limb.Upper.position).y;
            HideHead(neck);
            avatar.enabled = false;
            restEye = player.InverseTransformPoint(chest.position);
        }

        internal static FirstPersonBody Create(Transform player, CharacterController capsule, Transform eyes, GameObject prefab)
        {
            if (prefab == null) return null;
            GameObject instance = UnityEngine.Object.Instantiate(prefab, player);
            instance.name = "Cuerpo del jugador";
            // The source avatars face -Z and the player controller faces +Z.
            instance.transform.SetLocalPositionAndRotation(Vector3.zero, ModelForward);
            Animator avatar = instance.GetComponent<Animator>();
            if (avatar != null && avatar.isHuman) return new FirstPersonBody(player, capsule, eyes, avatar);
            UnityEngine.Object.Destroy(instance);
            return null;
        }

        internal void Reset()
        {
            hasLampClearance = false;
            lampRetraction = 0f;
            groundedPose = false;
            movingLastFrame = false;
            leftFoot.swinging = rightFoot.swinging = false;
            lastLanded = swing = nextDirectionalFoot = null;
            ResetRunningStride();
            runTorsoWeight = runHeadNod = 0f;
            runTorsoAngles = Vector3.zero;
            stepSide = 0;
            sideStep = firstDirectionalStep = false;
            lateralGaitDirection = Vector3.zero;
            travelSincePlant = 1f;
            pelvisDrop = feetYaw = torsoYaw = doubleSupport = groundGrace = transferReserve = 0f;
            previousFacing = bodyYaw = player.eulerAngles.y;
            turnRate = turnRecovery = footfallStrength = 0f;
            travelSinceFootfall = 1f;
            balanceOffset = reachOffset = Vector3.zero;
            stanceRotation = Quaternion.identity;
            hasHandTarget = false;
            focusFrame = propFrame = carryFrame = -1;
            reachWeight = propHoldWeight = grip = bend = gait = run = armPhase = gestureUntil = 0f;
            armPhaseVelocity = 0f;
            armTravel = signedTurnRate = 0f;
            ResetFreeArm(leftHand);
            ResetFreeArm(rightHand);
            hasLampClearance = false;
            lampRetraction = lampReleaseTime = lampRecoveryTime = 0f;
            leftGripWeight = rightGripWeight = 0f;
            thirdPersonCarry = thirdPerson ? 1f : 0f;
            fastRun = uphillStride = 0f;
            wantsRun = wantsFastRun = false;
            jumpAnticipation = verticalSpeed = airWeight = airborneTime = landingTime = landingStrength = 0f;
            hardLanding = landingBrace = 0f;
            airborne = ledgeAirborne = false;
            onContact = null;
            if (carried != null && workshopTool == null)
            {
                UnityEngine.Object.Destroy(carried);
                carried = null;
            }
        }

        internal static float HeavyLandingWeight(float impact) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6.4f, 10f, impact));

        internal float LandingMovementScale => 1f - landingBrace * .68f;

        internal void SetVerticalMotion(float anticipation, bool inAir, float speed, float impact)
        {
            jumpAnticipation = anticipation;
            airborne = inAir;
            verticalSpeed = speed;
            if (inAir)
            {
                hardLanding = landingBrace = landingStrength = 0f;
                return;
            }
            if (impact <= 2f) return;
            landingTime = 0f;
            hardLanding = HeavyLandingWeight(impact);
            float kneeBend = Mathf.Lerp(.055f, .150f, Mathf.InverseLerp(2f, 6.4f, impact));
            landingStrength = Mathf.Lerp(kneeBend, .30f, hardLanding);
        }

        internal void SetGaitOptions(bool sprint, bool fastSprint, float normalSpeed, float terrain, float lead)
        {
            wantsRun = sprint;
            wantsFastRun = fastSprint;
            normalSprintSpeed = normalSpeed;
            terrainAdjustment = terrain;
            leadCorrection = lead;
        }

        internal Vector3 TerrainSteering(Vector3 intent, float dt)
        {
            if (intent.sqrMagnitude < .04f || !groundedPose || airborne) return Vector3.zero;
            Vector3 direction = intent.normalized;
            Vector3 cross = StanceRight;
            Vector3 center = player.position + direction * .095f;
            bool leftFound = ProbeGround(center - cross * .14f, 0f, out Vector3 left, out Vector3 leftNormal);
            bool rightFound = ProbeGround(center + cross * .14f, 0f, out Vector3 right, out Vector3 rightNormal);
            if (!leftFound && !rightFound || leftNormal.y < .965f || rightNormal.y < .965f)
                return Vector3.zero;

            float floor = capsule.bounds.min.y;
            // Once the drop is deeper than the foot probe, it still counts as the lower side.
            if (!leftFound) left.y = floor - .43f;
            if (!rightFound) right.y = floor - .43f;
            float difference = right.y - left.y;
            if (Mathf.Abs(difference) < .125f) return Vector3.zero;
            Vector3 uphillSide = cross * Mathf.Sign(difference);
            float high = Mathf.Max(left.y, right.y);
            // An intentional move away from the higher support is free to leave the edge.
            float leaving = Vector3.Dot(direction, uphillSide);
            if (leaving < -.23f || high - floor > capsule.stepOffset + .075f) return Vector3.zero;
            float force = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.125f, .28f, Mathf.Abs(difference)));
            return uphillSide * (.36f * force * terrainAdjustment * dt);
        }

        internal void Release()
        {
            Reset();
            model.gameObject.SetActive(false);
        }

        internal void BeginFieldFall() => SetThirdPerson(true);

        internal void Dispose()
        {
            armClothing?.Dispose();
            foreach (var entry in bodyMeshes) UnityEngine.Object.Destroy(entry.Cropped);
            foreach (Mesh capture in captureMeshes) UnityEngine.Object.Destroy(capture);
            foreach (var material in ditherMaterials.Values) UnityEngine.Object.Destroy(material);
            if (liningMesh != null) UnityEngine.Object.Destroy(liningMesh);
            if (liningMaterial != null) UnityEngine.Object.Destroy(liningMaterial);
            if (lampLensMaterial != null) UnityEngine.Object.Destroy(lampLensMaterial);
        }

        internal void SetThirdPerson(bool active)
        {
            if (thirdPerson == active) return;
            thirdPerson = active;
            foreach (var entry in bodyMeshes)
            {
                entry.Skin.sharedMesh = active ? entry.Full : entry.Cropped;
                entry.Skin.sharedMaterials = active ? entry.Original : entry.Near;
            }
            foreach (var entry in headRenderers)
                entry.Skin.forceRenderingOff = !active || entry.WasHidden;
            foreach (MeshRenderer lining in bodyLinings) lining.enabled = !active;
            if (workshopCamera != null) workshopCamera.SetActive(active);
        }

        internal void MountWorkshopDevice(GameObject source, bool helmet)
        {
            Transform bone = helmet ? head : hips;
            if (source == null || bone == null) return;
            GameObject device = UnityEngine.Object.Instantiate(source, bone);
            device.transform.SetPositionAndRotation(bone.position + player.right * (helmet ? .105f : .19f) +
                player.up * (helmet ? .125f : -.075f) + player.forward * (helmet ? .105f : .025f),
                player.rotation * Quaternion.Euler(helmet ? 0 : 80, 180, 0));
            foreach (Collider collider in device.GetComponentsInChildren<Collider>()) collider.enabled = false;
            device.SetActive(!helmet || thirdPerson);
            if (helmet) workshopCamera = device;
        }

        internal void SetWorkshopPose(float weight,float crouch,Vector3? left,Vector3? right,
            Levels.WorkshopHandPose? leftDetail, Levels.WorkshopHandPose? rightDetail)
        {
            dressingWeight = weight;
            dressingCrouch = crouch;
            dressingLeft = left;
            dressingRight = right;
            dressingLeftDetail = leftDetail;
            dressingRightDetail = rightDetail;
            bool usingBothHands = left.HasValue && right.HasValue;
            if (handsBusyDressing == usingBothHands) return;
            handsBusyDressing = usingBothHands;
            if (lamp != null) lamp.SetActive(!usingBothHands);
            if (carried != null) carried.SetActive(!usingBothHands);
        }

        internal Levels.IWorkshopProtection WorkshopProtection()
        {
            foreach (MonoBehaviour component in model.GetComponentsInChildren<MonoBehaviour>(true))
                if (component is Levels.IWorkshopProtection protection) return protection;
            return null;
        }

        internal Vector3 WorkshopCuffCenter(bool right, float offset)
        {
            Hand hand = right ? rightHand : leftHand;
            Vector3 wrist = hand.limb.Tip.position;
            Transform middle = hand.fingers[6];
            return middle != null ? wrist + (middle.position - wrist).normalized * offset : wrist;
        }

        internal Vector3 WorkshopPinchCenter(bool right)
        {
            Hand hand = right ? rightHand : leftHand;
            Transform thumb = hand.fingers[2], index = hand.fingers[5];
            return thumb != null && index != null ? (thumb.position + index.position) * .5f : hand.limb.Tip.position;
        }

        internal void Focus(Transform anchor, Vector3 point)
        {
            if (Time.time < gestureUntil) return;
            reachAnchor = anchor;
            reachPoint = point;
            reachLocal = anchor != null ? anchor.InverseTransformPoint(point) : point;
            focusFrame = Time.frameCount;
        }

        internal bool Interact(Action action)
        {
            if (Time.time < gestureUntil) return false;
            onContact = action;
            contactTime = Time.time + Mathf.Lerp(.18f, .095f, reachWeight);
            gestureUntil = contactTime + .23f;
            return true;
        }

        internal void FollowProp(Transform prop, HandGripKind kind, Transform surface)
        {
            propContact = prop;
            propContactGrip = kind;
            propContactSurface = surface;
            propFrame = Time.frameCount;
        }

        internal Transform PropGrip => carrySocket;

        internal void CarryProp(Transform surface)
        {
            carriedSurface = surface;
            carryFrame = Time.frameCount;
        }

        internal void HoldItem(GameObject source, bool flashlight, bool persistent = false)
        {
            if (!flashlight && persistent) workshopTool = source;
            Transform socket = flashlight ? flashlightSocket : carrySocket;
            GameObject old = flashlight ? lamp : carried;
            if (old != null) { old.SetActive(false); UnityEngine.Object.Destroy(old); }
            GameObject visual = CopyVisual(source, socket, flashlight);
            if (visual != null && handsBusyDressing) visual.SetActive(false);
            if (flashlight)
            {
                lamp = visual;
                LampEmitter = null;
                hasLampClearance = false;
                lampRetraction = lampReleaseTime = lampRecoveryTime = 0f;
                foreach (var component in model.GetComponents<MonoBehaviour>())
                    if (component is IProceduralHeldArmLimits limits) limits.DelegateHeldArm(lamp != null ? leftHand.limb.Upper : null);
                if (lampLensMaterial != null) UnityEngine.Object.Destroy(lampLensMaterial);
                lampLensMaterial = null;
                if (lamp == null) return;
                Transform lens = source.transform.Find("Lente esmerilada");
                if (lens == null) return;
                Transform anchor = source.transform.Find("Salida del haz");
                LampEmitter = new GameObject("Salida del haz").transform;
                LampEmitter.SetParent(lamp.transform, false);
                Vector3 aperture = anchor != null ? anchor.position : lens.position - source.transform.right * .018f;
                LampEmitter.SetLocalPositionAndRotation(source.transform.InverseTransformPoint(aperture),
                    Quaternion.LookRotation(Vector3.left, Vector3.up));
                if (lamp.transform.Find(lens.name)?.GetComponent<MeshRenderer>() is MeshRenderer lensRenderer)
                {
                    lampLensMaterial = lensRenderer.material;
                    lampLensMaterial.EnableKeyword("_EMISSION");
                }
                lampAimDirection = camera.forward;
            }
            else
            {
                carried = visual;
                carriedUntil = persistent ? float.PositiveInfinity : Time.time + .65f;
            }
        }

        internal void SetLampLit(bool enabled, Color beamColor)
        {
            if (lampLensMaterial != null)
                lampLensMaterial.SetColor("_EmissionColor", enabled ? beamColor * .85f : Color.black);
        }

        internal void Tick(Vector3 velocity, Vector3 intent, float walkingSpeed, bool allowFocus, bool grounded, float dt)
        {
            if (!model.gameObject.activeSelf) model.gameObject.SetActive(true);
            if (dt <= 0f) return;
            footfallStrength = 0f;
            Vector3 position = player.position;
            bodyDisplacement = position - previousPosition;
            if (bodyDisplacement.sqrMagnitude > 1f)
            {
                Reset();
                bodyDisplacement = Vector3.zero;
            }
            previousPosition = position;
            if (grounded)
            {
                float groundTravel = Vector3.ProjectOnPlane(bodyDisplacement, player.up).magnitude;
                travelSinceFootfall += groundTravel;
                travelSincePlant += groundTravel;
            }
            // A capsule can still graze the last tread while its center drops past the edge.
            // Release the previous contact as soon as the character is actually descending.
            if (!airborne && (ledgeAirborne || groundedPose && bodyDisplacement.y < -.45f * dt))
            {
                float gap = ledgeAirborne ? .12f : .184f;
                ledgeAirborne = !ProbeGround(capsule.bounds.center, 0f, out Vector3 floor, out _) ||
                    floor.y < capsule.bounds.min.y - gap;
                if (ledgeAirborne)
                {
                    airborne = true;
                    verticalSpeed = bodyDisplacement.y / dt;
                }
            }

            if (carried != null && Time.time >= carriedUntil)
            {
                HoldItem(workshopTool, flashlight: false, persistent: true);
            }

            bool committed = Time.time < gestureUntil;
            bool prop = propFrame == Time.frameCount && propContact != null;
            bool aiming = allowFocus && (focusFrame == Time.frameCount || committed);
            Vector3 target = reachAnchor != null ? reachAnchor.TransformPoint(reachLocal) : reachPoint;
            if (prop) target = propContact.position;
            float low = Mathf.Clamp01((position.y + .94f - target.y) / .9f);
            float propLean = prop ? Mathf.InverseLerp(.12f, .49f, position.y + propShoulderHeight - target.y) : 0f;
            bend = Blend(bend, prop ? propLean : aiming ? low : 0f, 9f, dt);
            propHoldWeight = Blend(propHoldWeight, carryFrame == Time.frameCount || practiceGrip != HandGripKind.None ||
                workshopTool != null && carried != null ? 1f : 0f, 13f, dt);
            thirdPersonCarry = Blend(thirdPersonCarry, thirdPerson ? 1f : 0f, 11f, dt);

            float speed = velocity.magnitude;
            gait = Blend(gait, airborne ? 0f : Mathf.Clamp01(speed / walkingSpeed), 11f, dt);
            run = Blend(run, airborne ? run : Mathf.Min(
                Mathf.InverseLerp(walkingSpeed, walkingSpeed * 1.55f, intent.magnitude),
                Mathf.InverseLerp(walkingSpeed * .73f, walkingSpeed * 1.25f, speed)), 10f, dt);
            float fast = wantsFastRun ? Mathf.InverseLerp(normalSprintSpeed * .87f, normalSprintSpeed * 1.25f, speed) : 0f;
            fastRun = Blend(fastRun, airborne ? fastRun : fast, 9f, dt);
            AnimateProcedural(velocity, intent, grounded, dt);

            armClothing?.Update(player.position, chest.rotation * chestFacing);
            PoseHand(leftHand, -1, lamp != null, false, Vector3.zero, dt);
            PoseHand(rightHand, 1, carried != null, aiming || prop, target, dt, prop, committed);
            gripLimits?.DelegateGripDigits(leftHand.gripContact.Active ? leftHand.limb.Tip : null,
                rightHand.gripContact.Active ? rightHand.limb.Tip : null);
            if (!thirdPerson) UpdateShoulderFade();

            if (onContact != null && Time.time >= contactTime)
            {
                Action callback = onContact;
                onContact = null;
                if (allowFocus) callback();
            }
        }

        private void UpdateShoulderFade()
        {
            firstPersonProperties.Clear();
            Vector3 forward = (chest.rotation * chestFacing) * Vector3.forward;
            foreach (var entry in bodyMeshes)
            {
                entry.Skin.GetPropertyBlock(firstPersonProperties);
                firstPersonProperties.SetVector(LeftShoulder, leftHand.limb.Upper.position);
                firstPersonProperties.SetVector(RightShoulder, rightHand.limb.Upper.position);
                firstPersonProperties.SetVector(LeftElbow, leftHand.limb.Lower.position);
                firstPersonProperties.SetVector(RightElbow, rightHand.limb.Lower.position);
                firstPersonProperties.SetVector(LeftWrist, leftHand.limb.Tip.position);
                firstPersonProperties.SetVector(RightWrist, rightHand.limb.Tip.position);
                firstPersonProperties.SetVector(BodyForward, forward);
                entry.Skin.SetPropertyBlock(firstPersonProperties);
            }
        }

        internal Vector3 BodyCameraOffset
        {
            get
            {
                Vector3 motion = player.InverseTransformPoint(chest.position) - restEye;
                return new Vector3(Mathf.Clamp(motion.x * .12f, -.015f, .015f),
                    Mathf.Clamp(motion.y * .23f, Mathf.Lerp(-.054f, -.115f, landingBrace), .015f), 0f);
            }
        }

        internal bool TakeFootfall(out Vector3 position, out float strength)
        {
            position = footfallPosition;
            strength = footfallStrength;
            footfallStrength = 0f;
            return strength > 0f;
        }

        private void AnimateProcedural(Vector3 velocity, Vector3 intent, bool grounded, float dt)
        {
            Vector3 direction = velocity.sqrMagnitude > .04f ? velocity.normalized : intent.normalized;
            float forward = Vector3.Dot(direction, player.forward);
            float side = Vector3.Dot(direction, player.right);
            float requestedSide = Mathf.Abs(Vector3.Dot(intent.normalized, player.right));
            float strafeWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.84f, .98f, requestedSide));
            float desiredYaw = side * (forward < -.25f ? -1f : 1f) * Mathf.Lerp(13f, 43f, run) * (1f - strafeWeight);
            torsoYaw = Blend(torsoYaw, desiredYaw, 9f, dt);
            feetYaw = Blend(feetYaw, torsoYaw * .72f, 7f, dt);
            float facing = player.eulerAngles.y;
            float turn = Mathf.DeltaAngle(previousFacing, facing) / dt;
            previousFacing = facing;
            turnRate = Blend(turnRate, Mathf.Abs(turn), 20f, dt);
            signedTurnRate = Blend(signedTurnRate, turn, 10f, dt);
            armTravel += velocity.magnitude * dt;
            turnRecovery = turnRate > 105f ? .26f : Mathf.Max(0f, turnRecovery - dt);
            float stepHeading = facing + feetYaw;
            float torsoHeading = facing + torsoYaw * .66f;
            if (groundedPose && !airborne)
            {
                float leftHeading = BootHeading(leftFoot, -1);
                float rightHeading = BootHeading(rightFoot, 1);
                float supportHeading = swing == leftFoot ? rightHeading : swing == rightFoot ? leftHeading :
                    Mathf.LerpAngle(leftHeading, rightHeading, .5f);
                // The hips can lead the next step without twisting one planted leg across the other.
                stepHeading = LimitHeading(supportHeading, stepHeading, 50f);
                torsoHeading = LimitHeading(supportHeading, torsoHeading, swing != null ? 36f : 28f);
            }
            float turnResponse = Mathf.Lerp(11f, 17f, Mathf.InverseLerp(50f, 260f, turnRate));
            bodyYaw = Mathf.LerpAngle(bodyYaw, torsoHeading, 1f - Mathf.Exp(-turnResponse * dt));
            stanceRotation = Quaternion.Euler(0f, Mathf.DeltaAngle(facing, stepHeading), 0f);
            airborneTime = airborne ? airborneTime + dt : 0f;
            UpdateFootTargets(velocity, intent, grounded, dt);
            Vector3 separation = leftFoot.position - rightFoot.position;
            Vector3 chestForward = Quaternion.Euler(0f, bodyYaw, 0f) * Vector3.forward;
            Vector3 swingAxis = Vector3.Slerp(chestForward, direction,
                sideStep ? .94f : stepSide != 0 ? .43f : 0f);
            float phase = runSupport != null
                ? (runSupport == leftFoot ? 1f : -1f) * Mathf.Cos(Mathf.PI * runCycle)
                : Vector3.Dot(separation, swingAxis) / (Mathf.Lerp(.37f, .63f, run) + .10f * fastRun);
            float phaseTarget = airborne ? 0f : Mathf.Clamp(phase, -1f, 1f);
            if (run > .22f)
                armPhase = Mathf.SmoothDamp(armPhase, phaseTarget, ref armPhaseVelocity,
                    Mathf.Lerp(.051f, .042f, fastRun), Mathf.Infinity, dt);
            else
            {
                armPhase = Blend(armPhase, phaseTarget, 13f, dt);
                armPhaseVelocity = 0f;
            }
            airWeight = Blend(airWeight, airborne ? 1f : 0f, airborne ? 13f : 22f, dt);
            landingTime += dt;
            float landingCompression = Mathf.Lerp(.075f, .125f, hardLanding);
            float recoveryStart = Mathf.Lerp(.075f, .29f, hardLanding);
            float recovery = 1f - Mathf.SmoothStep(0f, 1f,
                (landingTime - recoveryStart) / Mathf.Lerp(.24f, .52f, hardLanding));
            float landing = landingStrength * Mathf.SmoothStep(0f, 1f, landingTime / landingCompression) * recovery;
            landingBrace = hardLanding * Mathf.SmoothStep(0f, 1f, (landingTime - .025f) / .13f) * recovery;
            float jumpLoad = airborne
                ? jumpAnticipation * (1f - Mathf.SmoothStep(0f, 1f, airborneTime / .085f))
                : jumpAnticipation;

            Vector3 center = (leftFoot.position + rightFoot.position) * .5f;
            if (swing != null && !runFlight)
            {
                Foot support = swing == leftFoot ? rightFoot : leftFoot;
                center = Vector3.Lerp(center, support.position, Mathf.Sin(swing.progress * Mathf.PI) * .30f);
            }
            Vector3 correction = Vector3.ProjectOnPlane(center - player.position, player.up);
            // Limit weight transfer independently of the long axis of the stride.
            Vector3 travel = direction.sqrMagnitude > .1f ? direction : chestForward;
            Vector3 across = Vector3.Cross(player.up, travel);
            Vector3 balance = across * Mathf.Clamp(Vector3.Dot(correction, across) * .32f, -.037f, .037f) +
                travel * Mathf.Clamp(Vector3.Dot(correction, travel) * .16f, -.035f, .035f);
            bool transferring = grounded && !airborne && !runFlight && intent.sqrMagnitude > .04f;
            Vector3 neutralHip = hips.parent.TransformPoint(hipsRest);
            float supportLimit = transferring ? PlantedLimit(travel) : 0f;
            float remaining = runSupport != null ? (1f - runCycle) * runStepTime :
                swing == null ? 0f : swing.duration * (1f - swing.progress) / swing.swingRate;
            float load = Vector3.Dot(neutralHip - player.position, travel) - supportLimit +
                Mathf.Max(0f, Vector3.Dot(velocity, travel)) * Mathf.Min(.065f, remaining * .46f);
            float reserve = transferring ? Mathf.Clamp(load + (sideStep ? .055f : .025f), 0f, sideStep ? .10f : .14f) : 0f;
            // Feet determine the load, while the weight shift stays continuous at touchdown.
            transferReserve = Blend(transferReserve, reserve, 8f, dt);
            Vector3 weightShift = balance - travel * transferReserve - StanceForward * (.075f * landingBrace);
            if (sideStep)
                weightShift -= player.forward * Vector3.Dot(weightShift, player.forward) * .85f;
            balanceOffset = Vector3.Lerp(balanceOffset, weightShift * (1f - airWeight), 1f - Mathf.Exp(-9f * dt));
            hips.localPosition = hipsRest + hips.parent.InverseTransformVector(balanceOffset-player.up*(.30f*dressingCrouch));
            hips.localRotation = Quaternion.AngleAxis(landingBrace * 22f,
                hips.parent.InverseTransformDirection(StanceRight)) *
                Quaternion.AngleAxis(Mathf.DeltaAngle(facing, bodyYaw) - armPhase * gait * (2.3f + run * 3.2f),
                    hips.parent.InverseTransformDirection(player.up)) * hipsRotationRest;
            float drop = Mathf.Max(0f, Mathf.Max(ReachDrop(leftFoot), ReachDrop(rightFoot)));
            float desiredDrop = Mathf.Clamp(drop + .004f + bend * .13f + runningCompression +
                jumpLoad * .094f + landing, .004f, .34f);
            pelvisDrop = Blend(pelvisDrop, desiredDrop, 16f, dt);
            hips.position += player.up * (runningRise - pelvisDrop);
            Vector3 leftCorrection = airborne ? Vector3.zero : SupportReachCorrection(leftFoot);
            Vector3 rightCorrection = airborne ? Vector3.zero : SupportReachCorrection(rightFoot);
            Vector3 correctionToReach = leftCorrection.sqrMagnitude > rightCorrection.sqrMagnitude
                ? leftCorrection : rightCorrection;
            reachOffset = Vector3.Lerp(reachOffset, Vector3.ClampMagnitude(correctionToReach, .038f),
                1f - Mathf.Exp(-9f * dt));
            hips.position += reachOffset;

            Vector3 lean = player.forward * (bend * 24f +
                jumpLoad * 15f + landing * 55f) +
                player.right * (side * (gait * 2.8f + run * 5f));
            PoseUpperBody(lean, grounded, dt);
            SolveLegs();
        }

        private float PlantedLimit(Vector3 travel)
        {
            float left = leftFoot.swinging ? float.NegativeInfinity : SupportBoundary(leftFoot, travel);
            float right = rightFoot.swinging ? float.NegativeInfinity : SupportBoundary(rightFoot, travel);
            return Mathf.Max(left, right);
        }

        private float SupportBoundary(Foot foot, Vector3 travel)
        {
            Vector3 forward = BootForward(foot.rotation);
            float across = Mathf.Abs(Vector3.Dot(BootRight(foot.rotation), travel));
            float along = Vector3.Dot(forward, travel);
            float sole = .052f * across + (along >= 0f ? .104f : .062f) * Mathf.Abs(along);
            return Vector3.Dot(foot.position - player.position, travel) + sole;
        }

        private void UpdateFootTargets(Vector3 velocity, Vector3 intent, bool grounded, float dt)
        {
            groundGrace = grounded ? .12f : Mathf.Max(0f, groundGrace - dt);
            bool nearGround = groundGrace > 0f;
            if (airborne)
            {
                ResetRunningStride();
                uphillStride = 0f;
                groundedPose = false;
                swing = null;
                stepSide = 0;
                sideStep = false;
                movingLastFrame = false;
                PoseAirFoot(leftFoot, -1, intent, dt);
                PoseAirFoot(rightFoot, 1, intent, dt);
                Vector3 spacing = SeparateBoot(leftFoot.position, leftFoot.rotation, rightFoot.position,
                    rightFoot.rotation, -StanceRight) - leftFoot.position;
                leftFoot.position += spacing * .5f;
                rightFoot.position -= spacing * .5f;
                return;
            }
            if (!groundedPose)
            {
                groundedPose = true;
                bool landing = landingStrength > 0f && landingTime < .04f;
                Foot lead = lastLanded == leftFoot ? rightFoot : leftFoot;
                Vector3 advance = landing ? Vector3.ClampMagnitude(velocity * .069f, .245f) : Vector3.zero;
                SetNeutral(leftFoot, -1, advance * (lead == leftFoot ? 1f : -.21f));
                SetNeutral(rightFoot, 1, advance * (lead == rightFoot ? 1f : -.21f));
                lastLanded = landing && advance.sqrMagnitude > .004f ? lead : null;
                doubleSupport = landing ? .05f : 0f;
            }
            if (!nearGround) return;

            bool input = intent.sqrMagnitude > .04f;
            float requestedSide = Vector3.Dot(intent.normalized, player.right);
            bool directionalIntent = input && Mathf.Abs(requestedSide) > .52f;
            bool moving = input && (directionalIntent || velocity.sqrMagnitude > .025f);
            bool starting = moving && !movingLastFrame && lastLanded == null;
            movingLastFrame = moving;
            doubleSupport = Mathf.Max(0f, doubleSupport - dt);
            Vector3 direction = PlanningDirection(velocity, intent);
            uphillStride = moving && grounded
                ? Blend(uphillStride, MeasureUphill(direction), 15f, dt)
                : 0f;
            float signedSide = Vector3.Dot(direction, player.right);
            if (TryRunStride(velocity, intent, direction, grounded, dt)) return;
            float backDiagonal = Mathf.Max(0f, -Vector3.Dot(direction, player.forward)) * Mathf.Abs(signedSide) * 2f;
            int sideInput = directionalIntent ? (requestedSide > 0f ? 1 : -1) : 0;
            bool lateral = sideInput != 0 && Mathf.Abs(requestedSide) > .92f;
            if (sideInput != stepSide || lateral != sideStep)
            {
                stepSide = sideInput;
                sideStep = lateral;
                firstDirectionalStep = sideInput != 0;
                nextDirectionalFoot = sideInput > 0 ? rightFoot : leftFoot;
                travelSincePlant = 1f;
            }
            Vector3 lateralDirection = UpdateLateralGaitDirection(direction, lateral, dt);
            if (lateral) direction = lateralDirection;
            float strafe = lateral ? Mathf.InverseLerp(.78f, 1f, Mathf.Abs(signedSide)) : 0f;
            float reach = Mathf.Lerp(Mathf.Lerp(.157f, .23f, run) + .045f * fastRun, .102f, strafe);
            reach *= Mathf.Lerp(1f, .78f, Mathf.Max(0f, -Vector3.Dot(direction, player.forward)));
            reach *= Mathf.Lerp(.52f, 1f, gait);
            if (!lateral) reach += .073f * uphillStride * gait;
            float leftTrail = Vector3.Dot(StancePoint(leftFoot.offset) - leftFoot.position, direction);
            float rightTrail = Vector3.Dot(StancePoint(rightFoot.offset) - rightFoot.position, direction);
            RollSupport(leftFoot, leftTrail, reach, direction, dt);
            RollSupport(rightFoot, rightTrail, reach, direction, dt);
            if (grounded && turnRate > 24f)
            {
                PivotPlantedFoot(leftFoot, rightFoot, -1, dt);
                PivotPlantedFoot(rightFoot, leftFoot, 1, dt);
            }
            bool walkingTurn = moving && !wantsRun && turnRate > 48f;
            bool leftExpired = SupportExpired(leftFoot, walkingTurn);
            bool rightExpired = SupportExpired(rightFoot, walkingTurn);
            Vector3 pathCenter = player.position;
            float frontier = Mathf.Max(Vector3.Dot(leftFoot.position - pathCenter, direction),
                Vector3.Dot(rightFoot.position - pathCenter, direction));
            float behind = lateral ? (walkingTurn ? .152f : .082f) :
                Mathf.Lerp(Mathf.Lerp(.11f, .212f, run), .079f, backDiagonal);
            float turnFrontier = Mathf.Lerp(-.092f, .045f, Mathf.InverseLerp(.75f, 2.9f, velocity.magnitude));
            float turnSpacing = lateral ? .40f : .48f;
            bool turningToNewSupport = moving && !lateral && turnRecovery > 0f && frontier < turnFrontier &&
                (!walkingTurn || travelSincePlant >= turnSpacing);
            bool needsForwardSupport = moving && (frontier < -behind || turningToNewSupport);

            if (swing == null)
            {
                bool recover = leftExpired || rightExpired || turningToNewSupport;
                // A camera turn alone should not add another contact while a loaded
                // foot can still support the body and the last plant was close.
                if (walkingTurn && !starting && !firstDirectionalStep && !needsForwardSupport &&
                    travelSincePlant < turnSpacing &&
                    (CanRetainTurnSupport(leftFoot, direction, leftExpired) ||
                     CanRetainTurnSupport(rightFoot, direction, rightExpired)))
                    return;
                if ((doubleSupport > 0f && !recover && !needsForwardSupport) || !grounded) return;
                float leftError = FootError(leftFoot, lateral && moving), rightError = FootError(rightFoot, lateral && moving);
                Foot next = leftError > rightError ? leftFoot : rightFoot;
                if (recover)
                {
                    if (leftExpired != rightExpired) next = leftExpired ? leftFoot : rightFoot;
                    else if (turningToNewSupport) next = leftTrail > rightTrail ? leftFoot : rightFoot;
                }
                else if (stepSide != 0)
                {
                    next = nextDirectionalFoot;
                    Vector3 stepDirection = lateral ? lateralDirection : direction;
                    float trail = Vector3.Dot(StancePoint(next.offset) - next.position, stepDirection);
                    Foot planted = next == leftFoot ? rightFoot : leftFoot;
                    float supportAhead = Vector3.Dot(planted.position - pathCenter, stepDirection);
                    // A lateral pair must not outrun the capsule either. Wait to open the
                    // next step while the previous crossover is still well ahead.
                    if (lateral && !firstDirectionalStep && supportAhead > .248f) return;
                    float nextTransfer = Mathf.Max(0f, Vector3.Dot(velocity, stepDirection)) * (lateral ? .08f : .092f);
                    if (!firstDirectionalStep && !needsForwardSupport && supportAhead > nextTransfer &&
                        (lateral ? Mathf.Max(leftError, rightError) < .32f :
                            trail < .028f && Mathf.Max(leftError, rightError) < .16f)) return;
                }
                else if (moving)
                {
                    next = leftTrail > rightTrail ? leftFoot : rightFoot;
                    if (lastLanded == next && Mathf.Abs(leftTrail - rightTrail) < .06f)
                        next = next == leftFoot ? rightFoot : leftFoot;
                    float trail = next == leftFoot ? leftTrail : rightTrail;
                    reach *= Mathf.Lerp(1f, .61f, backDiagonal);
                    if (!needsForwardSupport && (!starting || Mathf.Abs(signedSide) > .37f) && trail < reach &&
                        Mathf.Max(leftError, rightError) < .29f) return;
                }
                else if (Mathf.Max(leftError, rightError) < .082f)
                {
                    lastLanded = null;
                    return;
                }

                if (!BeginStep(next, velocity, moving ? intent : Vector3.zero, recover) &&
                    (recover || stepSide == 0 && Mathf.Max(leftError, rightError) > .21f))
                    BeginStep(next == leftFoot ? rightFoot : leftFoot, velocity, Vector3.zero, true);
            }

            if (swing == null) return;
            Foot foot = swing;
            Foot support = foot == leftFoot ? rightFoot : leftFoot;
            bool supportExpired = support == leftFoot ? leftExpired : rightExpired;
            bool turning = !lateral && turnRate > 65f && moving;
            bool changedHeading = moving && Vector3.Dot(foot.stepDirection, direction) <
                (foot.recovering ? .48f : .81f);
            float landingYaw = Quaternion.LookRotation(BootForward(foot.landingRotation)).eulerAngles.y;
            bool turnFirst = turning && !foot.recovering &&
                Mathf.Abs(Mathf.DeltaAngle(landingYaw, player.eulerAngles.y + feetYaw)) > 27f;
            bool stepBehind = Vector3.Dot(foot.landing - pathCenter, direction) < .055f;
            if (!lateral && (foot.progress < .79f || stepBehind && foot.progress < .94f) &&
                (turnFirst || changedHeading && foot.lastPlan <= 0f))
                RedirectSwing(foot, support, velocity, intent);
            bool redirect = supportExpired || needsForwardSupport ||
                (moving && Vector3.Dot((foot.landing - pathCenter), direction) < -.06f);
            foot.lastPlan -= dt;
            if (foot.lastPlan <= 0f && !foot.recovering && (!lateral || redirect && changedHeading) &&
                foot.progress < (redirect ? .90f : .68f))
            {
                foot.lastPlan = .036f;
                if (FindLanding(foot, support, velocity, moving ? intent : Vector3.zero,
                    foot.duration * (1f - foot.progress) / foot.swingRate, false,
                    out Vector3 point, out _, out Vector3 route) &&
                    (foot.crossingRoute == Vector3.zero || Vector3.Dot(foot.crossingRoute, route) > .65f))
                {
                    int planningSide = foot == leftFoot ? -1 : 1;
                    Vector3 outward = foot.crossingRoute != Vector3.zero ? foot.crossingRoute :
                        LandingSide(support, planningSide);
                    if (!moving || supportExpired || fastRun > .12f || Vector3.Dot(foot.stepDirection, direction) <= .95f ||
                        Vector3.Dot(point - foot.landing, direction) >= -.022f ||
                        !TryContact(foot, support, planningSide, outward, foot.landing, false, out _, out _))
                    {
                        Vector3 target = Vector3.MoveTowards(foot.landing, point, dt * (redirect ? 5.5f : 3.2f));
                        if (TryContact(foot, support, planningSide, outward, target, false,
                            out Vector3 valid, out Quaternion validRotation))
                        {
                            foot.landing = valid;
                            foot.landingRotation = Quaternion.RotateTowards(foot.landingRotation, validRotation, dt * 180f);
                            foot.clearance = Mathf.Max(foot.clearance, StepClearance(foot.start, valid));
                        }
                    }
                }
            }

            float supportExtension = Vector3.Distance(support.limb.Upper.position, support.position);
            float recovery = Mathf.InverseLerp(support.limb.Reach * .91f, support.limb.Reach * 1.01f, supportExtension);
            float cadence = supportExpired ? 1.58f : Mathf.Lerp(1f, 1.34f, recovery);
            if (moving && grounded)
            {
                float supportAhead = SupportBoundary(support, direction);
                float timeToEdge = supportAhead / Mathf.Max(.5f, Vector3.Dot(velocity, direction));
                float remaining = foot.duration * (1f - foot.progress);
                // Stay loaded longer on a continuous ramp while the supporting leg still has reach.
                float transfer = lateral ? .091f : .046f + .05f * uphillStride * (1f - recovery);
                float matchingRate = Mathf.Clamp(remaining / Mathf.Max(.073f, timeToEdge + transfer),
                    1f, lateral ? 1.43f : 1.71f);
                cadence = Mathf.Max(cadence, matchingRate);
                if (stepSide != 0 && !lateral)
                {
                    float pressure = Mathf.InverseLerp(.155f, -.095f, supportAhead);
                    cadence = Mathf.Max(cadence, 1f + pressure * Mathf.Lerp(.19f, .72f, run));
                }
            }
            foot.swingRate = Blend(foot.swingRate, cadence, 11f, dt);
            foot.progress = Mathf.Min(1f, foot.progress + dt * foot.swingRate / foot.duration);
            float t = Mathf.SmoothStep(0f, 1f, foot.progress);
            foot.position = SwingPosition(foot, t) +
                player.up * (Mathf.Sin(Mathf.PI * Mathf.Pow(foot.progress, .84f)) * foot.clearance);
            float roll = -Mathf.Sin(foot.progress * Mathf.PI) * Mathf.SmoothStep(0f, 1f, foot.progress * 1.6f) *
                Mathf.Lerp(Mathf.Lerp(10f, 16f, run), 4f, strafe);
            float straight = Mathf.Clamp01(Vector3.Dot(foot.stepDirection, StanceForward));
            float heelFirst = Mathf.SmoothStep(0f, 1f, (foot.progress - .52f) / .40f) * straight *
                (foot.turnPlacement ? 0f : Mathf.Lerp(8f, 4f, uphillStride));
            float maxSteer = lateral ? 3.5f : 7f;
            float steer = Mathf.Clamp(signedTurnRate * .032f, -maxSteer, maxSteer) * Mathf.Sin(Mathf.PI * t);
            float anklePitch = roll - heelFirst;
            foot.rotation = Quaternion.Slerp(foot.takeoffRotation, foot.landingRotation, t) *
                Quaternion.Euler(anklePitch, steer, 0f);
            Vector3 heel = new(0f, -foot.offset.y, -.066f);
            Vector3 heelOffset = (foot.landingRotation * heel - foot.rotation * heel) *
                Mathf.SmoothStep(0f, 1f, (foot.progress - .70f) / .30f);
            foot.position += heelOffset;
            int side = foot == leftFoot ? -1 : 1;
            GetFootPose(support, out Vector3 supportAnkle, out Quaternion supportFacing);
            if (foot.crossingRoute != Vector3.zero)
                foot.position = SeparateBoot(foot.position, foot.rotation, supportAnkle, supportFacing,
                    foot.crossingRoute, -.45f);
            else
                foot.position = SeparateBoot(foot.position, foot.rotation, supportAnkle, supportFacing,
                    LandingSide(support, side), lateral ? .083f : .09f);
            if (foot.progress >= 1f)
            {
                foot.rotation = foot.landingRotation;
                // Keep the heel at its actual contact while the sole settles in the next frames.
                foot.position -= heelOffset;
                foot.heelLift = -heelFirst;
                foot.heelSettle = heelFirst > 0f ? .075f : 0f;
                foot.swinging = false;
                foot.crossingRoute = Vector3.zero;
                lastLanded = foot;
                swing = null;
                travelSincePlant = 0f;
                if (grounded && moving && velocity.sqrMagnitude > .07f)
                    RecordFootfall(foot, run, foot.turnPlacement);
                doubleSupport = supportExpired || needsForwardSupport ? 0f :
                    lateral ? .030f : Mathf.Lerp(Mathf.Lerp(.034f, .016f, run), .018f, strafe) + .026f * uphillStride;
                if (stepSide != 0 && !lateral &&
                    SupportBoundary(foot, direction) < Mathf.Max(0f, Vector3.Dot(velocity, direction)) * .09f)
                    doubleSupport = 0f;
            }
        }

        private Vector3 UpdateLateralGaitDirection(Vector3 travel, bool lateral, float dt)
        {
            Vector3 desired = player.right * stepSide;
            if (!lateral)
            {
                lateralGaitDirection = Vector3.zero;
                return desired;
            }
            // The camera can lead a turn. Plan the next crossing around the direction of
            // the load transfer, and keep the already airborne foot on its existing arc.
            Vector3 heading = Vector3.RotateTowards(desired, travel, 28f * Mathf.Deg2Rad, 0f);
            bool starting = lateralGaitDirection == Vector3.zero || Vector3.Dot(lateralGaitDirection, heading) < -.16f;
            lateralGaitDirection = starting ? heading :
                Vector3.RotateTowards(lateralGaitDirection, heading, 3.7f * dt, 0f);
            return lateralGaitDirection;
        }

        private bool CanRetainTurnSupport(Foot foot, Vector3 direction, bool expired)
        {
            float reach = foot.limb.Reach * 1.01f;
            return !expired && SupportBoundary(foot, direction) > -.10f &&
                (foot.limb.Upper.position - foot.position).sqrMagnitude < reach * reach;
        }

        private void RedirectSwing(Foot foot, Foot support, Vector3 velocity, Vector3 intent)
        {
            float remaining = Mathf.Clamp(foot.duration * (1f - foot.progress), .084f, .122f);
            if (!FindTurningContact(foot, support, velocity, intent, remaining,
                out Vector3 point, out Quaternion rotation, out Vector3 route)) return;

            // Rebase from the current pose so changing the destination cannot teleport the ankle.
            foot.start = foot.position;
            foot.takeoffRotation = foot.rotation;
            foot.landing = point;
            foot.landingRotation = rotation;
            foot.crossingRoute = route;
            foot.stepDirection = PlanningDirection(velocity, intent);
            foot.progress = 0f;
            foot.duration = remaining;
            foot.lastPlan = .075f;
            foot.recovering = true;
            foot.turnPlacement = true;
            foot.clearance = Mathf.Max(.017f, StepClearance(foot.start, point) - .025f);
        }

        private bool FindTurningContact(Foot foot, Foot support, Vector3 velocity, Vector3 intent, float duration,
            out Vector3 point, out Quaternion rotation, out Vector3 route)
        {
            int side = foot == leftFoot ? -1 : 1;
            Vector3 travel = Vector3.Lerp(velocity.normalized, intent.normalized, .69f).normalized;
            Vector3 neutral = StancePoint(foot.offset);
            Vector3 lead = velocity * Mathf.Min(.06f, duration * .55f) +
                travel * Mathf.Lerp(.145f, .34f, run);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Vector3 target = neutral + lead * (1f - .19f * attempt) +
                    StanceRight * side * (attempt > 1 ? .065f : 0f);
                Vector3 outward = Vector3.ProjectOnPlane(target - support.position, player.up).normalized;
                if (Vector3.Dot(target - player.position, travel) < -.04f || outward.sqrMagnitude < .25f)
                    continue;
                if (!TryContact(foot, support, side, outward, target, true, out point, out rotation))
                    continue;
                if (Vector3.Dot(point - player.position, travel) < -.055f) continue;
                route = outward;
                return true;
            }
            point = foot.position;
            rotation = foot.rotation;
            route = Vector3.zero;
            return false;
        }

        private void RecordFootfall(Foot foot, float strength, bool correction = false)
        {
            // Suppress shuffles, while giving complete steps during a moving turn their own impact.
            float turnSpacing = Mathf.Lerp(.26f, .57f, run) + .14f * fastRun;
            if (correction && travelSinceFootfall < turnSpacing) return;
            Vector3 contact = new(0f, -foot.offset.y, foot.heelLift < 0f ? -.066f : 0f);
            footfallPosition = foot.position + foot.rotation * contact;
            footfallStrength = .35f + Mathf.Clamp01(strength) * .65f;
            travelSinceFootfall = 0f;
        }

        private static Vector3 SwingPosition(Foot foot, float t)
        {
            if (foot.crossingRoute == Vector3.zero) return Vector3.Lerp(foot.start, foot.landing, t);
            Vector3 delta = foot.landing - foot.start;
            Vector3 depth = Vector3.Project(delta, foot.crossingRoute);
            float around = Mathf.SmoothStep(0f, 1f, foot.progress / .53f);
            float across = Mathf.SmoothStep(0f, 1f, (foot.progress - .12f) / .88f);
            return foot.start + depth * around + (delta - depth) * across +
                foot.crossingRoute * (Mathf.Sin(foot.progress * Mathf.PI) * .046f);
        }

        private static Vector3 PlanningDirection(Vector3 velocity, Vector3 intent)
        {
            if (velocity.sqrMagnitude < .025f) return intent.normalized;
            if (intent.sqrMagnitude < .04f) return velocity.normalized;
            return Vector3.Lerp(velocity.normalized, intent.normalized, .47f).normalized;
        }

        private bool BeginStep(Foot foot, Vector3 velocity, Vector3 intent, bool recover)
        {
            Foot support = foot == leftFoot ? rightFoot : leftFoot;
            float lateral = Vector3.Dot(intent.normalized, player.right);
            float strafe = Mathf.InverseLerp(.70f, 1f, Mathf.Abs(lateral));
            float walkSwing = stepSide != 0 && !sideStep ? .233f : .258f;
            float recoverySwing = !wantsRun && turnRate > 48f ? .195f : .154f;
            float duration = recover ? recoverySwing : Mathf.Lerp(Mathf.Lerp(walkSwing, .145f, run), .251f, strafe);
            if (!recover) duration += .015f * fastRun;
            if (sideStep && !recover && intent.sqrMagnitude > .04f)
                duration = firstDirectionalStep ? .275f : .305f;
            if (intent.sqrMagnitude < .04f && Quaternion.Angle(foot.rotation,
                GroundRotation(Vector3.up, foot == leftFoot ? -1 : 1)) > 24f)
                duration = Mathf.Min(duration, .18f);
            bool turning = recover && intent.sqrMagnitude > .04f && (turnRecovery > 0f ||
                Mathf.Abs(Mathf.DeltaAngle(BootHeading(foot, foot == leftFoot ? -1 : 1), player.eulerAngles.y)) > 30f);
            if (!(turning && FindTurningContact(foot, support, velocity, intent, duration,
                    out Vector3 point, out Quaternion rotation, out Vector3 route)) &&
                !FindLanding(foot, support, velocity, intent, duration, recover, out point, out rotation, out route))
                return false;
            float rise = point.y - foot.position.y;
            float heightChange = Mathf.InverseLerp(.045f, .24f, Mathf.Abs(rise));
            if (!recover && !sideStep && rise > 0f)
                heightChange *= 1f - uphillStride;
            duration *= Mathf.Lerp(1f, .66f, heightChange);
            float minDistance = firstDirectionalStep ? .013f : .025f;
            if (Vector3.Distance(foot.position, point) < minDistance &&
                Quaternion.Angle(rotation, foot.rotation) < 13f) return false;
            GetFootPose(foot, out foot.start, out foot.takeoffRotation);
            foot.heelLift = 0f;
            foot.heelSettle = 0f;
            foot.landing = point;
            foot.landingRotation = rotation;
            foot.crossingRoute = route;
            foot.stepDirection = sideStep && lateralGaitDirection != Vector3.zero
                ? lateralGaitDirection : PlanningDirection(velocity, intent);
            foot.progress = 0f;
            foot.duration = duration;
            foot.swingRate = 1f;
            foot.lastPlan = .044f;
            foot.recovering = recover;
            foot.turnPlacement = turning;
            foot.openingFromRest = stepSide == 0 ? lastLanded == null :
                firstDirectionalStep && foot == nextDirectionalFoot;
            foot.clearance = StepClearance(foot.start, point);
            foot.swinging = true;
            swing = foot;
            if (stepSide != 0 && foot == nextDirectionalFoot)
            {
                nextDirectionalFoot = support;
                firstDirectionalStep = false;
            }
            return true;
        }

        private bool FindLanding(Foot foot, Foot support, Vector3 velocity, Vector3 intent, float duration, bool recover,
            out Vector3 point, out Quaternion rotation, out Vector3 route)
        {
            int side = foot == leftFoot ? -1 : 1;
            Vector3 travel = intent.sqrMagnitude > .04f ? PlanningDirection(velocity, intent) : Vector3.zero;
            float speed = Mathf.Max(0f, Vector3.Dot(velocity, travel));
            float lateral = Vector3.Dot(travel, player.right);
            float forward = Vector3.Dot(travel, player.forward);
            float strafe = sideStep ? Mathf.InverseLerp(.80f, .97f, Mathf.Abs(lateral)) : 0f;
            bool follows = side != stepSide;
            bool firstOpening = foot.swinging ? foot.openingFromRest :
                stepSide == 0 ? lastLanded == null : firstDirectionalStep;
            bool diagonal = stepSide != 0 && !sideStep && intent.sqrMagnitude > .04f && !recover;
            route = Vector3.zero;
            if (terrainAdjustment > 0f && recover &&
                TryRecoverLowFoot(foot, support, side, travel, out point, out rotation, out route))
                return true;
            if (sideStep && intent.sqrMagnitude > .04f && !recover &&
                FindCrossingContact(foot, support, side, follows, firstOpening, out point, out rotation, out route))
                return true;
            Vector3 nominal = StancePoint(foot.offset);
            if (sideStep) nominal += player.forward * (follows ? -.071f : .024f);
            float placement = (Mathf.Lerp(.235f, .445f, run) + .063f * fastRun) * Mathf.Lerp(.38f, 1f, gait);
            placement *= Mathf.Lerp(1f, .92f, Mathf.Max(0f, -forward));
            placement = Mathf.Lerp(placement, follows ? .09f : .215f, strafe);
            if (diagonal)
                placement = Mathf.Max(placement, follows ? Mathf.Lerp(.353f, .487f, run) : Mathf.Lerp(.318f, .457f, run));
            if (!recover && !sideStep) placement += .075f * uphillStride * gait;
            placement = Mathf.Max(0f, placement - leadCorrection);
            float horizon = recover ? duration * .62f : duration + .016f;
            if (stepSide == 0 && firstOpening && !recover)
            {
                // Predict acceleration over the first swing before there is a planted stride
                // to follow. Otherwise the first foot lands under the starting position.
                float requestedSpeed = Mathf.Max(0f, Vector3.Dot(intent, travel));
                speed = Mathf.Max(speed, Mathf.Lerp(speed, requestedSpeed, .62f));
            }
            Vector3 lead = travel * (speed * horizon + placement * (recover ? .68f : 1f));
            Vector3 outward = LandingSide(support, side);
            float supportLead = Vector3.Dot(support.position - player.position, travel);

            for (int candidate = 0; candidate < 6; candidate++)
            {
                Vector3 target = nominal + lead * Mathf.Clamp01(1f - candidate * .27f);
                if (candidate >= 4)
                    target = StancePoint(foot.offset) + outward * (candidate == 4 ? .09f : .03f)
                        - player.forward * (candidate == 5 ? .13f : 0f);
                if (strafe > 0f && candidate < 4)
                {
                    Vector3 sideAxis = player.right * stepSide;
                    float gap = Vector3.Dot(target - support.position, sideAxis);
                    float open = firstOpening ? .352f : supportLead < -.15f ? .585f : .515f;
                    float desiredGap = follows ? Mathf.Min(gap, -.134f) : Mathf.Min(gap, open);
                    target += sideAxis * (desiredGap - gap);
                    if (follows && candidate < 2)
                    {
                        float foreGap = Vector3.Dot(target - support.position, player.forward);
                        target += player.forward * (Mathf.Clamp(foreGap, -.14f, -.066f) - foreGap);
                    }
                }
                else if (diagonal && candidate < 3)
                {
                    // In a diagonal gait either shoe passes the last plant along the travel
                    // axis while still landing on its own side of the body.
                    float gap = Vector3.Dot(target - support.position, travel);
                    float maxGap = follows ? Mathf.Lerp(.545f, .71f, run) :
                        firstOpening ? Mathf.Lerp(.474f, .58f, run) : Mathf.Lerp(.575f, .77f, run);
                    float minGap = follows ? .198f : .10f;
                    target += travel * (Mathf.Clamp(gap, minGap, maxGap) - gap);
                }
                float foreSpan = Vector3.Dot(target - support.position, travel);
                target -= travel * Mathf.Max(0f, foreSpan - (Mathf.Lerp(.75f, .85f, run) + .045f * fastRun));
                if (fastRun > .01f && travel.sqrMagnitude > .1f)
                {
                    float predictedReach = .45f + speed * duration * .68f;
                    float ahead = Vector3.Dot(target - player.position, travel);
                    target -= travel * (Mathf.Max(0f, ahead - predictedReach) * fastRun);
                }
                if (terrainAdjustment > 0f)
                    target = AdjustTerrainLanding(foot, support, target, travel, recover);
                if (!TryContact(foot, support, side, outward, target, recover, out point, out rotation)) continue;
                return true;
            }
            point = foot.position;
            rotation = foot.rotation;
            return false;
        }

        private bool FindCrossingContact(Foot foot, Foot support, int side, bool crosses, bool firstOpening,
            out Vector3 point, out Quaternion rotation, out Vector3 route)
        {
            Vector3 axis = lateralGaitDirection != Vector3.zero ? lateralGaitDirection : player.right * stepSide;
            Vector3 forward = Vector3.Cross(axis * stepSide, player.up);
            float ahead = Vector3.Dot(player.position - support.position, axis);
            float advance = crosses ? Mathf.Clamp(ahead + .281f, .219f, .319f) :
                firstOpening ? .453f : Mathf.Clamp(ahead + .380f, .385f, .487f);
            route = crosses ? forward : -forward;
            // Cross in front of the planted shoe and let the opening step go around its heel.
            // The opening uses the outer lane so it can leave the neutral stance cleanly.
            float depth = (.168f - leadCorrection * .3f) * (crosses ? 1f : -1f);
            Vector3 midline = player.TransformPoint(new Vector3(0f, 0f, (leftFoot.offset.z + rightFoot.offset.z) * .5f));
            Vector3 outward = firstOpening && !crosses ? LandingSide(support, side) : route;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                float lane = depth * (1f + .12f * attempt);
                Vector3 target = support.position + axis * (advance - .025f * attempt);
                target += forward * (lane - Vector3.Dot(target - midline, forward));
                if (!TryContact(foot, support, side, outward, target, false, out point, out rotation, forward)) continue;
                if (Vector3.Dot(point - support.position, axis) < (crosses ? .072f : .18f)) continue;
                if (Mathf.Abs(Vector3.Dot(point - midline, forward)) > Mathf.Abs(lane) + .032f) continue;
                if (firstOpening && !crosses) route = Vector3.zero;
                return true;
            }
            point = foot.position;
            rotation = foot.rotation;
            route = Vector3.zero;
            return false;
        }

        private Vector3 LandingSide(Foot support, int side)
        {
            Vector3 plantedRight = BootRight(support.rotation);
            Vector3 right = Vector3.RotateTowards(plantedRight, StanceRight, 21f * Mathf.Deg2Rad, 0f);
            return right * side;
        }

        private Vector3 AdjustTerrainLanding(Foot foot, Foot support, Vector3 target, Vector3 travel, bool recovering)
        {
            if (!ProbeGround(target, foot.offset.y, out Vector3 point, out Vector3 normal)) return target;
            float uphill = -Vector3.Dot(normal, travel);
            float grade = Mathf.InverseLerp(.07f, .29f, uphill);
            if (grade > 0f)
                return target - travel * (.091f * grade * terrainAdjustment *
                    (recovering || sideStep ? 1f : 1f - uphillStride * .75f));

            if (!recovering || support.swinging || support.position.y - point.y < .145f) return target;
            Vector3 nominal = StancePoint(foot.offset);
            if (ProbeGround(nominal, foot.offset.y, out Vector3 floor, out _) && floor.y > point.y + .125f)
                return Vector3.Lerp(target, nominal, terrainAdjustment);
            return target;
        }

        private float MeasureUphill(Vector3 travel)
        {
            if (!ProbeGround(player.position, 0f, out Vector3 floor, out Vector3 normal) || normal.y < .707f)
                return 0f;

            float rise = Mathf.InverseLerp(.085f, .29f, -Vector3.Dot(normal, travel));
            if (rise <= 0f ||
                !ProbeGround(player.position + travel * .34f, 0f, out Vector3 ahead, out Vector3 nextNormal) ||
                Vector3.Dot(normal, nextNormal) < .99f ||
                Mathf.Abs(Vector3.Dot(ahead - floor, normal)) > .045f)
                return 0f;
            return rise;
        }

        private bool TryRecoverLowFoot(Foot foot, Foot support, int side, Vector3 travel,
            out Vector3 point, out Quaternion rotation, out Vector3 route)
        {
            point = foot.position;
            rotation = foot.rotation;
            route = Vector3.zero;
            float floor = capsule.bounds.min.y;
            if (support.swinging || floor + foot.offset.y - foot.position.y < .24f ||
                Mathf.Abs(support.position.y - support.offset.y - floor) > .17f)
                return false;

            Vector3 nominal = StancePoint(foot.offset);
            Vector3 inward = Vector3.Project(support.position - nominal, StanceRight);
            if (Vector3.Dot(travel, inward.normalized) < -.23f) return false;
            Vector3 acrossEdge = nominal + Vector3.ClampMagnitude(inward, .21f * terrainAdjustment);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Vector3 alongTread = StanceForward * (attempt % 2 == 0 ? 1f : -1f);
                Vector3 target = acrossEdge + alongTread * (attempt < 2 ? .15f : .27f);
                if (!TryContact(foot, support, side, alongTread, target, true, out point, out rotation) ||
                    point.y - foot.offset.y < floor - .165f) continue;
                route = alongTread;
                return true;
            }
            return false;
        }

        private bool TryContact(Foot foot, Foot support, int side, Vector3 outward, Vector3 target, bool recover,
            out Vector3 point, out Quaternion rotation, Vector3 heading = default)
        {
            float lane = sideStep ? .083f : .09f;
            Vector3 forward = heading == Vector3.zero ? StanceForward : heading;
            rotation = GroundRotation(Vector3.up, side, forward);
            target = SeparateBoot(target, rotation, support.position, support.rotation, outward, lane);
            if (!ProbeGround(target, foot.offset.y, out point, out Vector3 normal)) return false;
            float height = point.y - capsule.bounds.min.y - foot.offset.y;
            if (height > (recover ? .18f : .298f) || height < -.32f || AnkleBlocked(point)) return false;

            rotation = GroundRotation(normal, side, forward);
            Vector3 toeAxis = BootForward(rotation);
            if (!ProbeGround(point + toeAxis * .103f, foot.offset.y, out Vector3 front, out _) ||
                !ProbeGround(point - toeAxis * .067f, foot.offset.y, out Vector3 back, out _) ||
                Mathf.Abs(front.y - point.y) > .10f || Mathf.Abs(back.y - point.y) > .10f)
                return false;
            Vector3 safe = SeparateBoot(point, rotation, support.position, support.rotation, outward, lane);
            return (safe - point).sqrMagnitude <= .0001f;
        }

        private void RollSupport(Foot foot, float trail, float release, Vector3 direction, float dt)
        {
            if (foot.swinging) return;
            if (foot.heelSettle > 0f)
            {
                foot.heelSettle = Mathf.Max(0f, foot.heelSettle - dt);
                foot.heelLift = Mathf.MoveTowards(foot.heelLift, 0f, 115f * dt);
                return;
            }
            float push = Mathf.Clamp01(Vector3.Dot(foot.rotation * Vector3.forward, direction));
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(release * .51f, release, trail)) *
                push * Mathf.Lerp(16f, 26f, run);
            foot.heelLift = Blend(foot.heelLift, lift, 24f, dt);
        }

        private void PivotPlantedFoot(Foot foot, Foot other, int side, float dt)
        {
            if (foot.swinging || Mathf.Abs(foot.heelLift) > 9f) return;
            Vector3 center = Vector3.ProjectOnPlane(foot.position - StancePoint(foot.offset), player.up);
            if (center.sqrMagnitude > .235f * .235f) return;
            float turn = Mathf.DeltaAngle(BootHeading(foot, side), player.eulerAngles.y + feetYaw);
            if (Mathf.Abs(turn) < 12f || Mathf.Abs(turn) > (sideStep ? 58f : 48f)) return;
            float pivot = (sideStep ? 82f : 125f) * dt;
            Quaternion rotation = Quaternion.AngleAxis(Mathf.Clamp(turn, -pivot, pivot),
                foot.rotation * Vector3.up) * foot.rotation;
            if ((SeparateBoot(foot.position, rotation, other.position, other.rotation,
                LandingSide(other, side), -.45f) - foot.position).sqrMagnitude < .0001f)
                foot.rotation = rotation;
        }

        private void GetFootPose(Foot foot, out Vector3 ankle, out Quaternion rotation)
        {
            Vector3 toe = new(0f, -foot.offset.y, foot.heelLift < 0f ? -.066f : .119f);
            rotation = foot.rotation * Quaternion.Euler(foot.heelLift, 0f, 0f);
            ankle = foot.position + foot.rotation * toe - rotation * toe;
        }

        private void SolveLegs()
        {
            GetFootPose(leftFoot, out Vector3 leftAnkle, out Quaternion leftRotation);
            GetFootPose(rightFoot, out Vector3 rightAnkle, out Quaternion rightRotation);
            Quaternion heading = Quaternion.Euler(0f, bodyYaw, 0f);
            Vector3 right = heading * Vector3.right;
            Vector3 forward = heading * Vector3.forward;
            Vector3 split = rightAnkle - leftAnkle;
            float closeness = Mathf.InverseLerp(.21f, .03f, Vector3.Dot(split, right));
            float foreAft = Mathf.InverseLerp(.13f, .28f, Mathf.Abs(Vector3.Dot(split, forward)));
            // The ankles pass each other in depth. Keep the knees in their own lanes
            // so the pants and shins do not pass through one another at mid-stance.
            float width = .055f + closeness * foreAft * (sideStep ? .92f : .52f);
            SolveLeg(leftFoot.limb, leftAnkle, leftRotation, forward, right, -width);
            SolveLeg(rightFoot.limb, rightAnkle, rightRotation, forward, right, width);
        }

        private void SolveLeg(ProceduralLimb leg, Vector3 ankle, Quaternion rotation,
            Vector3 forward, Vector3 right, float kneeLane)
        {
            Vector3 delta = ankle - leg.Upper.position;
            float down = Mathf.Max(.19f, -Vector3.Dot(delta, player.up));
            float lateral = Mathf.Clamp(Vector3.Dot(delta, right), -down * .73f, down * .73f);
            float lengthwise = Mathf.Clamp(Vector3.Dot(delta, forward), -down * .83f, down * .95f);
            Vector3 legalTarget = leg.Upper.position + lateral * right + lengthwise * forward - down * player.up;
            Vector3 bootForward = BootForward(rotation);
            float twist = Vector3.SignedAngle(forward, bootForward, player.up);
            float yaw = Mathf.Clamp(twist, -AnkleYawLimit, AnkleYawLimit);
            rotation = Quaternion.AngleAxis(yaw - twist, player.up) * rotation;
            Quaternion flatBoot = Quaternion.LookRotation(Quaternion.AngleAxis(yaw, player.up) * forward);
            rotation = Quaternion.RotateTowards(flatBoot, rotation, runSupport != null ? 49f : 36f);
            Vector3 kneeDirection = Quaternion.AngleAxis(yaw * .36f, player.up) * forward + right * kneeLane;
            leg.Solve(legalTarget, kneeDirection, rotation);
        }

        private void PoseAirFoot(Foot foot, int side, Vector3 intent, float dt)
        {
            float tuck = Mathf.SmoothStep(0f, 1f, airborneTime / .15f) *
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-3.4f, .8f, verticalSpeed));
            float moving = Mathf.Clamp01(intent.magnitude);
            float stagger = side * (lastLanded == rightFoot ? -1f : 1f) * moving;
            Vector3 target = StancePoint(foot.offset) + player.up * (.014f + tuck * (.082f + stagger * .028f)) +
                StanceForward * (tuck * .039f + stagger * (.046f + run * .07f));
            foot.position = Vector3.Lerp(foot.position + bodyDisplacement, target, 1f - Mathf.Exp(-19f * dt));
            foot.rotation = Quaternion.Slerp(foot.rotation, GroundRotation(Vector3.up, side) *
                Quaternion.Euler(4f + tuck * 11f, 0f, 0f), 1f - Mathf.Exp(-16f * dt));
            foot.swinging = false;
            foot.crossingRoute = Vector3.zero;
            foot.heelLift = 0f;
            foot.heelSettle = 0f;
        }

        private bool AnkleBlocked(Vector3 point)
        {
            int count = Physics.OverlapSphereNonAlloc(point, .072f, ankleHits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!ankleHits[i].transform.IsChildOf(player)) return true;
            return false;
        }

        private float StepClearance(Vector3 from, Vector3 to)
        {
            float lift = Mathf.Lerp(.034f, .074f, run) + Mathf.Max(0f, to.y - from.y) * .31f;
            for (int i = 1; i <= 2; i++)
            {
                Vector3 sample = Vector3.Lerp(from, to, i / 3f);
                if (ProbeGround(sample, leftFoot.offset.y, out Vector3 surface, out _))
                    lift = Mathf.Max(lift, surface.y - sample.y + .038f);
            }
            return Mathf.Clamp(lift, .034f, .27f);
        }

        private float FootError(Foot foot, bool ignoreRotation = false)
        {
            Vector3 delta = foot.position - StancePoint(foot.offset);
            float turn = ignoreRotation ? 0f :
                Quaternion.Angle(foot.rotation, GroundRotation(Vector3.up, foot == leftFoot ? -1 : 1));
            return Vector3.ProjectOnPlane(delta, player.up).magnitude + Mathf.Max(0f, turn - 17f) * .004f;
        }

        private float ReachDrop(Foot foot)
        {
            if (foot.swinging) return 0f;
            GetFootPose(foot, out Vector3 ankle, out _);
            Vector3 delta = foot.limb.Upper.position - ankle;
            float horizontal = new Vector2(delta.x, delta.z).sqrMagnitude;
            float reach = foot.limb.Reach - .008f;
            return delta.y - Mathf.Sqrt(Mathf.Max(0f, reach * reach - horizontal));
        }

        private bool SupportExpired(Foot foot, bool walkingTurn)
        {
            if (foot.swinging) return false;
            Vector3 offset = foot.position - StancePoint(foot.offset);
            float groundGap = foot.position.y - foot.offset.y - capsule.bounds.min.y;
            float planar = new Vector2(offset.x, offset.z).magnitude;
            float lateral = Mathf.Abs(Vector3.Dot(offset, StanceRight));
            float forward = Mathf.Abs(Vector3.Dot(offset, StanceForward));
            int side = foot == leftFoot ? -1 : 1;
            float turn = Mathf.Abs(Mathf.DeltaAngle(BootHeading(foot, side), player.eulerAngles.y + feetYaw));
            float bodyTurn = Mathf.Abs(Mathf.DeltaAngle(BootHeading(foot, side), bodyYaw));
            float terrainGap = Mathf.Lerp(.5f, .205f, terrainAdjustment);
            float cameraTurnLimit = walkingTurn ? 84f : sideStep ? 68f :
                Mathf.Lerp(44f, 29f, Mathf.InverseLerp(40f, 185f, turnRate));
            float bodyTurnLimit = walkingTurn ? 50f : sideStep ? 43f : 33f;
            return turn > cameraTurnLimit ||
                bodyTurn > bodyTurnLimit || lateral > (sideStep ? .53f : .43f) ||
                forward > Mathf.Lerp(.72f, .86f, run) + .08f * fastRun ||
                terrainAdjustment > 0f && groundGap < -terrainGap ||
                groundGap > .24f && planar > .14f ||
                groundGap > .145f && planar > .24f && bodyDisplacement.y < -.005f;
        }

        private Vector3 SupportReachCorrection(Foot foot)
        {
            if (foot.swinging) return Vector3.zero;
            GetFootPose(foot, out Vector3 ankle, out _);
            Vector3 delta = ankle - foot.limb.Upper.position;
            float reach = foot.limb.Reach - .008f;
            if (delta.sqrMagnitude <= reach * reach) return Vector3.zero;
            Vector3 planar = Vector3.ProjectOnPlane(delta, player.up);
            float height = Vector3.Dot(delta, player.up);
            float available = Mathf.Sqrt(Mathf.Max(0f, reach * reach - height * height));
            return planar.normalized * Mathf.Max(0f, planar.magnitude - available);
        }

        private void SetNeutral(Foot foot, int side, Vector3 lead)
        {
            Vector3 rest = StancePoint(foot.offset);
            Vector3 nominal = rest + lead;
            if (!ProbeGround(nominal, foot.offset.y, out foot.position, out Vector3 normal))
            {
                if (!ProbeGround(rest, foot.offset.y, out foot.position, out normal))
                    foot.position = rest;
            }
            foot.rotation = GroundRotation(normal, side);
            foot.swinging = false;
            foot.crossingRoute = Vector3.zero;
            foot.heelLift = 0f;
        }

        private Quaternion GroundRotation(Vector3 normal, int side) => GroundRotation(normal, side, StanceForward);

        private static Quaternion GroundRotation(Vector3 normal, int side, Vector3 forward) =>
            Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, normal), normal) * Quaternion.AngleAxis(side * ToeOut, Vector3.up);

        private static float LimitHeading(float reference, float target, float limit) =>
            reference + Mathf.Clamp(Mathf.DeltaAngle(reference, target), -limit, limit);

        private static float BootHeading(Foot foot, int side) =>
            Quaternion.LookRotation(BootForward(foot.rotation)).eulerAngles.y - side * ToeOut;

        private static Vector3 BootForward(Quaternion rotation) =>
            Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up).normalized;

        private static Vector3 BootRight(Quaternion rotation) => Vector3.Cross(Vector3.up, BootForward(rotation));

        private static Vector3 SeparateBoot(Vector3 position, Quaternion rotation, Vector3 support,
            Quaternion supportRotation, Vector3 outward, float width = .101f)
        {
            Vector3 forward = BootForward(rotation);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 otherForward = BootForward(supportRotation);
            Vector3 otherRight = Vector3.Cross(Vector3.up, otherForward);
            Vector3 centerDelta = position - support + (forward - otherForward) * BootCenter;
            // Keep the ankles in order when the player turns. The oriented footprints also protect the toes.
            float lane = Mathf.Max(0f, width - Vector3.Dot(position - support, outward));
            if (Mathf.Abs(position.y - support.y) > .185f) return position + outward * lane;
            centerDelta += outward * lane;
            float ClearanceAlong(Vector3 axis)
            {
                float extent = BootHalfWidth * (Mathf.Abs(Vector3.Dot(right, axis)) +
                    Mathf.Abs(Vector3.Dot(otherRight, axis))) + BootHalfLength *
                    (Mathf.Abs(Vector3.Dot(forward, axis)) + Mathf.Abs(Vector3.Dot(otherForward, axis))) + .004f;
                float separation = Vector3.Dot(centerDelta, axis);
                if (Mathf.Abs(separation) >= extent) return 0f;
                float speed = Vector3.Dot(outward, axis);
                if (Mathf.Abs(speed) < .001f) return float.PositiveInfinity;
                return (extent - separation * Mathf.Sign(speed)) / Mathf.Abs(speed);
            }
            float move = Mathf.Min(Mathf.Min(ClearanceAlong(right), ClearanceAlong(forward)),
                Mathf.Min(ClearanceAlong(otherRight), ClearanceAlong(otherForward)));
            return position + outward * (lane + move);
        }

        private Vector3 StanceRight => player.TransformDirection(stanceRotation * Vector3.right);
        private Vector3 StanceForward => player.TransformDirection(stanceRotation * Vector3.forward);
        private Vector3 StancePoint(Vector3 offset) => player.TransformPoint(stanceRotation * offset);

        private bool ProbeGround(Vector3 ankle, float ankleHeight, out Vector3 point, out Vector3 normal)
        {
            float sole = capsule.bounds.min.y;
            Vector3 origin = new(ankle.x, Mathf.Max(sole + .37f, ankle.y + .25f), ankle.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, origin.y - sole + .43f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            normal = Vector3.up;
            point = new Vector3(ankle.x, sole + ankleHeight, ankle.z);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = groundHits[i];
                if (hit.collider.transform.IsChildOf(player) || hit.normal.y < .62f || hit.distance >= closest) continue;
                point.y = hit.point.y + ankleHeight;
                normal = hit.normal;
                closest = hit.distance;
            }
            return !float.IsPositiveInfinity(closest);
        }

        private void PoseHand(Hand hand, int side, bool holding, bool reaching, Vector3 target, float dt,
            bool followingProp = false, bool committed = false)
        {
            bool right = side > 0;
            float seed = armVariationSeed + (right ? 7.4f : 2.7f);
            float variation = Mathf.Clamp01(Mathf.PerlinNoise(armTravel * .68f, seed)) - .5f;
            float armRun = run * (2f - run);
            float timing = Mathf.PerlinNoise(armTravel * .39f + 17f, seed + 11f) - .5f;
            float handMotion = Mathf.PerlinNoise(armTravel * 1.21f, seed + 29f) - .5f;
            float steering = Mathf.Clamp(signedTurnRate / 180f, -1f, 1f) * side;
            float phaseOffset = Mathf.Clamp(armPhaseVelocity * .12f, -1f, 1f) * timing * .46f * armRun;
            float wave = ((armPhase + phaseOffset) * side * (1f + variation * (.25f + .49f * armRun)) -
                steering * .11f) * gait;
            Transform shoulder = hand.limb.Upper;
            Quaternion torsoFrame = chest.rotation * chestFacing;
            Vector3 front = torsoFrame * Vector3.forward;
            Vector3 torsoUp = torsoFrame * Vector3.up;
            Vector3 outward = torsoFrame * (Vector3.right * side);
            float armForward = Mathf.SmoothStep(0f, 1f, (wave + 1f) * .5f);
            // Open the swing from the shoulder while keeping the hand below the face at peak sprint.
            float shoulderSweep = Mathf.Lerp(28f, 72f, armRun) + fastRun * Mathf.Lerp(19f, 8f, armForward);
            float shoulderTarget = wave * shoulderSweep - run * 6f + fastRun * 4f + timing * 13f * armRun;
            hand.swingAngle = Mathf.SmoothDamp(hand.swingAngle, shoulderTarget, ref hand.swingVelocity,
                Mathf.Lerp(.080f, .045f, run), Mathf.Infinity, dt);
            float shoulderAngle = hand.swingAngle;
            float flexion = UpdateFreeArmFlex(hand, armForward, armRun, variation + handMotion * 1.8f * armRun, dt);
            float upperSwing = shoulderAngle * Mathf.Deg2Rad;
            float lowerSwing = (shoulderAngle + flexion) * Mathf.Deg2Rad;
            Vector3 gravity = Physics.gravity.sqrMagnitude > .0001f ? Physics.gravity.normalized : -player.up;
            Vector3 hang = Vector3.Slerp(gravity, -torsoUp, armRun * .75f);
            Vector3 armForwardAxis = Vector3.ProjectOnPlane(front, hang).normalized;
            float upperSpread = Mathf.Lerp(.010f + .015f * gait, .062f, armRun);
            float lowerSpread = Mathf.Lerp(-.025f + .028f * gait, .074f, armRun);
            Vector3 upperDirection = (hang * Mathf.Cos(upperSwing) + armForwardAxis * Mathf.Sin(upperSwing) +
                outward * (upperSpread + variation * .020f * gait)).normalized;
            Vector3 lowerDirection = (hang * Mathf.Cos(lowerSwing) + armForwardAxis * Mathf.Sin(lowerSwing) +
                outward * (lowerSpread + variation * .028f * gait)).normalized;
            Vector3 rest = shoulder.position + upperDirection * hand.limb.UpperLength +
                lowerDirection * hand.limb.LowerLength;
            rest += (player.up * .075f + outward * .065f + StanceForward * .075f) * airWeight;
            rest -= StanceForward * (jumpAnticipation * .105f);
            float lookDown = DownwardView();
            Vector3 lowCarry = hips.position + outward * .27f + player.up * (.20f + wave * .025f) +
                front * (.28f + wave * .054f);
            Vector3 goal = holding ? lowCarry : rest;
            Vector3 relaxedDirection = Quaternion.AngleAxis(hand.wristLag,
                torsoFrame * Vector3.right) * lowerDirection;
            Vector3 palmDirection = holding ? player.forward - player.up * .24f : relaxedDirection;
            Vector3 backOfHand = holding ? player.up :
                Quaternion.AngleAxis((handMotion * 19f + timing * 11f) * armRun, relaxedDirection) * outward;
            bool holdingLamp = !right && holding;
            bool hasPropGrip = right && (followingProp || propHoldWeight > .08f);
            Vector3 idleCarry = shoulder.position + outward * .125f - torsoUp * (hand.limb.Reach * .87f) + front * .055f;
            if (holdingLamp)
            {
                Vector3 raised = lowCarry + torsoUp * Mathf.Lerp(.15f, -.075f, lookDown) - front * (.020f * lookDown);
                Vector3 movingCarry = idleCarry + front * (.095f + wave * .045f) +
                    torsoUp * (.12f * (1f - lookDown));
                goal = Vector3.Lerp(raised, movingCarry, thirdPersonCarry);
                // Rotate the underside of the case away from the hip as the arm comes down.
                backOfHand = Vector3.Slerp(outward, -front, thirdPersonCarry * .75f);
                palmDirection = LampEmitter != null ? lampAimDirection :
                    Vector3.Slerp(player.forward - player.up * .28f, -player.up + player.forward * .35f, thirdPersonCarry);
            }
            float relaxedCurl = Mathf.Lerp(.31f, .46f, run);
            float curl = holding ? .82f : relaxedCurl;
            if (right)
            {
                if (practiceGrip != HandGripKind.None) rightGrip = practiceGrip;
                else if (followingProp) rightGrip = propContactGrip;
                else if (carryFrame == Time.frameCount) rightGrip = HandGripKind.Cassette;
                else if (workshopTool != null && carried != null)
                    rightGrip = workshopTool.TryGetComponent(out WorkshopHeldDimensions gripSettings)
                        ? gripSettings.Grip : HandGripKind.Multimeter;
                if (propHoldWeight > .001f)
                {
                    Vector3 carryForward = Vector3.RotateTowards(player.forward, camera.forward,
                        18f * Mathf.Deg2Rad, 0f);
                    Quaternion carryFrame = Quaternion.LookRotation(carryForward, player.up);
                    Vector3 carryGoal = Vector3.Lerp(camera.position + carryFrame * new Vector3(.235f, -.245f, .295f),
                        idleCarry + outward * .035f + front * .035f, thirdPersonCarry);
                    goal = Vector3.Lerp(goal, carryGoal, propHoldWeight);
                    Vector3 tapeDirection = Vector3.Slerp(front - torsoUp * .22f, -torsoUp + front * .24f, thirdPersonCarry);
                    Vector3 tapeBack = Vector3.Slerp(outward, front, thirdPersonCarry);
                    palmDirection = Vector3.Slerp(palmDirection, tapeDirection, propHoldWeight);
                    backOfHand = Vector3.Slerp(backOfHand, tapeBack, propHoldWeight);
                }
                reachWeight = Blend(reachWeight, reaching ? 1f : 0f, reaching ? 13f : 10f, dt);
                if (reaching)
                {
                    Vector3 direction = (target - hand.limb.Upper.position).normalized;
                    if (followingProp) direction = propContact.forward;
                    Vector3 wrist = followingProp ? target : target - direction * (committed ? .075f : .115f);
                    Vector3 near = camera.TransformPoint(new Vector3(.19f, -.035f, .40f));
                    if (!thirdPerson && !followingProp && lookDown < .999f)
                    {
                        float distance = Vector3.Distance(camera.position, target);
                        wrist = Vector3.Lerp(wrist, near, (1f - lookDown * .75f) * Mathf.InverseLerp(.62f, 1.15f, distance));
                    }
                    if (!hasHandTarget)
                    {
                        handTarget = goal;
                        handDirection = palmDirection;
                        handBack = backOfHand;
                    }
                    float speed = 1f - Mathf.Exp(-21f * dt);
                    handTarget = Vector3.Lerp(handTarget, wrist, speed);
                    handDirection = Vector3.Slerp(handDirection, direction, speed);
                    handBack = Vector3.Slerp(handBack, followingProp ? propContact.up : camera.up, speed);
                    hasHandTarget = true;
                }
                else if (reachWeight < .02f) hasHandTarget = false;
                float weight = holding && !followingProp ? (workshopTool == null ? 0f : reachWeight * .64f) : reachWeight;
                if (hasHandTarget)
                {
                    goal = Vector3.Lerp(goal, handTarget, weight);
                    palmDirection = Vector3.Slerp(palmDirection, handDirection, weight);
                    backOfHand = Vector3.Slerp(backOfHand, handBack, weight);
                }
                grip = Blend(grip, holding || propHoldWeight > .45f || followingProp ||
                    committed && Time.time >= contactTime - .035f ? .88f :
                    Mathf.Lerp(relaxedCurl, .14f, reachWeight), 18f, dt);
                curl = grip;
            }
            // A nearly straight arm still needs a pole behind the elbow in the swing plane.
            Vector3 relaxedElbow = Vector3.Slerp(-armForwardAxis + outward * .06f, upperDirection - lowerDirection, armRun);
            Vector3 raisedElbow = outward * .49f - player.up * .83f - front * .10f;
            if (holdingLamp)
                raisedElbow = Vector3.Slerp(raisedElbow, outward * .78f + player.up * .22f - front * .52f, lookDown);
            float elbowBlend = holding ? .6f : right ? Mathf.Max(reachWeight, propHoldWeight * .65f) : 0f;
            Vector3 elbow = Vector3.Slerp(relaxedElbow, raisedElbow, elbowBlend);
            float room = holding || followingProp ? 1f : right ? Mathf.Max(reachWeight, propHoldWeight) : 0f;
            float brace = holding ? 0f : landingBrace * (1f - room);
            if (brace > .001f)
            {
                ProceduralLimb leg = (right ? rightFoot : leftFoot).limb;
                Vector3 downThigh = (leg.Lower.position - leg.Upper.position).normalized;
                Vector3 braceOut = StanceRight * side;
                Vector3 surfaceNormal = Vector3.Cross(downThigh, StanceRight).normalized;
                // Put the palm on the front of the thigh, just above the knee.
                Vector3 wrist = Vector3.Lerp(leg.Upper.position, leg.Lower.position, .51f) +
                    surfaceNormal * .083f + braceOut * .027f;
                goal = Vector3.Lerp(goal, wrist, brace);
                elbow = Vector3.Slerp(elbow, braceOut * .80f - StanceForward * .28f, brace);
                palmDirection = Vector3.Slerp(palmDirection, downThigh, brace);
                backOfHand = Vector3.Slerp(backOfHand, surfaceNormal, brace);
                curl = Mathf.Lerp(curl, .12f, brace);
            }
            Vector3? dressed = right ? dressingRight : dressingLeft;
            Levels.WorkshopHandPose? dressingDetail = right ? dressingRightDetail : dressingLeftDetail;
            if (dressed.HasValue && dressingWeight > 0f)
            {
                goal = Vector3.Lerp(goal,dressed.Value,dressingWeight);
                palmDirection = Vector3.Slerp(palmDirection,dressingDetail?.Fingers ?? (goal-shoulder.position).normalized,dressingWeight);
                backOfHand = Vector3.Slerp(backOfHand,dressingDetail?.Back ?? outward,dressingWeight);
                elbow = Vector3.Slerp(elbow,raisedElbow,dressingWeight);
                curl = Mathf.Lerp(curl,dressingDetail?.Curl ?? .64f,dressingWeight);
                room = Mathf.Max(room,dressingWeight);
            }
            KeepArmOutside(hand, side, torsoFrame, palmDirection, elbowBlend, room, ref goal, ref elbow);
            if (holdingLamp && LampEmitter != null && !dressingDetail.HasValue)
                AimHeldLamp(hand, ref goal, ref elbow, backOfHand, ref palmDirection, lookDown, dt);
            if (hasPropGrip && !followingProp && !dressingDetail.HasValue)
            {
                hand.limb.Predict(goal, elbow, out Vector3 joint, out Vector3 wrist);
                palmDirection = Vector3.RotateTowards((wrist - joint).normalized, palmDirection, 45f * Mathf.Deg2Rad, 0f);
            }
            hand.limb.Solve(goal, elbow, HandFrame(palmDirection, backOfHand));
            if (dressingDetail is Levels.WorkshopHandPose handDetail && dressingWeight > .001f)
            {
                PoseFingers(hand, curl, HandGripKind.GloveCuff, handDetail.Pinch * dressingWeight, null);
                return;
            }
            if (right)
            {
                rightGripWeight = Blend(rightGripWeight, hasPropGrip ? Mathf.Max(propHoldWeight, followingProp ? reachWeight : 0f) : 0f, 19f, dt);
                Transform gripSurface = followingProp ? propContactSurface :
                    practiceGrip != HandGripKind.None ? practiceSurface :
                    carryFrame == Time.frameCount ? carriedSurface : carried != null ? carried.transform : null;
                PoseFingers(hand, curl, rightGrip, rightGripWeight, gripSurface);
            }
            else
            {
                leftGripWeight = Blend(leftGripWeight, holdingLamp ? 1f : 0f, 20f, dt);
                PoseFingers(hand, curl, HandGripKind.Flashlight, leftGripWeight, holding ? lamp.transform : null);
            }
        }

        private static void ResetFreeArm(Hand hand)
        {
            hand.swingAngle = hand.swingVelocity = hand.elbowVelocity = hand.wristLag = hand.wristVelocity = 0f;
            hand.elbowFlex = 5f;
        }

        private float UpdateFreeArmFlex(Hand hand, float forward, float running, float variation, float dt)
        {
            float bend = Mathf.Lerp(Mathf.Lerp(5f, 11f, gait) + (forward - .5f) * gait * 13f,
                Mathf.Lerp(42f, 88f, forward) + fastRun * 7f, running) + variation * gait * 5f;
            float restoring = Mathf.Lerp(Mathf.Lerp(53f, 95f, gait), 218f, running);
            float damping = elbowDamping + Mathf.Lerp(2.2f, 6f, running);
            float gravity = Physics.gravity.magnitude * armGravityInfluence / Mathf.Max(.18f, hand.limb.LowerLength);
            dt = Mathf.Min(dt, .08f);
            // Integrate the forearm around the elbow. Muscle drive sets the bend while
            // gravity pulls it downward and the moving shoulder carries it through reversals.
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 100f));
            float interval = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                float gravityPull = Mathf.Sin((hand.swingAngle + hand.elbowFlex) * Mathf.Deg2Rad) *
                    gravity * Mathf.Rad2Deg;
                float acceleration = restoring * (bend - hand.elbowFlex) - gravityPull -
                    damping * hand.elbowVelocity - hand.swingVelocity * Mathf.Lerp(1.3f, 2f, running);
                hand.elbowVelocity += acceleration * interval;
                hand.elbowFlex += hand.elbowVelocity * interval;
                float limited = Mathf.Clamp(hand.elbowFlex, 4f, 107f);
                if (limited != hand.elbowFlex) hand.elbowVelocity = 0f;
                hand.elbowFlex = limited;
            }
            float wristTarget = Mathf.Clamp(-hand.elbowVelocity * .032f - hand.swingVelocity * .014f, -9f, 9f);
            hand.wristLag = Mathf.SmoothDamp(hand.wristLag, wristTarget, ref hand.wristVelocity, .088f, 110f, dt);
            return hand.elbowFlex;
        }

        private void KeepArmOutside(Hand hand, int side, Quaternion frame, Vector3 palm, float reach, float room,
            ref Vector3 wrist, ref Vector3 elbow)
        {
            ProceduralLimb limb = hand.limb;
            Vector3 outward = frame * (Vector3.right * side);
            Vector3 forward = frame * Vector3.forward;
            Vector3 up = frame * Vector3.up;
            Vector3 palmDirection = palm.normalized;
            Vector3 fromChest = wrist - chest.position;
            float across = Mathf.InverseLerp(.12f, -.18f, Vector3.Dot(fromChest, outward));
            if (reach > .01f && across > 0f)
            {
                // Put the wrist ahead of the coat before sweeping the forearm across the chest.
                float frontClearance = Mathf.Lerp(.19f, .44f, across);
                wrist += forward * Mathf.Max(0f, frontClearance - Vector3.Dot(fromChest, forward));
            }
            // An empty hand presents its thin edge to the body. Use its actual
            // thickness for the free swing and give a reaching wrist more room.
            float elbowRadius = Mathf.Lerp(hand.palmLength * .71f, .060f, room);
            float forearmRadius = Mathf.Lerp(hand.palmLength * .55f, .052f, room);
            float palmRadius = Mathf.Lerp(hand.palmLength * .46f, .071f, room);
            float fingerRadius = Mathf.Lerp(hand.palmLength * .34f, .061f, room);
            for (int pass = 0; pass < 7; pass++)
            {
                limb.Predict(wrist, elbow, out Vector3 joint, out Vector3 tip);
                float upperOverlap = armClothing != null ? armClothing.Overlap(
                    Vector3.Lerp(limb.Upper.position, joint, .86f), hand.palmLength * .73f + .002f, side) : 0f;
                float elbowOverlap = ArmOverlap(joint, elbowRadius, side, outward, forward, up, room);
                float nearElbow = ArmOverlap(Vector3.Lerp(joint, tip, .24f), forearmRadius, side, outward, forward, up, room);
                float wristRadius = Mathf.Lerp(forearmRadius * .87f, .050f, room);
                float nearWrist = ArmOverlap(Vector3.Lerp(joint, tip, .72f), wristRadius, side, outward, forward, up, room);
                float lowerArmOverlap = Mathf.Max(nearElbow, nearWrist);
                float palmOverlap = ArmOverlap(tip + palmDirection * Mathf.Lerp(hand.palmLength * .63f, .038f, room),
                    palmRadius, side, outward, forward, up, room);
                float fingerOverlap = ArmOverlap(tip + palmDirection * Mathf.Lerp(hand.palmLength * 1.56f, .094f, room),
                    fingerRadius, side, outward, forward, up, room);
                float handOverlap = Mathf.Max(palmOverlap, fingerOverlap);
                float armOverlap = Mathf.Max(upperOverlap, Mathf.Max(elbowOverlap, lowerArmOverlap));
                if (Mathf.Max(armOverlap, handOverlap) < .001f) break;
                // Reach around the front edge of the jacket. The free swing stays alongside the thigh.
                float frontBias = reach * Mathf.InverseLerp(.03f, .21f, Vector3.Dot(tip - chest.position, forward));
                float armPush = Mathf.Min(.11f, Mathf.Max(upperOverlap * .34f, Mathf.Max(elbowOverlap * .51f, lowerArmOverlap)));
                float palmPush = Mathf.Min(.12f, handOverlap * Mathf.Lerp(1.04f, 1.12f, room));
                float lateralPalm = palmPush * (1f - frontBias);
                float lateralPush = Mathf.Lerp(Mathf.Max(armPush, lateralPalm), armPush + lateralPalm, room);
                wrist += outward * lateralPush + forward * (palmPush * frontBias);
                wrist += up * (Mathf.Min(.003f, Mathf.Max(elbowOverlap, upperOverlap) * .25f) * (1f - room));
                elbow += outward * Mathf.Min(.64f, armOverlap * Mathf.Lerp(5f, 9f, room));
            }
        }

        private float ArmOverlap(Vector3 point, float radius, int side, Vector3 outward, Vector3 forward, Vector3 up, float reach)
        {
            float clothing = armClothing?.Overlap(point, radius + .002f, side) ?? 0f;
            if (armClothing != null && reach < .001f) return clothing;
            Vector3 fromChest = point - chest.position;
            float height = Vector3.Dot(fromChest, up);
            float hipHeight = Vector3.Dot(hips.position - chest.position, up);
            float blend = Mathf.InverseLerp(hipHeight, 0f, height);
            Vector3 axis = Vector3.Lerp(hips.position, chest.position, blend);
            Vector3 fromAxis = point - axis;
            float depth = Mathf.Abs(Vector3.Dot(fromAxis, forward));
            float waist = Mathf.Lerp(Mathf.Lerp(.151f, .146f, blend), Mathf.Lerp(.192f, .182f, blend), reach);
            float front = Mathf.Lerp(.124f, .129f, blend);
            float trunk = 0f;
            if (height >= hipHeight - .065f - radius && height <= .23f + radius && depth < front + radius)
            {
                float edge = Mathf.InverseLerp(.040f, front, Mathf.Max(0f, depth - radius));
                float boundary = waist * Mathf.Sqrt(1f - edge * edge);
                trunk = boundary + radius - Vector3.Dot(fromAxis, outward);
            }
            float left = TrouserOverlap(point, radius, leftFoot.limb, outward, reach);
            float right = TrouserOverlap(point, radius, rightFoot.limb, outward, reach);
            float proxy = Mathf.Max(0f, Mathf.Max(trunk, Mathf.Max(left, right)));
            return armClothing == null ? proxy : Mathf.Max(clothing, proxy * reach);
        }

        private static float TrouserOverlap(Vector3 point, float radius, ProceduralLimb leg, Vector3 outward, float reach)
        {
            Vector3 segment = leg.Lower.position - leg.Upper.position;
            float t = Mathf.Clamp01(Vector3.Dot(point - leg.Upper.position, segment) / segment.sqrMagnitude);
            Vector3 displacement = point - (leg.Upper.position + segment * t);
            float separation = Mathf.Lerp(.092f, .082f, t) + reach * .02f + radius;
            if (displacement.sqrMagnitude >= separation * separation) return 0f;
            float along = Vector3.Dot(displacement, outward);
            return Mathf.Sqrt(separation * separation - displacement.sqrMagnitude + along * along) - along;
        }

        private Foot MakeFoot(Animator avatar, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones tip)
        {
            Transform ankle = avatar.GetBoneTransform(tip);
            Transform thigh = avatar.GetBoneTransform(upper);
            Vector3 offset = player.InverseTransformPoint(ankle.position);
            offset.x = Mathf.Sign(offset.x) * .079f;
            offset.z = player.InverseTransformPoint(hips.position).z;
            return new Foot
            {
                limb = new ProceduralLimb(thigh, avatar.GetBoneTransform(lower), ankle, player.rotation),
                offset = offset
            };
        }

        private Hand MakeHand(Animator avatar, bool left)
        {
            Transform Bone(HumanBodyBones l, HumanBodyBones r) => avatar.GetBoneTransform(left ? l : r);
            Transform wrist = Bone(HumanBodyBones.LeftHand, HumanBodyBones.RightHand);
            Transform middle = Bone(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal);
            Vector3 palm = middle.position - wrist.position;
            Vector3 fingerForward = palm.normalized;
            Quaternion handFrame = HandFrame(fingerForward, player.up);
            var hand = new Hand
            {
                limb = new ProceduralLimb(Bone(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm),
                    Bone(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm), wrist, handFrame, .0007f),
                fingers = new Transform[15], rests = new Quaternion[15], curlAxes = new Vector3[15],
                palmLength = palm.magnitude
            };
            int first = (int)(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
            for (int i = 0; i < hand.fingers.Length; i++)
            {
                Transform finger = avatar.GetBoneTransform((HumanBodyBones)(first + i));
                hand.fingers[i] = finger;
                if (finger == null) continue;
                hand.rests[i] = finger.localRotation;
                Transform neighbor = avatar.GetBoneTransform((HumanBodyBones)(first + (i % 3 == 2 ? i - 1 : i + 1)));
                Vector3 phalanx = neighbor == null ? fingerForward : (neighbor.position - finger.position) * (i % 3 == 2 ? -1f : 1f);
                Vector3 curlAxis = Vector3.Cross(phalanx.normalized, handFrame * Vector3.down).normalized;
                hand.curlAxes[i] = finger.InverseTransformDirection(curlAxis);
                if (i % 3 == 0)
                    hand.splayAxes[i / 3] = finger.InverseTransformDirection(handFrame * Vector3.up);
                if (i % 3 == 2)
                    hand.distalTips[i / 3] = finger.InverseTransformVector(phalanx * .91f);
                if (i == 0)
                {
                    float side = Mathf.Sign(Vector3.Dot(phalanx, handFrame * Vector3.right));
                    hand.thumbOppositionAxis = finger.InverseTransformDirection(handFrame * Vector3.down * side);
                }
            }
            return hand;
        }

        private static Transform GripSocket(Hand hand, string name)
        {
            Transform wrist = hand.limb.Tip;
            Transform socket = wrist.Find(name);
            if (socket != null) return socket;
            socket = new GameObject(name).transform;
            socket.SetParent(wrist, false);
            hand.limb.AlignSocket(socket);
            return socket;
        }

        private static Quaternion HandFrame(Vector3 direction, Vector3 up)
        {
            if (direction.sqrMagnitude < .01f) direction = Vector3.forward;
            Vector3 normal = Vector3.ProjectOnPlane(up, direction);
            if (normal.sqrMagnitude < .01f) normal = Vector3.ProjectOnPlane(Vector3.forward, direction);
            return Quaternion.LookRotation(direction, normal);
        }

        private float DownwardView() => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.26f, .82f, -camera.forward.y));

        private void HideHead(Transform neck)
        {
            var dither = Resources.Load<Shader>("FirstPersonBodyDither");
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.name.Contains("ManoBase") || skin.name.Contains("Guante") ||
                    skin.name.EndsWith("_Cuerpo", StringComparison.Ordinal))
                    skin.updateWhenOffscreen = true;

                if (skin.name.Contains("Cabello") || skin.name.StartsWith("Casco", StringComparison.Ordinal))
                {
                    headRenderers.Add((skin, skin.forceRenderingOff));
                    skin.forceRenderingOff = true;
                    continue;
                }
                if (!skin.name.EndsWith("_Cuerpo", StringComparison.Ordinal) || !skin.sharedMesh.isReadable) continue;
                Mesh mesh = UnityEngine.Object.Instantiate(skin.sharedMesh);
                // FBX bind-space axes can differ from the renderer's local axes.
                var restPose = new Mesh();
                skin.BakeMesh(restPose);
                var vertices = restPose.vertices;
                if (capsule != null && armClothing == null && skin.sharedMesh.boneWeights.Length == vertices.Length)
                    armClothing = new ArmClothingContact(skin, vertices, player, player.InverseTransformPoint(hips.position).y,
                        leftHand.limb.Upper, rightHand.limb.Upper);
                UnityEngine.Object.Destroy(restPose);
                Vector3 neckPosition = model.InverseTransformPoint(neck.position);
                // Leave the full collar and shoulder seams below the jaw on both rigs.
                float cutoff = neckPosition.y + (capsule != null ? .065f : .022f);
                var aboveNeck = new bool[vertices.Length];
                var skinInsideNeck = new bool[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 point = skin.transform.TransformPoint(vertices[i]);
                    Vector3 local = model.InverseTransformPoint(point);
                    aboveNeck[i] = local.y > cutoff;
                    skinInsideNeck[i] = Mathf.Abs(local.x - neckPosition.x) < .115f && local.y > neckPosition.y - .13f;
                }
                Material[] materials = skin.sharedMaterials;
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    bool skinSlot = submesh < materials.Length &&
                        materials[submesh] != null && materials[submesh].name.StartsWith("M_Piel", StringComparison.Ordinal);
                    int[] source = mesh.GetTriangles(submesh);
                    var visible = new List<int>(source.Length);
                    for (int i = 0; i < source.Length; i += 3)
                    {
                        int a = source[i], b = source[i + 1], c = source[i + 2];
                        if (aboveNeck[a] || aboveNeck[b] || aboveNeck[c]) continue;
                        if (skinSlot && (skinInsideNeck[a] || skinInsideNeck[b] || skinInsideNeck[c])) continue;
                        visible.Add(a);
                        visible.Add(b);
                        visible.Add(c);
                    }
                    mesh.SetTriangles(visible, submesh);
                }
                Material[] near = dither != null && dither.isSupported ? Array.ConvertAll(materials, source =>
                {
                    if (source == null) return null;
                    if (ditherMaterials.TryGetValue(source, out Material existing)) return existing;
                    var material = new Material(source) { shader = dither, name = source.name + " · primera persona" };
                    ditherMaterials.Add(source, material);
                    return material;
                }) : materials;
                bodyMeshes.Add((skin, skin.sharedMesh, mesh, materials, near));
                skin.sharedMesh = mesh;
                skin.sharedMaterials = near;
            }
            if (dither != null && dither.isSupported)
                AddBodyLinings(neck, dither);
        }

        private void AddBodyLinings(Transform neck, Shader shader)
        {
            // Close the first-person openings from inside the jacket.
            const int sides = 24;
            var vertices = new Vector3[sides + 1];
            var uv = new Vector2[sides + 1];
            var triangles = new int[sides * 3];
            uv[0] = Vector2.one * .5f;
            vertices[0] = Vector3.down * .12f;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
                vertices[i + 1] = new Vector3(x, 0f, z);
                uv[i + 1] = new Vector2(x, z) * .5f + uv[0];
                triangles[i * 3 + 1] = (i + 1) % sides + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            liningMesh = new Mesh { name = "Forro interior", vertices = vertices, uv = uv, triangles = triangles };
            liningMesh.RecalculateNormals();
            liningMaterial = new Material(shader) { name = "Sombra interior de la chaqueta" };
            liningMaterial.SetFloat(BodyLining, 1f);
            float shoulderSpan = Vector3.Distance(leftHand.limb.Upper.position, rightHand.limb.Upper.position);
            Vector3 neckSize = capsule == null ? new Vector3(.146f, .15f, .132f) :
                new Vector3(.24f, .33f, .22f) * shoulderSpan;
            Vector3 neckCenter = neck.position - player.up * (capsule == null ? .072f : .032f) + player.forward * .014f;
            AddLining("Forro interior del cuello", chest, neckCenter, player.rotation, neckSize);
            foreach (var hand in new[] { leftHand, rightHand })
            {
                ProceduralLimb arm = hand.limb;
                Vector3 axis = (arm.Tip.position - arm.Lower.position).normalized;
                MeshRenderer cuff = AddLining("Forro opaco de la manga", arm.Lower, arm.Lower.position + axis * .022f,
                    Quaternion.LookRotation(Vector3.Cross(axis, player.up), axis), Vector3.one * .025f);
                var properties = new MaterialPropertyBlock();
                properties.SetFloat(BodyLining, 2f);
                cuff.SetPropertyBlock(properties);
            }
        }

        private MeshRenderer AddLining(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            Transform lining = new GameObject(name).transform;
            lining.SetParent(parent, false);
            lining.SetPositionAndRotation(position, rotation);
            lining.localScale = scale;
            lining.gameObject.AddComponent<MeshFilter>().sharedMesh = liningMesh;
            var renderer = lining.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = liningMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            bodyLinings.Add(renderer);
            return renderer;
        }

        private GameObject CopyVisual(GameObject source, Transform socket, bool flashlight)
        {
            if (source == null) return null;
            var clone = new GameObject(flashlight ? "Linterna en mano" : "Objeto en mano");
            clone.transform.SetParent(socket, false);
            foreach (var filter in source.GetComponentsInChildren<MeshFilter>(true))
            {
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || !renderer.enabled || filter.sharedMesh == null) continue;
                var part = new GameObject(filter.name);
                part.transform.SetParent(clone.transform, false);
                part.transform.localPosition = source.transform.InverseTransformPoint(filter.transform.position);
                part.transform.localRotation = Quaternion.Inverse(source.transform.rotation) * filter.transform.rotation;
                Vector3 scale = filter.transform.lossyScale;
                Vector3 rootScale = source.transform.lossyScale;
                part.transform.localScale = new Vector3(scale.x / rootScale.x, scale.y / rootScale.y, scale.z / rootScale.z);
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var visual = part.AddComponent<MeshRenderer>();
                visual.sharedMaterials = renderer.sharedMaterials;
                visual.shadowCastingMode = ShadowCastingMode.Off;
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                visual.SetPropertyBlock(properties);
            }
            var parts = clone.GetComponentsInChildren<MeshRenderer>();
            if (parts.Length == 0)
            {
                UnityEngine.Object.Destroy(clone);
                return null;
            }
            // Measure in source axes before rotating the prop into the grip.
            var bounds = new Bounds();
            bool first = true;
            foreach (MeshRenderer part in parts)
            {
                Bounds local = part.GetComponent<MeshFilter>().sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 point = local.center + Vector3.Scale(local.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    point = clone.transform.InverseTransformPoint(part.transform.TransformPoint(point));
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            float max = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            float scaleFactor = (flashlight ? .27f : .115f) / Mathf.Max(max, .01f);
            var authored = flashlight ? null : source.GetComponent<WorkshopHeldDimensions>();
            if (authored != null) scaleFactor = 1f;
            clone.transform.localScale = Vector3.one * scaleFactor;
            clone.transform.localRotation = authored != null ? authored.Rotation :
                Quaternion.Euler(0f, flashlight ? 90f : -15f, 0f);
            Vector3 contact = authored != null && source.transform.Find("Punto de agarre") is Transform heldContact
                ? heldContact.localPosition : bounds.center;
            clone.transform.localPosition = new Vector3(0f, -.039f, .084f) -
                clone.transform.localRotation * (contact * scaleFactor);
            if (flashlight)
            {
                Transform grip = source.transform.Find("Puente de agarre");
                Vector3 gripCenter = grip != null ? grip.localPosition : new Vector3(.22f, -.29f, 0f);
                float palmSize = leftHand.palmLength;
                clone.transform.localPosition = new Vector3(0f, -palmSize * .63f, palmSize * 1.24f) -
                    clone.transform.localRotation * (gripCenter * scaleFactor);
                lampBoundsCenter = clone.transform.localPosition + clone.transform.localRotation * (bounds.center * scaleFactor);
                lampBoundsExtents = new Vector3(bounds.extents.z, bounds.extents.y, bounds.extents.x) * scaleFactor + Vector3.one * .006f;
            }
            return clone;
        }

        private static float Blend(float current, float target, float speed, float dt) =>
            Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));
    }
}
