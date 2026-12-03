using System;
using EcoElectry.Unity.Survival;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EcoElectry.Unity.Player
{
    internal sealed class LocomotionLabGripStation : IDisposable
    {
        private const float SurfaceHeight = 1.08f;
        private const float GripReach = .69f;
        private const float ContactRadius = .105f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color Graphite = new(.16f, .18f, .20f);
        private static readonly Color Rubber = new(.24f, .31f, .27f);
        private static readonly Color Steel = new(.52f, .55f, .56f);
        private static readonly Color Ochre = new(.75f, .49f, .24f);
        private static readonly Color Red = new(.62f, .20f, .14f);
        private static readonly Color Paper = new(.82f, .77f, .64f);

        private static readonly (HandGripKind Grip, string Name)[] Samples =
        {
            (HandGripKind.Flashlight, "Linterna"),
            (HandGripKind.Cassette, "Casete VHS"),
            (HandGripKind.Battery, "Batería"),
            (HandGripKind.Screwdriver, "Destornillador"),
            (HandGripKind.Pliers, "Alicate"),
            (HandGripKind.Wrench, "Llave fija"),
            (HandGripKind.Multimeter, "Multímetro"),
            (HandGripKind.Bottle, "Botella"),
            (HandGripKind.Cable, "Cable enrollado"),
            (HandGripKind.Key, "Llave de puerta")
        };

        private readonly HorrorCorridorExplorer explorer;
        private readonly InspectionModels models;
        private readonly Transform station;
        private readonly MaterialPropertyBlock colors = new();
        private Transform sample;
        private int index = -1;
        private bool holding;
        private float reachingSince = -1f;
        private string pickPrompt, carryPrompt;

        internal LocomotionLabGripStation(HorrorCorridorExplorer explorer, InspectionModels models)
        {
            this.explorer = explorer;
            this.models = models;
            station = new GameObject("Banco de práctica de agarres").transform;
            Vector3 start = explorer.transform.position;
            station.position = new Vector3(start.x + 1.45f, 0f, start.z + .88f);
            Part(station, "Mesa", PrimitiveType.Cube, new Vector3(0f, SurfaceHeight - .045f, 0f),
                new Vector3(.86f, .09f, .48f), new Color(.33f, .25f, .19f), collider: true);
            Part(station, "Soporte", PrimitiveType.Cube, new Vector3(0f, .49f, .02f),
                new Vector3(.56f, .98f, .38f), Graphite, collider: true);
            Part(station, "Superficie de apoyo", PrimitiveType.Cube, new Vector3(0f, SurfaceHeight, -.025f),
                new Vector3(.37f, .012f, .32f), Rubber);
            Select(0);
        }

        internal int Count => Samples.Length;

        internal void Select(int selected)
        {
            if ((uint)selected >= Samples.Length || selected == index) return;
            Release();
            if (sample != null) Object.Destroy(sample.gameObject);
            index = selected;
            sample = new GameObject(Samples[index].Name).transform;
            sample.SetParent(station, false);
            BuildSample(sample, Samples[index].Grip);
            PlaceOnBench();
            string name = Samples[index].Name;
            pickPrompt = $"[E] Agarrar {name} · 1–0 Cambiar objeto · V Cámara";
            carryPrompt = $"[E] Devolver {name} · V Cámara";
        }

        internal void Tick(bool interact)
        {
            if (holding)
            {
                if (interact) Release();
                return;
            }
            if (!InReach())
            {
                reachingSince = -1f;
                return;
            }
            if (interact) reachingSince = Time.time;
            if (reachingSince < 0f) return;
            if (Samples[index].Grip == HandGripKind.Flashlight)
            {
                EquipSelected();
                return;
            }
            explorer.FollowProp(sample, Samples[index].Grip, sample);
            float time = Time.time - reachingSince;
            Transform wrist = explorer.PropGrip;
            if (time >= .14f && wrist != null && (wrist.position - sample.position).sqrMagnitude <= ContactRadius * ContactRadius)
                EquipSelected();
            else if (time >= .90f)
                reachingSince = -1f;
        }

        internal bool EquipSelected()
        {
            Transform wrist = explorer.PropGrip;
            if (holding || sample == null || wrist == null) return false;
            HandGripKind grip = Samples[index].Grip;
            if (grip == HandGripKind.Flashlight)
            {
                if (InspectionModels.ClosedFlashlight == null) return false;
                explorer.ShowPracticeFlashlight(InspectionModels.ClosedFlashlight);
                explorer.PresentBeam(true);
                sample.gameObject.SetActive(false);
            }
            else
            {
                sample.SetParent(wrist, false);
                sample.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                explorer.SetPracticeGrip(grip, sample);
            }
            holding = true;
            reachingSince = -1f;
            return true;
        }

        internal void Release()
        {
            reachingSince = -1f;
            if (!holding) return;
            if (Samples[index].Grip == HandGripKind.Flashlight)
            {
                explorer.PresentBeam(false);
                explorer.ShowPracticeFlashlight(null);
            }
            explorer.SetPracticeGrip(HandGripKind.None);
            holding = false;
            PlaceOnBench();
        }

        internal void DrawPrompt()
        {
            if (holding) Bootstrap.MaintenanceUi.DrawAction(carryPrompt);
            else if (InReach()) Bootstrap.MaintenanceUi.DrawAction(pickPrompt);
        }

        public void Dispose()
        {
            if (sample != null && !sample.IsChildOf(station)) Object.Destroy(sample.gameObject);
            if (station != null) Object.Destroy(station.gameObject);
        }

        private bool InReach()
        {
            Vector3 delta = sample.position - explorer.transform.position;
            delta.y = 0f;
            return delta.sqrMagnitude <= GripReach * GripReach && Vector3.Dot(delta, explorer.transform.forward) > .12f;
        }

        private void PlaceOnBench()
        {
            sample.gameObject.SetActive(true);
            sample.SetParent(station, false);
            sample.SetLocalPositionAndRotation(new Vector3(0f, SurfaceHeight, -.025f), Quaternion.Euler(23f, 0f, 0f));
            float bottom = float.PositiveInfinity;
            foreach (Renderer renderer in sample.GetComponentsInChildren<Renderer>())
                bottom = Mathf.Min(bottom, renderer.bounds.min.y);
            if (!float.IsPositiveInfinity(bottom)) sample.position += Vector3.up * (SurfaceHeight + .008f - bottom);
        }

        private void BuildSample(Transform root, HandGripKind grip)
        {
            switch (grip)
            {
                case HandGripKind.Flashlight:
                    if (InspectionModels.ClosedFlashlight != null)
                    {
                        Transform lamp = Object.Instantiate(InspectionModels.ClosedFlashlight, root, false).transform;
                        lamp.localRotation = Quaternion.Euler(0f, 90f, 0f);
                        lamp.localScale = Vector3.one * .105f;
                    }
                    break;
                case HandGripKind.Cassette:
                    Box(root, "Cinta", -.072f, -.031f, .079f, .178f, .022f, .099f, Graphite);
                    Box(root, "Rótulo", -.087f, -.019f, .080f, .106f, .002f, .049f, Paper);
                    Box(root, "Ventana de cinta", -.077f, -.017f, .080f, .059f, .003f, .014f, Rubber);
                    break;
                case HandGripKind.Battery:
                    if (models != null && models.Cell != null)
                    {
                        Transform cell = Object.Instantiate(models.Cell, root, false).transform;
                        cell.localPosition = new Vector3(-.018f, -.022f, .075f);
                        cell.localScale = Vector3.one * .097f;
                    }
                    else Box(root, "Batería", -.018f, -.022f, .075f, .091f, .018f, .033f, Graphite);
                    break;
                case HandGripKind.Screwdriver:
                    Bar(root, "Mango", new Vector3(.050f, -.029f, .066f), new Vector3(-.054f, -.029f, .066f), .029f, Red);
                    Bar(root, "Vástago", new Vector3(-.051f, -.029f, .066f), new Vector3(-.177f, -.029f, .066f), .007f, Steel);
                    Box(root, "Punta", -.182f, -.029f, .066f, .018f, .003f, .007f, Steel);
                    break;
                case HandGripKind.Pliers:
                    Bar(root, "Mango superior", new Vector3(.049f, -.033f, .052f), new Vector3(-.042f, -.024f, .066f), .015f, Red);
                    Bar(root, "Mango inferior", new Vector3(.053f, -.041f, .092f), new Vector3(-.042f, -.026f, .071f), .015f, Red);
                    Box(root, "Bisagra", -.055f, -.024f, .069f, .036f, .021f, .028f, Steel);
                    Box(root, "Mandíbula superior", -.084f, -.024f, .062f, .041f, .016f, .010f, Steel);
                    Box(root, "Mandíbula inferior", -.084f, -.024f, .077f, .041f, .016f, .010f, Steel);
                    break;
                case HandGripKind.Wrench:
                    Box(root, "Mango", -.032f, -.024f, .067f, .151f, .011f, .025f, Steel);
                    Box(root, "Base de boca", -.110f, -.024f, .067f, .023f, .013f, .050f, Steel);
                    Box(root, "Boca superior", -.131f, -.024f, .087f, .038f, .013f, .011f, Steel);
                    Box(root, "Boca inferior", -.131f, -.024f, .047f, .038f, .013f, .011f, Steel);
                    break;
                case HandGripKind.Multimeter:
                    Transform caseGrip = new GameObject("Apoyo del multímetro").transform;
                    caseGrip.SetParent(root, false);
                    caseGrip.localPosition = new Vector3(0f, -.014f, 0f);
                    Box(caseGrip, "Funda", -.065f, -.038f, .068f, .143f, .038f, .078f, Ochre);
                    Box(caseGrip, "Carcasa", -.066f, -.017f, .068f, .126f, .015f, .068f, Graphite);
                    Box(caseGrip, "Pantalla", -.104f, -.008f, .068f, .035f, .003f, .049f, Rubber);
                    Bar(caseGrip, "Selector", new Vector3(-.058f, -.012f, .068f), new Vector3(-.058f, .001f, .068f), .033f, Graphite);
                    break;
                case HandGripKind.Bottle:
                    Bar(root, "Cuerpo", new Vector3(.062f, -.045f, .067f), new Vector3(-.069f, -.045f, .067f), .061f, Rubber);
                    Bar(root, "Cuello", new Vector3(-.068f, -.045f, .067f), new Vector3(-.095f, -.045f, .067f), .027f, Rubber);
                    Bar(root, "Tapón", new Vector3(-.094f, -.045f, .067f), new Vector3(-.107f, -.045f, .067f), .034f, Paper);
                    break;
                case HandGripKind.Cable:
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i * Mathf.PI * 2f / 14f;
                        float b = (i + 1) * Mathf.PI * 2f / 14f;
                        Vector3 center = new(-.086f, -.024f, .073f);
                        Bar(root, "Aislamiento", center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * .057f,
                            center + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * .057f, .009f, Graphite);
                    }
                    Bar(root, "Terminal pelado", new Vector3(-.031f, -.024f, .073f),
                        new Vector3(-.009f, -.024f, .087f), .007f, Ochre);
                    break;
                case HandGripKind.Key:
                    Box(root, "Cabeza", -.015f, -.016f, .075f, .034f, .011f, .031f, Graphite);
                    Box(root, "Paletón", -.055f, -.016f, .075f, .052f, .005f, .013f, Steel);
                    Box(root, "Diente", -.074f, -.016f, .067f, .013f, .005f, .008f, Steel);
                    Box(root, "Diente corto", -.056f, -.016f, .068f, .009f, .005f, .006f, Steel);
                    break;
            }
        }

        private void Box(Transform root, string name, float x, float y, float z, float width, float height, float depth, Color color) =>
            Part(root, name, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(width, height, depth), color);

        private void Bar(Transform root, string name, Vector3 start, Vector3 end, float diameter, Color color)
        {
            Vector3 direction = end - start;
            Transform part = Part(root, name, PrimitiveType.Cylinder, (start + end) * .5f,
                new Vector3(diameter, direction.magnitude * .5f, diameter), color);
            part.localRotation = Quaternion.FromToRotation(Vector3.up, direction);
        }

        private Transform Part(Transform root, string name, PrimitiveType shape, Vector3 position, Vector3 scale,
            Color color, bool collider = false)
        {
            GameObject item = GameObject.CreatePrimitive(shape);
            item.name = name;
            item.transform.SetParent(root, false);
            item.transform.localPosition = position;
            item.transform.localScale = scale;
            item.GetComponent<Collider>().enabled = collider;
            colors.SetColor(BaseColor, color);
            item.GetComponent<Renderer>().SetPropertyBlock(colors);
            return item.transform;
        }
    }
}
