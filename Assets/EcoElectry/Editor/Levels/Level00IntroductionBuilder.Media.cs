using System.Linq;
using EcoElectry.Unity.Levels;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EcoElectry.Editor.Levels
{
    internal static partial class Level00IntroductionBuilder
    {
        private const string SharedDrawerPath = "Assets/EcoElectry/Content/Prefabs/CajonConCorrederas.prefab";

        internal static void InstallWorkshopMediaAndLighting(Transform room)
        {
            var scene = room.gameObject.scene;
            var materials = new WorkshopMaterials();
            var installation = room.Find("Luminarias conmutadas M-01");
            if (installation != null) return;
            installation = Group(scene, room, "Luminarias conmutadas M-01");
            Transform fixtures = room.Find("Iluminación");
            foreach (Transform child in fixtures)
                if (child.name.StartsWith("Fluorescente frío") || child.name is "TuboLED" or "Luz del banco" or
                    "Difusor del banco" or "Luz cálida del vídeo" or "Carcasa del fluorescente" or
                    "PosteLuz_Estacionamiento_Este" or "Farola del estacionamiento (1)")
                    child.gameObject.SetActive(false);
            Transform entrance = room.Find("Acceso");
            foreach (Transform child in entrance)
                if (child.name is "Luz conmutada de entrada" or "LuminariaSolarMural" or "LuminariaEmergencia")
                    child.gameObject.SetActive(false);
            var hum = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/EcoElectry/SoundTracks/amb_fluorescent_hum.wav");
            Material cool = Glowing("DifusorFluorescenteM01", new Color(.67f,.81f,.89f), 2.1f);
            Material warm = Glowing("DifusorLamparaM01", new Color(.96f,.74f,.46f), 2.25f);
            var lamps = new WorkshopLuminaire[5];
            lamps[0] = Tube("Fluorescente del banco", new Vector3(-2.13f,3.14f,-.32f));
            lamps[1] = Tube("Fluorescente de estantes", new Vector3(2.13f,3.14f,-.32f));
            lamps[2] = Fixture("Lámpara del televisor", new Vector3(.07f,3.02f,2.93f), "", "Difusor",
                0f, Vector3.one, 6.1f, 7.8f, new(.99f,.83f,.62f), warm);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                Vector3 post = new(side * 4.5f, .12f, -8.35f);
                post.y = GroundAt(TerrainGrid.FromRoot(RequiredChild(room.parent.parent, "Terrain")),
                    room.TransformPoint(post).x, room.TransformPoint(post).z) - room.position.y;
                lamps[i+3] = Fixture(i == 0 ? "Poste izquierdo" : "Poste derecho", post,
                    "Poste/Prefabs/PosteLuz", "Difusor", side * -90f, Vector3.one * .75f,
                    13f, 15f, new(1f,.80f,.53f), warm);
            }
            var door = new WorkshopLuminaire[2];
            for (int i = 0; i < door.Length; i++)
                door[i] = Fixture(i == 0 ? "Farol izquierdo de la puerta" : "Farol derecho de la puerta",
                    new Vector3(i == 0 ? -1.76f : 1.76f,2.38f,-4.085f),
                    "LuminariaExterior/Prefabs/LuminariaSolarMural", "Difusor", 180f, Vector3.one * 1.16f,
                    8.2f, 8.7f, new(1f,.84f,.58f), warm);
            var circuit = new SerializedObject(room.GetComponentInChildren<WorkshopBoardStation>());
            References(circuit.FindProperty("lamps"), lamps);
            References(circuit.FindProperty("doorLamps"), door);
            circuit.ApplyModifiedPropertiesWithoutUndo();

            Transform bench = room.Find("Banco de trabajo y vídeo");
            foreach (string name in new[] {"Televisor CRT", "Videocasetera VHS", "Cinta VHS del encargo"})
                bench.Find(name).gameObject.SetActive(true);
            foreach (Transform part in bench)
                if (part.name is "Frente de cajón" or "Tirador de cajón") part.gameObject.SetActive(false);
            var rack = Group(scene, room, "Banco de indumentaria", new Vector3(3.08f,0f,2.91f));
            Block(rack, "Superficie", new Vector3(0,1.043f,0), new Vector3(1.78f,.12f,.74f), materials.Wood);
            foreach (float side in new[] {-1f,1f})
                foreach (float end in new[] {-.29f,.29f})
                    Block(rack,"Pata",new Vector3(side*.79f,.60f,end),new Vector3(.07f,.8f,.07f),materials.Metal);
            var drawerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SharedDrawerPath);
            if (drawerPrefab == null) throw new System.InvalidOperationException("Falta el cajón con correderas reutilizado del prólogo.");
            var drawer = ((GameObject)PrefabUtility.InstantiatePrefab(drawerPrefab, bench)).transform;
            drawer.name = "Cajón del equipo de turno";
            drawer.SetLocalPositionAndRotation(new Vector3(-1.91f,.84f,2.84f),Quaternion.identity);
            drawer.localScale = new Vector3(.94f,1,1.04f);
            var radio = Group(scene, drawer, "Radio portátil", new Vector3(-.15f,-.049f,-.085f));
            Block(radio,"Carcasa",new Vector3(0,.027f,0),new Vector3(.098f,.054f,.157f),materials.Rubber);
            Block(radio,"Antena flexible",new Vector3(.031f,.023f,.116f),new Vector3(.011f,.015f,.12f),materials.Rubber,false);
            Block(radio,"Pantalla",new Vector3(0,.056f,.042f),new Vector3(.062f,.006f,.026f),materials.Blue,false);
            for (int i=0;i<5;i++)
                Block(radio,"Ranura del altavoz",new Vector3(0,.055f,-.042f+i*.009f),new Vector3(.066f,.005f,.003f),materials.Silver,false);
            Block(radio,"Pulsador lateral",new Vector3(-.052f,.028f,.018f),new Vector3(.014f,.025f,.044f),materials.Orange,false);

            var camera = Group(scene, drawer, "Cámara de casco", new Vector3(.13f,-.049f,-.10f));
            Block(camera,"Cuerpo",new Vector3(0,.03f,0),new Vector3(.134f,.058f,.085f),materials.Metal);
            Block(camera,"Montura del casco",new Vector3(0,.009f,.036f),new Vector3(.092f,.018f,.052f),materials.Rubber,false);
            var lens = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lens.name = "Barril del objetivo";
            lens.transform.SetParent(camera,false);
            lens.transform.SetLocalPositionAndRotation(new Vector3(.019f,.030f,-.049f),Quaternion.Euler(90,0,0));
            lens.transform.localScale = new Vector3(.05f,.018f,.05f);
            lens.GetComponent<Renderer>().sharedMaterial = materials.Rubber;
            Object.DestroyImmediate(lens.GetComponent<Collider>());
            Block(camera,"Indicador REC",new Vector3(-.044f,.047f,-.044f),new Vector3(.01f,.009f,.004f),materials.Orange,false);
            foreach (Transform moving in drawer.GetComponentsInChildren<Transform>(true))
                moving.gameObject.isStatic = false;
            var training = new SerializedObject(room.GetComponent<WorkshopTraining>());
            training.FindProperty("gearStand").objectReferenceValue = rack;
            training.FindProperty("supplyDrawer").objectReferenceValue = drawer;
            training.FindProperty("radioProp").objectReferenceValue = radio;
            training.FindProperty("cameraProp").objectReferenceValue = camera;
            training.ApplyModifiedPropertiesWithoutUndo();
            RefreshWorkshopOptics(room);
            EditorSceneManager.MarkSceneDirty(scene);

            WorkshopLuminaire Tube(string name, Vector3 point)
            {
                var result = Fixture(name, point, "LuminariaInterior/Prefabs/TuboLED", "Difusor", 0f,
                    new Vector3(1.16f,1f,2.6f), 9.2f, 8.2f, new(.86f,.95f,1f), cool, hum);
                Block(result.transform,"Canal del fluorescente",new Vector3(0,.094f,0),new Vector3(1.56f,.085f,.22f),materials.Metal,false);
                return result;
            }

            WorkshopLuminaire Fixture(string name, Vector3 point, string prefab, string lensName, float yaw, Vector3 scale,
                float power, float range, Color tint, Material luminous, AudioClip buzz = null)
            {
                Transform root = Group(scene, installation, name, point);
                Renderer diffuser;
                if (prefab.Length != 0)
                {
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(
                        "Assets/ResourcePack/" + prefab + ".prefab"), root);
                    model.transform.localRotation = Quaternion.Euler(0,yaw,0);
                    model.transform.localScale = scale;
                    foreach (Light light in model.GetComponentsInChildren<Light>()) light.enabled = false;
                    diffuser = model.GetComponentsInChildren<Renderer>().First(item=>item.name.EndsWith(lensName));
                }
                else
                {
                    Block(root,"Pantalla de acero",new Vector3(0,.053f,0),new Vector3(1.55f,.10f,.23f),materials.Metal,false);
                    diffuser = Block(root,"Difusor",Vector3.zero,new Vector3(1.42f,.035f,.17f),materials.Screen,false)
                        .GetComponent<Renderer>();
                }
                var bulb = Group(scene,root,"Haz de " + name).gameObject.AddComponent<Light>();
                bulb.transform.position = diffuser.bounds.center + Vector3.down * (prefab.StartsWith("Poste") ? .27f : .15f);
                bulb.transform.rotation = Quaternion.LookRotation(Vector3.down, room.forward);
                bulb.type = LightType.Spot;
                bulb.spotAngle = 117f;
                bulb.innerSpotAngle = 75f;
                bulb.color = tint;
                bulb.range = prefab.StartsWith("Poste") ? 15f : range;
                bulb.intensity = power;
                bulb.shadows = LightShadows.None;
                var fixture = root.gameObject.AddComponent<WorkshopLuminaire>();
                var config = new SerializedObject(fixture);
                config.FindProperty("beam").objectReferenceValue = bulb;
                config.FindProperty("diffuser").objectReferenceValue = diffuser;
                config.FindProperty("unlit").objectReferenceValue = diffuser.sharedMaterial;
                config.FindProperty("lit").objectReferenceValue = luminous;
                config.FindProperty("hum").objectReferenceValue = buzz;
                config.ApplyModifiedPropertiesWithoutUndo();
                diffuser.sharedMaterial = luminous;
                return fixture;
            }
        }

        internal static void RefreshWorkshopOptics(Transform room)
        {
            const string folder = "Assets/EcoElectry/Content/Models/Level00/";
            var tubeGlow = VisibleLens("OpticaTuboM01",new Color(1.82f,2.11f,2.55f));
            var warmGlow = VisibleLens("OpticaCalidaM01",new Color(2.8f,1.88f,.93f));
            var dormant = AssetDatabase.LoadAssetAtPath<Material>(folder + "DifusorFluorescenteM01.mat");
            var hum = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/EcoElectry/SoundTracks/amb_fluorescent_hum.wav");
            foreach (WorkshopLuminaire fixture in room.Find("Luminarias conmutadas M-01").GetComponentsInChildren<WorkshopLuminaire>())
            {
                bool tube = fixture.name.StartsWith("Fluorescente");
                var data = new SerializedObject(fixture);
                Renderer surface = (Renderer)data.FindProperty("diffuser").objectReferenceValue;
                if (tube && fixture.transform.Find("Tubo visible") == null)
                {
                    var shape = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    shape.name = "Tubo visible";
                    shape.transform.SetParent(fixture.transform,false);
                    shape.transform.SetLocalPositionAndRotation(new Vector3(0,-.024f,0),Quaternion.Euler(0,0,90));
                    shape.transform.localScale = new Vector3(.056f,.668f,.056f);
                    Object.DestroyImmediate(shape.GetComponent<Collider>());
                    surface = shape.GetComponent<Renderer>();
                    surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    data.FindProperty("diffuser").objectReferenceValue = surface;
                }
                if (tube && dormant != null)
                {
                    var original = fixture.GetComponentsInChildren<Renderer>().First(item=>item.name=="TuboLED_Difusor");
                    var unpowered = data.FindProperty("unlit");
                    if (unpowered.objectReferenceValue != null) original.sharedMaterial = (Material)unpowered.objectReferenceValue;
                }
                if (tube)
                {
                    bool west = fixture.transform.localPosition.x < 0f;
                    var beam = (Light)data.FindProperty("beam").objectReferenceValue;
                    beam.intensity = 11.2f;
                    beam.range = 8.7f;
                    beam.spotAngle = 137f;
                    beam.innerSpotAngle = 90f;
                    beam.transform.rotation = Quaternion.LookRotation(room.TransformDirection(
                        new Vector3(west ? .13f : -.26f,-1f,west ? .32f : .14f)));
                    Transform bounce = fixture.transform.Find("Rebote tenue");
                    if (bounce == null) bounce = Group(room.gameObject.scene,fixture.transform,"Rebote tenue",
                        new Vector3(west ? .50f : -.53f,-1.22f,.54f));
                    if (!bounce.TryGetComponent<Light>(out var light)) light = bounce.gameObject.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = west ? new Color(.81f,.88f,.83f) : new Color(.81f,.89f,1f);
                    light.range = 4.25f;
                    light.intensity = .78f;
                    light.shadows = LightShadows.None;
                    data.FindProperty("spill").objectReferenceValue = light;
                    if (hum != null) data.FindProperty("hum").objectReferenceValue = hum;
                }
                Material lit = tube ? tubeGlow : warmGlow;
                data.FindProperty("lit").objectReferenceValue = lit;
                data.ApplyModifiedPropertiesWithoutUndo();
                surface.sharedMaterial = lit;
                PrefabUtility.RecordPrefabInstancePropertyModifications(surface);
            }
            EditorSceneManager.MarkSceneDirty(room.gameObject.scene);

            static Material VisibleLens(string name, Color color)
            {
                string path = folder + name + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) is Material found) return found;
                var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
                material.SetColor("_BaseColor",color);
                AssetDatabase.CreateAsset(material,path);
                return material;
            }
        }

        private static Material Glowing(string name, Color tint, float intensity)
        {
            const string path = "Assets/EcoElectry/Content/Models/Level00/";
            if (AssetDatabase.LoadAssetAtPath<Material>(path + name + ".mat") is Material existing) return existing;
            var surface = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            surface.SetColor("_BaseColor",tint);
            surface.EnableKeyword("_EMISSION");
            surface.SetColor("_EmissionColor",tint * intensity);
            AssetDatabase.CreateAsset(surface,path + name + ".mat");
            return surface;
        }
    }
}
