using System;
using System.Collections.Generic;
using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal sealed partial class FirstPersonBody
    {
        private readonly List<Mesh> captureMeshes = new();

        internal void ShowFieldCaptureBody(bool visible)
        {
            model.gameObject.SetActive(visible);
            if (lamp != null) lamp.SetActive(false);
            if (carried != null) carried.SetActive(false);
            if (!visible) return;

            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh != null)
                {
                    if (skin.name.Contains("CalzadoBase") || skin.name.StartsWith("Botas",StringComparison.Ordinal)) continue;
                    if (skin.name.EndsWith("_Cuerpo",StringComparison.Ordinal) && UseLegsMesh(skin)) continue;
                }
                renderer.forceRenderingOff = true;
            }
        }

        private bool UseLegsMesh(SkinnedMeshRenderer skin)
        {
            Mesh source = skin.sharedMesh;
            if (!source.isReadable) return false;
            Transform[] bones = skin.bones;
            var leg = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                leg[i] = bones[i] != null &&
                    (bones[i].IsChildOf(leftFoot.limb.Upper) || bones[i].IsChildOf(rightFoot.limb.Upper));

            var influences = source.GetBonesPerVertex();
            var weights = source.GetAllBoneWeights();
            var visible = new bool[source.vertexCount];
            int offset = 0;
            for (int i = 0; i < influences.Length; i++)
            {
                float supportedByLeg = 0f;
                for (int influence = 0; influence < influences[i]; influence++)
                {
                    BoneWeight1 weight = weights[offset++];
                    if (leg[weight.boneIndex]) supportedByLeg += weight.weight;
                }
                visible[i] = supportedByLeg >= .60f;
            }

            Mesh legs = UnityEngine.Object.Instantiate(source);
            legs.name = source.name + " · piernas de la grabación";
            var triangles = new List<int>();
            for (int part = 0; part < source.subMeshCount; part++)
            {
                triangles.Clear();
                int[] indices = source.GetTriangles(part);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                    if (!visible[a] || !visible[b] || !visible[c]) continue;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                }
                legs.SetTriangles(triangles,part,false);
            }
            skin.sharedMesh = legs;
            captureMeshes.Add(legs);
            return true;
        }

        internal Vector3 FieldCaptureLegCenter =>
            (leftFoot.limb.Lower.position + rightFoot.limb.Lower.position) * .5f;

        internal Vector3 PoseFieldCapture(Vector3 center,Vector3 direction,float floor,float effort,float elapsed)
        {
            Vector3 up = Vector3.up;
            Vector3 side = Vector3.Cross(up,direction);
            float recoil = effort * Mathf.Sin(elapsed * 10f);
            Quaternion facing = Quaternion.LookRotation(-up,direction);
            model.SetPositionAndRotation(center - direction * .77f,
                Quaternion.AngleAxis(recoil * 5f,direction) * facing * Quaternion.Euler(0f,-4f,0f));
            hips.localRotation = hipsRotationRest;
            chest.localRotation = chestRest * Quaternion.Euler(-4f - effort * 9f,recoil * 6f,0f);
            if (spine != null) spine.localRotation = spineRest;
            if (upperChest != null) upperChest.localRotation = upperChestRest;
            if (neck != null) neck.localRotation = neckRest;
            if (head != null) head.localRotation = headRest;

            void Leg(ProceduralLimb limb,float sign)
            {
                float extension = limb.Reach * (.976f - effort * .011f - recoil * .008f * sign);
                Vector3 ankle = limb.Upper.position - direction * (extension + sign * .039f)
                    + side * (sign * .067f);
                ankle.y = floor + .087f + .018f * effort * Mathf.Max(0f,recoil * sign);
                Vector3 toesUp = (up + side * (sign * .11f) - direction * (.11f + .09f * recoil)).normalized;
                limb.Solve(ankle,up + side * (.13f * sign),Quaternion.LookRotation(toesUp,direction));
            }
            void Arm(Hand hand,float sign)
            {
                Vector3 wrist = hand.limb.Upper.position - direction * (.36f - .07f * effort)
                    + side * (.22f * sign) + up * (.018f * recoil);
                wrist.y = Mathf.Max(floor + .09f,wrist.y - .035f);
                hand.limb.Solve(wrist,side * sign + up * .12f,Quaternion.LookRotation(-direction,up));
                PoseFingers(hand,.29f,HandGripKind.None,0f,null);
            }
            Leg(leftFoot.limb,-1f);
            Leg(rightFoot.limb,1f);
            Arm(leftHand,-1f);
            Arm(rightHand,1f);
            return chest.position + up * .045f + side * .07f;
        }
    }
}
