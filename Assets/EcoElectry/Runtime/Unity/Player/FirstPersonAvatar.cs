using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal sealed class FirstPersonAvatar : ScriptableObject
    {
        [SerializeField] private GameObject playerPrefab;

        internal GameObject Prefab => playerPrefab;
        internal static FirstPersonAvatar Load() => Resources.Load<FirstPersonAvatar>("FirstPersonAvatar");
    }
}
