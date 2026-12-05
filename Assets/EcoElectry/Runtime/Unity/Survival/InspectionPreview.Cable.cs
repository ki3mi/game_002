using EcoElectry.Application.Survival;
using UnityEngine;

namespace EcoElectry.Unity.Survival
{
    internal sealed partial class InspectionPreview
    {
        private readonly Transform[] cableEndsToRepair = new Transform[2];
        private readonly Transform[] burntTips = new Transform[2];
        private readonly Transform[] cableBridge = new Transform[2];
        private bool cableModel;

        public void ShowCableRepair(bool outlet = false)
        {
            BeginModel(false);
            cableModel = true;
            ResetView();
            workspace = Group("Mesa de medición", model, Vector3.zero);
            var sheet = new Color(.18f, .23f, .22f);
            var jacket = new Color(.15f, .19f, .19f);
            var replacement = new Color(.27f, .43f, .38f);
            if (outlet) BuildOutletHousing();
            else
            {
                Block("Base de canaleta", new Vector3(0, .31f, .23f), new Vector3(3.06f, .73f, .22f), sheet);
                for (int edge = -1; edge <= 1; edge += 2)
                    Block("Borde de canaleta", new Vector3(0, .31f + edge * .36f, .13f),
                        new Vector3(3.06f, .058f, .13f), Steel);
            }

            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                Vector3 end = new(side * .55f, .31f, 0);
                cableEndsToRepair[i] = Group("Contacto", workspace, end);
                HitBox(cableEndsToRepair[i], new Vector3(-side * .15f, 0, -.067f),
                    new Vector3(.47f, .25f, .17f), new Hit(TargetKind.CableEnd, terminal: i));
                CableRod("Cubierta existente", end + Vector3.right * side * .12f,
                    new Vector3(side * (outlet ? 1.15f : 1.55f), .31f, 0), .17f, jacket, workspace);
                CableRod("Contacto de cobre", end - Vector3.right * side * .11f,
                    end + Vector3.right * side * .14f, .106f, Copper, workspace);

                burntTips[i] = Group("Punta quemada", workspace, end);
                CableRod("Aislamiento carbonizado", new Vector3(side * .11f, 0, 0),
                    new Vector3(-side * .24f, -.025f, -.01f), .153f, Rubber, burntTips[i]);
                CableRod("Cobre quemado", new Vector3(-side * .23f, -.025f, -.01f),
                    new Vector3(-side * .37f, i == 0 ? -.11f : .07f, -.015f), .048f,
                    new Color(.32f, .18f, .12f), burntTips[i]);

                cableBridge[i] = Group("Tramo nuevo", workspace, end);
                CableRod("Empalme", new Vector3(side * .08f, 0, .027f),
                    new Vector3(-side * .17f, .01f, .027f), .114f, Steel, cableBridge[i]);
                // The original terminals stay exposed in the inspection so the player can test the splice.
                CableRod("Cable de repuesto", new Vector3(-side * .16f, .01f, .027f),
                    new Vector3(-side * .55f, -.072f, .027f), .117f, replacement, cableBridge[i]);
                cableBridge[i].gameObject.SetActive(false);

                AddProbe(i, new Vector3(i == 0 ? -.38f : .40f, outlet ? -.53f : -.22f, -.1f),
                    Quaternion.Euler(0, 4, i == 0 ? 141 : -141));
            }
        }

        private void CableRod(string name, Vector3 start, Vector3 end, float thickness, Color color, Transform parent)
        {
            Vector3 vector = end - start;
            Transform rod = Primitive(PrimitiveType.Cylinder, name, (start + end) * .5f,
                new Vector3(thickness, vector.magnitude * .5f, thickness), color, false, parent).transform;
            rod.localRotation = Quaternion.FromToRotation(Vector3.up, vector);
        }

        public void CutCableTip(int end, bool animate)
        {
            Transform tip = burntTips[end];
            if (!animate)
            {
                tip.gameObject.SetActive(false);
                return;
            }
            Vector3 rest = tip.localPosition;
            StartRepairMotion(.20f, progress =>
            {
                tip.localPosition = rest + new Vector3(end == 0 ? -.045f : .045f, -.18f, -.04f) * progress;
                tip.localRotation = Quaternion.Euler(0, 0, (end == 0 ? 25f : -25f) * progress);
                if (progress >= 1f) tip.gameObject.SetActive(false);
            });
        }

        public void ConnectCableEnd(int end) => cableBridge[end].gameObject.SetActive(true);

        public void UpdateCableRepair(CableRepair repair, float seconds)
        {
            UpdateRepairMotion(seconds);
            UpdateContinuityProbes(repair.Meter, seconds, true);
        }

        public Vector2 ProjectCableEnd(int end, Rect area) => Project(cableEndsToRepair[end].position, area);
    }
}
