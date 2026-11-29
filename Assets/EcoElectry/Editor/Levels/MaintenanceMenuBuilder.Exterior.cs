using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoElectry.Editor.Levels
{
    internal static partial class MaintenanceMenuBuilder
    {
        [MenuItem("Tools/EcoElectry/Menú/Construir patio 3D")]
        public static void BuildExterior()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Startup || scene.isDirty || EditorApplication.isPlaying)
                throw new System.InvalidOperationException("Abre Startup y guarda sus cambios antes de montar el patio.");
            var window = GameObject.Find("Taller del menú/Sala/Ventana al patio").transform;
            var camera = GameObject.Find("Taller del menú/Cámara del taller").GetComponent<Camera>();
            BuildExterior(window, camera);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
        }

        private static void BuildExterior(Transform window, Camera camera)
        {
            if (window.Find("Patio 3D") != null) return;
            foreach (Transform child in window)
            {
                if (child.name is "Luz del patio" or "Copa del patio" or "Sombra de rama")
                    child.gameObject.SetActive(false);
            }

            camera.farClipPlane = 65f;
            camera.backgroundColor = new Color(.062f, .104f, .161f);
            var yard = Group(window, "Patio 3D");
            var grass = Finish("Patio · césped", "#293B36", .12f);
            var paving = Finish("Patio · losa", "#535E64", .19f);
            var concrete = Finish("Patio · muro", "#687579", .14f);
            var baseboard = Finish("Patio · zócalo", "#45544A", .14f);
            var roof = Finish("Patio · teja", "#3B454D", .24f);
            var frame = Finish("Patio · carpintería", "#28373C", .18f);
            var glass = Finish("Patio · ventana apagada", "#172730", .26f, .10f);
            var warmGlass = Finish("Patio · ventana encendida", "#E0B779", .30f, .53f);
            var trunk = Finish("Patio · corteza", "#373634", .12f);
            var needles = Finish("Patio · pino", "#263C40", .11f);
            var crown = Finish("Patio · ciprés", "#354A47", .12f);
            var mountains = Finish("Patio · loma", "#263848", .05f, .16f);
            var moon = Finish("Patio · luna", "#B9C4C6", .20f, .8f);

            Cube(yard, "Terreno", grass, 5, -.08f, 15, 32, .15f, 26);
            Cube(yard, "Camino central", paving, 4.1f, .006f, 10.7f, 1.75f, .025f, 16.1f);
            Cube(yard, "Borde del sendero oeste", baseboard, 3.18f, .038f, 10.7f, .09f, .075f, 16.1f);
            Cube(yard, "Borde del sendero este", baseboard, 5.02f, .038f, 10.7f, .09f, .075f, 16.1f);
            for (int i = 0; i < 11; i++)
                Cube(yard, "Junta de losa", frame, 4.1f, .022f, 3.1f + i * 1.38f, 1.72f, .006f, .022f);
            Cube(yard, "Cruce del patio", paving, 4.1f, .018f, 11.75f, 13.4f, .045f, 1.4f);

            var fence = Group(yard, "Cerco de entrada");
            for (int i = 0; i < 13; i++)
            {
                if (i >= 7 && i <= 8) continue;
                float x = -.41f + i * .57f;
                Cube(fence, "Barrote", frame, x, .61f, 7.2f, .047f, 1.22f, .047f);
                var tip = Cube(fence, "Remate", frame, x, 1.25f, 7.2f, .068f, .068f, .068f);
                tip.localRotation = Quaternion.Euler(0, 0, 45f);
            }
            foreach (float y in new[] { .40f, .97f })
            {
                Cube(fence, "Travesaño", frame, 1.31f, y, 7.2f, 3.45f, .050f, .047f);
                Cube(fence, "Travesaño", frame, 5.58f, y, 7.2f, 2.42f, .050f, .047f);
            }
            foreach (float x in new[] { 3.11f, 5.11f })
            {
                Cube(fence, "Pilar de portón", concrete, x, .69f, 7.2f, .21f, 1.38f, .25f);
                Cube(fence, "Capitel", paving, x, 1.40f, 7.20f, .27f, .10f, .29f);
            }

            var school = Group(yard, "Pabellón de aulas");
            school.localPosition = new Vector3(-1.3f, 0, 2f);
            Cube(school, "Fachada", concrete, 3.2f, 1.35f, 17.1f, 10.7f, 2.70f, 2.8f);
            Cube(school, "Zócalo exterior", baseboard, 3.2f, .33f, 15.68f, 10.7f, .66f, .11f);
            Cube(school, "Alero este", roof, 3.2f, 2.88f, 16.16f, 11.1f, .11f, 2.55f).localRotation = Quaternion.Euler(-13, 0, 0);
            Cube(school, "Alero oeste", roof, 3.2f, 2.88f, 18.04f, 11.1f, .11f, 2.55f).localRotation = Quaternion.Euler(13, 0, 0);
            Cube(school, "Canalón", frame, 3.2f, 2.58f, 14.93f, 11.02f, .066f, .13f);
            for (int i = 0; i < 7; i++)
            {
                float x = -1.15f + i * 1.41f;
                if (i == 4) continue;
                Cube(school, "Marco de aula", frame, x, 1.74f, 15.64f, 1.04f, 1.01f, .11f);
                for (int j = 0; j < 3; j++)
                {
                    var pane = i is 2 or 5 ? warmGlass : glass;
                    Cube(school, "Paño", pane, x - .301f + j * .30f, 1.74f, 15.565f, .271f, .83f, .042f);
                }
                Cube(school, "División", frame, x, 1.91f, 15.53f, .94f, .047f, .059f);
                Cube(school, "Alféizar de aula", paving, x, 1.20f, 15.51f, 1.08f, .068f, .20f);
            }
            Cube(school, "Puerta del pabellón", frame, 4.49f, .96f, 15.57f, 1.06f, 1.92f, .13f);
            Cube(school, "Peldaño", paving, 4.49f, .06f, 15.28f, 1.48f, .12f, .62f);
            Cube(school, "Marquesina", roof, 4.49f, 2.09f, 15.23f, 1.68f, .11f, .94f);
            Cube(school, "Ventana de puerta", warmGlass, 4.49f, 1.66f, 15.49f, .61f, .38f, .026f);
            var entrance = LightAt(school, "Luz ámbar de entrada", LightType.Point, new Vector3(4.49f, 1.98f, 14.91f), new Color(1f, .73f, .43f), 3.8f);
            entrance.range = 5.5f;

            var wind = Group(yard, "Copas con viento");
            var trees = new[] { new Vector3(.5f, 0, 11.3f), new Vector3(4.9f, 0, 10.7f),
                new Vector3(8.2f, 0, 12.6f), new Vector3(1.2f, 0, 14.2f), new Vector3(9.4f, 0, 15.5f) };
            for (int i = 0; i < trees.Length; i++)
            {
                Vector3 point = trees[i];
                float height = 2.7f + (i % 3) * .35f;
                Shape(yard, "Tronco", PrimitiveType.Cylinder, trunk, point + Vector3.up * (height * .48f),
                    new Vector3(.19f, height * .51f, .19f));
                var tip = Group(wind, "Copa");
                tip.localPosition = point + Vector3.up * height * .52f;
                Shape(tip, "Ramaje", PrimitiveType.Sphere, i % 2 == 0 ? needles : crown, Vector3.up * .55f,
                    new Vector3(1.24f, 2.15f + i * .04f, 1.14f));
                Shape(tip, "Rama lateral", PrimitiveType.Sphere, crown, new Vector3(i % 2 == 0 ? .45f : -.40f, .32f, -.15f),
                    new Vector3(.86f, 1.34f, .81f));
            }
            for (int i = 0; i < 9; i++)
                Shape(yard, "Loma del bosque", PrimitiveType.Sphere, mountains,
                    new Vector3(-7 + i * 3.5f, 1.1f + (i % 3) * .37f, 26 + i % 2 * 3),
                    new Vector3(7, 5.6f + (i % 4) * .65f, 9));
            Shape(yard, "Luna sobre el pabellón", PrimitiveType.Sphere, moon,
                new Vector3(9.6f, 3.77f, 30f), new Vector3(.71f, .71f, .71f));

            var figure = Group(yard, "Aparición junto al muro");
            figure.localPosition = new Vector3(2.70f, 1.80f, 3.31f);
            var cloth = Finish("Aparición · tejido negro", "#171416", .04f);
            var face = Finish("Aparición · cera", "#886E64", .12f);
            face.shader = Shader.Find("Universal Render Pipeline/Unlit");
            face.color = new Color32(136, 110, 100, 255);
            var holes = Finish("Aparición · cavidades", "#070506", .04f);
            Shape(figure, "Cuerpo inclinado", PrimitiveType.Capsule, cloth, new Vector3(.02f, -.54f, .12f),
                new Vector3(.43f, .62f, .23f)).localRotation = Quaternion.Euler(0, 0, 9f);
            Shape(figure, "Cuello", PrimitiveType.Capsule, cloth, new Vector3(.015f, -.11f, .08f),
                new Vector3(.124f, .19f, .113f));
            var mask = Group(figure, "Cabeza esquiva");
            mask.localPosition = new Vector3(-.016f, .239f, .02f);
            mask.localRotation = Quaternion.Euler(5f, -14f, -16f);
            Shape(mask, "Frente", PrimitiveType.Sphere, face, new Vector3(0, .096f, 0), new Vector3(.27f, .28f, .168f));
            Shape(mask, "Mandíbula", PrimitiveType.Sphere, face, new Vector3(.015f, -.064f, -.013f), new Vector3(.15f, .31f, .126f));
            Shape(mask, "Cuenca izquierda", PrimitiveType.Sphere, holes, new Vector3(-.059f, .093f, -.071f), new Vector3(.067f, .079f, .042f));
            Shape(mask, "Cuenca derecha", PrimitiveType.Sphere, holes, new Vector3(.066f, .107f, -.071f), new Vector3(.060f, .069f, .042f));
            Shape(mask, "Boca", PrimitiveType.Sphere, holes, new Vector3(.014f, -.065f, -.073f), new Vector3(.047f, .181f, .026f));
            figure.gameObject.SetActive(false);
        }
    }
}
