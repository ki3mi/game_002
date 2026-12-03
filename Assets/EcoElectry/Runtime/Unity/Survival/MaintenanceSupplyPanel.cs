using EcoElectry.Unity.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EcoElectry.Unity.Survival
{
    [DisallowMultipleComponent]
    public sealed class MaintenanceSupplyPanel : MonoBehaviour
    {
        [SerializeField] private Collider panel;
        [SerializeField] private Transform lever;
        [SerializeField] private HorrorCorridorExplorer explorer;
        [SerializeField] private Camera view;
        [SerializeField] private string schoolScene;

        private bool aimed;
        internal string SchoolScene => schoolScene;
        private GUIStyle style;

        private void Start() => ShowSwitchPosition();

        private void Update()
        {
            aimed = explorer.isActiveAndEnabled && !explorer.IsImageMenuOpen &&
                Cursor.lockState == CursorLockMode.Locked && explorer.TryAimHit(
                    view.ViewportPointToRay(new Vector3(.5f, .5f)), 2.4f,
                    QueryTriggerInteraction.Ignore, out RaycastHit hit) && hit.collider == panel;
            if (!aimed || Keyboard.current?.eKey.wasPressedThisFrame != true) return;
            Operate();
        }

        private void Operate()
        {
            if (!SurvivalRun.SupplyCut)
            {
                SurvivalRun.CutSupply();
                ShowSwitchPosition();
                return;
            }
        }

        private void ShowSwitchPosition() => lever.localRotation = Quaternion.Euler(SurvivalRun.SupplyCut ? -32 : 32, 0, 0);

        private void OnGUI()
        {
            if (!aimed) return;
            style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, wordWrap = true };
            var area = new Rect((Screen.width - 405) * .5f, Screen.height * .5f + 23, 405, 60);
            Color previous = GUI.color;
            GUI.color = new Color(.046f, .077f, .091f, .96f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(area, SurvivalRun.SupplyCut
                ? "Suministro cortado. Dirígete a la entrada principal."
                : "Aísla el circuito antes de desmontar o medir.\nE   Cortar suministro del colegio", style);
        }
    }
}
