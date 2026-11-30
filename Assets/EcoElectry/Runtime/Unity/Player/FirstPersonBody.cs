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

    internal sealed class FirstPersonBody
    {
        private static readonly Quaternion ModelForward = Quaternion.Euler(0f, 180f, 0f);
        private static readonly Vector3 ModelOffset = new(0f, 0f, -.165f);
        private sealed class Foot
        {
            internal ProceduralLimb limb;
            internal Vector3 offset, hipOffset;
            internal Vector3 start, landing, position;
            internal Quaternion rotation, takeoffRotation, landingRotation;
            internal float swingFraction;
            internal bool swinging;
        }

        private sealed class Hand
        {
            internal ProceduralLimb limb;
            internal Transform[] fingers;
            internal Quaternion[] rests;
            internal Vector3[] curlAxes;
        }

        private readonly Transform player, camera, model, hips, chest;
        private readonly CharacterController capsule;
        private readonly Transform flashlightSocket, carrySocket;
        private readonly Vector3 hipsRest;
        private readonly Quaternion chestRest, hipsRotationRest;
        private readonly Foot leftFoot, rightFoot;
        private readonly Hand leftHand, rightHand;
        private readonly RaycastHit[] groundHits = new RaycastHit[12];
        private readonly List<(SkinnedMeshRenderer Skin, Mesh Full, Mesh Cropped)> bodyMeshes = new();
        private readonly List<(SkinnedMeshRenderer Skin, bool WasHidden)> headRenderers = new();
        private Quaternion stanceRotation = Quaternion.identity;
        private GameObject lamp, carried;
        private Transform propContact;
        private Transform reachAnchor;
        private Vector3 reachLocal, reachPoint, handTarget, handDirection, previousPosition, travelDirection;
        private Vector3 poseDirection;
        private Action onContact;
        private Foot lastLanded;
        private float locomotionPhase, launch, weightShift, pelvisDrop, feetYaw;
        private float gait, run, reachWeight, grip, bend, stepCycle, contactTime, gestureUntil, carriedUntil;
        private int focusFrame = -1, propFrame = -1;
        private bool groundedPose, hasHandTarget, walking, thirdPerson;

        private FirstPersonBody(Transform player, CharacterController capsule, Transform eyes, Animator avatar)
        {
            this.player = player;
            camera = eyes;
            this.capsule = capsule;
            model = avatar.transform;
            hips = avatar.GetBoneTransform(HumanBodyBones.Hips);
            chest = avatar.GetBoneTransform(HumanBodyBones.Chest);
            hipsRest = hips.localPosition;
            hipsRotationRest = hips.localRotation;
            chestRest = chest.localRotation;
            leftFoot = MakeFoot(avatar, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            rightFoot = MakeFoot(avatar, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            leftHand = MakeHand(avatar, true);
            rightHand = MakeHand(avatar, false);
            flashlightSocket = new GameObject("Agarre de linterna").transform;
            flashlightSocket.SetParent(leftHand.limb.Tip, false);
            leftHand.limb.AlignSocket(flashlightSocket);
            carrySocket = new GameObject("Agarre de objeto").transform;
            carrySocket.SetParent(rightHand.limb.Tip, false);
            rightHand.limb.AlignSocket(carrySocket);
            HideHead(avatar.GetBoneTransform(HumanBodyBones.Neck));
            avatar.enabled = false;
        }

        internal static FirstPersonBody Create(Transform player, CharacterController capsule, Transform eyes, GameObject prefab)
        {
            if (prefab == null) return null;
            GameObject instance = UnityEngine.Object.Instantiate(prefab, player);
            instance.name = "Cuerpo del jugador";
            // The source avatars face -Z and the player controller faces +Z.
            instance.transform.SetLocalPositionAndRotation(ModelOffset, ModelForward);
            Animator avatar = instance.GetComponent<Animator>();
            if (avatar != null && avatar.isHuman) return new FirstPersonBody(player, capsule, eyes, avatar);
            UnityEngine.Object.Destroy(instance);
            return null;
        }

        internal void Reset()
        {
            groundedPose = false;
            walking = false;
            leftFoot.swinging = rightFoot.swinging = false;
            lastLanded = null;
            locomotionPhase = launch = weightShift = pelvisDrop = feetYaw = 0f;
            stanceRotation = Quaternion.identity;
            travelDirection = Vector3.zero;
            poseDirection = Vector3.zero;
            hasHandTarget = false;
            focusFrame = propFrame = -1;
            reachWeight = grip = bend = gait = run = stepCycle = gestureUntil = 0f;
            onContact = null;
            if (carried != null) UnityEngine.Object.Destroy(carried);
            carried = null;
        }

        internal void Release()
        {
            Reset();
            model.gameObject.SetActive(false);
        }

        internal void Dispose()
        {
            foreach (var entry in bodyMeshes) UnityEngine.Object.Destroy(entry.Cropped);
        }

        internal void SetThirdPerson(bool active)
        {
            if (thirdPerson == active) return;
            thirdPerson = active;
            foreach (var entry in bodyMeshes)
                entry.Skin.sharedMesh = active ? entry.Full : entry.Cropped;
            foreach (var entry in headRenderers)
                entry.Skin.forceRenderingOff = !active || entry.WasHidden;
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

        internal void FollowProp(Transform prop)
        {
            propContact = prop;
            propFrame = Time.frameCount;
        }

        internal void HoldItem(GameObject source, bool flashlight)
        {
            Transform socket = flashlight ? flashlightSocket : carrySocket;
            GameObject old = flashlight ? lamp : carried;
            if (old != null) UnityEngine.Object.Destroy(old);
            GameObject visual = CopyVisual(source, socket, flashlight);
            if (flashlight) lamp = visual;
            else
            {
                carried = visual;
                carriedUntil = Time.time + .65f;
            }
        }

        internal void Tick(Vector3 velocity, Vector3 intent, float walkingSpeed, bool allowFocus, bool grounded, float dt)
        {
            if (!model.gameObject.activeSelf) model.gameObject.SetActive(true);
            if (dt <= 0f) return;
            Vector3 position = player.position;
            if ((position - previousPosition).sqrMagnitude > 1f) Reset();
            previousPosition = position;

            if (carried != null && Time.time >= carriedUntil)
            {
                UnityEngine.Object.Destroy(carried);
                carried = null;
            }

            bool committed = Time.time < gestureUntil;
            bool prop = propFrame == Time.frameCount && propContact != null;
            bool aiming = allowFocus && (focusFrame == Time.frameCount || committed);
            Vector3 target = reachAnchor != null ? reachAnchor.TransformPoint(reachLocal) : reachPoint;
            if (prop) target = propContact.TransformPoint(new Vector3(.105f, -.015f, 0f));
            float low = Mathf.Clamp01((position.y + .94f - target.y) / .9f);
            bend = Blend(bend, aiming && !prop ? low : 0f, 9f, dt);

            float speed = velocity.magnitude;
            poseDirection = Vector3.Lerp(poseDirection, intent.sqrMagnitude > .0289f ? intent.normalized : Vector3.zero,
                1f - Mathf.Exp(-12f * dt));
            gait = Blend(gait, Mathf.Clamp01(speed / walkingSpeed), 11f, dt);
            run = Blend(run, Mathf.InverseLerp(walkingSpeed, walkingSpeed * 1.55f, intent.magnitude), 10f, dt);
            Vector3 movement = player.InverseTransformDirection(poseDirection);
            float directionSign = movement.z < -.33f ? -1f : 1f;
            float yawTarget = Mathf.Clamp(movement.x * directionSign * 64f, -64f, 64f);
            feetYaw = Blend(feetYaw, yawTarget, 10f, dt);
            stanceRotation = Quaternion.Euler(0f, feetYaw, 0f);
            UpdateFootTargets(velocity, intent, grounded, dt);
            float wave = Mathf.Sin(stepCycle);
            float forward = Vector3.Dot(player.forward, poseDirection);
            float side = Vector3.Dot(player.right, poseDirection);
            float support = Mathf.Cos(stepCycle);
            float lookDown = thirdPerson ? 0f : DownwardView();
            weightShift = Blend(weightShift, LateralSupport() * Mathf.Abs(side) * gait, 21f, dt);
            float reachDrop = Mathf.Max(DropForFoot(leftFoot), DropForFoot(rightFoot));
            float desiredDrop = Mathf.Clamp(reachDrop + Mathf.Abs(wave) * gait * .012f, .035f, .175f);
            if (pelvisDrop <= 0f) pelvisDrop = desiredDrop;
            pelvisDrop = Blend(pelvisDrop, desiredDrop, desiredDrop > pelvisDrop ? 24f : 12f, dt);
            hips.localPosition = hipsRest + new Vector3(support * gait * .019f,
                -pelvisDrop - bend * .14f,
                bend * -.045f) + hips.parent.InverseTransformVector(StanceRight * weightShift);
            float hipYaw = feetYaw * .81f;
            hips.localRotation = Quaternion.AngleAxis(hipYaw, hips.parent.InverseTransformDirection(player.up)) *
                hipsRotationRest * Quaternion.Euler(0f, 0f, support * gait * 1.8f);
            chest.localRotation = Quaternion.AngleAxis(-hipYaw, chest.parent.InverseTransformDirection(player.up)) *
                chestRest * Quaternion.Euler(lookDown * 12f * (1f - bend) -
                forward * (gait * 3f + run * 6f) - 32f * bend,
                wave * gait * 3f, wave * gait * 1.5f - side * gait * 3.5f);
            leftFoot.limb.Solve(leftFoot.position, leftFoot.rotation * Vector3.forward - StanceRight * .08f, leftFoot.rotation);
            rightFoot.limb.Solve(rightFoot.position, rightFoot.rotation * Vector3.forward + StanceRight * .08f, rightFoot.rotation);
            PoseHand(leftHand, -1, lamp != null, false, Vector3.zero, dt);
            PoseHand(rightHand, 1, carried != null, aiming || prop, target, dt, prop, committed);

            if (onContact != null && Time.time >= contactTime)
            {
                Action callback = onContact;
                onContact = null;
                if (allowFocus) callback();
            }
        }

        private void UpdateFootTargets(Vector3 velocity, Vector3 intent, bool grounded, float dt)
        {
            if (!grounded || !groundedPose)
            {
                groundedPose = grounded;
                leftFoot.swinging = rightFoot.swinging = false;
                Plant(leftFoot, -1);
                Plant(rightFoot, 1);
                if (!grounded)
                {
                    walking = false;
                    return;
                }
            }

            bool input = intent.sqrMagnitude > .0289f;
            float speed = velocity.magnitude;
            if (input && !walking) launch = .115f;
            if (!input) launch = 0f;
            bool moving = input && (speed > .12f || launch > 0f);
            bool turning = !input && Mathf.Max(
                Mathf.Abs(Vector3.SignedAngle(leftFoot.rotation * Vector3.forward, player.forward, Vector3.up)),
                Mathf.Abs(Vector3.SignedAngle(rightFoot.rotation * Vector3.forward, player.forward, Vector3.up))) > 22f;
            float leftError = RestError(leftFoot), rightError = RestError(rightFoot);
            bool settling = !moving && speed < .15f && (leftError > .085f || rightError > .085f);
            bool active = moving || turning || settling;
            bool swinging = leftFoot.swinging || rightFoot.swinging;
            bool starting = active && !walking && !swinging;
            if (input) travelDirection = intent.normalized;
            if (starting)
            {
                float side = Vector3.Dot(travelDirection, player.right);
                bool rightFirst = moving
                    ? (Mathf.Abs(side) > .56f ? side > 0f : lastLanded == leftFoot)
                    : rightError > leftError;
                locomotionPhase = rightFirst ? .5f : 0f;
            }
            if (!active && !swinging)
            {
                walking = false;
                return;
            }

            // The stance lasts longer than the swing, so a foot stays on the ground through a direction change.
            float swingFraction = Mathf.Lerp(.425f, .475f, run);
            float lateralMotion = input ? Mathf.Abs(Vector3.Dot(travelDirection, player.right)) : 0f;
            float backwardMotion = input ? Mathf.Max(0f, -Vector3.Dot(travelDirection, player.forward)) : 0f;
            float stride = Mathf.Lerp(.49f, .63f, run) * (1f - .31f * lateralMotion - .13f * backwardMotion);
            float cycles = speed / (2f * stride);
            if (launch > 0f) cycles = Mathf.Max(cycles, 1.12f);
            if (turning || settling || !active) cycles = Mathf.Max(cycles, 1.2f);
            launch = Mathf.Max(0f, launch - dt);
            locomotionPhase = Mathf.Repeat(locomotionPhase + Mathf.Min(cycles * dt, .16f), 1f);
            stepCycle = locomotionPhase * Mathf.PI * 2f;

            // Input picks the direction of a new step. Measured speed governs cadence and how far it travels.
            float newSpeed = input ? Mathf.Min(intent.magnitude, Mathf.Max(speed, intent.magnitude * .56f)) : 0f;
            Vector3 travel = moving ? travelDirection * newSpeed : Vector3.zero;
            UpdateFoot(leftFoot, rightFoot, -1, locomotionPhase, swingFraction,
                moving || turning || settling && leftError > .085f, travel, dt);
            UpdateFoot(rightFoot, leftFoot, 1, Mathf.Repeat(locomotionPhase + .5f, 1f), swingFraction,
                moving || turning || settling && rightError > .085f, travel, dt);
            walking = input || turning || settling;
        }

        private void UpdateFoot(Foot foot, Foot support, int side, float phase, float swingFraction,
            bool active, Vector3 travel, float dt)
        {
            if (foot.swinging) swingFraction = foot.swingFraction;
            if (phase >= swingFraction)
            {
                if (foot.swinging) Land(foot);
                return;
            }

            if (!foot.swinging)
            {
                if (!active || phase > .13f || support.swinging) return;
                foot.swinging = true;
                foot.swingFraction = swingFraction;
                foot.start = foot.position;
                foot.takeoffRotation = foot.rotation;
                FindLanding(foot, support, side, travel, out foot.landing, out foot.landingRotation);
            }

            float progress = phase / swingFraction;
            if (progress < .72f)
            {
                FindLanding(foot, support, side, travel, out Vector3 point, out Quaternion angle);
                foot.landing = Vector3.MoveTowards(foot.landing, point, dt * 3.2f);
                foot.landingRotation = Quaternion.RotateTowards(foot.landingRotation, angle, dt * 260f);
            }

            float t = Mathf.SmoothStep(0f, 1f, progress);
            float lift = Mathf.Sin(Mathf.PI * progress);
            float clearance = Mathf.Lerp(.055f, .092f, run) + Mathf.Min(.065f, Mathf.Abs(foot.landing.y - foot.start.y) * .42f);
            foot.position = Vector3.Lerp(foot.start, foot.landing, t) + Vector3.up * (lift * clearance);
            float direction = Vector3.Dot(poseDirection, player.forward);
            float roll = Mathf.Sin(progress * Mathf.PI * 2f) * Mathf.Lerp(8f, 12f, run) * direction;
            foot.rotation = Quaternion.Slerp(foot.takeoffRotation, foot.landingRotation, t) *
                Quaternion.AngleAxis(roll, Vector3.right);
        }

        private void FindLanding(Foot foot, Foot support, int side, Vector3 travel, out Vector3 point, out Quaternion rotation)
        {
            Vector3 lead = Vector3.ClampMagnitude(travel * Mathf.Lerp(.145f, .132f, run), .34f);
            float strafe = Mathf.Abs(Vector3.Dot(travelDirection, player.right));
            lead -= Vector3.Project(lead, StanceRight) * (strafe * .28f);
            Vector3 nominal = StancePoint(foot.offset) + lead;
            float gap = Vector3.Dot(nominal - support.position, StanceRight) * side;
            float lateral = Vector3.Dot(travel, StanceRight);
            float maxGap = strafe > .72f && travel.sqrMagnitude > .1f ? Mathf.Lerp(.50f, .56f, run) : float.PositiveInfinity;
            lead += StanceRight * (side * (Mathf.Clamp(gap, .15f, maxGap) - gap));
            point = GroundGoal(foot, lead, out Vector3 normal);
            float toeYaw = Mathf.Clamp(lateral * 3.5f, -8f, 8f);
            rotation = GroundRotation(normal, side) * Quaternion.AngleAxis(toeYaw, Vector3.up);
        }

        private float RestError(Foot foot)
        {
            Vector3 error = foot.position - StancePoint(foot.offset);
            return Mathf.Abs(Vector3.Dot(error, StanceRight)) +
                Mathf.Abs(Vector3.Dot(error, StanceForward)) * .4f;
        }

        private float LateralSupport()
        {
            float left = leftFoot.swinging ? 0f : Vector3.Dot(leftFoot.position - StancePoint(leftFoot.offset), StanceRight);
            float right = rightFoot.swinging ? 0f : Vector3.Dot(rightFoot.position - StancePoint(rightFoot.offset), StanceRight);
            float offset = Mathf.Abs(left) > Mathf.Abs(right) ? left : right;
            return Mathf.Sign(offset) * Mathf.Clamp((Mathf.Abs(offset) - .16f) * .8f, 0f, .13f);
        }

        private float DropForFoot(Foot foot)
        {
            Vector3 hip = StancePoint(foot.hipOffset) + StanceRight * weightShift;
            Vector3 reach = hip - foot.position;
            float horizontal = new Vector2(reach.x, reach.z).sqrMagnitude;
            float leg = foot.limb.Reach - .026f;
            return reach.y - Mathf.Sqrt(Mathf.Max(0f, leg * leg - horizontal));
        }

        private void Land(Foot foot)
        {
            foot.position = foot.landing;
            foot.rotation = foot.landingRotation;
            foot.swinging = false;
            lastLanded = foot;
        }

        private void Plant(Foot foot, int side)
        {
            foot.position = GroundGoal(foot, Vector3.zero, out Vector3 normal);
            foot.rotation = GroundRotation(normal, side);
        }

        private Quaternion GroundRotation(Vector3 normal, int side) =>
            Quaternion.LookRotation(Vector3.ProjectOnPlane(StanceForward, normal), normal) *
            Quaternion.AngleAxis(side * 5f, Vector3.up);

        private Vector3 StanceRight => player.TransformDirection(stanceRotation * Vector3.right);
        private Vector3 StanceForward => player.TransformDirection(stanceRotation * Vector3.forward);
        private Vector3 StancePoint(Vector3 offset) => player.TransformPoint(ModelOffset + stanceRotation * (offset - ModelOffset));

        private Vector3 GroundGoal(Foot foot, Vector3 lead, out Vector3 normal)
        {
            Vector3 ankle = StancePoint(foot.offset) + lead;
            float sole = capsule.bounds.min.y;
            Vector3 origin = new(ankle.x, sole + .46f, ankle.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, .83f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float height = sole;
            float closest = float.PositiveInfinity;
            normal = Vector3.up;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = groundHits[i];
                if (hit.collider.transform.IsChildOf(player) || hit.normal.y < .58f || hit.distance >= closest) continue;
                height = hit.point.y;
                normal = hit.normal;
                closest = hit.distance;
            }
            return new Vector3(ankle.x, height + foot.offset.y, ankle.z);
        }

        private void PoseHand(Hand hand, int side, bool holding, bool reaching, Vector3 target, float dt,
            bool followingProp = false, bool committed = false)
        {
            bool right = side > 0;
            float wave = Mathf.Sin(stepCycle) * side * gait;
            Vector3 rest = player.TransformPoint(new Vector3(side * .25f,
                .91f + Mathf.Max(0f, wave) * (.038f + run * .077f), -.13f + wave * (.10f + run * .055f)));
            float lookDown = DownwardView();
            Vector3 lowCarry = player.TransformPoint(new Vector3(side * .26f, 1.02f + wave * .025f, .13f + wave * .054f));
            Vector3 goal = holding ? lowCarry : rest;
            Vector3 relaxedDirection = player.forward * (.15f + wave * .17f) - player.up;
            Vector3 palmDirection = holding ? player.forward - player.up * .24f : relaxedDirection;
            Vector3 backOfHand = holding ? player.up : player.right * side;
            float curl = holding ? .82f : .31f;
            if (right)
            {
                reachWeight = Blend(reachWeight, reaching ? 1f : 0f, reaching ? 13f : 10f, dt);
                if (reaching)
                {
                    Vector3 direction = (target - hand.limb.Upper.position).normalized;
                    if (followingProp) direction = (propContact.position - target + camera.forward * .05f).normalized;
                    Vector3 wrist = target - direction * (committed || followingProp ? .075f : .115f);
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
                    }
                    float speed = 1f - Mathf.Exp(-21f * dt);
                    handTarget = Vector3.Lerp(handTarget, wrist, speed);
                    handDirection = Vector3.Slerp(handDirection, direction, speed);
                    hasHandTarget = true;
                }
                else if (reachWeight < .02f) hasHandTarget = false;
                float weight = holding && !followingProp ? 0f : reachWeight;
                if (hasHandTarget)
                {
                    goal = Vector3.Lerp(goal, handTarget, weight);
                    palmDirection = Vector3.Slerp(palmDirection, handDirection, weight);
                    backOfHand = Vector3.Slerp(backOfHand, camera.up, weight);
                }
                grip = Blend(grip, holding || followingProp || committed && Time.time >= contactTime - .035f ? .88f :
                    Mathf.Lerp(.31f, .14f, reachWeight), 18f, dt);
                curl = grip;
            }
            Vector3 relaxedElbow = player.right * side * .15f - player.up * .14f - player.forward * .82f;
            Vector3 raisedElbow = player.right * side * .38f - player.up * .83f - player.forward * .10f;
            float elbowBlend = holding ? .6f : right ? reachWeight : 0f;
            Vector3 elbow = Vector3.Slerp(relaxedElbow, raisedElbow, elbowBlend);
            hand.limb.Solve(goal, elbow, HandFrame(palmDirection, backOfHand));
            for (int i = 0; i < hand.fingers.Length; i++)
            {
                Transform finger = hand.fingers[i];
                if (finger != null)
                    finger.localRotation = hand.rests[i] * Quaternion.AngleAxis(curl * (i < 3 ? 24f : 68f), hand.curlAxes[i]);
            }
        }

        private Foot MakeFoot(Animator avatar, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones tip)
        {
            Transform ankle = avatar.GetBoneTransform(tip);
            Transform thigh = avatar.GetBoneTransform(upper);
            Vector3 offset = player.InverseTransformPoint(ankle.position);
            offset.z += .090f;
            return new Foot
            {
                limb = new ProceduralLimb(thigh, avatar.GetBoneTransform(lower), ankle, player.rotation),
                offset = offset,
                hipOffset = player.InverseTransformPoint(thigh.position)
            };
        }

        private Hand MakeHand(Animator avatar, bool left)
        {
            Transform Bone(HumanBodyBones l, HumanBodyBones r) => avatar.GetBoneTransform(left ? l : r);
            Transform wrist = Bone(HumanBodyBones.LeftHand, HumanBodyBones.RightHand);
            Transform middle = Bone(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal);
            Vector3 fingerForward = (middle.position - wrist.position).normalized;
            Quaternion handFrame = HandFrame(fingerForward, player.up);
            var hand = new Hand
            {
                limb = new ProceduralLimb(Bone(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm),
                    Bone(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm), wrist, handFrame),
                fingers = new Transform[15], rests = new Quaternion[15], curlAxes = new Vector3[15]
            };
            int first = (int)(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
            Vector3 curlAxis = Vector3.Cross(fingerForward, -player.up).normalized;
            for (int i = 0; i < hand.fingers.Length; i++)
            {
                Transform finger = avatar.GetBoneTransform((HumanBodyBones)(first + i));
                hand.fingers[i] = finger;
                if (finger == null) continue;
                hand.rests[i] = finger.localRotation;
                hand.curlAxes[i] = finger.InverseTransformDirection(curlAxis);
            }
            return hand;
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
                UnityEngine.Object.Destroy(restPose);
                float cutoff = neck.position.y + .022f;
                Vector3 neckPosition = model.InverseTransformPoint(neck.position);
                var aboveNeck = new bool[vertices.Length];
                var neckSkin = new bool[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 point = skin.transform.TransformPoint(vertices[i]);
                    Vector3 local = model.InverseTransformPoint(point);
                    aboveNeck[i] = point.y > cutoff;
                    neckSkin[i] = Mathf.Abs(local.x - neckPosition.x) < .115f && local.y > neckPosition.y - .13f;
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
                        if (aboveNeck[a] || aboveNeck[b] || aboveNeck[c] ||
                            skinSlot && (neckSkin[a] || neckSkin[b] || neckSkin[c])) continue;
                        visible.Add(a);
                        visible.Add(b);
                        visible.Add(c);
                    }
                    mesh.SetTriangles(visible, submesh);
                }
                bodyMeshes.Add((skin, skin.sharedMesh, mesh));
                skin.sharedMesh = mesh;
            }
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
            clone.transform.localScale = Vector3.one * scaleFactor;
            clone.transform.localRotation = Quaternion.Euler(0f, flashlight ? 90f : -15f, 0f);
            clone.transform.localPosition = new Vector3(0f, -.039f, .084f) -
                clone.transform.localRotation * (bounds.center * scaleFactor);
            return clone;
        }

        private static float Blend(float current, float target, float speed, float dt) =>
            Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));
    }
}
