using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal sealed partial class FirstPersonBody
    {
        private Foot runSupport;
        private bool runFlight;
        private float runCycle, runStepTime, runContactShare, runningCompression, runningRise;
        private Vector3 runSwingStart, runPushOff, runDirection;
        private Quaternion runSwingRotation, runPushRotation;
        private Vector3 runLanding;
        private Quaternion runLandingRotation;
        private bool hasRunLanding;
        private readonly Transform spine, upperChest, neck, head;
        private readonly Quaternion spineRest, upperChestRest, neckRest, headRest, neckFacing, headFacing;
        private Vector3 runTorsoAngles;
        private float runTorsoWeight, runHeadNod;
        internal Vector3 FatiguePose { private get; set; }
        internal Vector3 RunningViewAngles => new(
            (runHeadNod - .65f) * runTorsoWeight * .27f, runTorsoAngles.y * .065f, runTorsoAngles.z * .15f);
        internal float RunningLampSway => Mathf.Clamp(runTorsoAngles.z / 4.2f, -1f, 1f);

        private void PoseUpperBody(Vector3 lean, bool grounded, float dt)
        {
            float targetWeight = grounded && !airborne && wantsRun
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.27f, .92f, run)) * (1f - jumpAnticipation)
                : 0f;
            runTorsoWeight = Blend(runTorsoWeight, targetWeight, 14f, dt);

            Foot support = runSupport ?? (swing == leftFoot ? rightFoot : leftFoot);
            float phase = runSupport != null ? runCycle : swing != null ? swing.progress : 0f;
            float supportSide = support == leftFoot ? 1f : -1f;
            // The support side changes at touchdown. The sway passes through center as the load transfers.
            float arc = phase * Mathf.PI;
            float sway = supportSide * Mathf.Sin(arc) * (1.24f - .48f * phase);
            float counterTwist = runSupport != null ? supportSide * Mathf.Cos(arc) : armPhase;
            float compression = Mathf.Cos(2f * (arc - .26f * Mathf.PI));
            if (runSupport == null && swing == null) compression = 0f;
            Vector3 torsoTarget = new(
                Mathf.Lerp(5.4f, 10.4f, fastRun) + compression * Mathf.Lerp(1.45f, 2.35f, fastRun),
                counterTwist * Mathf.Lerp(12.8f, 17.4f, fastRun),
                sway * Mathf.Lerp(4.2f, 6.2f, fastRun));
            float follow = 1f - Mathf.Exp(-23f * dt);
            runTorsoAngles = Vector3.Lerp(runTorsoAngles, torsoTarget * runTorsoWeight, follow);
            runHeadNod = Mathf.Lerp(runHeadNod, .65f - compression * Mathf.Lerp(.90f, 1.65f, fastRun), follow);

            Quaternion axes = Quaternion.AngleAxis(bodyYaw, player.up);
            Quaternion inverseAxes = Quaternion.Inverse(axes);
            Vector3 torsoAngles = runTorsoAngles + FatiguePose * (1f - Mathf.Max(airWeight, landingBrace));
            float spineShare = spine != null ? .44f : 0f;
            float upperShare = upperChest != null ? .20f : 0f;
            if (spine != null)
                spine.rotation = axes * Quaternion.Euler(torsoAngles * spineShare) * inverseAxes *
                    spine.parent.rotation * spineRest;

            Vector3 leanAxis = Vector3.Cross(player.up, lean);
            Quaternion tilt = leanAxis.sqrMagnitude > .001f ? Quaternion.AngleAxis(lean.magnitude, leanAxis) : Quaternion.identity;
            float twist = torsoYaw * .34f + armPhase * gait * (5f + run * 8.5f) * (1f - runTorsoWeight);
            chest.rotation = tilt * Quaternion.AngleAxis(twist, player.up) *
                axes * Quaternion.Euler(torsoAngles * (1f - spineShare - upperShare)) * inverseAxes *
                chest.parent.rotation * chestRest;
            if (upperChest != null)
                upperChest.rotation = axes * Quaternion.Euler(torsoAngles * upperShare) * inverseAxes *
                    upperChest.parent.rotation * upperChestRest;

            // Let the neck absorb part of the torso motion and keep the head looking along the player's heading.
            float counterRoll = -runTorsoAngles.z * .38f;
            float headYaw = runTorsoAngles.y * .11f;
            if (neck != null)
            {
                Quaternion forwardNeck = player.rotation * Quaternion.Euler(runHeadNod, headYaw, counterRoll * .5f) * neckFacing;
                neck.rotation = Quaternion.Slerp(neck.parent.rotation * neckRest, forwardNeck, runTorsoWeight * .64f);
            }
            if (head != null)
            {
                Quaternion forwardHead = player.rotation * Quaternion.Euler(runHeadNod, headYaw, counterRoll) * headFacing;
                head.rotation = Quaternion.Slerp(head.parent.rotation * headRest, forwardHead, runTorsoWeight);
            }
        }

        private void ResetRunningStride()
        {
            runSupport = null;
            runFlight = false;
            hasRunLanding = false;
            runCycle = runningCompression = runningRise = 0f;
        }

        private bool TryRunStride(Vector3 velocity, Vector3 intent, Vector3 direction, bool grounded, float dt)
        {
            float speed = Vector3.Dot(velocity, direction);
            float forward = Vector3.Dot(intent.normalized, player.forward);
            float enter = forward < .86f ? .44f : .72f;
            bool movingForward = Vector3.Dot(velocity, intent.normalized) > speed * .25f;
            bool finishFlight = runFlight && grounded && jumpAnticipation < .01f;
            bool running = grounded && jumpAnticipation < .01f && intent.sqrMagnitude > .04f &&
                wantsRun && run > (runSupport != null ? enter - .12f : enter) && forward > .57f &&
                movingForward;
            if (finishFlight && !running) direction = runDirection;
            if ((!running && !finishFlight) || !TryRunSurface(direction, out float floor))
            {
                if (runSupport != null) EndRunningStride();
                return false;
            }

            if (runSupport == null)
            {
                runSupport = swing != null ? (swing == leftFoot ? rightFoot : leftFoot) :
                    lastLanded ?? (Vector3.Dot(leftFoot.position - rightFoot.position, direction) > 0f ? leftFoot : rightFoot);
                swing = runSupport == leftFoot ? rightFoot : leftFoot;
                GetFootPose(swing, out runSwingStart, out runSwingRotation);
                BeginRunningStride(speed, direction, 0f);
            }

            // Turning changes where the free foot lands. The support and flight clock
            // continue through the turn so the loaded shoe never chases the camera.
            runDirection = Vector3.RotateTowards(runDirection, direction, dt * 5.4f, 0f);
            movingLastFrame = true;
            sideStep = false;
            runCycle += dt / runStepTime;

            if (!UpdateRunningContact(velocity, floor, dt))
            {
                EndRunningStride();
                return false;
            }

            if (runCycle >= 1f)
            {
                Foot released = runSupport;
                if (!runFlight)
                {
                    GetFootPose(released, out runPushOff, out runPushRotation);
                    runFlight = true;
                }
                PoseReleasedFoot(released, floor, 1f);
                runSwingStart = released.position;
                runSwingRotation = released.rotation;

                runSupport = swing;
                runSupport.position = runLanding;
                runSupport.rotation = runLandingRotation;
                runSupport.heelLift = Mathf.Lerp(-9f, 2f, fastRun);
                runSupport.swinging = false;
                lastLanded = runSupport;
                RecordFootfall(runSupport, Mathf.Lerp(.73f, 1f, fastRun));
                swing = released;
                BeginRunningStride(speed, runDirection, (runCycle - 1f) * runStepTime);
                if (!UpdateRunningContact(velocity, floor, dt))
                {
                    EndRunningStride();
                    return false;
                }
            }

            float stance = Mathf.InverseLerp(0f, runContactShare, runCycle);
            if (!runFlight)
            {
                float heelStrike = 1f - Mathf.SmoothStep(0f, 1f, stance / .23f);
                float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.43f, 1f, stance));
                runSupport.heelLift = Mathf.Lerp(-9f, 2f, fastRun) * heelStrike + Mathf.Lerp(32f, 44f, fastRun) * push;
            }
            if (!runFlight && runCycle >= runContactShare)
            {
                GetFootPose(runSupport, out runPushOff, out runPushRotation);
                runFlight = true;
            }
            float flight = Mathf.InverseLerp(runContactShare, 1f, runCycle);
            if (runFlight) PoseReleasedFoot(runSupport, floor, flight);
            PoseRunningSwing(swing, floor, runLanding, runLandingRotation);

            // Pose-level flight keeps the capsule's collision and actual jump independent.
            float load = Mathf.Sin(Mathf.PI * stance) * (1f - Mathf.SmoothStep(0f, 1f, stance));
            runningCompression = runFlight ? 0f : load * Mathf.Lerp(.061f, .073f, fastRun);
            float lift = 4f * flight * (1f - flight) * Mathf.Lerp(.037f, .052f, fastRun);
            runningRise = Blend(runningRise, lift, 24f, dt);
            return true;
        }

        private bool TryRunSurface(Vector3 direction, out float floor)
        {
            floor = capsule.bounds.min.y;
            if (!ProbeGround(player.position, 0f, out Vector3 center, out Vector3 normal) ||
                Mathf.Abs(center.y - floor) > .10f || normal.y < .982f)
                return false;

            foreach (float distance in RunningGroundSamples)
            {
                if (!ProbeGround(player.position + direction * distance, 0f, out Vector3 sample, out _) ||
                    Mathf.Abs(Vector3.Dot(sample - center, normal)) > .081f)
                    return false;
            }
            floor = center.y;
            return true;
        }

        private static readonly float[] RunningGroundSamples = { -.23f, .42f };

        private void BeginRunningStride(float speed, Vector3 direction, float elapsed)
        {
            float stride = Mathf.Lerp(.69f, 1.06f, fastRun);
            runStepTime = Mathf.Clamp(stride / Mathf.Max(speed, 1f), .17f, .263f);
            runContactShare = Mathf.Lerp(.74f, .59f, fastRun);
            runCycle = Mathf.Clamp01(elapsed / runStepTime);
            runDirection = direction;
            runFlight = false;
            hasRunLanding = false;
            swing.swinging = true;
            swing.heelLift = 0f;
            swing.crossingRoute = Vector3.zero;
            swing.progress = runCycle;
        }

        private bool UpdateRunningContact(Vector3 velocity, float floor, float dt)
        {
            int side = swing == leftFoot ? -1 : 1;
            Vector3 outward = Vector3.Cross(player.up, runDirection) * side;
            Vector3 heading = RunningFootHeading();
            if (!TryRunningContact(swing, runSupport, velocity, floor, heading, out Vector3 point, out Quaternion rotation))
            {
                // At a tight bend the predicted point can be invalid for one frame.
                // Keep the last reachable plant instead of creating an extra recovery step.
                return hasRunLanding && Vector3.ProjectOnPlane(runLanding - player.position, player.up).sqrMagnitude < .69f * .69f &&
                    TryContact(swing, runSupport, side, outward, runLanding, false, out _, out _, heading);
            }
            if (hasRunLanding)
            {
                Vector3 smoothed = Vector3.MoveTowards(runLanding, point, dt * Mathf.Lerp(4.2f, 2.1f, Mathf.Clamp01(runCycle)));
                if (TryContact(swing, runSupport, side, outward, smoothed, false, out Vector3 valid, out _, heading))
                    point = valid;
                rotation = Quaternion.RotateTowards(runLandingRotation, rotation, dt * 230f);
            }
            runLanding = point;
            runLandingRotation = rotation;
            hasRunLanding = true;
            return true;
        }

        private Vector3 RunningFootHeading()
        {
            Vector3 bodyForward = Quaternion.Euler(0f, bodyYaw, 0f) * Vector3.forward;
            // Keep the knee and boot in the same turning lane even as the head leads.
            return Vector3.RotateTowards(bodyForward, runDirection, 27f * Mathf.Deg2Rad, 0f);
        }

        private bool TryRunningContact(Foot lead, Foot support, Vector3 velocity, float floor,
            Vector3 heading, out Vector3 point, out Quaternion rotation)
        {
            int side = lead == leftFoot ? -1 : 1;
            float advance = Mathf.Max(0f, Vector3.Dot(velocity, runDirection)) * runStepTime;
            float remaining = 1f - Mathf.Clamp01(runCycle);
            // Keep the extra reach on straight runs, where the foot can land in its own lane.
            float strideExtension = Mathf.Lerp(.018f, .057f, fastRun) *
                (1f - Mathf.InverseLerp(35f, 120f, turnRate));
            float reach = Mathf.Clamp(advance * runContactShare * .51f, .225f, .39f) + strideExtension;
            Vector3 place = StancePoint(lead.offset);
            Vector3 outward = Vector3.Cross(player.up, runDirection) * side;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                float distance = advance * remaining + reach - .12f * attempt;
                Vector3 target = place + runDirection * distance;
                // Keep the foot in its lane relative to the actual direction, including a forward diagonal.
                float fromCenter = Vector3.Dot(target - player.position, outward);
                target += outward * (Mathf.Clamp(fromCenter, .068f, .135f) - fromCenter);
                if (TryContact(lead, support, side, outward, target, false, out point, out rotation, heading) &&
                    Mathf.Abs(point.y - lead.offset.y - floor) < .24f) return true;
            }
            point = lead.position;
            rotation = lead.rotation;
            return false;
        }

        private void PoseReleasedFoot(Foot foot, float floor, float phase)
        {
            Vector3 home = StancePoint(foot.offset);
            home.y = floor + foot.offset.y;
            Vector3 trailing = home - runDirection * Mathf.Lerp(.355f, .482f, fastRun) +
                player.up * Mathf.Lerp(.119f, .178f, fastRun);
            float t = Mathf.SmoothStep(0f, 1f, phase);
            foot.position = Vector3.Lerp(runPushOff, trailing, t);
            foot.position.y = Mathf.Lerp(runPushOff.y, trailing.y, phase * (2f - phase));
            Quaternion follow = GroundRotation(player.up, foot == leftFoot ? -1 : 1, RunningFootHeading()) *
                Quaternion.Euler(44f, 0f, 0f);
            // The released ankle has only a short flight before becoming the next swing.
            // Carry the remaining turn across recovery instead of twisting during toe-off.
            foot.rotation = Quaternion.Slerp(runPushRotation, Quaternion.RotateTowards(runPushRotation, follow, 22f), t);
            foot.heelLift = 0f;
            foot.swinging = true;
        }

        private void PoseRunningSwing(Foot foot, float floor, Vector3 contact, Quaternion rotation)
        {
            float phase = Mathf.Clamp01(runCycle);
            Vector3 home = StancePoint(foot.offset);
            home.y = floor + foot.offset.y;
            // Heel recovery, knee drive, then extension to the receiving step.
            float turn = Mathf.InverseLerp(80f, 185f, turnRate);
            Vector3 heel = home - runDirection * Mathf.Lerp(.235f, .29f, fastRun) * Mathf.Lerp(1f, .77f, turn) +
                player.up * Mathf.Lerp(.216f, .321f, fastRun);
            Vector3 knee = home + runDirection * Mathf.Lerp(.116f, .172f, fastRun) * Mathf.Lerp(1f, .76f, turn) +
                player.up * Mathf.Lerp(.194f, .29f, fastRun);
            Quaternion heelRotation = Quaternion.RotateTowards(runSwingRotation,
                rotation * Quaternion.Euler(Mathf.Lerp(39f, 49f, fastRun), 0f, 0f), 31f);
            Quaternion kneeRotation = Quaternion.RotateTowards(heelRotation, rotation * Quaternion.Euler(12f, 0f, 0f), 31f);
            float receive = Mathf.Lerp(-9f, 2f, fastRun);
            Quaternion contactRotation = rotation * Quaternion.Euler(receive, 0f, 0f);
            // Match the pivot used by the planted pose at impact.
            Vector3 pivot = new(0f, -foot.offset.y, receive < 0f ? -.066f : .119f);
            Vector3 impact = contact + rotation * pivot - contactRotation * pivot;
            Vector3 heelVelocity = (knee - runSwingStart) * .37f;
            Vector3 kneeVelocity = (impact - heel) * .37f;
            if (phase < .30f)
            {
                float t = phase / .30f;
                foot.position = SwingArc(runSwingStart, heel, Vector3.zero, heelVelocity, t);
                foot.rotation = Quaternion.Slerp(runSwingRotation, heelRotation, t);
            }
            else if (phase < .64f)
            {
                float t = Mathf.InverseLerp(.30f, .64f, phase);
                foot.position = SwingArc(heel, knee, heelVelocity, kneeVelocity, t);
                foot.rotation = Quaternion.Slerp(heelRotation, kneeRotation, t);
            }
            else
            {
                float t = Mathf.InverseLerp(.64f, 1f, phase);
                foot.position = SwingArc(knee, impact, kneeVelocity, Vector3.zero, t);
                foot.position += player.up * (Mathf.Sin(Mathf.PI * Mathf.InverseLerp(runContactShare, 1f, phase)) *
                    Mathf.Lerp(.019f, .03f, fastRun));
                foot.rotation = Quaternion.Slerp(kneeRotation, contactRotation, t);
            }
            foot.progress = phase;
        }

        private static Vector3 SwingArc(Vector3 from, Vector3 to, Vector3 exit, Vector3 entry, float t)
        {
            float inv = 1f - t;
            return Vector3.LerpUnclamped(from, to, t * t * (3f - 2f * t)) +
                exit * (t * inv * inv) - entry * (t * t * inv);
        }

        private void EndRunningStride()
        {
            Foot planted = runFlight ? swing : runSupport;
            Foot free = planted == leftFoot ? rightFoot : leftFoot;
            if (runFlight)
            {
                // When a turn interrupts flight, finish under the receiving foot instead of snapping it to the stance.
                planted.heelLift = 0f;
                planted.swinging = false;
                if (ProbeGround(planted.position, planted.offset.y, out Vector3 floor, out Vector3 normal))
                {
                    planted.position.y = floor.y;
                    planted.rotation = Quaternion.RotateTowards(planted.rotation,
                        GroundRotation(normal, planted == leftFoot ? -1 : 1, RunningFootHeading()), 12f);
                    RecordFootfall(planted, Mathf.Lerp(.6f, .9f, fastRun), correction: true);
                }
            }
            lastLanded = planted;
            free.swinging = false;
            swing = null;
            doubleSupport = 0f;
            ResetRunningStride();
            BeginStep(free, Vector3.zero, Vector3.zero, true);
        }
    }
}
