using EcoElectry.Unity.Survival;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    internal static class IntroductionWorkshop
    {
        internal static SurvivalScene Setup(Transform room, Transform player, SurvivalSettings settings,
            InspectionModels models, Material previewMaterial)
        {
            if (room == null || settings == null || models == null || !models.Assigned || previewMaterial == null) return null;
            Transform bench = room.Find("Banco de trabajo y vídeo");
            Camera view = player.GetComponentInChildren<Camera>(true);
            if (bench == null || view == null || player.gameObject.activeInHierarchy) return null;

            GameObject flashlight = DisplayModel("Linterna del tutorial", models.HeldFlashlight, bench,
                new Vector3(-1.03f, 1.115f, 2.57f), 0.33f, 18f);
            PrepareStock(room, models, previewMaterial);
            ConnectVideoBench(room, bench);
            var interfaceOwner = player.gameObject.AddComponent<SurvivalScene>();
            interfaceOwner.ConfigureTutorial(settings, view, previewMaterial, models, flashlight);
            return interfaceOwner;
        }

        private static void PrepareStock(Transform room, InspectionModels models, Material material)
        {
            Transform storage = room.Find("Almacenamiento y electricidad");
            Transform rack = storage?.Find("Estantería de repuestos");
            if (rack == null) return;

            AddCase(rack, material, "REPUESTOS", "Caja de suministros",
                "Baterías de reserva. Abre la caja para recoger un repuesto de linterna.", models.Cell);
            AddCase(rack, material, "FIJACIONES", "Caja de fijaciones",
                "Tornillos, anclajes y abrazaderas para sujetar equipos y canaletas.");
            AddCase(rack, material, "CONECTORES", "Caja de conectores",
                "Bornes y conectores de repuesto. Se usan para unir y organizar conductores.");
            AddCase(rack, material, "CABLES", "Caja de cables",
                "Conductores de repuesto para sustituir tramos dañados.");
            AddCase(rack, material, "TUBOS", "Caja de tubos",
                "Tubos y difusores para luminarias del colegio.");

            var stock = new GameObject("Caja de fusibles");
            stock.transform.SetParent(rack, false);
            stock.transform.localPosition = new Vector3(0.52f, 0.858f, -0.12f);
            Material body = rack.Find("Caja de REPUESTOS")?.GetComponent<Renderer>()?.sharedMaterial;
            StockPart(stock.transform, "Caja", PrimitiveType.Cube, new Vector3(0f, 0.055f, 0f),
                new Vector3(0.52f, 0.11f, 0.29f), body);
            WorkshopItemDefinition fuse = Resources.Load<WorkshopItemDefinition>("WorkshopUi/FuseF02");
            if (fuse != null && fuse.Visual != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    GameObject pickup = DisplayModel(fuse.DisplayName, fuse.Visual, stock.transform,
                        new Vector3((i-1)*.15f,.109f,0f),.17f,90f);
                    BoxCollider target = pickup.GetComponent<BoxCollider>();
                    if (target == null) continue;
                    target.size = new Vector3(.10f,.075f,.185f);
                    pickup.AddComponent<WorkshopInventoryPickup>().Configure(fuse, departureSupply: true);
                }
            }
            Inspect(storage.Find("TableroDistribucion"),
                "Cuadro eléctrico · Distribuye la alimentación hacia los circuitos del colegio.");
            Inspect(storage.Find("Carrete de cable"), "Carrete · Reserva de conductor para reparaciones de cableado.");
            Inspect(storage.Find("TomacorrienteIndustrial"), "Tomacorriente industrial · Punto de conexión para equipos del taller.");
        }

        private static void ConnectVideoBench(Transform room, Transform bench)
        {
            Transform outlet = room.Find("Almacenamiento y electricidad/Tomacorriente") ??
                room.Find("Almacenamiento y electricidad/TomacorrienteIndustrial");
            Transform tv = bench.Find("Televisor CRT");
            Transform deck = bench.Find("Videocasetera VHS");
            Material insulation = deck?.Find("Chasis")?.GetComponent<Renderer>()?.sharedMaterial;
            if (outlet == null || tv == null || deck == null || insulation == null) return;
            Transform insert = outlet.Find("TomacorrienteIndustrial_Root/TomacorrienteIndustrial_InsertoContactos");
            Renderer contacts = insert != null ? insert.GetComponent<Renderer>() : null;
            Vector3 jack = room.InverseTransformPoint(contacts != null ? contacts.bounds.center : outlet.position);
            if (contacts == null) jack += new Vector3(0f,.062f,-.041f);
            Vector3 splitter = jack + new Vector3(0f, -.167f, -.035f);
            Vector3 tvJack = room.InverseTransformPoint(tv.TransformPoint(new Vector3(-.01f,.16f,.360f)));
            Vector3 deckJack = room.InverseTransformPoint(deck.TransformPoint(new Vector3(.13f,.08f,.214f)));
            Vector3 plugCenter = jack + Vector3.back*.025f;
            Transform plug = StockPart(room,"Clavija del banco audiovisual",PrimitiveType.Cylinder,
                plugCenter,new Vector3(.041f,.023f,.041f),insulation);
            plug.localRotation = Quaternion.Euler(90f,0f,0f);
            plug.GetComponent<Collider>().enabled = false;
            Cable("Alimentación del enchufe", .015f, plugCenter, jack + Vector3.back*.057f,
                splitter + Vector3.up*.035f, splitter);
            Cable("Alimentación del CRT", .013f,
                tvJack, tvJack + new Vector3(.03f,-.07f,.069f),
                new Vector3(-.02f,1.14f,3.42f), new Vector3(.61f,1.14f,3.43f),
                new Vector3(1.18f,1.13f,3.48f), splitter + Vector3.left*.015f);
            Cable("Alimentación de la videocasetera", .011f,
                deckJack, deckJack + new Vector3(.04f,-.045f,.13f),
                new Vector3(1.10f,1.13f,3.40f), new Vector3(1.53f,1.12f,3.52f),
                splitter + Vector3.right*.015f);
            StockPart(room,"Adaptador de dos tomas",PrimitiveType.Cube,splitter,new Vector3(.083f,.045f,.046f),insulation)
                .GetComponent<Collider>().enabled = false;

            void Cable(string name, float width, params Vector3[] points)
            {
                var cable = new GameObject(name).AddComponent<LineRenderer>();
                cable.transform.SetParent(room,false);
                cable.sharedMaterial = insulation;
                cable.useWorldSpace = false;
                cable.widthMultiplier = width;
                cable.numCornerVertices = 3;
                cable.positionCount = points.Length;
                cable.SetPositions(points);
            }
        }

        private static void AddCase(Transform rack, Material material, string label, string title, string description,
            GameObject part = null)
        {
            Transform box = rack.Find("Caja de " + label);
            if (box == null) return;
            var physical = new GameObject(title);
            Transform root = physical.transform;
            root.SetParent(rack, false);
            Vector3 size = box.localScale;
            float scale = Mathf.Min(size.x / SupplyCaseGeometry.Width, size.z / SupplyCaseGeometry.Depth, .32f);
            root.localScale = Vector3.one * scale;
            root.localRotation = Quaternion.Euler(0f, 180f, 0f);
            root.localPosition = box.localPosition + Vector3.up * (-size.y * .5f - SupplyCaseGeometry.Bottom * scale);
            int index = box.GetSiblingIndex();
            string[] decorations = { "Cinta adhesiva", "Etiqueta de caja", label };
            for (int i = 0; i < decorations.Length && index + i + 1 < rack.childCount; i++)
            {
                Transform candidate = rack.GetChild(index + i + 1);
                if (candidate.name == decorations[i]) candidate.gameObject.SetActive(false);
            }
            box.gameObject.SetActive(false);

            var colors = new MaterialPropertyBlock();
            var (hinge, _) = SupplyCaseGeometry.Build(root, (name, position, dimensions, color, pickable, parent) =>
            {
                GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.name = name;
                piece.transform.SetParent(parent, false);
                piece.transform.localPosition = position;
                piece.transform.localScale = dimensions;
                piece.GetComponent<Collider>().enabled = pickable;
                Renderer renderer = piece.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                colors.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(colors);
                return piece;
            });

            BatteryPickup battery = null;
            if (part != null)
            {
                Vector3 position = rack.InverseTransformPoint(root.TransformPoint(new Vector3(.11f, -.15f, -.09f)));
                GameObject model = DisplayModel("Batería de la caja", part, rack, position, scale * .86f, 0f);
                battery = model.AddComponent<BatteryPickup>();
                battery.ConfigureWorkshop("level00-taller-caja-bateria");
                model.SetActive(false);
            }

            physical.AddComponent<BatteryCase>().ConfigureWorkshop(title, description, hinge, battery);
        }

        private static void Inspect(Transform item, string text)
        {
            if (item != null) item.gameObject.AddComponent<WorkshopInspection>().Description = text;
        }

        private static Transform StockPart(Transform root, string name, PrimitiveType type, Vector3 position,
            Vector3 size, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(root, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            if (type == PrimitiveType.Cylinder) part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            if (material != null) part.GetComponent<Renderer>().sharedMaterial = material;
            return part.transform;
        }

        internal static GameObject DisplayModel(string name, GameObject prefab, Transform parent, Vector3 position, float width, float yaw,
            bool arrangeGloves = false)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var model = Object.Instantiate(prefab, root.transform);
            if (arrangeGloves)
            {
                var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
                var bakedDisplay = root.AddComponent<WorkshopDisplayMeshes>();
                for (int i = 0; i < skins.Length; i++)
                {
                    var piece = new GameObject(skins[i].name, typeof(MeshFilter), typeof(MeshRenderer));
                    piece.transform.SetParent(root.transform, false);
                    var mesh = new Mesh { name = skins[i].name + " · pieza expuesta" };
                    skins[i].BakeMesh(mesh);
                    bakedDisplay.Meshes.Add(mesh);
                    var vertices = mesh.vertices;
                    Vector3 center = skins[i].transform.TransformPoint(mesh.bounds.center);
                    Quaternion displayRotation = Quaternion.Euler(0, 72f + i * 25f, 0);
                    for (int j = 0; j < vertices.Length; j++)
                        vertices[j] = displayRotation * (skins[i].transform.TransformPoint(vertices[j]) - center);
                    mesh.vertices = vertices;
                    mesh.RecalculateBounds();
                    mesh.RecalculateNormals();
                    piece.transform.localPosition = new Vector3((i - .5f) * .145f, -mesh.bounds.min.y, i * .045f);
                    piece.GetComponent<MeshFilter>().sharedMesh = mesh;
                    piece.GetComponent<MeshRenderer>().sharedMaterials = skins[i].sharedMaterials;
                    string side = skins[i].name.EndsWith("_R", System.StringComparison.OrdinalIgnoreCase) ? ".R" : ".L";
                    Transform wrist = System.Array.Find(skins[i].bones, bone => bone != null && bone.name == "Hand" + side);
                    Transform middle = System.Array.Find(skins[i].bones, bone => bone != null && bone.name == "Middle01" + side);
                    if (wrist != null && middle != null)
                    {
                        Vector3 fingers = (middle.position - wrist.position).normalized;
                        var cuff = new GameObject("Puño del guante").transform;
                        cuff.SetParent(piece.transform, false);
                        cuff.SetLocalPositionAndRotation(displayRotation * (wrist.position - center - fingers * .045f),
                            Quaternion.LookRotation(displayRotation * fingers, displayRotation * model.transform.up));
                    }
                }
                model.SetActive(false);
                Object.Destroy(model);
                var touch = root.AddComponent<BoxCollider>();
                touch.center = new Vector3(0, .055f, .02f);
                touch.size = new Vector3(.32f, .11f, .29f);
                return root;
            }
            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (Light light in model.GetComponentsInChildren<Light>(true)) light.enabled = false;
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return root;
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            if (bounds.size.sqrMagnitude <= 0.000001f) return root;
            model.transform.localScale *= width / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            Vector3 baseCenter = new(bounds.center.x, bounds.min.y, bounds.center.z);
            model.transform.position += root.transform.position - baseCenter;
            var target = root.AddComponent<BoxCollider>();
            target.center = root.transform.InverseTransformPoint(bounds.center + root.transform.position - baseCenter);
            target.size = Vector3.one * Mathf.Max(0.12f, width);
            return root;
        }

    }
}
