using UnityEngine;
using UnityEngine.InputSystem;
using EcoElectry.Unity.Survival;

namespace EcoElectry.Unity.Player
{
    [RequireComponent(typeof(HorrorCorridorExplorer))]
    internal sealed class LocomotionLabView : MonoBehaviour
    {
        private static readonly Key[] Samples =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
            Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0
        };

        [SerializeField] private InspectionModels inspectionModels;
        private HorrorCorridorExplorer explorer;
        private LocomotionLabGripStation grips;

        private void Awake() => explorer = GetComponent<HorrorCorridorExplorer>();

        private void Start() => grips = new LocomotionLabGripStation(explorer, inspectionModels);

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (keys.vKey.wasPressedThisFrame) explorer.TogglePerspective();
            if (!explorer.CanReach || grips == null) return;
            for (int i = 0; i < Samples.Length; i++)
            {
                if (!keys[Samples[i]].wasPressedThisFrame) continue;
                grips.Select(i);
                break;
            }
            grips.Tick(keys.eKey.wasPressedThisFrame);
        }

        private void OnGUI()
        {
            if (Event.current.type == EventType.Repaint && explorer.CanReach)
                grips?.DrawPrompt();
        }

        private void OnDestroy() => grips?.Dispose();
    }
}
