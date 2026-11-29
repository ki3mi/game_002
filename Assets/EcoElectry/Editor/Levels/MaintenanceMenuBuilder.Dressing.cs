using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoElectry.Editor.Levels
{
    internal static partial class MaintenanceMenuBuilder
    {
        private const string WorkshopArt = "Assets/EcoElectry/Content/UI/WorkshopArt/";
        private const string WorkshopMeshes = WorkshopArt + "Modelos.asset";

        [MenuItem("Tools/EcoElectry/Menú/Vestir taller y montar apariciones")]
        public static void DressCurrentWorkshop()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Startup || scene.isDirty || EditorApplication.isPlaying)
                throw new System.InvalidOperationException("Abre Startup y guarda la escena antes de vestir el taller.");
            var set = GameObject.Find("Taller del menú");
            if (set == null) throw new System.InvalidOperationException("Falta el taller de Startup.");
            DressWorkshop(set.transform);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void DressWorkshop(Transform set)
        {
            if (set.Find("Estación de mantenimiento") != null) return;
            var yard = set.Find("Sala/Ventana al patio/Patio 3D");
            var faceShader = AssetDatabase.LoadAssetAtPath<Shader>(WorkshopArt + "FaceProjection.shader");
            var spectral = LoadPortrait("Espectral.png");
            var jaw = LoadPortrait("Mandibula.png");
            if (yard == null || faceShader == null || spectral == null || jaw == null)
                throw new System.InvalidOperationException("Falta el patio 3D o las texturas de las apariciones.");
            var original = yard.Find("Aparición junto al muro");
            if (original != null) original.gameObject.SetActive(false);
            var cast = Group(yard, "Figuras de señal");
            MakeFigure(cast, "Espectral", faceShader, spectral, new Rect(386, 19, 216, 264), false);
            MakeFigure(cast, "Mandíbula", faceShader, jaw, new Rect(166, 88, 194, 429), true);

            var room = Group(set, "Estación de mantenimiento");
            var enamel = Finish("Taller · esmalte verde", "#52665C", .26f);
            var trim = Finish("Taller · canto de acero", "#6F8178", .36f);
            var rubber = Finish("Taller · goma", "#2B3432", .15f);
            var ceramic = Finish("Taller · cerámica clara", "#C4B69A", .26f);
            var copper = Finish("Taller · cobre mate", "#A36843", .44f);
            var red = Finish("Taller · aislante rojo", "#854D3B", .28f);
            var yellow = Finish("Taller · aislante ocre", "#C0A063", .20f);
            var wood = Finish("Madera del banco", "#967553", .24f);

            var cabinet = Group(room, "Armario de repuestos con estantería");
            Cube(cabinet, "Cuerpo del armario", enamel, -.88f, 1.38f, 1.54f, .83f, 2.06f, .48f);
            Cube(cabinet, "Hueco de baldas", rubber, -.88f, 1.91f, 1.29f, .76f, .85f, .045f);
            for (int i = 0; i < 3; i++)
                Cube(cabinet, "Balda metálica", trim, -.88f, 1.48f + .39f * i, 1.16f, .85f, .044f, .39f);
            for (int i = 0; i < 2; i++)
            {
                float x = -1.08f + .39f * i;
                Cube(cabinet, "Puerta baja", enamel, x, .92f, 1.26f, .37f, 1.02f, .06f);
                Cube(cabinet, "Tirador", trim, x + (i == 0 ? .135f : -.135f), 1f, 1.203f, .037f, .15f, .053f);
                Cube(cabinet, "Etiqueta de inventario", ceramic, x, 1.27f, 1.221f, .155f, .049f, .014f);
                Cube(cabinet, "Caja de bornes", i == 0 ? rubber : red, x, 1.58f, 1.20f, .28f, .15f, .29f);
                Cube(cabinet, "Etiqueta de caja", ceramic, x, 1.59f, 1.047f, .125f, .031f, .012f);
            }
            for (int i = 0; i < 4; i++)
                Cube(cabinet, "Archivador de planos", i % 2 == 0 ? red : yellow,
                    -1.14f + i * .132f, 2.01f, 1.10f, .092f, .25f - i * .018f, .24f)
                    .localRotation = Quaternion.Euler(0, -3 + i * 3, i == 3 ? -8 : 0);
            var extinguisher = Group(room, "Extintor junto al banco");
            Shape(extinguisher, "Cilindro", PrimitiveType.Capsule, red, new Vector3(-.20f, .44f, 1.43f),
                new Vector3(.19f, .36f, .18f));
            Cube(extinguisher, "Etiqueta", ceramic, -.20f, .48f, 1.336f, .091f, .11f, .012f);
            Cube(extinguisher, "Palanca", rubber, -.19f, .81f, 1.42f, .137f, .036f, .069f);
            Cable(extinguisher, "Manguera", rubber, new Vector3(-.15f, .80f, 1.43f),
                new Vector3(.04f, .76f, 1.43f), new Vector3(.04f, .46f, 1.40f), new Vector3(-.09f, .56f, 1.36f));

            var bench = Group(room, "Accesorios del banco");
            Cube(bench, "Bandeja baja", enamel, -.42f, 1.011f, .37f, .51f, .043f, .37f);
            foreach (float x in new[] {-.65f, -.19f})
                Cube(bench, "Reborde de bandeja", trim, x, 1.049f, .37f, .032f, .055f, .36f);
            for (int i = 0; i < 4; i++)
                Shape(bench, "Fusible de cerámica", PrimitiveType.Cylinder, ceramic,
                    new Vector3(-.59f + i * .104f, 1.060f, .338f), new Vector3(.049f, .067f, .049f))
                    .localRotation = Quaternion.Euler(90, 18 - i * 13, 0);
            Spool(bench, new Vector3(-.31f, 1.072f, .80f), rubber, copper);
            Spool(bench, new Vector3(-.57f, 1.055f, .79f), enamel, yellow, .79f);
            Cube(bench, "Rollo de cinta", rubber, .22f, 1.026f, -.07f, .118f, .057f, .107f)
                .localRotation = Quaternion.Euler(0, 28, 0);
            Cube(bench, "Taburete · asiento", wood, -.35f, .46f, -.61f, .37f, .074f, .32f);
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Cube(bench, "Taburete · pata", enamel, -.35f + x * .136f, .22f, -.61f + z * .105f, .040f, .44f, .040f);

            DressTraces(set);
        }

        private static void DressTraces(Transform set)
        {
            var traces = Group(set, "Huellas de interferencia");
            var dry = StainMaterial("Rastro oscuro", new Color32(59, 13, 13, 255));
            var wet = StainMaterial("Rastro rojo", new Color32(103, 22, 19, 255));
            Spot(traces, "Mancha sobre el banco", new Vector3(.24f, .982f, -.17f), new Vector2(.49f, .23f), Quaternion.Euler(90, 0, 4), dry, 9);
            Spot(traces, "Mancha entre herramientas", new Vector3(1.33f, 1.001f, .27f), new Vector2(.46f, .30f), Quaternion.Euler(90, 0, -8), wet, 33);
            Spot(traces, "Rastro en el borde", new Vector3(.85f, .899f, -.323f), new Vector2(.41f, .073f), Quaternion.identity, wet, 12);
            Spot(traces, "Rastro bajo la ventana", new Vector3(2.22f, 1.531f, 1.760f), new Vector2(.35f, .153f), Quaternion.identity, dry, 58);
            for (int i = 0; i < 5; i++)
                Spot(traces, "Goteo en pared " + i, new Vector3(1.96f + i * .107f, 1.415f - (i % 3) * .017f, 1.757f),
                    new Vector2(.016f + i * .002f, .077f + (i % 3) * .039f), Quaternion.Euler(0, 0, i - 2), wet, 83 + i);
            for (int i = 0; i < 7; i++)
                Spot(traces, "Gota sobre la mesa " + i, new Vector3(.65f + i * .101f, .982f, -.18f + (i % 4) * .046f),
                    new Vector2(.012f + i * .0021f, .021f - i * .0014f), Quaternion.Euler(90, 0, i * 13), wet, 113 + i);
            Spot(traces, "Rastro en yeso", new Vector3(2.86f, 2.0f, 1.893f), new Vector2(.13f, .42f), Quaternion.identity, wet, 45);
            var sidelight = LightAt(traces, "Reflejo rojo de la emergencia", LightType.Point, new Vector3(2.65f, 1.42f, 1.24f),
                new Color(1f, .14f, .09f), 2f);
            sidelight.range = 2.2f;
            traces.gameObject.SetActive(false);
        }

        private static void Spool(Transform parent, Vector3 center, Material shell, Material cable, float scale = 1f)
        {
            Shape(parent, "Bobina de cable", PrimitiveType.Cylinder, cable, center, new Vector3(.138f, .077f, .138f) * scale);
            foreach (float y in new[] { -.074f, .073f })
                Shape(parent, "Llanta de bobina", PrimitiveType.Cylinder, shell, center + Vector3.up * (y * scale),
                    new Vector3(.176f, .013f, .176f) * scale);
        }

        private static Texture2D LoadPortrait(string file)
        {
            string path = WorkshopArt + file;
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void MakeFigure(Transform parent, string variant, Shader shader, Texture2D texture, Rect crop, bool longJaw)
        {
            var figure = Group(parent, variant);
            var shadow = Finish("Aparición · sombra corporal", "#231A19", .15f);
            var tendon = Finish("Aparición · tendón", "#4C3732", .17f);
            var dark = Finish("Rostro · " + variant, "#191011", .05f);
            dark.shader = shader;
            dark.SetTexture("_BaseMap", texture);
            dark.SetColor("_EdgeColor", new Color(.026f, .015f, .014f));
            dark.SetFloat("_Exposure", longJaw ? 1.16f : 1.0f);
            EditorUtility.SetDirty(dark);
            Shape(figure, "Pelvis inclinada", PrimitiveType.Sphere, shadow, new Vector3(0f, .96f, .025f),
                new Vector3(.30f, .29f, .17f)).localRotation = Quaternion.Euler(0, 0, 8);
            Shape(figure, "Caja torácica", PrimitiveType.Sphere, shadow, new Vector3(-.035f, 1.44f, .043f),
                new Vector3(longJaw ? .28f : .36f, .62f, .21f)).localRotation = Quaternion.Euler(10, 0, -8);
            Segment(figure, "Espalda arqueada", shadow, new Vector3(0f,.95f,.06f), new Vector3(-.09f,1.79f,.12f), .115f);
            Segment(figure, "Cuello", shadow, new Vector3(-.05f,1.62f,.10f), new Vector3(-.045f,longJaw ? 2.06f : 1.90f,.045f), .102f);
            for (int side = -1; side <= 1; side += 2)
            {
                float lift = side < 0 ? .08f : -.045f;
                var shoulder = new Vector3(side * .174f, 1.64f + lift, .018f);
                var elbow = new Vector3(side * .275f, 1.17f + lift, .096f);
                var wrist = new Vector3(side * (longJaw ? .325f : .29f), .75f + lift, -.095f);
                Segment(figure, "Brazo", shadow, shoulder, elbow, .112f);
                Segment(figure, "Antebrazo", tendon, elbow, wrist, .065f);
                for (int finger = 0; finger < 3; finger++)
                    Segment(figure, "Dedo", shadow, wrist + Vector3.right * ((finger - 1) * .024f),
                        wrist + new Vector3((finger - 1) * .041f, -.135f + finger * .016f, -.035f), .025f);
                Vector3 knee = new(side * .10f, .46f, -.028f + lift);
                Segment(figure, "Muslo", shadow, new Vector3(side * .096f, .99f, .05f), knee, .121f);
                Segment(figure, "Pierna", tendon, knee, new Vector3(side * .135f, .07f, .10f), .075f);
            }
            var head = Group(figure, "Rostro con relieve");
            head.localPosition = new Vector3(-.046f, longJaw ? 2.02f : 1.93f, -.092f);
            head.localRotation = Quaternion.Euler(3, 0, longJaw ? -10 : 7);
            MeshRendererFor(head, dark, HeadMesh(texture, crop, variant, longJaw));
            figure.gameObject.SetActive(false);
        }

        private static void Segment(Transform parent, string name, Material material, Vector3 a, Vector3 b, float width)
        {
            Vector3 axis = b - a;
            Shape(parent, name, PrimitiveType.Sphere, material, (a + b) * .5f, new Vector3(width, axis.magnitude + width, width))
                .localRotation = Quaternion.FromToRotation(Vector3.up, axis);
        }

        private static Mesh HeadMesh(Texture2D image, Rect crop, string label, bool longJaw)
        {
            const int rings = 19, slices = 40;
            var vertices = new Vector3[rings * (slices + 1)];
            var uv = new Vector2[vertices.Length];
            var color = new Color[vertices.Length];
            var indices = new int[(rings - 1) * slices * 6];
            int index = 0;
            for (int row = 0; row < rings; row++)
            {
                float t = row / (rings - 1f);
                float bell = Mathf.Pow(Mathf.Max(.03f, Mathf.Sin(Mathf.PI * t)), .42f);
                float width = Mathf.Lerp(longJaw ? .52f : .69f, 1.10f, Mathf.SmoothStep(0, 1, t));
                for (int side = 0; side <= slices; side++)
                {
                    int i = row * (slices + 1) + side;
                    float angle = Mathf.PI * 2f * side / slices;
                    float x = Mathf.Sin(angle);
                    float front = Mathf.Cos(angle);
                    vertices[i] = new Vector3(x * .198f * width * bell + Mathf.Sin(t * 3.4f) * .015f,
                        (t - .41f) * (longJaw ? .60f : .47f), -front * .126f * bell - .035f * Mathf.Sin(Mathf.PI * t));
                    uv[i] = new Vector2((crop.xMin + crop.width * (.5f + .48f * x * bell)) / image.width,
                        1f - (crop.yMax - crop.height * t) / image.height);
                    float weight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, .67f, front));
                    weight *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0f, .14f, t));
                    weight *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1f, .87f, t));
                    color[i] = new Color(1, 1, 1, weight);
                    if (row == rings - 1 || side == slices) continue;
                    int upper = i + slices + 1;
                    indices[index++] = i;
                    indices[index++] = upper;
                    indices[index++] = i + 1;
                    indices[index++] = i + 1;
                    indices[index++] = upper;
                    indices[index++] = upper + 1;
                }
            }
            var mesh = new Mesh { name = "Relieve · " + label, vertices = vertices, uv = uv, colors = color, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Material StainMaterial(string name, Color color)
        {
            var material = Finish(name, "#210706", .2f);
            material.shader = Shader.Find("Universal Render Pipeline/Unlit");
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Spot(Transform parent, string name, Vector3 center, Vector2 size, Quaternion rotation, Material material, int seed)
        {
            var item = Group(parent, name);
            item.SetLocalPositionAndRotation(center, rotation);
            const int count = 57;
            var points = new Vector3[count + 1];
            var tris = new int[3 * count];
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                float spread = .72f + .16f * Mathf.Sin(angle * 3f + seed)
                    + .09f * Mathf.Sin(angle * 6f - seed * .13f)
                    + .07f * Mathf.Sin(angle * 11f + seed * .51f);
                points[i + 1] = new Vector3(Mathf.Cos(angle) * size.x * spread, Mathf.Sin(angle) * size.y * spread);
                tris[3 * i + 1] = (i + 1) % count + 1;
                tris[3 * i + 2] = i + 1;
            }
            var mesh = new Mesh { name = name, vertices = points, triangles = tris };
            mesh.RecalculateNormals();
            MeshRendererFor(item, material, mesh);
        }

        private static void MeshRendererFor(Transform item, Material material, Mesh mesh)
        {
            Mesh stored = null;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(WorkshopMeshes))
                if (asset is Mesh existing && existing.name == mesh.name) stored = existing;
            if (stored == null)
            {
                stored = mesh;
                if (System.IO.File.Exists(WorkshopMeshes)) AssetDatabase.AddObjectToAsset(mesh, WorkshopMeshes);
                else AssetDatabase.CreateAsset(mesh, WorkshopMeshes);
            }
            else
            {
                EditorUtility.CopySerialized(mesh, stored);
                EditorUtility.SetDirty(stored);
                Object.DestroyImmediate(mesh);
            }
            item.gameObject.AddComponent<MeshFilter>().sharedMesh = stored;
            item.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
