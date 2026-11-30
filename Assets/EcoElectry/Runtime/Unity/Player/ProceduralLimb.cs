using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal sealed class ProceduralLimb
    {
        internal readonly Transform Upper, Lower, Tip;

        private readonly Quaternion upperRest, lowerRest, tipRest, tipFacing;
        private readonly Vector3 upperAxis, lowerAxis;
        private readonly float upperLength, lowerLength;
        internal float Reach => upperLength + lowerLength;

        internal ProceduralLimb(Transform upper, Transform lower, Transform tip, Quaternion facing)
        {
            Upper = upper;
            Lower = lower;
            Tip = tip;
            upperRest = upper.localRotation;
            lowerRest = lower.localRotation;
            tipRest = tip.localRotation;
            tipFacing = Quaternion.Inverse(facing) * tip.rotation;
            upperAxis = upper.InverseTransformDirection((lower.position - upper.position).normalized);
            lowerAxis = lower.InverseTransformDirection((tip.position - lower.position).normalized);
            upperLength = Vector3.Distance(upper.position, lower.position);
            lowerLength = Vector3.Distance(lower.position, tip.position);
        }

        internal void Solve(Vector3 goal, Vector3 bend, Quaternion facing)
        {
            Upper.localRotation = upperRest;
            Lower.localRotation = lowerRest;
            Tip.localRotation = tipRest;

            Vector3 origin = Upper.position;
            Vector3 direction = (goal - origin).normalized;
            if (direction == Vector3.zero) return;

            float distance = Mathf.Clamp(Vector3.Distance(goal, origin),
                Mathf.Abs(upperLength - lowerLength) + .004f, upperLength + lowerLength - .004f);
            Vector3 side = Vector3.ProjectOnPlane(bend, direction).normalized;
            if (side.sqrMagnitude < .01f) side = Vector3.ProjectOnPlane(Upper.up, direction).normalized;
            if (side.sqrMagnitude < .01f) side = Vector3.ProjectOnPlane(Upper.right, direction).normalized;
            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
            float outwards = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 joint = origin + direction * along + side * outwards;
            RotateTowards(Upper, upperAxis, joint);
            RotateTowards(Lower, lowerAxis, origin + direction * distance);
            Tip.rotation = facing * tipFacing;
        }

        internal void AlignSocket(Transform socket) => socket.localRotation = Quaternion.Inverse(tipFacing);

        private static void RotateTowards(Transform bone, Vector3 axis, Vector3 target)
        {
            Vector3 desired = target - bone.position;
            if (desired.sqrMagnitude > .000001f)
                bone.rotation = Quaternion.FromToRotation(bone.TransformDirection(axis), desired) * bone.rotation;
        }
    }
}
