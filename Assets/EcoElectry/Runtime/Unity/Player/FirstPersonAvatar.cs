using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal sealed class FirstPersonAvatar : ScriptableObject
    {
        internal enum BodyVariant
        {
            [InspectorName("Varón")] Male,
            [InspectorName("Mujer")] Female
        }

        [SerializeField, Tooltip("Personaje que cargan las escenas del proyecto.")]
        private BodyVariant defaultBody;
        [SerializeField] private GameObject playerPrefab;
        [SerializeField] private GameObject femalePrefab;
        private static BodyVariant? selectedBody;

        internal GameObject Prefab => GetPrefab(selectedBody ?? defaultBody);
        internal bool UsesFemalePrefab => femalePrefab != null && Prefab == femalePrefab;
        internal GameObject GetPrefab(BodyVariant variant) => variant == BodyVariant.Female && femalePrefab != null
            ? femalePrefab
            : playerPrefab;
        internal static void Select(BodyVariant variant) => selectedBody = variant;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSelection() => selectedBody = null;
        internal static FirstPersonAvatar Load() => Resources.Load<FirstPersonAvatar>("FirstPersonAvatar");
    }
}
