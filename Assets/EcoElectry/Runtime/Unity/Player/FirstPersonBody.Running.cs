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

        private void ResetRunningStride()
        {
            runSupport = null;
            runFlight = false;
            runCycle = runningCompression = runningRise = 0f;
        }

        private bool TryRunStride(Vector3 velocity, Vector3 intent, Vector3 direction, bool grounded, float dt)
        {
            float speed = Vector3.Dot(velocity, direction);
            float forward = Vector3.Dot(direction, player.forward);
            float enter = forward < .86f ? .44f : .72f;
            bool turningSafely = runSupport == null ? turnRecovery <= 0f && turnRate < 105f :
                turnRate < 158f && Vector3.Dot(runDirection, direction) > .79f;
            bool running = grounded && jumpAnticipation < .01f && intent.sqrMagnitude > .04f &&
                wantsRun && run > (runSupport != null ? enter - .12f : enter) && forward > .57f &&
                turningSafely;
            if (!running || !TryRunSurface(direction, out float floor))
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

            // Follow changing input without spinning the loaded shoe with the body.
            runDirection = Vector3.RotateTowards(runDirection, direction, dt * 3.2f, 0f);
            movingLastFrame = true;
            sideStep = false;
            runCycle += dt / runStepTime;

            if (!TryRunningContact(swing, runSupport, velocity, floor, out Vector3 contact, out Quaternion rotation))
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
                runSupport.position = contact;
                runSupport.rotation = rotation;
                runSupport.heelLift = Mathf.Lerp(-9f, 2f, fastRun);
                runSupport.swinging = false;
                lastLanded = runSupport;
                RecordFootfall(runSupport, Mathf.Lerp(.73f, 1f, fastRun));
                swing = released;
                BeginRunningStride(speed, runDirection, (runCycle - 1f) * runStepTime);
                rotation = GroundRotation(player.up, released == leftFoot ? -1 : 1);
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
            PoseRunningSwing(swing, floor, contact, rotation);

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
            float stride = Mathf.Lerp(.905f, 1.36f, fastRun);
            runStepTime = Mathf.Clamp(stride / Mathf.Max(speed, 1f), .185f, .285f);
            runContactShare = Mathf.Lerp(.74f, .59f, fastRun);
            runCycle = Mathf.Clamp01(elapsed / runStepTime);
            runDirection = direction;
            runFlight = false;
            swing.swinging = true;
            swing.heelLift = 0f;
            swing.crossingRoute = Vector3.zero;
            swing.progress = runCycle;
        }

        private bool TryRunningContact(Foot lead, Foot support, Vector3 velocity, float floor,
            out Vector3 point, out Quaternion rotation)
        {
            int side = lead == leftFoot ? -1 : 1;
            float advance = Vector3.Dot(velocity, runDirection) * runStepTime;
            float remaining = 1f - Mathf.Clamp01(runCycle);
            float reach = Mathf.Clamp(advance * runContactShare * .51f, .225f, .39f);
            Vector3 place = StancePoint(lead.offset);
            Vector3 outward = Vector3.Cross(player.up, runDirection) * side;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                float distance = advance * remaining + reach - .12f * attempt;
                Vector3 target = place + runDirection * distance;
                // Keep the foot in its lane relative to the actual direction, including a forward diagonal.
                float fromCenter = Vector3.Dot(target - player.position, outward);
                target += outward * (Mathf.Clamp(fromCenter, .068f, .135f) - fromCenter);
                if (TryContact(lead, support, side, outward, target, false, out point, out rotation) &&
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
            Vector3 trailing = home - runDirection * Mathf.Lerp(.34f, .435f, fastRun) +
                player.up * Mathf.Lerp(.119f, .178f, fastRun);
            float t = Mathf.SmoothStep(0f, 1f, phase);
            foot.position = Vector3.Lerp(runPushOff, trailing, t);
            foot.position.y = Mathf.Lerp(runPushOff.y, trailing.y, phase * (2f - phase));
            foot.rotation = Quaternion.Slerp(runPushRotation,
                GroundRotation(player.up, foot == leftFoot ? -1 : 1) * Quaternion.Euler(44f, 0f, 0f), t);
            foot.heelLift = 0f;
            foot.swinging = true;
        }

        private void PoseRunningSwing(Foot foot, float floor, Vector3 contact, Quaternion rotation)
        {
            float phase = Mathf.Clamp01(runCycle);
            Vector3 home = StancePoint(foot.offset);
            home.y = floor + foot.offset.y;
            // Heel recovery, knee drive, then extension to the receiving step.
            Vector3 heel = home - runDirection * Mathf.Lerp(.235f, .29f, fastRun) +
                player.up * Mathf.Lerp(.216f, .321f, fastRun);
            Vector3 knee = home + runDirection * Mathf.Lerp(.116f, .172f, fastRun) +
                player.up * Mathf.Lerp(.194f, .29f, fastRun);
            Quaternion heelRotation = rotation * Quaternion.Euler(Mathf.Lerp(39f, 49f, fastRun), 0f, 0f);
            Quaternion kneeRotation = rotation * Quaternion.Euler(12f, 0f, 0f);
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
                    planted.rotation = GroundRotation(normal, planted == leftFoot ? -1 : 1);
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
