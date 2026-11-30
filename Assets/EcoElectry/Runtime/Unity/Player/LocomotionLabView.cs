using UnityEngine;
using UnityEngine.InputSystem;

namespace EcoElectry.Unity.Player
{
    [RequireComponent(typeof(HorrorCorridorExplorer))]
    internal sealed class LocomotionLabView : MonoBehaviour
    {
        private HorrorCorridorExplorer explorer;

        private void Awake() => explorer = GetComponent<HorrorCorridorExplorer>();

        private void Update()
        {
            if (Keyboard.current?.vKey.wasPressedThisFrame == true) explorer.TogglePerspective();
        }
    }
}
