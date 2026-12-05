using UnityEngine;
using UnityEngine.InputSystem;
using EcoElectry.Unity.Bootstrap;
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
        internal float FastSprintSpeed { get; private set; }
        internal float FastCameraStrength { get; private set; } = 1f;
        internal bool IsTuning { get; private set; }

        private void Awake()
        {
            explorer = GetComponent<HorrorCorridorExplorer>();
            FastSprintSpeed = explorer.RegularSprintSpeed;
        }

        private void Start() => grips = new LocomotionLabGripStation(explorer, inspectionModels);

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (keys.f6Key.wasPressedThisFrame && !explorer.IsImageMenuOpen)
                SetTuning(!IsTuning);
            if (IsTuning) return;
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
            if (IsTuning)
            {
                DrawTuning();
                return;
            }
            if (Event.current.type == EventType.Repaint && explorer.CanReach)
            {
                GUI.Label(new Rect(24, 20, 430, 28), $"[F6] Ajustes de sprint    ·    {explorer.PlanarSpeed:F2} m/s");
                grips?.DrawPrompt();
            }
        }

        private void DrawTuning()
        {
            var panel = new Rect(20, 20, Mathf.Min(430f, Screen.width - 40f), 227);
            MaintenanceUi.DrawCaseSurface(panel);
            GUILayout.BeginArea(new Rect(panel.x + 18, panel.y + 12, panel.width - 36, panel.height - 24));
            GUILayout.Label("Ajustes de sprint", GUI.skin.box);
            GUILayout.Label($"Velocidad máxima (Alt + W)    {FastSprintSpeed:F2} m/s");
            FastSprintSpeed = GUILayout.HorizontalSlider(FastSprintSpeed,
                explorer.RegularSprintSpeed * .75f, explorer.RegularSprintSpeed * 2.5f);
            GUILayout.Space(12);
            GUILayout.Label($"Movimiento frenético de cámara    {FastCameraStrength:P0}");
            FastCameraStrength = GUILayout.HorizontalSlider(FastCameraStrength, 0f, 2f);
            if (MaintenanceUi.ReducedMotion)
                GUILayout.Label("El ajuste visual se aplica con el movimiento reducido desactivado.");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Volver a la prueba  [F6]", MaintenanceUi.ButtonStyle))
                SetTuning(false);
            GUILayout.EndArea();
        }

        private void SetTuning(bool value)
        {
            IsTuning = value;
            HorrorCorridorExplorer.SetCursorLocked(!value);
        }

        private void OnDestroy() => grips?.Dispose();
    }
}
