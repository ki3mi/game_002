using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal sealed class FirstPersonAvatar : ScriptableObject
    {
        [SerializeField] private GameObject playerPrefab;

        internal static GameObject Load() => Resources.Load<FirstPersonAvatar>("FirstPersonAvatar")?.playerPrefab;
    }
}
