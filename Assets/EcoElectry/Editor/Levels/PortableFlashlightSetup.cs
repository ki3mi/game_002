using System;
using EcoElectry.Unity.Survival;
using UnityEditor;
using UnityEngine;

namespace EcoElectry.Editor.Levels
{
    internal static class PortableFlashlightSetup
    {
        private const string Definitions = "Assets/EcoElectry/Content/Definitions/Survival/";
        private const string PickupPath = "Assets/EcoElectry/Content/Prefabs/Survival/PF_BatteryPickup.prefab";

        internal static void Configure(GameObject player, Camera view, SurvivalScene.FlashlightMode mode,
            BatteryPickup spare = null)
        {
            var scene = player.GetComponent<SurvivalScene>() ?? player.AddComponent<SurvivalScene>();
            var serialized = new SerializedObject(scene);
            serialized.FindProperty("settings").objectReferenceValue = Load<SurvivalSettings>(Definitions + "PortableFlashlight.asset");
            serialized.FindProperty("view").objectReferenceValue = view;
            serialized.FindProperty("previewMaterial").objectReferenceValue =
                Load<Material>("Assets/EcoElectry/Content/Models/HorrorCorridor/Iron.mat");
            serialized.FindProperty("inspectionModels").objectReferenceValue =
                Load<InspectionModels>(Definitions + "InspectionModels.asset");
            serialized.FindProperty("flashlightMode").enumValueIndex = (int)mode;
            var pickups = serialized.FindProperty("pickups");
            pickups.arraySize = spare == null ? 0 : 1;
            if (spare != null) pickups.GetArrayElementAtIndex(0).objectReferenceValue = spare;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static BatteryPickup PlaceLevel02Spare(Transform room, float floor)
        {
            const string name = "Batería de repuesto · banco eléctrico";
            Transform existing = room.Find(name);
            if (existing != null) return existing.GetComponent<BatteryPickup>();

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PickupPath), room);
            instance.name = name;
            instance.transform.SetLocalPositionAndRotation(new Vector3(8.14f, floor + .905f, 37.08f),
                Quaternion.Euler(0f, -18f, 0f));
            var pickup = instance.GetComponent<BatteryPickup>();
            var serialized = new SerializedObject(pickup);
            serialized.FindProperty("pickupId").stringValue = "level02-banco-electrico";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return pickup;
        }

        private static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Falta el recurso de linterna " + path);
    }
}
