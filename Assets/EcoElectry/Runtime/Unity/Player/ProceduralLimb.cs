using UnityEngine;

namespace EcoElectry.Unity.Player
{
    public interface IProceduralLegLimits
    {
        void DelegarPiernas(Transform pelvis, Transform izquierda, Transform derecha);
    }

    public interface IProceduralHeldArmLimits
    {
        void DelegateHeldArm(Transform upperArm);
    }

    public interface IProceduralGripLimits
    {
        void DelegateGripDigits(Transform leftPalm, Transform rightPalm);
    }

    internal sealed class ProceduralLimb
    {
        internal readonly Transform Upper, Lower, Tip;

        private readonly Quaternion upperRest, lowerRest, tipRest, tipFacing;
        private readonly Vector3 upperAxis, lowerAxis;
        private readonly float upperLength, lowerLength, extensionMargin;
        internal float Reach => upperLength + lowerLength;
        internal float UpperLength => upperLength;
        internal float LowerLength => lowerLength;

        internal ProceduralLimb(Transform upper, Transform lower, Transform tip, Quaternion facing, float extensionMargin = .004f)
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
            this.extensionMargin = extensionMargin;
        }

        internal void Solve(Vector3 goal, Vector3 bend, Quaternion facing)
        {
            Upper.localRotation = upperRest;
            Lower.localRotation = lowerRest;
            Tip.localRotation = tipRest;

            Predict(goal, bend, out Vector3 joint, out Vector3 end);
            RotateTowards(Upper, upperAxis, joint);
            RotateTowards(Lower, lowerAxis, end);
            Tip.rotation = facing * tipFacing;
        }

        internal void Predict(Vector3 goal, Vector3 bend, out Vector3 joint, out Vector3 end)
        {
            Vector3 origin = Upper.position;
            Vector3 ray = goal - origin;
            Vector3 direction = ray.sqrMagnitude > .000001f ? ray.normalized : Upper.TransformDirection(upperAxis);

            float distance = Mathf.Clamp(ray.magnitude,
                Mathf.Abs(upperLength - lowerLength) + .004f, Reach - extensionMargin);
            Vector3 side = Vector3.ProjectOnPlane(bend, direction).normalized;
            if (side.sqrMagnitude < .01f) side = Vector3.ProjectOnPlane(Upper.up, direction).normalized;
            if (side.sqrMagnitude < .01f) side = Vector3.ProjectOnPlane(Upper.right, direction).normalized;
            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
            float outwards = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            joint = origin + direction * along + side * outwards;
            end = origin + direction * distance;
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
