using System;
using EcoElectry.Unity.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace EcoElectry.Editor.Levels
{
    internal sealed class HorrorCorridorEnvironment
    {
        private const string Models = "Assets/EcoElectry/Content/Models";
        private const string Materials = Models + "/HorrorCorridor";
        private const float Ceiling = 3.05f;
        private const float DoorWidth = 1.01f;
        private const float DoorHeight = 2.39f;
        private const float EntranceZ = -1.30f;

        private Transform shell, details, lighting;
        private Material plaster, paint, trim, metal, cork, paper, floor, ceiling, tube, signal;

        public static Transform Build()
        {
            return new HorrorCorridorEnvironment().BuildInterior();
        }

        private Transform BuildInterior()
        {
            if (!AssetDatabase.IsValidFolder(Materials)) AssetDatabase.CreateFolder(Models, "HorrorCorridor");
            plaster = Surface("Plaster", new Color32(176, 172, 149, 255));
            paint = Surface("Dado", new Color32(76, 100, 94, 255));
            trim = Surface("Trim", new Color32(43, 58, 56, 255));
            metal = Surface("Iron", new Color32(67, 72, 72, 255));
            cork = Surface("Cork", new Color32(132, 96, 66, 255));
            paper = Surface("Paper", new Color32(197, 191, 155, 255));
            floor = Surface("Floor", Color.white);
            floor.SetTexture("_BaseMap", FloorTexture());
            floor.SetTextureScale("_BaseMap", new Vector2(21f, 21f));
            EditorUtility.SetDirty(floor);
            AssetDatabase.SaveAssetIfDirty(floor);
            ceiling = Surface("Ceiling", new Color32(144, 146, 135, 255));
            tube = Surface("Fluorescent", new Color32(222, 228, 205, 255), new Color(1.4f, 1.55f, 1.16f));
            signal = Surface("Wayfinding", new Color32(48, 106, 94, 255), new Color(.035f, .11f, .075f));

            Transform building = Group("Pabellon de aulas", null);
            shell = Group("Arquitectura", building);
            details = Group("Carpinteria y mobiliario", building);
            lighting = Group("Iluminacion nocturna", building);
            // One continuous slab and flush thresholds keep the controller grounded across the turn.
            Box(shell, "Terrazo", new Vector3(4.3f, -.1f, 7), new Vector3(21, .2f, 21), floor, true);
            Box(shell, "Techo pasillo", new Vector3(0, Ceiling + .08f, 6.2f), new Vector3(3.3f,.16f,15.25f), ceiling, true);
            Box(shell, "Techo retorno", new Vector3(4.95f, Ceiling + .08f,12.2f), new Vector3(6.6f,.16f,3.12f), ceiling, true);
            Box(shell, "Techo aula", new Vector3(11.05f, Ceiling + .08f,12.2f), new Vector3(5.85f,.16f,5.8f), ceiling, true);

            Wall(true, -1.55f, -1.40f, 2.695f);
            Door(-1.55f, 3.2f, -90f, 0f, "Puerta cerrada");
            Wall(true, -1.55f, 3.705f, 7.595f);
            Door(-1.55f, 8.1f, -90f, 25f, "Puerta entreabierta");
            Wall(true, -1.55f, 8.605f, 13.79f);
            Wall(false, -1.30f, -1.64f, 1.64f);
            Wall(true, 1.55f, -1.4f, 4.6f);
            Window();
            Wall(true, 1.55f, 7.6f, 10.79f);
            Wall(false, 13.7f, -1.64f, 8.29f);
            Wall(false, 10.7f, 1.46f, 8.29f);

            Wall(true, 8.2f, 9.35f, 11.695f);
            Door(8.2f, 12.2f, 90f, 93f, "Puerta abierta");
            Wall(true, 8.2f, 12.705f, 15.05f);
            Wall(true, 13.9f, 9.35f, 15.05f);
            Wall(false, 9.45f, 8.2f, 13.9f);
            Wall(false, 14.95f, 8.2f, 13.9f);

            // A shallow secondary classroom is visible through the partly open leaf.
            Wall(true, -5.0f, 5.9f, 10.35f);
            Wall(false, 6.0f, -5f, -1.55f);
            Wall(false, 10.25f, -5f, -1.55f);
            Box(shell, "Techo anexo", new Vector3(-3.27f, Ceiling+.08f,8.12f), new Vector3(3.5f,.16f,4.45f), ceiling);
            Prefab("CarpetaEscolar", "CarpetaIndividual", new Vector3(-3.35f, 0, 8.55f), -80f);
            FurnishClassroom();
            CorridorDetails();
            return LightScene();
        }

        private void Door(float x, float z, float yaw, float angle, string label)
        {
            PlaceDoor(x, z, yaw, angle, label);
            Box(shell, "Dintel", new Vector3(x, (Ceiling+DoorHeight)/2, z),
                new Vector3(.18f, Ceiling-DoorHeight, DoorWidth), plaster, true);
        }

        private Transform PlaceDoor(float x, float z, float yaw, float angle, string label)
        {
            Transform instance = Prefab("Puerta", "PuertaInterior", new Vector3(x, 0, z), yaw);
            instance.name = label;
            instance.localScale = Vector3.one * 1.12f;
            // The original hinge carries both the wooden mesh and its BoxCollider.
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.gameObject);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            foreach (var behaviour in instance.GetComponentsInChildren<MonoBehaviour>())
            {
                behaviour.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(behaviour);
            }
            Transform hinge = instance.Find("PuertaInterior_Ensamble/PuertaInterior_PivoteBisagra");
            hinge.localRotation = Quaternion.Euler(0, angle, 0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(hinge);
            return hinge;
        }

        internal static Transform InstallEntrance(Transform building)
        {
            Transform architecture = building.Find("Arquitectura");
            Transform furnishings = building.Find("Carpinteria y mobiliario");
            const string name = "Puerta de entrada del pasillo";
            if (furnishings.Find(name) is Transform existing && existing != null)
                return existing.Find("PuertaInterior_Ensamble/PuertaInterior_PivoteBisagra");

            foreach (Transform wall in architecture)
            {
                if (wall.name != "Muro" || Mathf.Abs(wall.position.z - EntranceZ) > .01f ||
                    Mathf.Abs(wall.position.x) > .01f) continue;

                var environment = new HorrorCorridorEnvironment
                {
                    shell = architecture,
                    details = furnishings,
                    plaster = wall.Find("Enlucido").GetComponent<Renderer>().sharedMaterial,
                    paint = wall.Find("Pintura inferior").GetComponent<Renderer>().sharedMaterial,
                    trim = wall.Find("Guarda").GetComponent<Renderer>().sharedMaterial
                };
                float halfWidth = wall.Find("Enlucido").localScale.x * .5f;
                environment.Wall(false, EntranceZ, -halfWidth, -DoorWidth * .5f);
                environment.Wall(false, EntranceZ, DoorWidth * .5f, halfWidth);
                Box(architecture, "Dintel de entrada", new Vector3(0f, (Ceiling + DoorHeight) * .5f, EntranceZ),
                    new Vector3(DoorWidth, Ceiling - DoorHeight, .18f), environment.plaster, true);
                Object.DestroyImmediate(wall.gameObject);
                return environment.PlaceDoor(0f, EntranceZ, 180f, 0f, name);
            }
            throw new InvalidOperationException("No se encontró el muro de entrada detrás del explorador.");
        }

        internal static void InstallEscape(Transform building, HorrorPrologue controller)
        {
            Transform architecture = building.Find("Arquitectura");
            Transform furniture = building.Find("Carpinteria y mobiliario");
            if (furniture.Find("Cajonera del aula") != null) return;
            Transform southWall = null;
            foreach (Transform piece in architecture)
                if (piece.name == "Muro" && Vector3.Distance(piece.position, new Vector3(11.05f, 0f, 9.45f)) < .03f)
                    southWall = piece;
            if (southWall == null) throw new InvalidOperationException("Falta el muro lateral del aula.");

            var room = new HorrorCorridorEnvironment
            {
                shell = architecture,
                details = furniture,
                plaster = southWall.Find("Enlucido").GetComponent<Renderer>().sharedMaterial,
                paint = southWall.Find("Pintura inferior").GetComponent<Renderer>().sharedMaterial,
                trim = southWall.Find("Guarda").GetComponent<Renderer>().sharedMaterial
            };
            const float wallZ = 9.45f, doorX = 12.27f, leftWindow = 8.64f, rightWindow = 10.92f;
            room.Wall(false, wallZ, 8.2f, leftWindow);
            room.Wall(false, wallZ, rightWindow, doorX - DoorWidth / 2f);
            room.Wall(false, wallZ, doorX + DoorWidth / 2f, 13.9f);
            Box(architecture, "Dintel de salida", new Vector3(doorX, (Ceiling + DoorHeight) / 2f, wallZ),
                new Vector3(DoorWidth, Ceiling - DoorHeight, .18f), room.plaster, true);
            Transform door = room.PlaceDoor(doorX, wallZ, 180f, 0f, "Puerta de salida al patio").parent.parent;
            float windowX = (leftWindow + rightWindow) * .5f;
            float width = rightWindow - leftWindow;
            Box(architecture, "Antepecho del aula", new Vector3(windowX, .51f, wallZ), new Vector3(width, 1.02f, .18f), room.paint, true);
            Box(architecture, "Dintel de ventana del aula", new Vector3(windowX, 2.87f, wallZ),
                new Vector3(width, .36f, .18f), room.plaster, true);
            Box(furniture, "Alféizar del aula", new Vector3(windowX, 1.02f, wallZ), new Vector3(width + .10f, .075f, .30f), room.trim);
            for (int i = 0; i <= 4; i++)
                Box(furniture, "Montante del aula", new Vector3(leftWindow + width * i / 4f, 1.86f, wallZ),
                    new Vector3(.042f, 1.68f, .105f), room.trim);
            Box(furniture, "Travesaño del aula", new Vector3(windowX, 1.72f, wallZ), new Vector3(width, .035f, .10f), room.trim);
            Transform glazing = Group("Colisión de ventana del aula", furniture);
            glazing.position = new Vector3(windowX, 1.86f, wallZ);
            glazing.gameObject.AddComponent<BoxCollider>().size = new Vector3(width, 1.68f, .035f);
            Object.DestroyImmediate(southWall.gameObject);

            Transform cabinet = Group("Cajonera del aula", furniture);
            cabinet.SetPositionAndRotation(new Vector3(13.55f, 0f, 10.70f), Quaternion.Euler(0f, 90f, 0f));
            Material wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/EcoElectry/Content/Models/Level01Interior/Wood.mat");
            Box(cabinet, "Tablero", new Vector3(0f, .84f, 0f), new Vector3(.76f, .065f, .51f), wood, true);
            Box(cabinet, "Trasera", new Vector3(0f, .42f, .221f), new Vector3(.72f, .84f, .052f), wood, true);
            foreach (float side in new[]{-.36f, .36f})
                Box(cabinet, "Costado", new Vector3(side, .42f, 0f), new Vector3(.055f, .84f, .49f), wood, true);
            var drawers = new Transform[3];
            for (int i = 0; i < drawers.Length; i++)
            {
                Transform drawer = Group("Cajón " + (i + 1), cabinet);
                drawer.localPosition = new Vector3(0f, .68f - i * .225f, 0f);
                Box(drawer, "Frente", new Vector3(0f, 0f, -.224f), new Vector3(.66f, .195f, .044f), wood, true);
                Box(drawer, "Tirador", new Vector3(0f, 0f, -.259f), new Vector3(.125f, .030f, .039f), room.trim);
                Box(drawer, "Fondo", new Vector3(0f, -.069f, 0f), new Vector3(.62f, .027f, .42f), wood, true);
                drawers[i] = drawer;
            }
            Transform key = Group("Llave encontrada", drawers[0]);
            key.localPosition = new Vector3(-.08f, -.043f, -.062f);
            Material brass = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Cork.mat");
            Box(key, "Cabeza", new Vector3(-.044f, 0f, 0f), new Vector3(.045f,.014f,.040f), brass);
            Box(key, "Vástago", new Vector3(.014f, 0f, 0f), new Vector3(.088f,.013f,.014f), brass);
            Box(key, "Diente", new Vector3(.052f, 0f, -.010f), new Vector3(.016f,.013f,.028f), brass);
            key.gameObject.AddComponent<BoxCollider>().size = new Vector3(.155f,.04f,.078f);
            key.gameObject.SetActive(false);

            var data = new SerializedObject(controller);
            var slots = data.FindProperty("drawers");
            slots.arraySize = drawers.Length;
            for (int i = 0; i < drawers.Length; i++) slots.GetArrayElementAtIndex(i).objectReferenceValue = drawers[i];
            data.FindProperty("classroomKey").objectReferenceValue = key;
            data.FindProperty("escapeDoor").objectReferenceValue = door;
            data.ApplyModifiedPropertiesWithoutUndo();
            Transform entryLeaf = furniture.Find("Puerta abierta/PuertaInterior_Ensamble/PuertaInterior_PivoteBisagra");
            if (entryLeaf != null)
            {
                entryLeaf.localRotation = Quaternion.Euler(0f, -93f, 0f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(entryLeaf);
            }
            InstallNightExterior(building);
            PolishEscape(building);
            var camera = (Camera)data.FindProperty("view").objectReferenceValue;
            camera.clearFlags = CameraClearFlags.Skybox;
        }

        internal static void PolishEscape(Transform building)
        {
            Transform furniture = building.Find("Carpinteria y mobiliario");
            Transform cabinet = furniture.Find("Cajonera del aula");
            Material iron = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Iron.mat");
            Material trim = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Trim.mat");
            if (cabinet.Find("Zócalo") == null)
            {
                Material wood = cabinet.Find("Tablero").GetComponent<Renderer>().sharedMaterial;
                Box(cabinet, "Zócalo", new Vector3(0, .045f, -.03f), new Vector3(.67f, .09f, .40f), iron);
                Box(cabinet, "Canto de madera", new Vector3(0, .821f, -.257f), new Vector3(.73f, .026f, .025f), trim);
                foreach (Transform drawer in cabinet)
                {
                    if (!drawer.name.StartsWith("Cajón")) continue;
                    Transform handle = drawer.Find("Tirador");
                    handle.localPosition = new Vector3(0, -.038f, -.292f);
                    handle.localScale = new Vector3(.14f, .017f, .019f);
                    handle.GetComponent<Renderer>().sharedMaterial = iron;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Box(drawer, "Apoyo del tirador", new Vector3(.058f * side, -.038f, -.272f),
                            new Vector3(.02f, .025f, .047f), iron);
                        Box(drawer, "Lateral de bandeja", new Vector3(.293f * side, -.024f, -.013f),
                            new Vector3(.026f, .072f, .402f), wood, true);
                        Box(drawer, "Corredera", new Vector3(.314f * side, -.053f, 0),
                            new Vector3(.012f, .017f, .37f), iron);
                    }
                    Box(drawer, "Trasera de bandeja", new Vector3(0, -.024f, .191f),
                        new Vector3(.60f, .072f, .025f), wood, true);
                    Box(drawer, "Portaetiqueta", new Vector3(0, .043f, -.249f), new Vector3(.103f, .045f, .012f), iron);
                    Box(drawer, "Papel de la etiqueta", new Vector3(0, .043f, -.257f), new Vector3(.079f, .026f, .006f),
                        AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Paper.mat"));
                }
                Transform key = cabinet.Find("Cajón 1/Llave encontrada");
                key.localPosition = new Vector3(-.08f, -.025f, -.119f);
                key.localRotation = Quaternion.Euler(0, -22f, 0);
            }

            Transform exterior = building.Find("Patio nocturno");
            if (exterior.Find("Acera de salida") != null) return;
            Vector3 door = furniture.Find("Puerta de salida al patio").position;
            var walk = Group("Acera de salida", exterior);
            Material terrazzo = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Floor.mat");
            Box(walk, "Descanso exterior", door + new Vector3(0, .02f, -.48f),
                new Vector3(1.94f, .13f, .94f), terrazzo, true);
            for (int i = 0; i < 7; i++)
                Box(walk, "Losa", door + new Vector3(0, -.01f, -1.34f - i * .81f),
                    new Vector3(1.47f, .12f, .793f), terrazzo, true);
            foreach (float side in new[] { -1f, 1f })
                Box(walk, "Bordillo", door + new Vector3(side * .78f, .008f, -3.76f),
                    new Vector3(.085f, .14f, 5.63f), trim, true);

            foreach (Transform plant in exterior)
            {
                Vector3 point = plant.position;
                float lateral = point.x - door.x;
                if (plant.name == "tree_1" && point.z > door.z - 12f)
                {
                    if (point.x > door.x - 2.55f && point.x < door.x - .75f)
                        plant.position = new Vector3(door.x - 4.45f, point.y, point.z);
                    else if (Mathf.Abs(lateral) < 2f)
                        plant.position += Vector3.right * ((lateral < 0 ? -1f : 1f) * (2.35f - Mathf.Abs(lateral)));
                }
                if (plant.name == "Grass_01" && Mathf.Abs(lateral) < 1.05f)
                    plant.position += Vector3.right * ((lateral < 0 ? -1f : 1f) * (1.12f - Mathf.Abs(lateral)));
            }

            const string nature = "Assets/EcoElectry/ThirdParty/Nature/Prefabs/";
            GameObject grass = AssetDatabase.LoadAssetAtPath<GameObject>(nature + "Grass_01.prefab");
            GameObject bush = AssetDatabase.LoadAssetAtPath<GameObject>(nature + "Bush_01_01.prefab");
            for (int i = 0; i < 30; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                var plant = (GameObject)PrefabUtility.InstantiatePrefab(i % 5 == 0 ? bush : grass, exterior);
                plant.transform.SetPositionAndRotation(door + new Vector3(side * (1.23f + i % 4 * .59f), .012f,
                    -.9f - (i / 2) * .57f), Quaternion.Euler(0, i * 137.5f, 0));
                plant.transform.localScale *= .48f + i % 3 * .13f;
            }

            var lampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ResourcePack/Poste/Prefabs/PosteLuz.prefab");
            var lamp = (GameObject)PrefabUtility.InstantiatePrefab(lampPrefab, exterior);
            lamp.name = "Farol de la salida";
            lamp.transform.SetPositionAndRotation(door + new Vector3(1.12f, .02f, -3.15f), Quaternion.Euler(0, 180f, 0));
            lamp.transform.localScale *= .67f;
            var diffuser = Array.Find(lamp.GetComponentsInChildren<Renderer>(), part => part.name == "PosteLuz_Difusor");
            if (diffuser != null)
                diffuser.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Fluorescent.mat");
            Light glow = Group("Luz del farol", lamp.transform).gameObject.AddComponent<Light>();
            glow.type = LightType.Spot;
            glow.transform.position = diffuser != null ? diffuser.bounds.center + Vector3.down * .13f :
                lamp.transform.position + Vector3.up * 2.8f;
            glow.transform.rotation = Quaternion.LookRotation(door + Vector3.back * 3.4f - glow.transform.position);
            glow.color = new Color(1f, .76f, .55f);
            glow.intensity = 5.5f;
            glow.range = 8.5f;
            glow.spotAngle = 84f;
            glow.innerSpotAngle = 45f;
            glow.shadows = LightShadows.None;
        }

        private static void InstallNightExterior(Transform building)
        {
            const string sky = "Assets/EcoElectry/AllSkyFree/Night MoonBurst/Night Moon Burst.mat";
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(sky);
            Transform exterior = Group("Patio nocturno", building);
            var lawn = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/EcoElectry/Content/Terrain/Level00/M_Level00_CespedFrontis.mat");
            Box(exterior, "Césped", new Vector3(13f, -.042f, -6f), new Vector3(42f, .10f, 30.6f), lawn);
            const string forest = "Assets/EcoElectry/ThirdParty/FantasyForest/Prefabs/";
            // The trees from the old corridor window frame both views from the side.
            foreach (Transform prop in building.Find("Carpinteria y mobiliario"))
                if (prop.name is "ArbolMediano" or "ArbolPequeno")
                    prop.position -= Vector3.right * 3.7f;
            for (int i = 0; i < 12; i++)
            {
                var tree = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(forest + "tree_1.prefab"), exterior);
                float x = i < 5 ? -5.5f + i * 1.65f : 20f + (i - 5) * 2.0f;
                tree.transform.SetLocalPositionAndRotation(new Vector3(x, -.105f, -6.5f + Mathf.Sin(i * 2.3f) * 2.2f),
                    Quaternion.Euler(0f, i * 43f, 0f));
                tree.transform.localScale *= .62f + i % 4 * .09f;
            }
            var grassPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/EcoElectry/ThirdParty/Nature/Prefabs/Grass_01.prefab");
            for (int i = 0; i < 24; i++)
            {
                var grass = (GameObject)PrefabUtility.InstantiatePrefab(grassPrefab, exterior);
                grass.transform.localScale *= .61f;
                grass.transform.SetLocalPositionAndRotation(new Vector3(6.5f + i % 8 * .94f, .012f, 8.6f - i / 8 * 1.4f + Mathf.Sin(i * 1.4f) * .4f),
                    Quaternion.Euler(0f, i * 59f, 0f));
            }
            Vector3 moonDirection = new Vector3(.035f, .33f, -1f).normalized;
            var moon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            moon.name = "Luna";
            moon.transform.SetParent(exterior, false);
            moon.transform.position = new Vector3(9.75f, 1.6f, 12.2f) + moonDirection * 25f;
            moon.transform.localScale = Vector3.one * .70f;
            Object.DestroyImmediate(moon.GetComponent<Collider>());
            const string moonMatPath = Materials + "/LunaPatio.mat";
            Material disk = AssetDatabase.LoadAssetAtPath<Material>(moonMatPath);
            if (disk == null)
            {
                disk = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Luna del patio" };
                disk.SetColor("_BaseColor", new Color(.77f, .85f, .97f));
                AssetDatabase.CreateAsset(disk, moonMatPath);
            }
            var renderer = moon.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = disk;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Light light = Group("Luz de luna", exterior).gameObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.LookRotation(-moonDirection);
            light.color = new Color(.62f, .74f, 1f);
            light.intensity = .38f;
            light.shadows = LightShadows.Soft;
            RenderSettings.sun = light;
        }

        private void Wall(bool alongZ, float fixedAxis, float from, float to)
        {
            float middle = (from + to) / 2;
            Transform wall = Group("Muro", shell);
            wall.position = alongZ ? new Vector3(fixedAxis,0,middle) : new Vector3(middle,0,fixedAxis);
            wall.rotation = Quaternion.Euler(0, alongZ ? 90 : 0, 0);
            Box(wall, "Enlucido", new Vector3(0, Ceiling/2, 0), new Vector3(to-from,Ceiling,.18f), plaster, true);
            Box(wall, "Pintura inferior", new Vector3(0,.54f,0), new Vector3(to-from,1.08f,.184f), paint);
            Box(wall, "Guarda", new Vector3(0,1.10f,0), new Vector3(to-from,.037f,.196f), trim);
            Box(wall, "Rodapie", new Vector3(0,.065f,0), new Vector3(to-from,.13f,.205f), trim);
        }

        private void Window()
        {
            const float x=1.55f, z=6.1f;
            Box(shell, "Antepecho", new Vector3(x,.49f,z), new Vector3(.18f,.98f,3f), paint, true);
            Box(shell, "Dintel ventana", new Vector3(x,2.775f,z), new Vector3(.18f,.55f,3f), plaster, true);
            Box(details, "Alfeizar", new Vector3(x-.04f,.97f,z), new Vector3(.33f,.065f,3.1f), plaster);
            for (int i=0;i<=4;i++)
                Box(details, "Montante", new Vector3(x,1.735f,4.63f + i*.735f), new Vector3(.12f,1.53f,.05f), metal);
            foreach (float y in new[]{1.02f,2.08f,2.47f})
                Box(details, "Travesano", new Vector3(x,y,z), new Vector3(.10f,.045f,3f), metal);
            var glazing = Group("Vidrio", details);
            glazing.position = new Vector3(x,1.74f,z);
            glazing.gameObject.AddComponent<BoxCollider>().size = new Vector3(.02f,1.52f,3f);
            Prefab("Arbol", "ArbolMediano", new Vector3(7f,-1.4f,5.15f), 50f);
            Prefab("Arbol", "ArbolPequeno", new Vector3(9f,-1.1f,7.2f), 140f);
        }

        private void FurnishClassroom()
        {
            Prefab("Pizarra", "PizarraTiza", new Vector3(13.78f, .88f,12.2f), -90);
            Prefab("EscritorioDocente", "EscritorioBasico", new Vector3(12.84f,0,13.86f), -92);
            foreach (float x in new[] {9.9f,11.5f})
            foreach (float z in new[] {10.6f,13.85f})
                Prefab("CarpetaEscolar", "CarpetaIndividual", new Vector3(x,0,z), x < 10 && z < 11 ? 72f : 90f);
        }

        private void CorridorDetails()
        {
            for (int i=0;i<4;i++)
            {
                float z=.8f + 3.8f*i;
                Box(details, "Viga", new Vector3(0,2.99f,z), new Vector3(3.12f,.13f,.19f), plaster);
                Box(details, "Canaleta electrica", new Vector3(-1.42f,2.83f,z+1.1f), new Vector3(.055f,.051f,2.2f), metal);
            }
            Box(details, "Cartelera",new Vector3(1.426f,1.68f,2.38f),new Vector3(.065f,.89f,1.72f),trim);
            Box(details, "Corcho",new Vector3(1.388f,1.68f,2.38f),new Vector3(.024f,.80f,1.64f),cork);
            for (int i=0;i<4;i++)
            {
                var sheet = Box(details,"Circular",new Vector3(1.367f,1.69f+(i%3)*.056f,1.83f+i*.36f),
                    new Vector3(.008f,.34f,.25f),paper);
                sheet.Rotate(i%2==0 ? -4 : 7,0,0);
            }
            Sign(new Vector3(-1.447f,1.62f,2.42f),-90f, "A - 101", .36f);
            Sign(new Vector3(-1.447f,1.62f,7.32f),-90f, "A - 102", .36f);
            Sign(new Vector3(8.097f,1.62f,11.42f),90f, "A - 103", .36f);
            Sign(new Vector3(0,2.09f,13.592f),0f, "AULAS   >", .88f);
        }

        private void Sign(Vector3 position, float yaw, string caption, float width)
        {
            Transform sign = Group("Placa " + caption, details);
            sign.SetPositionAndRotation(position, Quaternion.Euler(0,yaw,0));
            Box(sign, "Placa",Vector3.zero,new Vector3(width,width*.32f,.028f), signal);
            var face = Group("Rotulo",sign);
            face.localPosition = new Vector3(0,0,-.017f);
            var text = face.gameObject.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            ConfigureSignText(text);
            text.fontSize = 64;
            text.characterSize = width * .041f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color32(166,184,153,255);
            text.text = caption;
        }

        internal static void ConfigureSignText(TextMesh text)
        {
            const string path = Materials + "/SignText.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(
                    "Assets/EcoElectry/Content/Rendering/CorridorSignText.shader");
                if (shader == null) throw new InvalidOperationException("Falta el shader de los rótulos.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            text.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!text.TryGetComponent<CorridorSignText>(out _))
                text.gameObject.AddComponent<CorridorSignText>();

            // The shader uses the sign's local front direction to receive light.
            var flags = GameObjectUtility.GetStaticEditorFlags(text.gameObject);
            if ((flags & StaticEditorFlags.BatchingStatic) != 0)
                GameObjectUtility.SetStaticEditorFlags(text.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
        }

        private Transform LightScene()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color32(34,42,54,255);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color32(26,32,41,255);
            RenderSettings.fogDensity = .032f;
            Fixture(new Vector3(0,2.93f,1.6f), true);
            Fixture(new Vector3(0,2.93f,9.0f), false);
            Transform housing = Fixture(new Vector3(5.25f,2.93f,12.2f), false);
            var pilot = Group("Piloto de emergencia", lighting);
            pilot.position = new Vector3(0f, 2.44f, 13.57f);
            Box(pilot, "Soporte", Vector3.zero, new Vector3(.29f, .15f, .10f), metal);
            var lens = Surface("EmergencyLens", new Color32(155, 51, 32, 255), new Color(2.0f, .13f, .045f));
            Box(pilot, "Lente", new Vector3(0f, 0f, -.06f), new Vector3(.19f, .072f, .04f), lens);
            Light glow = Group("Resplandor", pilot).gameObject.AddComponent<Light>();
            glow.transform.localPosition = new Vector3(0f, 0f, -.21f);
            glow.type = LightType.Point;
            glow.range = 2.2f;
            glow.intensity = .46f;
            glow.color = new Color32(255, 99, 66, 255);
            Light spot = Spotlight("Fluorescente de guardia", new Vector3(0,2.83f,1.6f), Vector3.down,
                new Color32(208,224,200,255), 2.6f, 9, 132);
            spot.innerSpotAngle = 85f;
            // A real shadow-casting source outside the opening projects the window bars across the floor.
            Spotlight("Luna en el patio", new Vector3(3.1f,3.10f,5.15f), new Vector3(-1,-.58f,.33f),
                new Color32(154,192,241,255), 5.3f, 12, 86);
            return housing;
        }

        private Transform Fixture(Vector3 position, bool lit)
        {
            Transform fixture = Group(lit ? "Luminaria encendida" : "Luminaria apagada", lighting);
            fixture.position = position;
            Box(fixture,"Carcasa",Vector3.zero,new Vector3(1.18f,.08f,.25f),metal);
            foreach (float z in new[] {-.064f,.064f})
                Box(fixture,"Tubo",new Vector3(0,-.05f,z),new Vector3(1.08f,.031f,.038f),lit ? tube : ceiling);
            return fixture;
        }

        private Light Spotlight(string label, Vector3 position, Vector3 direction, Color color, float power, float reach, float cone)
        {
            var fixture = Group(label,lighting);
            fixture.SetPositionAndRotation(position, Quaternion.LookRotation(direction, Vector3.forward));
            var source = fixture.gameObject.AddComponent<Light>();
            source.type = LightType.Spot;
            source.range = reach;
            source.spotAngle = cone;
            source.innerSpotAngle = cone * .6f;
            source.color = color;
            source.intensity = power;
            source.shadows = LightShadows.Soft;
            source.shadowBias = .035f;
            source.shadowNormalBias = .15f;
            return source;
        }

        private Transform Prefab(string family, string model, Vector3 position, float yaw)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ResourcePack/{family}/Prefabs/{model}.prefab");
            if (!asset) throw new InvalidOperationException("Prefab ausente: " + model);
            var instance = ((GameObject)PrefabUtility.InstantiatePrefab(asset, details)).transform;
            instance.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            return instance;
        }

        private static Transform Group(string name, Transform parent)
        {
            var result = new GameObject(name).transform;
            result.SetParent(parent, false);
            return result;
        }

        private static Transform Box(Transform parent, string name, Vector3 position, Vector3 dimensions, Material material, bool solid = false)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent,false);
            box.transform.localPosition = position;
            box.transform.localScale = dimensions;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(box.GetComponent<BoxCollider>());
            return box.transform;
        }

        private static Material Surface(string name, Color color, Color emission = default)
        {
            string path = $"{Materials}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) {name = name};
                AssetDatabase.CreateAsset(mat,path);
            }
            mat.SetColor("_BaseColor",color);
            mat.SetFloat("_Smoothness",.16f);
            if (emission.maxColorComponent > 0)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",emission);
            }
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        private static Texture2D FloorTexture()
        {
            const string path = Materials + "/Terrazzo.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture) return texture;
            const int size = 128;
            texture = new Texture2D(size,size,TextureFormat.RGB24,true) {name = "Terrazzo", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4};
            var pixels = new Color32[size*size];
            var noise = new System.Random(617);
            for (int y=0;y<size;y++)
            for (int x=0;x<size;x++)
            {
                int grain = noise.Next(-6,7) + (noise.Next(10)==0 ? noise.Next(-20,21) : 0);
                int tone = (((x/64)+(y/64))%2==0 ? 121 : 115) + grain;
                if (x%64==0 || y%64==0) tone -= 27;
                pixels[y*size+x] = new Color32((byte)(tone+1),(byte)(tone+1),(byte)(tone-3),255);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            AssetDatabase.CreateAsset(texture,path);
            return texture;
        }
    }
}
