using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal sealed class FirstPersonAvatar : ScriptableObject
    {
        private enum BodyVariant
        {
            [InspectorName("Varón")] Male,
            [InspectorName("Mujer")] Female
        }

        [SerializeField, Tooltip("Personaje que cargan las escenas del proyecto.")]
        private BodyVariant defaultBody;
        [SerializeField] private GameObject playerPrefab;
        [SerializeField] private GameObject femalePrefab;

        internal GameObject Prefab => defaultBody == BodyVariant.Female ? femalePrefab : playerPrefab;
        internal static FirstPersonAvatar Load() => Resources.Load<FirstPersonAvatar>("FirstPersonAvatar");
    }
}
