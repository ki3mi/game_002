using System;
using EcoElectry.Unity.Player;
using EcoElectry.Unity.Survival;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoElectry.Editor.Levels
{
    internal static class HorrorCorridorBuilder
    {
        private const string ScenePath = "Assets/EcoElectry/Content/Scenes/HorrorCorridorPrototype.unity";
        private const string InputPath = "Assets/ResourcePack/InputSystem_Actions.inputactions";
        private const string MusicPath = "Assets/EcoElectry/SoundTracks/music_corridor.mp3";
        private const string IntroductionPath = "Assets/EcoElectry/Content/Scenes/Level00-Introduction.unity";
        private const string AnomalyPath = "Assets/EcoElectry/Content/Prefabs/Anomalias/Anomalia01_Filamentos.prefab";
        private const string StingPath = OpeningAudio + "HorrorPrologueSting.wav";
        private const string BreakPath = OpeningAudio + "CorridorFluorescentBreak.wav";
        private const string MaterialFolder = "Assets/EcoElectry/Content/Models/HorrorCorridor/";
        private const string OpeningAudio = "Assets/EcoElectry/SoundTracks/HorrorPrologue/";

        [MenuItem("Tools/EcoElectry/Prototipos/Abrir pasillos de noche")]
        public static void OpenOrCreate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }

            BuildScene();
        }

        private static void BuildScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Transform housing = HorrorCorridorEnvironment.Build();
            Camera camera = CreateExplorer();
            HorrorCorridorImage.Build(camera);
            AddMusic(camera);
            AddPrologue(camera, housing);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("No se pudo guardar el prototipo de pasillos.");
        }

        private static void AddPrologue(Camera camera, Transform housing)
        {
            var controller = camera.transform.parent.gameObject.AddComponent<HorrorPrologue>();
            var prologue = new SerializedObject(controller);
            prologue.FindProperty("view").objectReferenceValue = camera;
            prologue.FindProperty("anomalyPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(AnomalyPath);
            prologue.FindProperty("sting").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(StingPath);
            prologue.FindProperty("revealCue").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(
                OpeningAudio + "HorrorPrologueReveal.wav");
            prologue.FindProperty("introductionScene").stringValue = IntroductionPath;
            prologue.ApplyModifiedPropertiesWithoutUndo();
            InstallExitFluorescent(controller, housing);
            ConfigureOpening(controller, housing.parent.parent);
            HorrorCorridorEnvironment.InstallEscape(housing.parent.parent, controller);
        }

        internal static void ConfigureOpening(HorrorPrologue controller, Transform building)
        {
            var data = new SerializedObject(controller);
            data.FindProperty("entranceHinge").objectReferenceValue = HorrorCorridorEnvironment.InstallEntrance(building);
            Assign("struggle", "Prologo_Estruendos");
            Assign("doorSlam", "Prologo_Puertazo");
            Assign("heartbeat", "Prologo_Pulso_Resonante");
            Assign("femaleBreath", "Prologo_Respiracion_Mujer");
            Assign("maleBreath", "Prologo_Respiracion_Varon");
            Assign("doorHiss", "Prologo_Siseo_Cerradura");
            data.ApplyModifiedPropertiesWithoutUndo();

            void Assign(string field, string clip)
            {
                string path = OpeningAudio + clip + ".wav";
                data.FindProperty(field).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(path)
                    ?? throw new InvalidOperationException("Falta audio del prólogo en " + path);
            }
        }

        internal static void InstallExitFluorescent(HorrorPrologue controller, Transform template)
        {
            var housing = UnityEngine.Object.Instantiate(template, template.parent);
            housing.name = "Fluorescente averiado del techo";
            housing.localPosition = new Vector3(0f, 3.01f, 12.98f);
            var tubeMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "FluorescentCeilingGlow.mat");
            foreach (Renderer part in housing.GetComponentsInChildren<Renderer>())
                if (part.name == "Tubo") part.sharedMaterial = tubeMaterial;

            var bulb = new GameObject("Luz del fluorescente");
            bulb.transform.SetParent(housing, false);
            bulb.transform.localPosition = new Vector3(0f, -.08f, 0f);
            bulb.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -1f, -.20f), Vector3.forward);
            Light light = bulb.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(.77f, .87f, .70f);
            light.intensity = 2.05f;
            light.range = 5.6f;
            light.spotAngle = 114f;
            light.innerSpotAngle = 70f;
            var audio = bulb.AddComponent<AudioSource>();
            audio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(BreakPath);
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 1.8f;
            audio.maxDistance = 9f;
            audio.rolloffMode = AudioRolloffMode.Linear;

            var prologue = new SerializedObject(controller);
            prologue.FindProperty("exitLight").objectReferenceValue = light;
            prologue.FindProperty("fluorescentTube").objectReferenceValue = tubeMaterial;
            prologue.FindProperty("unlitTube").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "Ceiling.mat");
            prologue.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void AddMusic(Camera camera)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
            if (clip == null)
            {
                Debug.LogWarning("No se encontró la música de los pasillos en " + MusicPath);
                return;
            }

            var source = camera.gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.playOnAwake = true;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0.32f;
        }

        private static Camera CreateExplorer()
        {
            var player = new GameObject("Explorador");
            player.transform.position = new Vector3(0f, 0.03f, 0f);
            var body = player.AddComponent<CharacterController>();
            body.height = 1.85f;
            body.center = Vector3.up * 0.925f;
            body.radius = 0.28f;
            body.skinWidth = 0.025f;
            body.stepOffset = 0.16f;
            body.minMoveDistance = 0f;

            var head = new GameObject("Camara");
            head.tag = "MainCamera";
            head.transform.SetParent(player.transform, false);
            head.transform.localPosition = Vector3.up * 1.65f;
            var camera = head.AddComponent<Camera>();
            camera.nearClipPlane = 0.04f;
            camera.farClipPlane = 55f;
            camera.fieldOfView = 67f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.05f, 0.07f);
            head.AddComponent<AudioListener>();

            var lamp = new GameObject("Linterna");
            lamp.transform.SetParent(head.transform, false);
            lamp.transform.localPosition = new Vector3(0.10f, -0.12f, 0.02f);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 11.5f;
            light.innerSpotAngle = 28f;
            light.spotAngle = 64f;
            light.color = new Color(1f, 0.86f, 0.68f);
            light.intensity = 7.4f;
            light.shadows = LightShadows.Soft;
            light.shadowNearPlane = 0.08f;
            light.shadowBias = 0.025f;
            light.shadowNormalBias = 0.08f;

            var explorer = new SerializedObject(player.AddComponent<HorrorCorridorExplorer>());
            var controls = AssetDatabase.LoadMainAssetAtPath(InputPath);
            if (controls == null) throw new InvalidOperationException("Faltan las acciones del jugador en " + InputPath);
            explorer.FindProperty("controls").objectReferenceValue = controls;
            explorer.FindProperty("view").objectReferenceValue = camera;
            explorer.FindProperty("flashlight").objectReferenceValue = light;
            explorer.ApplyModifiedPropertiesWithoutUndo();
            PortableFlashlightSetup.Configure(player, camera, SurvivalScene.FlashlightMode.Prologue);
            return camera;
        }
    }
}
