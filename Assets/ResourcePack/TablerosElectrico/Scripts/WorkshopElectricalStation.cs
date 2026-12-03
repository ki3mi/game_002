using System;
using EcoElectry.Unity.Levels;
using Interruptores;
using UnityEngine;

namespace TablerosEnergia
{
    public sealed class WorkshopElectricalStation : WorkshopBoardStation
    {
        [SerializeField] private ModularBoard secondary, general, automation;
        [SerializeField] private WorkshopLuminaire[] lamps;
        [SerializeField] private WorkshopLuminaire[] doorLamps;
        private static readonly string[] BranchIds = { "TGD_Fila2_01", "TGD_Fila2_02", "TGD_Fila2_03", "TGD_Fila2_04", "TGD_Fila2_05" };
        private static readonly string[] BranchNames = { "Fluorescente del banco", "Fluorescente de estantes", "Lámpara del VHS", "Poste izquierdo", "Poste derecho" };
        private readonly BoardSlot[] branches = new BoardSlot[5];
        private BoardSlot interior, exterior, practice;
        private BoardDoorInteractable practiceDoor;
        private GameObject placementGhost;
        private Transform switchPlate;
        private InterruptorInteractivo wallSwitch;
        private Material placementMaterial;
        private int opened;
        private bool testedInteriorOff, testedExteriorOff, observedGeneral, observedAutomation;

        public override Transform Cabinet(int index) => (index == 0 ? secondary : index == 1 ? general : automation).transform;
        public override bool Observed(int index) => index == 0 ? (opened & 1) != 0 : index == 1 ? observedGeneral : observedAutomation;
        public override bool CircuitsTested => testedInteriorOff && testedExteriorOff && interior.IsEnergized && exterior.IsEnergized;
        private bool WallLighting => wallSwitch == null || wallSwitch.IsOn;
        public override bool InteriorLit => WallLighting && (interior == null || (interior.IsEnergized &&
            (branches[0].IsEnergized || branches[1].IsEnergized || branches[2].IsEnergized)));
        public override bool TrainingModuleInstalled => practice != null && practice.IsOccupied;
        public override bool PracticeIsolated => !secondary.IsBusEnergized;

        private void Start()
        {
            practice = secondary.FindSlot("TD_Circuito_03");
            practiceDoor = secondary.GetComponentInChildren<BoardDoorInteractable>(true);
            foreach (ModularBoard board in new[] { secondary, general, automation })
            {
                foreach (BoardSlot slot in board.Slots)
                {
                    if (slot == practice || (board == secondary && slot.Role == BoardSlotRole.Load &&
                        slot.SlotId != "TD_Circuito_01" && slot.SlotId != "TD_Circuito_02")) continue;
                    if (board == general && slot.Role != BoardSlotRole.Main && slot.Role != BoardSlotRole.Terminals &&
                        slot.SlotId != "TGD_AREAS" && slot.SlotId != "TGD_AUTOM" && Array.IndexOf(BranchIds, slot.SlotId) < 0) continue;
                    if (slot.TryInstall(slot.AcceptedPart) == InstallResult.Installed)
                    {
                        slot.SwitchControl?.SetState(true);
                        slot.InstalledObject.GetComponentInChildren<ContactorDevice>(true)?.SetControlSignal(true);
                        if (board == general && Array.IndexOf(BranchIds, slot.SlotId) < 0 &&
                            slot.Role != BoardSlotRole.Terminals && slot.Role != BoardSlotRole.Main)
                            HideInternalControl(slot);
                    }
                }
                foreach (BoardDoorInteractable door in board.GetComponentsInChildren<BoardDoorInteractable>())
                    door.SetOpen(false);
            }
            general.SetExternalSupply(true, true);
            secondary.ConnectFeed(general, "TGD_AREAS");
            automation.ConnectFeed(general, "TGD_AUTOM");
            interior = secondary.FindSlot("TD_Circuito_01");
            exterior = secondary.FindSlot("TD_Circuito_02");
            for (int i = 0; i < branches.Length; i++) branches[i] = general.FindSlot(BranchIds[i]);
            EnergyGridRegistry.Instance.Changed += ApplyCircuits;
            ApplyCircuits();
        }

        private void OnDestroy()
        {
            if (EnergyGridRegistry.Instance != null) EnergyGridRegistry.Instance.Changed -= ApplyCircuits;
            if (wallSwitch != null) wallSwitch.OnStateChanged.RemoveListener(OnWallLighting);
            if (placementMaterial != null) Destroy(placementMaterial);
        }

        public override void BindWallSwitch(Transform wall)
        {
            switchPlate = wall;
            if (wall == null) return;
            wallSwitch = wall.GetComponentInChildren<InterruptorInteractivo>(true);
            if (wallSwitch == null) return;
            wallSwitch.enabled = true;
            wallSwitch.SetState(true);
            wallSwitch.OnStateChanged.AddListener(OnWallLighting);
            ApplyCircuits();
        }

        private void OnWallLighting(bool _) => ApplyCircuits();

        public override void PreviewPlacement(Collider target, bool equipped)
        {
            bool aiming = equipped && target != null && practice != null && !practice.IsOccupied &&
                (practiceDoor == null || practiceDoor.IsOpen) &&
                target.GetComponentInParent<ModularBoard>() == secondary &&
                target.GetComponentInParent<BoardDoorInteractable>() == null;
            if (aiming && placementGhost == null) CreatePlacementGhost();
            if (placementGhost == null) return;
            if (placementGhost.activeSelf != aiming) placementGhost.SetActive(aiming);
            if (aiming) placementMaterial.SetColor("_BaseColor", PracticeIsolated
                ? new Color(.46f, .82f, .60f, .58f) : new Color(.96f, .57f, .24f, .55f));
        }

        private void CreatePlacementGhost()
        {
            GameObject prefab = practice.ComponentPrefab;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (prefab == null || shader == null) return;
            placementMaterial = new Material(shader) { renderQueue = 3001 };
            placementMaterial.SetFloat("_Surface", 1f);
            placementMaterial.SetFloat("_ZWrite", 0f);
            placementMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            placementMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            placementMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            placementGhost = new GameObject("Previsualización del interruptor");
            placementGhost.transform.SetParent(practice.transform, false);
            Transform source = prefab.transform;
            placementGhost.transform.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            placementGhost.transform.localScale = source.localScale;
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null || !filter.TryGetComponent(out MeshRenderer original) || !original.enabled) continue;
                var part = new GameObject(filter.name);
                part.transform.SetParent(placementGhost.transform, false);
                part.transform.SetLocalPositionAndRotation(source.InverseTransformPoint(filter.transform.position),
                    Quaternion.Inverse(source.rotation) * filter.transform.rotation);
                part.transform.localScale = new Vector3(
                    filter.transform.lossyScale.x / source.lossyScale.x,
                    filter.transform.lossyScale.y / source.lossyScale.y,
                    filter.transform.lossyScale.z / source.lossyScale.z);
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var visual = part.AddComponent<MeshRenderer>();
                var materials = new Material[filter.sharedMesh.subMeshCount];
                Array.Fill(materials, placementMaterial);
                visual.sharedMaterials = materials;
                visual.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void ApplyCircuits()
        {
            if (interior == null || exterior == null) return;
            for (int i = 0; i < lamps.Length && i < branches.Length; i++)
                lamps[i].SetPower(branches[i].IsEnergized && (i < 3 ? interior.IsEnergized && WallLighting : exterior.IsEnergized));
            for (int i = 0; i < doorLamps.Length; i++)
                doorLamps[i].SetPower(exterior.IsEnergized && branches[3 + i].IsEnergized);
        }

        private static void HideInternalControl(BoardSlot slot)
        {
            foreach (Renderer visual in slot.InstalledObject.GetComponentsInChildren<Renderer>())
                visual.enabled = false;
            foreach (Collider collider in slot.GetComponentsInChildren<Collider>())
                collider.enabled = false;
        }

        public override bool TryAction(Collider target, WorkshopTraining tutorial, out string prompt, out Action action)
        {
            prompt = null;
            action = null;
            if (wallSwitch != null && target.transform.IsChildOf(switchPlate))
            {
                prompt = wallSwitch.IsOn ? "Apagar luces del garito" : "Encender luces del garito";
                action = wallSwitch.ToggleState;
                return true;
            }
            ModularBoard board = target.GetComponentInParent<ModularBoard>();
            if (board != secondary && board != general && board != automation) return false;
            if (board == null) return false;
            if (target.GetComponentInParent<BoardDoorInteractable>() is BoardDoorInteractable door)
            {
                prompt = door.IsOpen ? "Cerrar tablero" : "Abrir tablero";
                action = () =>
                {
                    door.Toggle();
                    EcoElectry.Unity.GameplayAudio.PlayDoor(door.transform);
                    if (!door.IsOpen) return;
                    if (board == secondary) opened |= 1;
                    if (board == general) observedGeneral = true;
                    if (board == automation) observedAutomation = true;
                };
                return true;
            }
            BoardSlot slot = target.GetComponentInParent<BoardSlot>();
            if (slot == null) return false;
            if (slot == practice)
            {
                bool ready = tutorial.HasReadyModule;
                bool cut = !secondary.IsBusEnergized;
                prompt = slot.IsOccupied ? "Retirar módulo de práctica" : "Anclar el interruptor de práctica";
                if (!cut) { prompt = "Baja el diferencial del tablero del garito"; return true; }
                if (!ready && !slot.IsOccupied) { prompt = "Abre el estuche y prepara el interruptor"; return true; }
                action = () =>
                {
                    if (secondary.IsBusEnergized) return;
                    if (slot.IsOccupied)
                    {
                        if (tutorial.ReturnPracticeModule() && !slot.TryRemove(out _)) tutorial.UsePracticeModule();
                    }
                    else if (tutorial.HasReadyModule && slot.TryInstall(BoardPartKind.Breaker) == InstallResult.Installed)
                        tutorial.UsePracticeModule();
                };
                return true;
            }
            if (target.GetComponentInParent<DifferentialTestButton>() is DifferentialTestButton test)
            {
                prompt = "Probar el diferencial";
                action = () => test.TryTest();
                return true;
            }
            if (slot.InstalledObject != null && slot.InstalledObject.GetComponentInChildren<ContactorDevice>(true) is ContactorDevice contactor)
            {
                prompt = "Cambiar señal del contactor";
                action = contactor.ToggleControlSignal;
                return true;
            }
            int branch = Array.IndexOf(branches, slot);
            string label = branch >= 0 ? BranchNames[branch] : slot == interior ? "Luces interiores" :
                slot == exterior ? "Luces de la entrada" : slot.DisplayName;
            if (slot.SwitchControl == null)
            {
                prompt = label;
                return true;
            }
            prompt = label + (slot.RequestedOn ? " · cortar" : " · restablecer");
            action = () =>
            {
                slot.SwitchControl.ToggleState();
                if (slot == interior && !slot.RequestedOn) testedInteriorOff = true;
                if (slot == exterior && !slot.RequestedOn) testedExteriorOff = true;
                tutorial.RecordWorkshopEvent(label + (slot.RequestedOn ? " restablecido" : " cortado"));
            };
            return true;
        }
    }
}
