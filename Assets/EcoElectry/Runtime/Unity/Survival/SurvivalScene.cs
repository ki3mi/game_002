using EcoElectry.Application.Survival;
using EcoElectry.Domain.Survival;
using EcoElectry.Unity.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace EcoElectry.Unity.Survival
{
    [DefaultExecutionOrder(5)]
    [DisallowMultipleComponent, RequireComponent(typeof(HorrorCorridorExplorer))]
    public sealed partial class SurvivalScene : MonoBehaviour
    {
        public enum FlashlightMode { Survival, Prologue, CampaignEquipment }

        [SerializeField] private SurvivalSettings settings = null;
        [SerializeField] private Camera view = null;
        [SerializeField] private Material previewMaterial = null;
        [SerializeField] private InspectionModels inspectionModels = null;
        [SerializeField] private BatteryPickup[] pickups = System.Array.Empty<BatteryPickup>();
        [SerializeField] private string continuationScene = "";
        [SerializeField] private bool directEntrySupplyCut;
        [SerializeField] private FlashlightMode flashlightMode;
        [SerializeField, Min(.1f)] private float reach = 2.3f;

        private HorrorCorridorExplorer explorer;
        private SurvivalSession session;
        private FearRules fearRules;
        private InspectionPreview preview;
        private BatteryCase openCase;
        private BatteryCase aimedCase;
        private BatteryPickup aimedBattery;
        private BatteryCell selectedCell;
        private MeterProbe? heldProbe;
        private bool manualOpen;
        private bool paused;
        private float previousTimeScale;
        private bool loading;
        private string message = "";
        private float messageUntil;
        private bool tutorialMode;
        private bool tutorialStarted;
        private bool equipped = true;
        private bool flashlightHeld = true;
        private bool workshopCameraEquipped;
        private bool externalMenu;
        private bool tutorialTasks;
        private bool tutorialMounted;
        private bool tutorialLightTried;
        private GameObject workshopFlashlight;
        private bool aimedFlashlight;
        private int closedWorkshopInspectionAt = -1;
        private string inspectedPart;
        private string aimedPart;
        private Levels.WorkshopTraining fieldEquipment;
        private Levels.Level01Maintenance corridorMaintenance;

        internal bool IsReady => isActiveAndEnabled && explorer != null && explorer.isActiveAndEnabled && session != null;
        internal bool BlocksExplorerInput => IsReady && (externalMenu || paused || loading || session.IsDefeated || Inspecting);
        internal bool UsesPauseMenu => IsReady && flashlightMode != FlashlightMode.Prologue;
        internal bool IsPaused => paused;
        internal Transform UncollectedFlashlight => !equipped && workshopFlashlight != null ? workshopFlashlight.transform : null;
        internal bool WorkshopLightOn => WorkshopFlashlightHeld && session?.HasBeam == true;
        internal bool WorkshopFlashlightHeld => equipped && flashlightHeld;
        internal bool WorkshopCameraEquipped => workshopCameraEquipped;
        internal int FieldTubeCount => fieldEquipment?.FieldTubeCount ?? 0;
        internal bool StoreFieldTube(GameObject model) => fieldEquipment?.StoreFieldTube(model) == true;
        internal bool UseFieldTube() => fieldEquipment?.UseFieldTube() == true;
        internal void StowFieldTool() => fieldEquipment?.StowFieldTool();
        internal void RestoreFieldToolVisual() => fieldEquipment?.RestoreFieldToolVisual();
        internal bool HasFieldTool(Levels.WorkshopItemDefinition item) => fieldEquipment?.HasFieldTool(item) == true;
        internal bool CollectFieldTool(Levels.WorkshopInventoryPickup item) => fieldEquipment?.CollectFieldTool(item) == true;
        internal void RetainFieldEquipment() => fieldEquipment?.RetainEquipment(force: true);
        internal GameObject WorkshopFlashlightModel => inspectionModels?.HeldFlashlight;
        internal GameObject WorkshopCellModel => inspectionModels?.Cell;
        internal void SetWorkshopCameraEquipped(bool value) => workshopCameraEquipped = value;
        internal void AddWorkshopFuses(int quantity) => session.AddWorkshopFuses(quantity);
        internal void ShowWorkshopNotice(string message) => Notify(message);
        internal bool WorkshopLightTried => tutorialLightTried;
        internal bool WorkshopBatteriesMounted => tutorialMounted;
        internal int WorkshopReserve => session?.Inventory.Count ?? 0;
        internal int WorkshopFuseCount => session?.WorkshopFuseCount ?? 0;
        internal bool CollectedDepartureBattery =>
            session?.HasCollected($"{gameObject.scene.path}/level00-taller-caja-bateria") == true;
        internal bool ClosedWorkshopInspectionThisFrame => closedWorkshopInspectionAt == Time.frameCount;
        private bool Inspecting => session.IsInspecting || openCase != null || !string.IsNullOrEmpty(inspectedPart) || repairView != RepairView.None;

        internal void ConfigureTutorial(SurvivalSettings configuration, Camera camera, Material material,
            InspectionModels models, GameObject flashlightObject)
        {
            settings = configuration;
            view = camera;
            previewMaterial = material;
            inspectionModels = models;
            workshopFlashlight = flashlightObject;
            tutorialMode = true;
            equipped = false;
            flashlightHeld = false;
        }

        internal void SetTutorialStarted(bool value)
        {
            tutorialStarted = value;
            if (!value) tutorialTasks = false;
        }

        internal void SetExternalMenu(bool value)
        {
            externalMenu = value;
            if (value) preview?.CancelPointer();
            HorrorCorridorExplorer.SetCursorLocked(!value && !paused && !Inspecting);
        }

        internal void CloseWorkshopInspection()
        {
            if (IsReady && Inspecting) CloseInspection();
        }

        private void Awake()
        {
            explorer = GetComponent<HorrorCorridorExplorer>();
            if (settings == null || view == null || previewMaterial == null || inspectionModels == null || !inspectionModels.Assigned)
            {
                Debug.LogError("Asigna la configuración, cámara, material y modelos del visor de linterna.", this);
                enabled = false;
                return;
            }

            session = flashlightMode == FlashlightMode.Prologue
                ? settings.CreateSession()
                : SurvivalRun.Enter(settings, directEntrySupplyCut);
            PrepareRepair();
            fearRules = settings.CreateFearRules();
            foreach (BatteryPickup pickup in pickups)
                if (pickup != null) pickup.ApplySession(session);
        }

        private void Start()
        {
            if (!IsReady) return;
            if (!tutorialMode && (gameObject.scene.name == "Level01" || gameObject.scene.name == "Level02"))
                fieldEquipment = Levels.WorkshopTraining.RestoreEquipment(explorer,this);
            if (gameObject.scene.name == "Level01")
                corridorMaintenance = GetComponentInChildren<Levels.Level01Maintenance>() ??
                    transform.root.GetComponentInChildren<Levels.Level01Maintenance>();
            if (WorkshopFlashlightHeld) explorer.EquipFlashlight(inspectionModels.HeldFlashlight);
            explorer.PresentBeam(WorkshopLightOn);
        }

        internal void RestoreWorkshopFlashlight(bool owned,bool held)
        {
            equipped = owned;
            flashlightHeld = owned && held;
        }

        internal void SkipWorkshopFlashlight()
        {
            if (!equipped) GrantWorkshopFlashlight();
            for (int i = 0; i < 2; i++)
            {
                if (session.GetSlot(i) != null) continue;
                session.TryCollect(new BatteryCell("level00/skip/" + i,1));
                if (session.BeginInspection(true)) session.ConfirmReplacement(i,"level00/skip/" + i);
            }
            tutorialMounted = true;
            tutorialLightTried = true;
        }

        internal void PrepareFieldSupplies()
        {
            RestoreWorkshopFlashlight(true,true);
            SkipWorkshopFlashlight();
            if (session.RequestedOn) session.ToggleFlashlight();
            if (session.Inventory.Count == 0) session.TryCollect(new BatteryCell("level00/tutorial/reserva",1));
        }

        private void OnEnable()
        {
            if (session != null) session.Fainted += OnFainted;
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.Fainted -= OnFainted;
                if (session.IsInspecting && preview != null) session.CancelInspection();
            }
            openCase = null;
            CloseRepair();
            meterFace.CancelInput();
            preview?.Hide();
            if (paused) ReturnTimeToGame();
        }

        private void OnDestroy()
        {
            if (softPaper != null)
            {
                softPaper.Release();
                Destroy(softPaper);
            }
            fieldEquipment?.RetainEquipment();
            preview?.Dispose();
            fuseTools?.Dispose();
            if (continuityClip != null) Destroy(continuityClip);
        }

        internal void ToggleFlashlight()
        {
            if (!equipped || externalMenu || explorer.PrologueControlsRestricted) return;
            if (!flashlightHeld) SetWorkshopFlashlightHeld(true);
            session.ToggleFlashlight();
            if (tutorialMode && tutorialMounted && session.HasBeam) tutorialLightTried = true;
        }

        internal void SetWorkshopFlashlightHeld(bool held)
        {
            if (!IsReady || !equipped || flashlightHeld == held || session.IsInspecting) return;
            flashlightHeld = held;
            if (!held && session.RequestedOn) session.ToggleFlashlight();
            explorer.EquipFlashlight(held ? inspectionModels.HeldFlashlight : null);
            explorer.PresentBeam(WorkshopLightOn);
        }

        private void Update()
        {
            bool hadExternalMenu = externalMenu;
            fieldEquipment?.TickFieldEquipment();
            if (!IsReady || explorer.PrologueControlsRestricted ||
                hadExternalMenu || externalMenu || loading || session.IsDefeated ||
                explorer.IsImageMenuOpen || explorer.ClosedImageMenuThisFrame ||
                gameObject.scene != SceneManager.GetActiveScene())
                return;

            var keyboard = Keyboard.current;
            bool escape = keyboard?.escapeKey.wasPressedThisFrame == true;
            if (escape && Inspecting && !paused)
            {
                CloseInspection(returnToInventory: true);
                return;
            }
            if (UsesPauseMenu && (escape || keyboard?.pKey.wasPressedThisFrame == true) &&
                (paused || Time.timeScale > 0f && corridorMaintenance?.HandlesEscape != true))
            {
                SetPaused(!paused);
                return;
            }

            if (paused || Time.timeScale <= 0 || tutorialMode && !tutorialStarted) return;
            if (tutorialMode && !Inspecting && keyboard?.jKey.wasPressedThisFrame == true)
                tutorialTasks = !tutorialTasks;

            if (repair != null && (corridorMaintenance == null || repairView != RepairView.None) &&
                keyboard?.jKey.wasPressedThisFrame == true && !session.IsInspecting && openCase == null)
            {
                if (repairView == RepairView.None) ShowRepairView(RepairView.Journal);
                else if (repairView is RepairView.Journal or RepairView.Inventory) CloseInspection();
                else taskSheetOpen = !taskSheetOpen;
                return;
            }

            if ((tutorialMode || fieldEquipment != null) && !session.IsInspecting) return;
            if (!equipped || openCase != null || !string.IsNullOrEmpty(inspectedPart) || repairView != RepairView.None ||
                keyboard?.tabKey.wasPressedThisFrame != true) return;
            if (session.IsInspecting)
            {
                if (tutorialMode || fieldEquipment != null) closedWorkshopInspectionAt = Time.frameCount;
                CloseInspection();
            }
            else if (session.BeginInspection(allowSingleCell: flashlightMode != FlashlightMode.Survival)) ShowCompartment();
            else Notify("Busca una batería de repuesto.");
        }

        private void LateUpdate()
        {
            if (!IsReady || gameObject.scene != SceneManager.GetActiveScene()) return;
            if (explorer.PrologueControlsRestricted) return;
            if (!tutorialMode || session.IsInspecting)
                session.Advance(Time.deltaTime, settings.SecondsPerBattery, fearRules, paused || loading,
                    trackFear: corridorMaintenance == null && !tutorialMode && flashlightMode == FlashlightMode.Survival);
            explorer.PresentBeam(WorkshopLightOn);
            aimedBattery = null;
            aimedCase = null;
            aimedRepair = null;
            aimedFlashlight = false;
            aimedPart = null;
            if (externalMenu || (tutorialMode && !tutorialStarted) || paused || loading || session.IsDefeated || Time.timeScale <= 0) return;

            if (session.IsInspecting)
            {
                preview.UpdateCompartment(session.Inspection, selectedCell, Time.deltaTime);
                return;
            }

            if (repairView != RepairView.None)
            {
                if (repairView == RepairView.Box) preview.UpdateRepair(repair, Time.deltaTime);
                else if (repairView == RepairView.LooseFuse) preview.UpdateFuseProbes(looseFuseMeter, Time.deltaTime);
                else if (repairView == RepairView.Cable) preview.UpdateCableRepair(cableRepair, Time.deltaTime);
                return;
            }

            if (Inspecting || explorer.IsImageMenuOpen || Cursor.lockState != CursorLockMode.Locked) return;
            Ray aim = explorer.AimRay;
            if (!explorer.TryAimHit(aim, reach, QueryTriggerInteraction.Collide, out RaycastHit hit))
                return;

            aimedBattery = hit.collider.GetComponentInParent<BatteryPickup>();
            aimedCase = hit.collider.GetComponentInParent<BatteryCase>();
            aimedRepair = hit.collider.GetComponentInParent<FuseRepairInteractable>();
            aimedFlashlight = !equipped && workshopFlashlight != null && hit.transform.IsChildOf(workshopFlashlight.transform);
            if (tutorialMode && equipped) aimedPart = hit.collider.GetComponentInParent<WorkshopInspection>()?.Description;
            bool repairTarget = aimedRepair != null && aimedRepair.Definition == repairDefinition && repair != null;
            if (!repairTarget) aimedRepair = null;
            if (repairTarget || aimedFlashlight || equipped &&
                (aimedBattery != null && aimedBattery.Available || aimedCase != null || !string.IsNullOrEmpty(aimedPart)))
                explorer.FocusHand(hit.transform, hit.point);
            if (Keyboard.current?.eKey.wasPressedThisFrame != true) return;
            if (repairTarget)
            {
                var target = aimedRepair;
                explorer.InteractWithHand(() =>
                {
                    if (!CanUse(target) || !explorer.CanReach) return;
                    InteractRepairWorld(target);
                });
            }
            else if (aimedFlashlight)
            {
                explorer.InteractWithHand(EquipWorkshopFlashlight);
            }
            else if (!equipped) return;
            else if (aimedBattery != null && aimedBattery.Available)
            {
                var target = aimedBattery;
                explorer.InteractWithHand(() =>
                {
                    if (!CanUse(target) || !Collect(target)) return;
                    explorer.ShowHeldItem(target.gameObject);
                });
            }
            else if (aimedCase != null)
            {
                var target = aimedCase;
                explorer.InteractWithHand(() =>
                {
                    if (!CanUse(target)) return;
                    openCase = target;
                    GetPreview().ShowCase(openCase.IsOpen, openCase.Battery != null && openCase.Battery.Available);
                    HorrorCorridorExplorer.SetCursorLocked(false);
                });
            }
            else if (!string.IsNullOrEmpty(aimedPart))
            {
                string description = aimedPart;
                explorer.InteractWithHand(() =>
                {
                    inspectedPart = description;
                    HorrorCorridorExplorer.SetCursorLocked(false);
                });
            }
        }

        private bool CanUse(Component item) => item != null && item.gameObject.activeInHierarchy &&
            Vector3.Distance(explorer.Eyes.position, item.transform.position) <= reach + .35f;

        private void EquipWorkshopFlashlight()
        {
            if (equipped || workshopFlashlight == null || !CanUse(workshopFlashlight.transform)) return;
            GrantWorkshopFlashlight();
        }

        private void GrantWorkshopFlashlight()
        {
            equipped = true;
            flashlightHeld = true;
            if (session.RequestedOn) session.ToggleFlashlight();
            explorer.EquipFlashlight(inspectionModels.HeldFlashlight);
            GameplayAudio.Play(transform, GameplayAudio.Shared?.partPickup, .54f);
            workshopFlashlight.SetActive(false);
            session.TryCollect(new BatteryCell("level00/linterna/repuesto", 1.0));
            Notify("Linterna recogida. Pulsa Tab para abrir el estuche.");
        }

        internal void InspectWorkshopFlashlight()
        {
            if (!IsReady || !equipped || Inspecting) return;
            if (session.BeginInspection(allowSingleCell: true)) ShowCompartment();
            else Notify("Busca una batería de repuesto.");
        }

        private InspectionPreview GetPreview() => preview ??= new InspectionPreview(previewMaterial, inspectionModels);

        private bool Collect(BatteryPickup battery)
        {
            if (!battery.TryCollect(session)) return false;
            GameplayAudio.Play(transform, GameplayAudio.Shared?.partPickup, .54f);
            Notify("Batería guardada como repuesto.");
            return true;
        }

        private void ShowCompartment()
        {
            selectedCell = null;
            heldProbe = null;
            manualOpen = false;
            GetPreview().ShowFlashlight(session.Inspection);
            explorer.PresentBeam(false);
            HorrorCorridorExplorer.SetCursorLocked(false);
        }

        private void InteractWithCompartment(InspectionPreview.Hit target)
        {
            if (preview.IsMovingCell) return;
            BatteryInspection inspection = session.Inspection;
            var meter = inspection.Meter;
            if (target.Kind == InspectionPreview.TargetKind.Probe)
            {
                var probe = (MeterProbe)target.Index;
                meter.Lift(probe);
                heldProbe = heldProbe == probe ? null : probe;
                selectedCell = null;
                return;
            }

            if (heldProbe.HasValue)
            {
                if (target.Kind == InspectionPreview.TargetKind.Terminal &&
                    meter.TryContact(heldProbe.Value, target.Cell, (BatteryTerminal)target.Index))
                    heldProbe = null;
                return;
            }

            if (target.Kind == InspectionPreview.TargetKind.Slot)
            {
                PlaceSelectedCell(target.Index);
                return;
            }
            if (target.Kind != InspectionPreview.TargetKind.Cell && target.Kind != InspectionPreview.TargetKind.Terminal) return;

            BatteryCell cell = target.Cell;
            int slot = inspection.FindInstalled(cell);
            if (slot >= 0 && inspection.TryExtract(slot, out int home))
            {
                preview.TransferCell(cell, home, true);
                return;
            }

            if (inspection.FindOnTray(cell) < 0) return;
            selectedCell = selectedCell == cell ? null : cell;
            if ((!tutorialMode || tutorialMounted) && selectedCell != null &&
                (inspection.Slots[0] == null) != (inspection.Slots[1] == null))
                PlaceSelectedCell(inspection.Slots[0] == null ? 0 : 1);
        }

        private void PlaceSelectedCell(int slot)
        {
            if (preview.IsMovingCell || selectedCell == null) return;
            BatteryInspection inspection = session.Inspection;
            if (!inspection.TryInsert(inspection.FindOnTray(selectedCell), slot)) return;
            preview.TransferCell(selectedCell, slot, false);
            selectedCell = null;
        }

        private void StoreProbes()
        {
            session.Inspection.Meter.StoreProbes();
            heldProbe = null;
        }

        private void ConfirmCompartment()
        {
            if (preview.IsMovingCell || !CanConfirmTutorialMount(session.Inspection) || !session.ConfirmInspection()) return;
            if (tutorialMode) tutorialMounted = true;
            CloseInspection();
            GameplayAudio.Play(transform, GameplayAudio.Shared?.partInstall, .64f);
            Notify("Montaje de la linterna guardado.");
        }

        private bool CanConfirmTutorialMount(BatteryInspection inspection) =>
            !tutorialMode || tutorialMounted || (inspection.Slots[0] != null && inspection.Slots[1] != null);

        private void CloseInspection(bool returnToInventory = false)
        {
            bool openCaseInventory = returnToInventory && repairView == RepairView.LooseFuse;
            session.CancelInspection();
            heldProbe = null;
            selectedCell = null;
            openCase = null;
            CloseRepair();
            meterFace.CancelInput();
            inspectedPart = null;
            preview?.Hide();
            explorer.PresentBeam(WorkshopLightOn);
            HorrorCorridorExplorer.SetCursorLocked(!externalMenu && !paused && !session.IsDefeated);
            if (openCaseInventory) fieldEquipment?.SetInventory(true);
        }

        private void OnFainted()
        {
            CloseInspection();
            HorrorCorridorExplorer.SetCursorLocked(false);
        }

        private void SetPaused(bool value)
        {
            if (value == paused) return;
            if (value)
            {
                paused = true;
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0;
                meterFace.CancelInput();
                preview?.CancelPointer();
                if (repairView == RepairView.Box)
                {
                    preview.FinishRepairMotion();
                    StowRepairProbes();
                    preview.UpdateRepair(repair, 1f);
                }
            }
            else ReturnTimeToGame();
            HorrorCorridorExplorer.SetCursorLocked(!paused && !Inspecting && !session.IsDefeated);
        }

        private void ReturnTimeToGame()
        {
            Time.timeScale = previousTimeScale;
            paused = false;
        }

        private void LoadScene(string path, bool restart)
        {
            if (loading) return;
            int index = SceneUtility.GetBuildIndexByScenePath(path);
            if (index < 0)
            {
                Notify("La escena de destino no está registrada.");
                return;
            }
            if (paused) ReturnTimeToGame();
            CloseInspection();
            if (restart) SurvivalRun.StartNew();
            else if (path == continuationScene) SurvivalRun.CutSupply();
            loading = true;
            SceneManager.LoadSceneAsync(index, LoadSceneMode.Single);
        }

        private void Notify(string text)
        {
            message = text;
            messageUntil = Time.unscaledTime + 2.8f;
        }
    }
}
