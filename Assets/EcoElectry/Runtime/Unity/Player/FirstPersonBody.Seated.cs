using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal sealed partial class FirstPersonBody
    {
        private static readonly int CabinBody = Shader.PropertyToID("_CabinBody");
        private static readonly int CabinLeftWrist = Shader.PropertyToID("_CabinLeftWrist");
        private static readonly int CabinRightWrist = Shader.PropertyToID("_CabinRightWrist");
        private Transform seatedNeck;
        private Vector3 seatedNeckPosition;
        private Quaternion seatedNeckRotation;

        internal static FirstPersonBody CreateSeated(Transform truck, Transform view, Transform wheel, GameObject prefab)
        {
            FirstPersonBody driver = Create(truck, null, view, prefab);
            if (driver == null) return null;

            driver.model.name = "Conductor sentado";
            // The seat cushion is 0.90 m above the truck origin. Fit the pelvis to it for either rig.
            float seatX = truck.InverseTransformPoint(wheel.position).x;
            driver.model.position += truck.TransformPoint(seatX, .96f, .12f) - driver.hips.position;
            driver.PlaceSeatedFoot(driver.leftFoot, new Vector3(seatX - .105f, .675f, .66f));
            driver.PlaceSeatedFoot(driver.rightFoot, new Vector3(seatX + .10f, .682f, .745f));
            driver.PoseSeatedChest(0f);
            driver.seatedNeck = driver.model.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Neck);
            driver.seatedNeckPosition = truck.InverseTransformPoint(driver.seatedNeck.position);
            driver.seatedNeckRotation = Quaternion.Inverse(truck.rotation) * driver.seatedNeck.rotation;
            foreach (Material material in driver.ditherMaterials.Values) material.SetFloat(CabinBody, 1f);
            if (driver.liningMaterial != null) driver.liningMaterial.SetFloat(CabinBody, 1f);
            driver.PoseSeatedDriver(wheel, 0f);
            FitRimGrip(driver.leftHand, wheel);
            FitRimGrip(driver.rightHand, wheel);
            return driver;
        }

        internal void SetSeatedVisibility(bool visible) => model.gameObject.SetActive(visible);

        private void PlaceSeatedFoot(Foot foot, Vector3 localPosition)
        {
            foot.limb.Solve(player.TransformPoint(localPosition), player.up,
                player.rotation * Quaternion.Euler(-12f, 0f, 0f));
        }

        private void PoseSeatedChest(float steering)
        {
            chest.rotation = Quaternion.AngleAxis(steering * 5f, player.up) *
                Quaternion.AngleAxis(17f, player.right) * chest.parent.rotation * chestRest;
        }

        internal void PoseSeatedDriver(Transform wheel, float steering)
        {
            if (!model.gameObject.activeSelf) return;
            PoseSeatedChest(steering);
            seatedNeck.SetPositionAndRotation(player.TransformPoint(seatedNeckPosition), player.rotation * seatedNeckRotation);
            PoseSeatedHand(leftHand, wheel, -1f);
            PoseSeatedHand(rightHand, wheel, 1f);
            UpdateShoulderFade();
        }

        private void PoseSeatedHand(Hand hand, Transform wheel, float side)
        {
            // These points lie on the cabin wheel's rim and rotate in its local plane.
            Vector3 radial = new Vector3(side * .79f, .61f, 0f).normalized;
            Vector3 tangent = new Vector3(-side * radial.y, side * radial.x, 0f);
            Vector3 fingerDirection = (Vector3.forward * .78f - radial * .38f + tangent * .43f).normalized;
            Vector3 handBack = Vector3.ProjectOnPlane(radial - Vector3.forward * .56f, fingerDirection).normalized;
            float knuckleLength = Vector3.Distance(hand.limb.Tip.position, hand.fingers[6].position);
            Vector3 wrist = wheel.TransformPoint(radial * .207f + Vector3.forward * .013f - fingerDirection * knuckleLength);
            Vector3 fingers = wheel.TransformDirection(fingerDirection);
            Vector3 back = wheel.TransformDirection(handBack);
            hand.limb.Solve(wrist, -player.up + player.right * (side * .72f), HandFrame(fingers, back));
        }

        private static void FitRimGrip(Hand hand, Transform wheel)
        {
            // Cross-section of the actual ring: roughly 0.155–0.199 m in radius and 0.047 m thick.
            // Four fingers curl around its dash side. The opposed thumb closes on the cabin side.
            for (int baseIndex = 0; baseIndex < hand.fingers.Length; baseIndex += 3)
            {
                Transform proximal = hand.fingers[baseIndex];
                Transform middle = hand.fingers[baseIndex + 1];
                Transform distal = hand.fingers[baseIndex + 2];
                if (proximal == null || middle == null || distal == null) continue;

                Vector3 slice = Vector3.ProjectOnPlane(wheel.InverseTransformPoint(proximal.position), Vector3.forward).normalized;
                bool thumb = baseIndex == 0;
                Vector3 distalAxis = distal.InverseTransformDirection((distal.position - middle.position).normalized);

                Vector3 joint = wheel.TransformPoint(slice * (thumb ? .190f : .185f) + Vector3.forward * (thumb ? -.032f : .032f));
                proximal.rotation = Quaternion.FromToRotation(middle.position - proximal.position, joint - proximal.position) * proximal.rotation;
                joint = wheel.TransformPoint(slice * (thumb ? .165f : .158f) + Vector3.forward * (thumb ? -.032f : .030f));
                middle.rotation = Quaternion.FromToRotation(distal.position - middle.position, joint - middle.position) * middle.rotation;
                Vector3 tip = wheel.TransformPoint(slice * (thumb ? .150f : .140f) + Vector3.forward * (thumb ? -.023f : .010f));
                distal.rotation = Quaternion.FromToRotation(distal.TransformDirection(distalAxis), tip - distal.position) * distal.rotation;
            }
        }
    }
}
