using System;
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
        internal static void InstallWorkshopTraining(Transform room)
        {
            Type stationType = TypeCache.GetTypesDerivedFrom<WorkshopBoardStation>().Single(type => !type.IsAbstract);
            var materials = new WorkshopMaterials();
            var scene = room.gameObject.scene;
            Transform bench = room.Find("Banco de trabajo y vídeo");
            foreach (string name in new[] { "Televisor CRT", "Videocasetera VHS", "Cinta VHS del encargo" })
            {
                Transform prop = bench.Find(name);
                if (prop != null) prop.gameObject.SetActive(true);
            }

            Transform power = room.Find("Almacenamiento y electricidad");
            foreach (string name in new[] { "TableroDistribucion", "Identificación del cuadro", "Seccionador del colegio" })
            {
                Transform old = power.Find(name);
                if (old != null) old.gameObject.SetActive(false);
            }

            Transform stations = Group(scene, room, "Práctica eléctrica M-01");
            var station = (WorkshopBoardStation)stations.gameObject.AddComponent(stationType);
            Component secondary = Board("TableroDistribucion", "LUCES · INTERIOR / ENTRADA", new Vector3(-4.69f, 1.10f, -2.03f), 90f, 1.24f, 2.02f);
            Component general = Board("TableroGeneralDistrib", "DISTRIBUCIÓN GENERAL", new Vector3(-4.67f, 1.03f, -.47f), 90f, 1.2f, 2.08f);
            Component automation = Board("TableroControlAutom", "AUTOMATIZACIÓN", new Vector3(-4.56f, .20f, 1.58f), -90f, .98f, 2.49f);
            if (power.Find("Carrete de cable") is Transform reel)
                reel.localPosition = new Vector3(3.7f, .59f, -.65f);

            var circuit = new SerializedObject(station);
            circuit.FindProperty("secondary").objectReferenceValue = secondary;
            circuit.FindProperty("general").objectReferenceValue = general;
            circuit.FindProperty("automation").objectReferenceValue = automation;
            circuit.ApplyModifiedPropertiesWithoutUndo();

            Transform frame = Group(scene, room, "Espejo de indumentaria", new Vector3(4.68f, 1.44f, -2.16f));
            frame.localRotation = Quaternion.Euler(0f, -90f, 0f);
            Block(frame, "Marco de taller", Vector3.zero, new Vector3(.90f, 1.75f, .070f), materials.Metal);
            var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glass.name = "Cristal del espejo";
            glass.transform.SetParent(frame, false);
            glass.transform.SetLocalPositionAndRotation(Vector3.forward * .039f, Quaternion.Euler(0, 180, 0));
            glass.transform.localScale = new Vector3(.78f, 1.63f, 1f);
            Object.DestroyImmediate(glass.GetComponent<Collider>());
            var renderer = glass.GetComponent<Renderer>();
            renderer.sharedMaterial = materials.Silver;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mirror = frame.gameObject.AddComponent<WorkshopMirror>();
            var optics = new SerializedObject(mirror);
            optics.FindProperty("glass").objectReferenceValue = renderer;
            optics.ApplyModifiedPropertiesWithoutUndo();

            var shadow = Group(scene, room, "Silueta tras la ventana", new Vector3(3.18f, .19f, -5.75f));
            var tutorial = room.GetComponent<WorkshopTraining>() ?? room.gameObject.AddComponent<WorkshopTraining>();
            var setup = new SerializedObject(tutorial);
            setup.FindProperty("bench").objectReferenceValue = bench;
            setup.FindProperty("station").objectReferenceValue = station;
            setup.FindProperty("mirror").objectReferenceValue = mirror;
            setup.FindProperty("shadowPosition").objectReferenceValue = shadow;
            setup.FindProperty("nightCreature").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/EcoElectry/Content/Prefabs/Anomalias/Anomalia01_Filamentos.prefab");
            setup.FindProperty("practiceObject").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/ResourcePack/Interruptor/Prefabs/InterruptorTermomagnetico.prefab");
            References(setup.FindProperty("maleGear"), Gear("Male"));
            References(setup.FindProperty("femaleGear"), Gear("Female"));
            setup.ApplyModifiedPropertiesWithoutUndo();
            BindBlackRecordings(tutorial);
            InstallWorkshopMediaAndLighting(room);
            EditorSceneManager.MarkSceneDirty(scene);

            Component Board(string prefab, string label, Vector3 position, float yaw, float scale, float placardHeight)
            {
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ResourcePack/TablerosElectrico/Prefabs/{prefab}.prefab");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, stations);
                instance.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                instance.transform.localScale = Vector3.one * scale;
                var sign = Group(scene, stations, label, new Vector3(-4.63f, placardHeight, position.z));
                sign.localRotation = Quaternion.Euler(0f, -90f, 0f);
                Block(sign, "Placa esmaltada", Vector3.zero, new Vector3(.95f, .13f, .027f), materials.Green, false);
                Label(sign, Vector3.back * .017f, label, .91f, .08f, materials.Paper, .45f);
                return instance.GetComponents<MonoBehaviour>().Single(item => item.GetType().Name == "ModularBoard");
            }
        }

        internal static void BindBlackRecordings(WorkshopTraining tutorial)
        {
            const string root = "Assets/EcoElectry/SoundTracks/Level00/SrBlack";
            var data = new SerializedObject(tutorial);
            Object[] clips = AssetDatabase.FindAssets("t:AudioClip",new[]{root})
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path=>path,StringComparer.Ordinal)
                .Select(path=>(Object)AssetDatabase.LoadAssetAtPath<AudioClip>(path)).ToArray();
            References(data.FindProperty("recordings"),clips);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Object[] Gear(string suffix) => new[] { "Guantes", "Casco", "Botas" }
            .Select(name => (Object)AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/EcoElectry/Content/Characters/Prefabs/{name}{suffix}.prefab")).ToArray();

        private static void References(SerializedProperty property, Object[] items)
        {
            property.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
