using System.IO;
using EcoElectry.Unity.Bootstrap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EcoElectry.Editor.Levels
{
    internal static partial class MaintenanceMenuBuilder
    {
        private const string Startup = "Assets/EcoElectry/Content/Scenes/Startup.unity";
        private const string MaterialsPath = "Assets/EcoElectry/Content/Scenes/StartupWorkshop.mat";
        private const string Prefabs = "Assets/EcoElectry/Content/Prefabs/Survival/";

        [MenuItem("Tools/EcoElectry/Menú/Construir sala de mantenimiento")]
        public static void Build()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != Startup)
                throw new System.InvalidOperationException("Abre Startup antes de reconstruir el taller.");
            if (GameObject.Find("Taller del menú") != null)
                throw new System.InvalidOperationException("Retira el taller anterior de Startup si deseas reconstruirlo.");

            var set = new GameObject("Taller del menú").transform;
            var room = Group(set, "Sala");
            var wood = Finish("Madera del banco", "#967553", .24f);
            var plaster = Finish("Yeso envejecido", "#DED4B8", .13f);
            var green = Finish("Pintura escolar", "#677463", .24f);
            var metal = Finish("Acero pintado", "#333E39", .4f);
            var paper = Finish("Papel técnico", "#E4D8B2", .17f);
            var gold = Finish("Ocre de herramientas", "#D6A24E", .35f);
            var black = Finish("Goma y aislamiento", "#252B29", .19f);
            var red = Finish("Cable terracota", "#9B5642", .33f);
            var slate = Finish("Azul de exteriores", "#526E7E", .12f);
            var bulb = Finish("Difusor de lámpara", "#EFD4A1", .25f, .45f);
            wood.mainTexture = WoodGrain(wood);

            Cube(room, "Piso", wood, 0, -.11f, -.2f, 9, .20f, 8);
            Cube(room, "Pared inferior", green, 0, .64f, 1.98f, 9, 1.28f, .15f);
            Cube(room, "Guardapolvo", metal, 0, .14f, 1.82f, 9, .12f, .09f);
            Cube(room, "Moldura", paper, 0, 1.28f, 1.86f, 9, .043f, .08f);
            Cube(room, "Yeso izquierdo", plaster, -.72f, 2.28f, 1.98f, 4.57f, 2, .15f);
            Cube(room, "Yeso derecho", plaster, 3.85f, 2.28f, 1.98f, 2.35f, 2, .15f);
            Cube(room, "Dintel", plaster, 2.14f, 2.91f, 1.98f, 1.4f, .78f, .15f);
            Cube(room, "Antepecho", plaster, 2.12f, 1.48f, 1.98f, 1.4f, .42f, .15f);
            Cube(room, "Pared lateral", plaster, 4.36f, 1.60f, -.6f, .14f, 3.2f, 5);
            Cube(room, "Techo", green, 0, 3.28f, -.2f, 9, .16f, 6);
            Cube(room, "Canaleta", metal, -.36f, 2.49f, 1.878f, 1.49f, .029f, .029f);
            Cube(room, "Canaleta vertical", metal, .36f, 2.36f, 1.878f, .029f, .29f, .029f);

            var window = Group(room, "Ventana al patio");
            Cube(window, "Luz del patio", slate, 2.12f, 2.13f, 2.18f, 1.4f, .95f, .06f);
            Shape(window, "Copa del patio", PrimitiveType.Sphere, green,
                new Vector3(2.67f, 2.40f, 2.11f), new Vector3(.48f, .36f, .04f));
            Shape(window, "Copa del patio", PrimitiveType.Sphere, green,
                new Vector3(2.48f, 2.48f, 2.12f), new Vector3(.43f, .29f, .04f));
            Cube(window, "Marco izquierdo", wood, 1.56f, 2.12f, 1.84f, .065f, 1, .14f);
            Cube(window, "Marco derecho", wood, 2.70f, 2.12f, 1.84f, .065f, 1, .14f);
            Cube(window, "Travesaño superior", wood, 2.13f, 2.59f, 1.84f, 1.2f, .065f, .14f);
            Cube(window, "Alféizar", wood, 2.13f, 1.68f, 1.75f, 1.30f, .08f, .26f);
            Cube(window, "División", wood, 2.13f, 2.12f, 1.83f, .045f, .95f, .13f);
            var branch = Cube(window, "Sombra de rama", green, 2.56f, 2.39f, 2.12f, .46f, .055f, .05f);
            branch.localRotation = Quaternion.Euler(0, 0, -30f);
            var shadow = Group(window, "Silueta tras el vidrio");
            Shape(shadow, "Cabeza", PrimitiveType.Sphere, black, new Vector3(2.39f, 2.22f, 2.04f), new Vector3(.19f, .26f, .05f));
            Shape(shadow, "Hombro", PrimitiveType.Capsule, black, new Vector3(2.42f, 1.79f, 2.04f), new Vector3(.34f, .31f, .05f));
            shadow.gameObject.SetActive(false);

            var bench = Group(set, "Banco de trabajo");
            Cube(bench, "Tablero de madera", wood, .67f, .92f, .36f, 3.03f, .12f, 1.36f);
            Cube(bench, "Canto frontal", wood, .67f, .84f, -.304f, 3.03f, .085f, .036f);
            foreach (float x in new[] { -.72f, 2.06f })
            {
                Cube(bench, "Pata de acero", metal, x, .45f, -.22f, .075f, .88f, .08f);
                Cube(bench, "Pata de acero", metal, x, .45f, .94f, .075f, .88f, .08f);
            }
            Cube(bench, "Travesaño bajo", metal, .67f, .23f, .85f, 2.73f, .065f, .08f);
            Cube(bench, "Tapete de goma", green, .86f, .987f, .43f, 1.43f, .014f, .73f);
            var board = Group(room, "Tablero perforado");
            Cube(board, "Panel", wood, .68f, 1.77f, 1.84f, 1.55f, .77f, .10f);
            for (int row = 0; row < 6; row++)
            for (int col = 0; col < 14; col++)
                Cube(board, "Perforación", black, -.005f + col * .106f, 1.51f + row * .106f, 1.783f, .018f, .019f, .005f);
            for (int i = 0; i < 3; i++)
            {
                var tool = Group(board, "Útil colgado");
                tool.localPosition = new Vector3(.22f + i * .21f, 1.82f, 1.74f);
                tool.localRotation = Quaternion.Euler(0, 0, -15 + i * 10);
                Cube(tool, "Mango", i == 1 ? red : green, 0, -.08f, 0, .056f, .17f, .048f);
                Cube(tool, "Vástago", metal, 0, .11f, 0, .025f, .22f, .029f);
            }

            var meter = Group(bench, "Multímetro");
            meter.localPosition = new Vector3(1.02f, 1.04f, .45f);
            meter.localRotation = Quaternion.Euler(0, -16f, 0);
            Cube(meter, "Funda", gold, 0, .022f, 0, .48f, .14f, .66f);
            Cube(meter, "Frontal", black, 0, .101f, 0, .41f, .023f, .59f);
            Cube(meter, "Pantalla LCD", green, 0, .117f, .161f, .31f, .014f, .137f);
            WorldText(meter, "Lectura", "00.0", new Vector3(-.092f, .127f, .205f), Quaternion.Euler(90, 0, 0), .021f, Color.black);
            Shape(meter, "Selector", PrimitiveType.Cylinder, metal, new Vector3(0, .127f, -.049f), new Vector3(.192f, .022f, .192f));
            Cube(meter, "Indicador del selector", paper, 0, .151f, -.003f, .025f, .008f, .075f);
            for (int i = 0; i < 3; i++)
                Shape(meter, "Bornes", PrimitiveType.Cylinder, i == 1 ? red : green,
                    new Vector3(-.12f + i * .12f, .117f, -.223f), new Vector3(.058f, .012f, .058f));
            Cable(bench, "Cable de prueba rojo", red, new Vector3(.95f, 1.03f, .16f), new Vector3(.55f, 1.007f, -.13f),
                new Vector3(.28f, 1.007f, -.05f), new Vector3(.37f, 1.025f, .28f));
            Cable(bench, "Cable de prueba negro", black, new Vector3(.84f, 1.03f, .18f), new Vector3(.75f, 1.007f, -.16f),
                new Vector3(.48f, 1.007f, -.18f), new Vector3(.49f, 1.026f, .18f));
            Prop(bench, "PF_InspectionFlashlight", new Vector3(1.55f, 1.10f, .15f), Quaternion.Euler(0, -18, 0), .23f);
            Prop(bench, "Fuses/PF_MaintenanceScrewdriver", new Vector3(.49f, 1.029f, .18f), Quaternion.Euler(0, -35, 0), .62f);
            Prop(bench, "Fuses/PF_CeramicFuse", new Vector3(1.60f, 1.03f, .57f), Quaternion.Euler(0, 45, 0), .47f);
            Prop(bench, "Fuses/PF_CeramicFuse", new Vector3(1.75f, 1.03f, .56f), Quaternion.Euler(0, 36, 0), .47f);

            var worksheet = Group(bench, "Orden de trabajo");
            worksheet.localPosition = new Vector3(.10f, 1.001f, .61f);
            worksheet.localRotation = Quaternion.Euler(0, -12, 0);
            Cube(worksheet, "Carpeta", metal, 0, 0, 0, .64f, .022f, .40f);
            Cube(worksheet, "Hoja", paper, 0, .016f, 0, .60f, .012f, .37f);
            WorldText(worksheet, "Título", "REGISTRO DE TURNO", new Vector3(-.25f, .025f, .128f),
                Quaternion.Euler(90, 0, 0), .010f, new Color(.18f, .22f, .17f));
            for (int i = 0; i < 6; i++) Cube(worksheet, "Renglón", green, .012f, .023f, .066f - i * .040f, .50f, .003f, .002f);

            var lamp = Group(room, "Lámpara del banco");
            Cube(lamp, "Cuerpo", metal, .75f, 2.24f, 1.46f, 1.44f, .10f, .22f);
            Cube(lamp, "Difusor", bulb, .75f, 2.185f, 1.45f, 1.34f, .024f, .15f);
            Light key = LightAt(lamp, "Luz cálida", LightType.Spot, new Vector3(.88f, 2.17f, 1.38f),
                new Color(1, .83f, .60f), 9.4f);
            key.transform.LookAt(new Vector3(.95f, .94f, .27f));
            key.spotAngle = 104f;
            key.innerSpotAngle = 63f;
            key.range = 5f;
            key.shadows = LightShadows.Soft;
            var mainLight = LightAt(set, "Luz general de la sala", LightType.Directional, new Vector3(0, 3, -2),
                new Color(1, .93f, .81f), .74f);
            mainLight.transform.rotation = Quaternion.Euler(36f, -21f, 0f);
            var fill = LightAt(set, "Luz del patio", LightType.Point, new Vector3(2.45f, 2.47f, .95f),
                new Color(.77f, .84f, 1f), .67f);
            fill.range = 4.2f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.38f, .40f, .36f);

            var cameraObject = new GameObject("Cámara del taller", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(set, false);
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(1.12f, 2.22f, -2.95f);
            cameraObject.transform.LookAt(new Vector3(-.23f, 1.40f, .84f));
            var camera = cameraObject.GetComponent<Camera>();
            camera.fieldOfView = 52f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.23f, .27f, .25f);
            camera.farClipPlane = 25f;

            var controller = new SerializedObject(Object.FindAnyObjectByType<CampaignBootstrap>());
            controller.FindProperty("workshopCamera").objectReferenceValue = camera;
            controller.FindProperty("benchLamp").objectReferenceValue = key;
            controller.FindProperty("windowShadow").objectReferenceValue = shadow.gameObject;
            controller.FindProperty("workshopAmbience").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/EcoElectry/Content/Audio/Level00/BosqueNocturno.wav");
            controller.ApplyModifiedProperties();
            BuildExterior(window, camera);
            DressWorkshop(set);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static Transform Group(Transform parent, string name)
        {
            var transform = new GameObject(name).transform;
            transform.SetParent(parent, false);
            return transform;
        }

        private static Transform Cube(Transform parent, string name, Material material,
            float x, float y, float z, float width, float height, float depth) =>
            Shape(parent, name, PrimitiveType.Cube, material, new Vector3(x, y, z), new Vector3(width, height, depth));

        private static Transform Shape(Transform parent, string name, PrimitiveType type, Material material,
            Vector3 position, Vector3 scale)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            return obj.transform;
        }

        private static Light LightAt(Transform parent, string name, LightType type, Vector3 position, Color color, float intensity)
        {
            Transform holder = Group(parent, name);
            holder.localPosition = position;
            var light = holder.gameObject.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            return light;
        }

        private static Material Finish(string name, string hex, float smoothness, float emission = 0)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(MaterialsPath))
                if (asset is Material existing && existing.name == name) return existing;
            ColorUtility.TryParseHtmlString(hex, out Color color);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };
            material.SetFloat("_Smoothness", smoothness);
            if (emission > 0)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            if (File.Exists(MaterialsPath)) AssetDatabase.AddObjectToAsset(material, MaterialsPath);
            else AssetDatabase.CreateAsset(material, MaterialsPath);
            return material;
        }

        private static Texture2D WoodGrain(Material material)
        {
            if (material.mainTexture is Texture2D existing) return existing;
            var texture = new Texture2D(128, 128, TextureFormat.RGB24, true) { name = "Veta del banco" };
            var pixels = new Color[128 * 128];
            for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                float bend = 2f * Mathf.PerlinNoise(x * .02f, y * .012f);
                float grain = Mathf.PerlinNoise(x * .035f, y * .30f + bend);
                float fine = Mathf.PerlinNoise(x * .13f, y * .83f);
                float tone = .73f + .22f * grain + .08f * fine;
                pixels[y * 128 + x] = new Color(tone, tone * .97f, tone * .92f);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            AssetDatabase.AddObjectToAsset(texture, MaterialsPath);
            return texture;
        }

        private static void Prop(Transform parent, string prefab, Vector3 point, Quaternion rotation, float scale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + prefab + ".prefab");
            if (asset == null) throw new System.InvalidOperationException("No se encontró la utilería " + prefab);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            visual.transform.SetLocalPositionAndRotation(point, rotation);
            visual.transform.localScale = Vector3.one * scale;
        }

        private static void WorldText(Transform parent, string name, string value, Vector3 point,
            Quaternion rotation, float size, Color color)
        {
            Transform marker = Group(parent, name);
            marker.SetLocalPositionAndRotation(point, rotation);
            var text = marker.gameObject.AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            text.text = value;
            text.color = color;
            text.characterSize = size;
            text.fontSize = 32;
        }

        private static void Cable(Transform parent, string name, Material material, Vector3 start, Vector3 bendA, Vector3 bendB, Vector3 end)
        {
            var line = Group(parent, name).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.widthMultiplier = .012f;
            line.numCapVertices = 4;
            line.useWorldSpace = false;
            line.positionCount = 24;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (line.positionCount - 1f);
                float s = 1f - t;
                line.SetPosition(i, s * s * s * start + 3f * s * s * t * bendA + 3f * s * t * t * bendB + t * t * t * end);
            }
        }
    }
}
