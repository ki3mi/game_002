using UnityEngine;

namespace EcoElectry.Unity.Survival
{
    internal sealed partial class InspectionPreview
    {
        private static readonly Vector3 OutletCoverHome = new(0f, .28f, -.25f);
        private static readonly Vector3 OutletCoverRest = new(1.26f, .92f, -.18f);
        private readonly Transform[] outletCoverScrews = new Transform[2];
        private readonly Transform[] outletTerminals = new Transform[2];
        private readonly Transform[] outletLooseTips = new Transform[2];
        private readonly GameObject[] outletFasteners = new GameObject[2];
        private Transform outletCover;

        private void BuildOutletHousing()
        {
            var housing = new Color(.26f, .29f, .26f);
            var ivory = new Color(.65f, .62f, .51f);
            Block("Caja empotrada", new Vector3(0, .28f, .22f), new Vector3(2.50f, 1.27f, .24f), housing);
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                Block("Pestaña de la caja", new Vector3(side * 1.19f, .28f, .08f),
                    new Vector3(.12f, 1.27f, .16f), Steel);
                Transform terminal = Group("Borne", workspace, new Vector3(side * .66f, -.08f, -.02f));
                outletTerminals[i] = terminal;
                Block("Borne metálico", Vector3.zero, new Vector3(.25f, .19f, .11f), Steel, parent: terminal);
                Block("Ranura del borne", new Vector3(0, .01f, -.059f), new Vector3(.13f, .026f, .008f), Graphite,
                    parent: terminal);
                HitBox(terminal, Vector3.zero, new Vector3(.32f, .26f, .16f), new Hit(TargetKind.OutletTerminal, i));
                CableRod("Conductor suelto", new Vector3(side * 1.10f, -.19f, .01f),
                    new Vector3(side * .83f, -.17f, .01f), .093f,
                    i == 0 ? new Color(.30f, .22f, .16f) : new Color(.23f, .36f, .48f), workspace);
                Transform tip = Group("Extremo suelto", workspace, new Vector3(side * .82f, -.17f, .01f));
                CableRod("Cobre", Vector3.zero, new Vector3(-side * .17f, 0, 0), .046f, Copper, tip);
                outletLooseTips[i] = tip;
            }

            outletCover = Group("Tapa del tomacorriente", workspace, OutletCoverHome);
            Block("Placa marfil", Vector3.zero, new Vector3(2.55f, 1.34f, .11f), ivory, parent: outletCover);
            HitBox(outletCover, Vector3.zero, new Vector3(2.55f, 1.34f, .11f), new Hit(TargetKind.OutletCover));
            Block("Frente del receptáculo", new Vector3(0, 0, -.067f),
                new Vector3(.78f, .69f, .073f), new Color(.53f, .55f, .50f), parent: outletCover);
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                Block("Ranura del receptáculo", new Vector3(side * .151f, .065f, -.107f),
                    new Vector3(.058f, .28f, .009f), Rubber, parent: outletCover);
                Transform screw = Group("Fijación de la tapa", outletCover, new Vector3(side * 1.01f, 0, -.062f));
                outletCoverScrews[i] = screw;
                Block("Alojamiento", Vector3.zero, new Vector3(.15f, .15f, .018f), Graphite, parent: screw);
                Transform head = Group("Tornillo", screw, new Vector3(0, 0, -.015f));
                Primitive(PrimitiveType.Cylinder, "Cabeza", Vector3.zero, new Vector3(.128f, .015f, .128f),
                    Steel, false, head).transform.localRotation = Quaternion.Euler(90, 0, 0);
                Block("Ranura del tornillo", new Vector3(0, 0, -.018f), new Vector3(.078f, .017f, .005f), Rubber,
                    parent: head);
                outletFasteners[i] = head.gameObject;
                HitBox(screw, new Vector3(0, 0, -.061f), new Vector3(.25f, .24f, .11f),
                    new Hit(TargetKind.OutletScrew, i));
            }
        }

        public void SetOutletScrew(int screw, bool fastened) => outletFasteners[screw].SetActive(fastened);

        public void MoveOutletCover(bool removed, bool animate)
        {
            Vector3 from = outletCover.localPosition;
            Vector3 to = removed ? OutletCoverRest : OutletCoverHome;
            Quaternion rotation = outletCover.localRotation;
            Quaternion goal = removed ? Quaternion.Euler(12, -7, -19) : Quaternion.identity;
            Vector3 scale = outletCover.localScale;
            Vector3 goalScale = removed ? Vector3.one * .42f : Vector3.one;
            void Pose(float amount)
            {
                outletCover.SetLocalPositionAndRotation(Vector3.Lerp(from, to, amount) + Vector3.back * .16f *
                    Mathf.Sin(Mathf.PI * amount), Quaternion.Slerp(rotation, goal, amount));
                outletCover.localScale = Vector3.Lerp(scale, goalScale, amount);
            }
            if (animate) StartRepairMotion(.27f, Pose);
            else Pose(1f);
        }

        public void TightenOutletTerminal(int index, bool animate)
        {
            Transform tip = outletLooseTips[index];
            Quaternion rest = tip.localRotation;
            Quaternion goal = Quaternion.Euler(0, 0, index == 0 ? 32f : -32f);
            if (animate) StartRepairMotion(.16f, amount => tip.localRotation = Quaternion.Slerp(rest, goal, amount));
            else tip.localRotation = goal;
        }

        public Vector2 ProjectOutletScrew(int i, Rect area) => Project(outletCoverScrews[i].position, area);
        public Vector2 ProjectOutletTerminal(int i, Rect area) => Project(outletTerminals[i].position, area);
        public Vector2 ProjectOutletCover(Rect area) => Project(outletCover.position, area);
    }
}
