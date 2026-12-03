using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal sealed partial class FirstPersonBody
    {
        private const float LampClearance = .008f;
        private const float MaxLampRetraction = .34f;
        private const float LampReleaseDelay = .10f;
        private readonly Collider[] lampOverlaps = new Collider[12];
        private readonly RaycastHit[] lampSweep = new RaycastHit[12];
        private Vector3 lampBoundsCenter, lampBoundsExtents, lastLampCenter;
        private bool hasLampClearance;
        private float lampRetraction, lampReleaseTime, lampRecoveryTime;

        private readonly struct LampPose
        {
            internal readonly Vector3 Goal, Elbow, Direction, Center;
            internal readonly Quaternion Frame;

            internal LampPose(Vector3 goal, Vector3 elbow, Vector3 direction, Vector3 wrist, Vector3 boundsCenter, Vector3 back)
            {
                Goal = goal;
                Elbow = elbow;
                Direction = direction;
                Frame = HandFrame(direction, back);
                Center = wrist + Frame * boundsCenter;
            }
        }

        private void AimHeldLamp(Hand hand, ref Vector3 goal, ref Vector3 elbow, Vector3 back,
            ref Vector3 direction, float lookDown, float dt)
        {
            Vector3 emitterOffset = flashlightSocket.InverseTransformPoint(LampEmitter.position);
            Vector3 withdraw = Vector3.Slerp(-camera.forward, -player.forward, thirdPersonCarry);
            Vector3 wristGoal = goal;
            Vector3 elbowHint = elbow;
            Vector3 aimFrom = HandFrame(lampAimDirection, back) * emitterOffset;
            LampPose Predict(float distance) => PredictLampPose(hand, wristGoal + withdraw * distance, elbowHint,
                back, aimFrom, lookDown, dt);

            LampPose pose = Predict(lampRetraction);
            bool found = !LampTouchesSolid(pose);
            if (!found)
            {
                lampReleaseTime = 0f;
                float blocked = lampRetraction;
                const float probeSpacing = .04f;
                while (blocked < MaxLampRetraction)
                {
                    float clear = Mathf.Min(blocked + probeSpacing, MaxLampRetraction);
                    LampPose candidate = Predict(clear);
                    if (LampTouchesSolid(candidate))
                    {
                        blocked = clear;
                        continue;
                    }
                    pose = candidate;
                    for (int i = 0; i < 4; i++)
                    {
                        float mid = (blocked + clear) * .5f;
                        candidate = Predict(mid);
                        if (LampTouchesSolid(candidate)) blocked = mid;
                        else
                        {
                            clear = mid;
                            pose = candidate;
                        }
                    }
                    lampRetraction = clear;
                    found = true;
                    break;
                }
            }
            else if (lampRetraction > 0f)
            {
                // Probe ahead of the intended release. A resting object should stay at contact
                // while camera sway or numerical noise only clears a few millimeters.
                LampPose forwardProbe = Predict(Mathf.Max(0f, lampRetraction - .022f));
                bool releaseClear = !LampTouchesSolid(forwardProbe);
                lampReleaseTime = releaseClear ? lampReleaseTime + dt : 0f;
                if (lampReleaseTime >= LampReleaseDelay)
                {
                    float release = Mathf.MoveTowards(lampRetraction, 0f, dt * .55f);
                    LampPose candidate = Predict(release);
                    if (!LampTouchesSolid(candidate))
                    {
                        lampRetraction = release;
                        pose = candidate;
                    }
                }
            }

            // Keep the beam off when there's no reachable pose outside solid scenery.
            lampRecoveryTime = found ? Mathf.Min(LampReleaseDelay, lampRecoveryTime + dt) : 0f;
            bool visible = found && (lamp.activeSelf || lampRecoveryTime >= LampReleaseDelay);
            if (lamp.activeSelf != visible) lamp.SetActive(visible);
            hasLampClearance = found;
            goal = pose.Goal;
            elbow = pose.Elbow;
            if (!found) return;
            lastLampCenter = pose.Center;
            direction = lampAimDirection = pose.Direction;
        }

        private LampPose PredictLampPose(Hand hand, Vector3 goal, Vector3 elbow, Vector3 back,
            Vector3 emitterOffset, float lookDown, float dt)
        {
            hand.limb.Predict(goal, elbow, out _, out Vector3 wrist);
            Vector3 aim = LampAimPoint - wrist - emitterOffset;
            if (Vector3.Dot(aim, camera.forward) < .06f) aim = camera.forward;
            Vector3 lowered = -player.up + player.forward * .45f;
            Vector3 outsideAim = Vector3.Slerp(lowered.normalized, aim.normalized, .70f);
            aim = Vector3.Slerp(aim.normalized, outsideAim, thirdPersonCarry);
            Vector3 direction = Vector3.Slerp(lampAimDirection, aim, 1f - Mathf.Exp(-17f * dt));
            Vector3 naturalElbow = wrist - direction * hand.limb.LowerLength - hand.limb.Upper.position;
            Vector3 outside = -player.right;
            naturalElbow += outside * Mathf.Max(0f, .055f - Vector3.Dot(naturalElbow, outside));
            elbow = Vector3.Slerp(elbow, naturalElbow.normalized, Mathf.Lerp(.36f, .92f, lookDown));
            hand.limb.Predict(goal, elbow, out Vector3 joint, out wrist);
            direction = Vector3.RotateTowards((wrist - joint).normalized, direction, 33f * Mathf.Deg2Rad, 0f);
            return new LampPose(goal, elbow, direction, wrist, lampBoundsCenter, back);
        }

        private bool LampTouchesSolid(LampPose pose)
        {
            Vector3 extents = lampBoundsExtents + Vector3.one * LampClearance;
            int count = Physics.OverlapBoxNonAlloc(pose.Center, extents, lampOverlaps, pose.Frame,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Collider[] overlaps = lampOverlaps;
            if (count == overlaps.Length)
            {
                overlaps = Physics.OverlapBox(pose.Center, extents, pose.Frame, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                count = overlaps.Length;
            }
            for (int i = 0; i < count; i++)
                if (!overlaps[i].transform.IsChildOf(player)) return true;

            Vector3 movement = pose.Center - lastLampCenter;
            float distance = movement.magnitude;
            if (!hasLampClearance || distance < .005f || distance > .65f) return false;
            Vector3 direction = movement / distance;
            int hits = Physics.BoxCastNonAlloc(lastLampCenter, lampBoundsExtents, direction, lampSweep, pose.Frame,
                distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit[] sweep = lampSweep;
            if (hits == sweep.Length)
            {
                sweep = Physics.BoxCastAll(lastLampCenter, lampBoundsExtents, direction, pose.Frame, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                hits = sweep.Length;
            }
            for (int i = 0; i < hits; i++)
                if (!sweep[i].transform.IsChildOf(player)) return true;
            return false;
        }
    }
}
