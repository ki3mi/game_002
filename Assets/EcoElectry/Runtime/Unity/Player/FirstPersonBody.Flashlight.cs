using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal sealed partial class FirstPersonBody
    {
        private readonly Collider[] lampOverlaps = new Collider[12];
        private readonly RaycastHit[] lampSweep = new RaycastHit[12];
        private Vector3 lampBoundsCenter, lampBoundsExtents, lastLampCenter;
        private bool hasLampClearance;
        private float lampRetraction;

        private void AimHeldLamp(Hand hand, ref Vector3 goal, ref Vector3 elbow, Vector3 back,
            ref Vector3 direction, float lookDown, float dt)
        {
            Vector3 emitterOffset = flashlightSocket.InverseTransformPoint(LampEmitter.position);
            Vector3 withdraw = -camera.forward;
            // Move the whole arm back against an obstruction. Ease the extension once it is free.
            lampRetraction = Mathf.MoveTowards(lampRetraction, 0f, dt * .7f);
            float retraction = lampRetraction;
            bool found = false;
            Quaternion orientation = HandFrame(lampAimDirection, back);
            Vector3 desired = lampAimDirection;
            Vector3 clearGoal = goal;
            Vector3 clearElbow = elbow;
            for (int attempt = 0; attempt < 7; attempt++, retraction += .048f)
            {
                clearGoal = goal + withdraw * retraction;
                hand.limb.Predict(clearGoal, elbow, out _, out Vector3 wrist);
                Vector3 aim = LampAimPoint - wrist - orientation * emitterOffset;
                if (Vector3.Dot(aim, camera.forward) < .06f) aim = camera.forward;
                desired = Vector3.Slerp(lampAimDirection, aim.normalized, 1f - Mathf.Exp(-24f * dt));
                Vector3 naturalElbow = wrist - desired * hand.limb.LowerLength - hand.limb.Upper.position;
                Vector3 outside = -player.right;
                naturalElbow += outside * Mathf.Max(0f, .055f - Vector3.Dot(naturalElbow, outside));
                clearElbow = Vector3.Slerp(elbow, naturalElbow.normalized, Mathf.Lerp(.36f, .92f, lookDown));
                hand.limb.Predict(clearGoal, clearElbow, out Vector3 joint, out wrist);
                // Bound wrist flexion by redirecting the elbow first, then keeping any remaining bend within range.
                desired = Vector3.RotateTowards((wrist - joint).normalized, desired, 48f * Mathf.Deg2Rad, 0f);
                Quaternion frame = HandFrame(desired, back);
                Vector3 center = wrist + frame * lampBoundsCenter;
                if (LampTouchesSolid(center, frame)) continue;
                lastLampCenter = center;
                found = true;
                break;
            }

            // A cramped corner can leave no room for the object at all. Keep the beam off while holstered.
            if (lamp.activeSelf != found) lamp.SetActive(found);
            hasLampClearance = found;
            lampRetraction = found ? retraction : .29f;
            goal = clearGoal;
            elbow = clearElbow;
            direction = lampAimDirection = desired;
        }

        private bool LampTouchesSolid(Vector3 center, Quaternion frame)
        {
            int count = Physics.OverlapBoxNonAlloc(center, lampBoundsExtents, lampOverlaps, frame,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Collider[] overlaps = lampOverlaps;
            if (count == overlaps.Length)
            {
                overlaps = Physics.OverlapBox(center, lampBoundsExtents, frame, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                count = overlaps.Length;
            }
            for (int i = 0; i < count; i++)
                if (!overlaps[i].transform.IsChildOf(player)) return true;

            Vector3 movement = center - lastLampCenter;
            float distance = movement.magnitude;
            if (!hasLampClearance || distance < .005f || distance > .65f) return false;
            Vector3 direction = movement / distance;
            int hits = Physics.BoxCastNonAlloc(lastLampCenter, lampBoundsExtents, direction, lampSweep, frame,
                distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit[] sweep = lampSweep;
            if (hits == sweep.Length)
            {
                sweep = Physics.BoxCastAll(lastLampCenter, lampBoundsExtents, direction, frame, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                hits = sweep.Length;
            }
            for (int i = 0; i < hits; i++)
                if (!sweep[i].transform.IsChildOf(player)) return true;
            return false;
        }
    }
}
