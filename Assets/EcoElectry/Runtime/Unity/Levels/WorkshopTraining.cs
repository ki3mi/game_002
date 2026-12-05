using System;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Player;
using EcoElectry.Unity.Survival;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EcoElectry.Unity.Levels
{
    public sealed class WorkshopTraining : MonoBehaviour
    {
        [SerializeField] private GameObject[] maleGear, femaleGear;
        [SerializeField] private Transform bench, gearStand, supplyDrawer, radioProp, cameraProp;
        [SerializeField] private WorkshopBoardStation station;
        [SerializeField] private WorkshopMirror mirror;
        [SerializeField] private GameObject nightCreature;
        [SerializeField] private GameObject practiceObject;
        [SerializeField] private Transform shadowPosition;
        [SerializeField] private AudioClip[] recordings;

        private static readonly string[] GearNames = { "Guantes", "Casco", "Calzado de seguridad" };
        private static readonly Vector3[] GearPositions = { new(-.57f, 1.11f, -.04f), new(0f, 1.11f, .02f), new(.57f, 1.11f, -.02f) };
        private static readonly float[] GearWidths = { .38f, .32f, .48f };
        private readonly GameObject[] display = new GameObject[3];
        private readonly bool[] worn = new bool[3];
        private WorkshopToolCase toolCase;
        private HorrorCorridorExplorer explorer;
        private SurvivalScene survival;
        private IntroductionDrivingCall captions;
        private WorkshopRecorder recorder;
        internal (TimeSpan Duration, int EvidenceCount, int IdentifiedCount) RecordingStats => recorder?.Stats ?? default;
        internal void SetCinematicRecording(bool visible) => recorder?.SetCinematicRecording(visible);
        private WorkshopDressing dressing;
        private Vector3 shutDrawer;
        private float channelUntil;
        private string channelSpeaker;
        private bool drawerOpen, radioAcquired, cameraAcquired, previousShadow;
        private GameObject shadow;
        private string prompt;
        private string heldToolId;
        private Transform wallSwitch;
        private bool started, checkedMirror, moduleInCase = true, completed, circuitsPracticed;
        private float darkTime;
        private float nextCameraAttempt;
        private bool guided;
        private WorkshopStep filmStep;

        public bool HasReadyModule => moduleInCase && heldToolId == "interruptor";
        public WorkshopInventory Inventory { get; private set; } = new();
        internal bool Completed => completed;
        private const string FieldTube = "tubo-recambio";
        internal int FieldTubeCount => Inventory.Count(FieldTube);
        internal bool HasFieldTool(WorkshopItemDefinition item) => item != null && Inventory.Count(item.ItemId) > 0;

        internal bool CollectFieldTool(WorkshopInventoryPickup pickup)
        {
            WorkshopItemDefinition item = pickup.Item;
            return pickup.TryCollect(Inventory, () => ToggleTool(item.ItemId,item.Visual));
        }

        internal void SyncFieldFuses()
        {
            if (!fieldUse) return;
            string id = "fusible-f02";
            int quantity = survival.WorkshopFuseCount;
            Inventory.SetCount(id,"Fusible F-02",WorkshopItemSize.Pocket,quantity,10);
            if (quantity > 0)
            {
                var model = Resources.Load<WorkshopItemDefinition>("WorkshopUi/FuseF02")?.Visual;
                Inventory.TrySetFieldVisual(id,model,() => ToggleTool(id,model));
            }
            else if (heldToolId == id) StowFieldTool();
        }

        internal bool StoreFieldTube(GameObject model) => Inventory.TryStore(FieldTube,"Tubo de recambio",
            WorkshopItemSize.Sleeve,1,3,() => ToggleTool(FieldTube,model),model);

        internal bool UseFieldTube()
        {
            if (!Inventory.Remove(FieldTube)) return false;
            if (FieldTubeCount == 0 && heldToolId == FieldTube) StowFieldTool();
            return true;
        }

        internal void StowFieldTool()
        {
            if (heldToolId == null) return;
            heldToolId = null;
            explorer.EquipWorkshopTool(null);
        }

        internal void RestoreFieldToolVisual()
        {
            foreach (WorkshopInventory.Item item in Inventory.Items)
            {
                if (item.Id != heldToolId) continue;
                explorer.EquipWorkshopTool(PreviewModel(item));
                return;
            }
            explorer.EquipWorkshopTool(null);
        }

        private sealed class EquipmentState
        {
            internal WorkshopInventory Inventory;
            internal GameObject[] Gear;
            internal GameObject Breaker;
            internal bool[] Worn;
            internal bool Radio, Camera, Owned, Held, ModuleInCase;
            internal string Tool;
            internal (string Folder, float Recorded, int Shots)? Recording;
        }

        private static EquipmentState carriedEquipment;
        private bool fieldUse;

        internal static void ClearEquipment() => carriedEquipment = null;

        internal void RetainEquipment(bool force = false)
        {
            if (fieldUse && carriedEquipment == null && !force) return;
            carriedEquipment = new EquipmentState
            {
                Inventory = Inventory,
                Gear = fieldUse ? (GameObject[])display.Clone() :
                    (FirstPersonAvatar.Load()?.UsesFemalePrefab == true ? femaleGear : maleGear),
                Breaker = practiceObject,
                Worn = (bool[])worn.Clone(),
                Radio = radioAcquired,
                Camera = recorder != null,
                Owned = HasFlashlight,
                Held = survival.WorkshopFlashlightHeld,
                ModuleInCase = moduleInCase,
                Tool = heldToolId,
                Recording = recorder?.State
            };
        }

        internal static WorkshopTraining RestoreEquipment(HorrorCorridorExplorer player, SurvivalScene owner)
        {
            EquipmentState state = carriedEquipment;
            var root = new GameObject("Equipo de campaña");
            root.transform.SetParent(player.transform,false);
            var kit = root.AddComponent<WorkshopTraining>();
            kit.fieldUse = true;
            kit.started = kit.completed = true;
            kit.explorer = player;
            kit.survival = owner;
            if (state == null)
            {
                WorkshopFieldLoadout loadout = Resources.Load<WorkshopFieldLoadout>("Campaign/FieldLoadout");
                if (loadout == null) return kit;
                state = CreateFieldLoadout(loadout,owner);
            }

            kit.Inventory = state.Inventory;
            kit.practiceObject = state.Breaker;
            kit.moduleInCase = state.ModuleInCase;
            kit.radioAcquired = state.Radio;
            kit.cameraAcquired = state.Camera;
            owner.RestoreWorkshopFlashlight(state.Owned,state.Held);
            for (int i=0; i<kit.worn.Length; i++)
            {
                kit.worn[i] = state.Worn[i];
                kit.display[i] = state.Gear[i];
                if (kit.worn[i]) player.WorkshopProtection()?.Equip((WorkshopProtection)i);
            }
            kit.radioProp = Resources.Load<GameObject>("Campaign/PF_WorkshopRadio")?.transform;
            kit.cameraProp = Resources.Load<GameObject>("Campaign/PF_WorkshopCamera")?.transform;
            if (kit.radioAcquired && kit.radioProp != null) player.MountWorkshopDevice(kit.radioProp.gameObject,false);
            if (kit.cameraAcquired && kit.cameraProp != null) kit.FitCamera(state.Recording);
            foreach (WorkshopInventory.Item item in kit.Inventory.Items)
            {
                string id = item.Id;
                GameObject model = kit.PreviewModel(item);
                item.Equip = id == "linterna" ? () => owner.SetWorkshopFlashlightHeld(!owner.WorkshopFlashlightHeld) :
                    id == "interruptor" || item.Visual != null && item.Fuse == null ? () => kit.ToggleTool(id,model) : null;
                if (id == state.Tool && model != null)
                {
                    kit.heldToolId = id;
                    player.EquipWorkshopTool(model);
                }
            }
            return kit;
        }

        private static EquipmentState CreateFieldLoadout(WorkshopFieldLoadout loadout, SurvivalScene owner)
        {
            var inventory = new WorkshopInventory();
            for (int i = 0; i < GearNames.Length; i++)
                inventory.TryStore("proteccion-" + i,GearNames[i],WorkshopItemSize.Wearable);
            inventory.TryStore("radio","Radio portátil",WorkshopItemSize.Wearable);
            inventory.TryStore("camara","Cámara de casco",WorkshopItemSize.Wearable);
            inventory.TryStore("interruptor","Interruptor de práctica",WorkshopItemSize.Sleeve);
            owner.PrepareFieldSupplies();
            return new EquipmentState
            {
                Inventory = inventory,
                Gear = loadout.Gear(FirstPersonAvatar.Load()?.UsesFemalePrefab == true),
                Breaker = loadout.PracticeBreaker,
                Worn = new[] { true, true, true },
                Radio = true, Camera = true, Owned = true, Held = true, ModuleInCase = true
            };
        }

        internal void TickFieldEquipment()
        {
            var keys = Keyboard.current;
            if (InventoryOpen)
            {
                recorder?.Tick(false,radioAcquired);
                NavigateInventory(keys);
                return;
            }
            bool walking = explorer.CanReach && !survival.BlocksExplorerInput && !explorer.IsImageMenuOpen;
            recorder?.Tick(walking,radioAcquired);
            if (!walking) return;
            if (keys?.tabKey.wasPressedThisFrame == true && !survival.ClosedWorkshopInspectionThisFrame) SetInventory(true);
            if (keys?.cKey.wasPressedThisFrame == true && radioAcquired)
            {
                survival.ShowWorkshopNotice("Control M-01 · Recibido. Continúa por el canal de mantenimiento.");
                recorder?.Record("Contacto con el personal");
            }
            if (keys?.kKey.wasPressedThisFrame == true && recorder != null) CaptureEvidence();
        }

        private void CaptureEvidence()
        {
            string Identify()
            {
                if (!fieldUse) return null;
                var maintenance = explorer.transform.root.GetComponentInChildren<Level01Maintenance>();
                return maintenance?.CenteredAnomalyForEvidence();
            }
            StartCoroutine(recorder.TakeEvidence(
                () => explorer != null && explorer.CanReach && survival != null && !survival.BlocksExplorerInput && !InventoryOpen,
                Identify,
                (saved, subject) =>
                {
                    string message = !saved ? "No se pudo guardar el fotograma." : subject == null
                        ? "Evidencia guardada." : $"Evidencia clasificada · {WorkshopEvidence.DisplayName(subject)}.";
                    if (fieldUse) survival.ShowWorkshopNotice(message);
                    else Signal("Cámara de casco",message);
                }));
        }
        internal AudioClip[] Recordings => recordings;
        internal bool Started => started;
        internal bool WaitingForFilmAction => guided && filmStep != WorkshopStep.None;
        internal bool ContainsModule => moduleInCase;
        internal bool HasFlashlight => survival != null && survival.UncollectedFlashlight == null;
        internal bool FlashlightOn => survival?.WorkshopLightOn == true;
        internal int Batteries => survival?.WorkshopReserve ?? 0;
        internal bool Worn(int index) => worn[index];
        internal bool IsEquipped(string id) => id switch
        {
            "linterna" => survival.WorkshopFlashlightHeld,
            "camara" => recorder != null,
            "radio" => radioAcquired,
            _ => heldToolId == id || id.StartsWith("proteccion-", StringComparison.Ordinal)
        };

        internal GameObject PreviewModel(WorkshopInventory.Item item) => item.Id switch
        {
            "linterna" => survival.WorkshopFlashlightModel,
            "baterias" => survival.WorkshopCellModel,
            "interruptor" => practiceObject,
            "camara" => cameraProp?.gameObject,
            "radio" => radioProp?.gameObject,
            "proteccion-0" => display[0],
            "proteccion-1" => display[1],
            "proteccion-2" => display[2],
            _ => item.Visual
        };

        internal void Bind(HorrorCorridorExplorer walker, SurvivalScene interfaceOwner, IntroductionDrivingCall dialogue)
        {
            explorer = walker;
            dressing = new WorkshopDressing(walker);
            survival = interfaceOwner;
            captions = dialogue;
            wallSwitch = transform.Find("Acceso/Interruptor") ?? transform.Find("Acceso/InterruptorPared");
            station.BindWallSwitch(wallSwitch);
            if (supplyDrawer != null) shutDrawer = supplyDrawer.localPosition;
            var gear = FirstPersonAvatar.Load()?.UsesFemalePrefab == true ? femaleGear : maleGear;
            Transform surface = gearStand != null ? gearStand : bench;
            for (int i = 0; i < display.Length; i++)
                display[i] = IntroductionWorkshop.DisplayModel(GearNames[i], gear[i], surface, GearPositions[i], GearWidths[i], i * 21f,
                    arrangeGloves: i == 0);
            Inventory.TryStore("interruptor","Interruptor de práctica",WorkshopItemSize.Sleeve,equip: ToggleModule);
        }

        internal void Begin()
        {
            if (started || explorer == null || survival == null) return;
            started = true;
            survival.SetTutorialStarted(!guided);
        }

        internal void SetFilmStep(WorkshopStep step)
        {
            guided = true;
            filmStep = step;
            Begin();
            if (step == WorkshopStep.Flashlight) survival?.SetTutorialStarted(true);
        }

        internal void EndGuidedSession(bool finished = true)
        {
            if (guided && finished) completed = true;
            filmStep = WorkshopStep.None;
            guided = false;
            survival?.SetTutorialStarted(true);
        }

        internal void SkipTutorial()
        {
            if (dressing.Active) dressing.Cancel();
            IWorkshopProtection protection = explorer.WorkshopProtection();
            for (int i=0; i<worn.Length; i++)
            {
                if (worn[i]) continue;
                protection?.Equip((WorkshopProtection)i);
                FinishGear(i);
            }
            checkedMirror = true;
            if (!radioAcquired && radioProp != null) FinishDevice(false,radioProp);
            if (!cameraAcquired && cameraProp != null) FinishDevice(true,cameraProp);
            if (recorder == null && cameraAcquired) FitCamera();
            survival.SkipWorkshopFlashlight();
            started = completed = true;
            EndGuidedSession();
        }

        internal bool StepComplete(WorkshopStep step) => step switch
        {
            WorkshopStep.Devices => radioAcquired && cameraAcquired,
            WorkshopStep.Protection => checkedMirror,
            WorkshopStep.Flashlight => HasFlashlight,
            WorkshopStep.Batteries => survival?.WorkshopBatteriesMounted == true,
            WorkshopStep.TestFlashlight => survival?.WorkshopLightTried == true,
            WorkshopStep.Lights => station.CircuitsTested,
            WorkshopStep.Boards => station.Observed(1) && station.Observed(2),
            WorkshopStep.Isolate => station.TrainingModuleInstalled || (station.PracticeIsolated && HasReadyModule),
            WorkshopStep.Restore => station.TrainingModuleInstalled && station.CircuitsTested,
            _ => true
        };

        internal bool InventoryOpen => toolCase?.Visible == true;

        internal void Tick(Camera view, IntroductionWaypoint guide, bool allowInput)
        {
            prompt = null;
            if (!explorer || !explorer.isActiveAndEnabled || survival == null)
            {
                station.PreviewPlacement(null, false);
                return;
            }
            bool walking = !InventoryOpen && allowInput && !survival.BlocksExplorerInput && !explorer.IsImageMenuOpen;
            guide.SetCameraFraming(recorder != null && walking);
            if (walking && !dressing.Active && wallSwitch != null && explorer.CanReach &&
                explorer.TryAimHit(explorer.AimRay, 2.35f, QueryTriggerInteraction.Collide, out RaycastHit wallHit) &&
                wallHit.transform.IsChildOf(wallSwitch) &&
                station.TryAction(wallHit.collider, this, out string wallLabel, out Action wallAction))
                Offer(wallHit, wallLabel, Keyboard.current?.eKey.wasPressedThisFrame == true, wallAction);
            if (!started) return;
            recorder?.Tick(walking, radioAcquired);
            if (channelUntil > 0 && Time.unscaledTime >= channelUntil)
            {
                channelUntil = 0;
                captions?.HideSceneLine(channelSpeaker);
            }
            mirror.Follow(walking ? view : null, explorer);
            if (!walking || dressing.Active || (guided && filmStep == WorkshopStep.None))
                station.PreviewPlacement(null, false);
            if (dressing.Active)
            {
                dressing.Tick();
                if (dressing.Active)
                {
                    guide.Hide();
                    return;
                }
            }
            if (cameraAcquired && worn[(int)WorkshopProtection.Helmet] && recorder == null && allowInput &&
                Time.time >= nextCameraAttempt && !survival.BlocksExplorerInput && !explorer.IsImageMenuOpen)
            {
                nextCameraAttempt = Time.time + 3f;
                dressing.Begin(cameraProp,WorkshopDressingKind.AttachCamera,()=>FitCamera());
                station.PreviewPlacement(null, false);
                guide.Hide();
                return;
            }
            Keyboard keys = Keyboard.current;
            if (InventoryOpen)
            {
                NavigateInventory(keys);
                guide.Hide();
                return;
            }
            if (!allowInput || survival.BlocksExplorerInput || explorer.IsImageMenuOpen)
            {
                guide.Hide();
                return;
            }
            if (guided && filmStep == WorkshopStep.None)
            {
                guide.Hide();
                return;
            }
            if (keys?.tabKey.wasPressedThisFrame == true && !survival.ClosedWorkshopInspectionThisFrame)
            {
                SetInventory(true);
                station.PreviewPlacement(null, false);
                guide.Hide();
                return;
            }
            if (radioAcquired && keys?.cKey.wasPressedThisFrame == true)
                Signal("Control M-01", "Recibido. Permanece en el canal de mantenimiento.", "Contacto con el personal");
            if (recorder != null && keys?.kKey.wasPressedThisFrame == true) CaptureEvidence();
            if (supplyDrawer != null)
                supplyDrawer.localPosition = Vector3.MoveTowards(supplyDrawer.localPosition,
                    shutDrawer + Vector3.back * (drawerOpen ? .415f : 0f), Time.deltaTime * 1.3f);
            Vector3 position = transform.InverseTransformPoint(explorer.transform.position);
            bool inRoom = Mathf.Abs(position.x) <= 4.78f && Mathf.Abs(position.z) <= 3.77f && position.y < 3f;
            if (inRoom && explorer.CanReach && explorer.TryAimHit(explorer.AimRay, 2.35f, QueryTriggerInteraction.Collide, out RaycastHit hit))
            {
                station.PreviewPlacement(hit.collider, HasReadyModule);
                if (wallSwitch == null || !hit.transform.IsChildOf(wallSwitch))
                    Aim(hit, keys?.eKey.wasPressedThisFrame == true);
            }
            else station.PreviewPlacement(null, false);
            if (guided) ShowFilmObjective(view,guide);
            else ShowObjective(view, guide);
            UpdateDarkness(inRoom);
        }

        private void ShowFilmObjective(Camera view,IntroductionWaypoint guide)
        {
            if (StepComplete(filmStep)) { guide.Hide(); return; }
            switch (filmStep)
            {
                case WorkshopStep.Devices:
                    Mark(supplyDrawer,"Equipo del turno",!drawerOpen ? "Abre el cajón con E." :
                        !radioAcquired ? "Recoge la radio con E." : "Recoge la cámara con E.");
                    break;
                case WorkshopStep.Protection:
                    int next = Array.FindIndex(worn,value => !value);
                    if (next >= 0) Mark(display[next].transform,GearNames[next],"Mira la prenda y pulsa E para ponértela.");
                    else Mark(mirror.transform,"Espejo","Mira el espejo y pulsa E para revisar la indumentaria.");
                    break;
                case WorkshopStep.Flashlight:
                    Mark(survival.UncollectedFlashlight,"Linterna","Recoge la linterna con E.");
                    break;
                case WorkshopStep.Batteries:
                    Instruct("Pulsa Tab, selecciona la linterna y abre su compartimento.");
                    break;
                case WorkshopStep.TestFlashlight:
                    Instruct("Pulsa F para encender la linterna.");
                    break;
                case WorkshopStep.Lights:
                    Mark(station.Cabinet(0),"Tablero del garito","Prueba las dos luces y restablécelas.");
                    break;
                case WorkshopStep.Boards:
                    int board = station.Observed(1) ? 2 : 1;
                    Mark(station.Cabinet(board),board == 1 ? "Tablero general" : "Automatización","Abre la puerta del tablero con E.");
                    break;
                case WorkshopStep.Isolate:
                    if (!station.PracticeIsolated) Mark(station.Cabinet(0),"Diferencial","Baja el diferencial del garito.");
                    else Instruct("Pulsa Tab, selecciona el interruptor y pulsa Equipar.");
                    break;
                case WorkshopStep.Restore:
                    Mark(station.Cabinet(0),"Riel de práctica",station.TrainingModuleInstalled ? "Restablece el diferencial y las luces." :
                        station.PracticeIsolated ? "Pulsa E en el alojamiento libre para anclar el interruptor." : "Baja el diferencial para montar el interruptor.");
                    break;
            }
            void Mark(Transform target,string name,string instruction)
            {
                if (target != null) guide.ShowTutorial(view,target.position + Vector3.up*.26f,name,instruction);
            }
            void Instruct(string instruction) { guide.Hide(); guide.ShowInstruction(instruction); }
        }

        private void Aim(RaycastHit hit, bool pressed)
        {
            var pickup = hit.collider.GetComponentInParent<WorkshopInventoryPickup>();
            if (pickup != null && pickup.Item != null)
            {
                Offer(hit,"Guardar " + pickup.Item.DisplayName,pressed,() => CollectInventoryPickup(pickup));
                return;
            }
            if (supplyDrawer != null && hit.transform.IsChildOf(supplyDrawer))
            {
                if (drawerOpen && !cameraAcquired && hit.transform.IsChildOf(cameraProp))
                    OfferNearby(hit,cameraProp,"Recoger cámara",pressed,()=>CollectDevice(helmet:true));
                else if (drawerOpen && !radioAcquired)
                    OfferNearby(hit,radioProp,"Recoger radio",pressed,()=>CollectDevice(helmet:false));
                else if (drawerOpen && !cameraAcquired)
                    OfferNearby(hit,cameraProp,"Recoger cámara",pressed,()=>CollectDevice(helmet:true));
                else Offer(hit, drawerOpen ? "Cerrar cajón" : "Abrir cajón", pressed, () =>
                {
                    drawerOpen = !drawerOpen;
                    GameplayAudio.Play(supplyDrawer, GameplayAudio.Shared?.door, .23f, 4f);
                });
                return;
            }
            for (int i = 0; i < display.Length; i++)
            {
                if (worn[i] || !hit.transform.IsChildOf(display[i].transform)) continue;
                int index = i;
                OfferNearby(hit,display[i].transform,"Ponerse " + GearNames[i].ToLowerInvariant(),pressed,()=>Equip(index));
                return;
            }
            if (hit.transform.IsChildOf(mirror.transform))
            {
                prompt = "[E]  Revisar la indumentaria";
                if (pressed) checkedMirror = Array.TrueForAll(worn, value => value);
                return;
            }
            if (station.TryAction(hit.collider, this, out string label, out Action action))
                Offer(hit, label, pressed, action);
        }

        private void CollectInventoryPickup(WorkshopInventoryPickup pickup)
        {
            if (!pickup.isActiveAndEnabled) return;
            WorkshopItemDefinition definition = pickup.Item;
            Action equip = definition.Visual == null ? null : () => ToggleTool(definition.ItemId, definition.Visual);
            if (!pickup.TryCollect(Inventory,equip))
            {
                Signal("Estuche","El alojamiento de ese tamaño está lleno.");
                return;
            }
            if (definition.ItemId == "fusible-f02") survival.AddWorkshopFuses(pickup.Quantity);
            GameplayAudio.Play(transform, GameplayAudio.Shared?.partPickup,.5f);
        }

        private void Offer(RaycastHit hit, string label, bool pressed, Action action)
        {
            prompt = action != null ? "[E]  " + label : label;
            if (action == null) return;
            explorer.FocusHand(hit.transform, hit.point);
            if (pressed) explorer.InteractWithHand(() =>
            {
                if (hit.collider != null && Vector3.Distance(explorer.Eyes.position, hit.collider.ClosestPoint(explorer.Eyes.position)) <= 2.65f)
                    action();
            });
        }

        private void OfferNearby(RaycastHit hit,Transform item,string label,bool pressed,Action action)
        {
            if (item == null || Vector3.ProjectOnPlane(item.position-explorer.transform.position,transform.up).sqrMagnitude > 1.05f*1.05f)
            {
                prompt = "Acércate para " + label.ToLowerInvariant();
                return;
            }
            Offer(hit,label,pressed,action);
        }

        private void Equip(int index)
        {
            IWorkshopProtection protection = explorer.WorkshopProtection();
            if (protection == null || worn[index]) return;
            if (index == (int)WorkshopProtection.Gloves)
            {
                Transform left = Glove("_L"), right = Glove("_R");
                if (left != null && right != null)
                {
                    bool leftAlreadyOn = !left.gameObject.activeSelf;
                    if (leftAlreadyOn) PutRight();
                    else dressing.Begin(left,WorkshopDressingKind.Glove,()=> { protection.EquipGlove(false); PutRight(); },
                        glove: protection);
                    return;
                }
                void PutRight() => dressing.Begin(right,WorkshopDressingKind.Glove,()=>{
                    protection.Equip(WorkshopProtection.Gloves);
                    FinishGear(index);
                },rightGlove:true,glove:protection);
                Transform Glove(string side)
                {
                    foreach (Transform part in display[index].transform)
                        if (part.name.EndsWith(side,StringComparison.OrdinalIgnoreCase)) return part;
                    return null;
                }
            }
            WorkshopProtection gear = (WorkshopProtection)index;
            dressing.Begin(display[index].transform,gear == WorkshopProtection.Boots ? WorkshopDressingKind.Boots :
                WorkshopDressingKind.Helmet,()=>FinishGear(index),onSeat:()=>protection.Equip(gear));
        }

        private void FinishGear(int index)
        {
            worn[index] = true;
            display[index].SetActive(false);
            Inventory.TryStore("proteccion-" + index,GearNames[index],WorkshopItemSize.Wearable);
            GameplayAudio.Play(transform, GameplayAudio.Shared?.partPickup, .48f);
        }

        private void ShowObjective(Camera view, IntroductionWaypoint guide)
        {
            if (completed) { guide.Hide(); return; }
            if (supplyDrawer != null && (!radioAcquired || !cameraAcquired))
            {
                guide.ShowTutorial(view, supplyDrawer.position + Vector3.up * .24f,"Equipo de turno",
                    !drawerOpen ? "Abre el cajón de la mesa con E." :
                    !radioAcquired ? "Recoge la radio con E." : "Recoge la cámara del casco con E.");
                return;
            }
            for (int i = 0; i < worn.Length; i++)
            {
                if (worn[i]) continue;
                guide.ShowTutorial(view, display[i].transform.position + Vector3.up * .24f, GearNames[i], "Mira la prenda y pulsa E para ponértela.");
                return;
            }
            if (!checkedMirror)
                guide.ShowTutorial(view, mirror.transform.position, "Espejo", "Mira el espejo y pulsa E para revisar la indumentaria.");
            else if (survival.UncollectedFlashlight is Transform flashlight)
                guide.ShowTutorial(view, flashlight.position + Vector3.up * .2f, "Linterna", "Recoge la linterna con E.");
            else if (!survival.WorkshopBatteriesMounted)
            {
                guide.Hide();
                guide.ShowInstruction("Pulsa Tab y selecciona la linterna para montar la batería.");
            }
            else if (!survival.WorkshopLightTried)
            {
                guide.Hide();
                guide.ShowInstruction("Pulsa F para probar la linterna.");
            }
            else if (!circuitsPracticed && !station.CircuitsTested)
                guide.ShowTutorial(view, station.Cabinet(0).position + Vector3.up * .45f, "Tablero del garito",
                    "Abre el tablero y prueba las luces interior y exterior. Restablece ambas.");
            else if (!station.Observed(1))
                guide.ShowTutorial(view, station.Cabinet(1).position + Vector3.up * .45f, "Tablero general",
                    "Abre el tablero general con E.");
            else if (!station.Observed(2))
                guide.ShowTutorial(view, station.Cabinet(2).position + Vector3.up * 1.4f, "Tablero de automatización",
                    "Abre el tablero de automatización con E.");
            else if (!station.TrainingModuleInstalled)
                guide.ShowTutorial(view, station.Cabinet(0).position + Vector3.up * .45f, "Riel de práctica",
                    "Baja el diferencial del garito. Prepara el interruptor con I y ánclalo con E.");
            else if (!station.CircuitsTested)
                guide.ShowTutorial(view, station.Cabinet(0).position + Vector3.up * .45f, "Diferencial del garito",
                    "Restablece el diferencial y deja las luces encendidas.");
            else
            {
                completed = true;
                guide.Hide();
            }
            circuitsPracticed |= station.CircuitsTested;
        }

        private void UpdateDarkness(bool inRoom)
        {
            bool dark = inRoom && !station.InteriorLit && !FlashlightOn;
            darkTime = dark ? darkTime + Time.deltaTime : 0f;
            bool fleetingImage = darkTime >= 8.4f && darkTime < 8.85f;
            bool animalAtWindow = darkTime >= 15f && darkTime < 18f;
            bool visible = (fleetingImage || animalAtWindow) && MaintenanceUi.Atmosphere && !MaintenanceUi.ReducedMotion;
            if (shadow == null && visible && nightCreature != null && shadowPosition != null)
            {
                shadow = Instantiate(nightCreature, shadowPosition.position, shadowPosition.rotation);
                foreach (Collider collider in shadow.GetComponentsInChildren<Collider>()) collider.enabled = false;
            }
            if (shadow != null)
            {
                shadow.transform.position = shadowPosition.position + (fleetingImage ? transform.right * .65f : Vector3.zero);
                if (shadow.activeSelf != visible) shadow.SetActive(visible);
            }
            if (visible && !previousShadow) RecordWorkshopEvent("Presencia sin identificar junto a la ventana");
            previousShadow = visible;
        }

        private void OnGUI()
        {
            if (!InventoryOpen && prompt != null) MaintenanceUi.DrawAction(prompt);
            else if (darkTime >= 7f && darkTime < 15f && !InventoryOpen)
                MaintenanceUi.DrawAction("Restablece la luz");
        }

        internal bool HasSupplyNote => survival.HasSupplyNote;
        internal bool HasFieldMap => survival.HasFieldMap;
        internal string TurnObjective => !survival.WorkshopBatteriesMounted ? "Monta las baterías de la linterna." :
            !survival.WorkshopLightTried ? "Prueba la linterna con F." :
            !completed ? "Completa la inducción y comprueba los tableros del taller." :
            !survival.CollectedDepartureBattery ? "Recoge la batería de reserva en la caja de suministros." :
            "Dirígete a la entrada principal del colegio.";

        internal void OpenMap(bool ledger)
        {
            survival.SelectFieldLedger(ledger);
            if (InventoryOpen) toolCase.SelectTab(WorkshopToolCase.Tab.Map);
            else SetInventory(true, WorkshopToolCase.Tab.Map);
        }

        internal void DrawInventoryPage()
        {
            if (InventoryOpen) survival.DrawInventoryPage(toolCase);
        }

        private void NavigateInventory(Keyboard keys)
        {
            var pad = Gamepad.current;
            if (keys?.tabKey.wasPressedThisFrame == true)
                SetInventory(false);
            else if (keys?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            {
                if (!toolCase.CloseDocument()) SetInventory(false);
            }
            else if (keys?.qKey.wasPressedThisFrame == true || pad?.leftShoulder.wasPressedThisFrame == true)
                toolCase.CycleTab(-1);
            else if (keys?.eKey.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true)
                toolCase.CycleTab(1);
            else if (keys?.mKey.wasPressedThisFrame == true || keys?.jKey.wasPressedThisFrame == true)
                OpenMap(keys.jKey.wasPressedThisFrame);
        }

        internal void SetInventory(bool open, WorkshopToolCase.Tab tab = WorkshopToolCase.Tab.Equipment)
        {
            if (toolCase == null && !open) return;
            toolCase ??= new WorkshopToolCase(transform, this);
            if (open)
            {
                SyncFieldFuses();
                Inventory.SetCount("baterias","Baterías de repuesto",WorkshopItemSize.Pocket,Batteries,3);
                Inventory.SetCount("linterna","Linterna",WorkshopItemSize.Sleeve,HasFlashlight ? 1 : 0,
                    equip: () => survival.SetWorkshopFlashlightHeld(!survival.WorkshopFlashlightHeld));
            }
            survival.SetExternalMenu(open);
            toolCase.SetVisible(open, tab);
        }

        internal void OpenFlashlight()
        {
            if (!HasFlashlight) return;
            SetInventory(false);
            survival.InspectWorkshopFlashlight();
        }

        internal void InspectFuse(WorkshopInventory.Item item) => survival.InspectInventoryFuse(item);

        internal void ToggleModule()
        {
            if (moduleInCase) ToggleTool("interruptor", practiceObject);
        }

        private void ToggleTool(string id, GameObject model)
        {
            if (model == null) return;
            heldToolId = heldToolId == id ? null : id;
            explorer.EquipWorkshopTool(heldToolId == null ? null : model);
            if (heldToolId != null) GameplayAudio.Play(transform, GameplayAudio.Shared?.partPickup, .42f);
        }

        private void CollectDevice(bool helmet)
        {
            var prop = helmet ? cameraProp : radioProp;
            if (prop == null || (helmet ? cameraAcquired : radioAcquired)) return;
            dressing.Begin(prop,helmet ? WorkshopDressingKind.Camera : WorkshopDressingKind.Radio,()=>FinishDevice(helmet,prop));
        }

        private void FinishDevice(bool helmet,Transform prop)
        {
            if (!Inventory.TryStore(helmet ? "camara" : "radio", helmet ? "Cámara de casco" : "Radio portátil",
                    WorkshopItemSize.Wearable))
            {
                prop.gameObject.SetActive(true);
                return;
            }
            if (helmet)
            {
                cameraAcquired = true;
            }
            else
            {
                radioAcquired = true;
                explorer.MountWorkshopDevice(prop.gameObject, false);
            }
            prop.gameObject.SetActive(false);
            GameplayAudio.Play(transform, GameplayAudio.Shared?.partPickup, .5f);
        }

        private void FitCamera((string Folder, float Recorded, int Shots)? previous = null)
        {
            if (recorder != null) return;
            explorer.MountWorkshopDevice(cameraProp.gameObject, true);
            recorder = new WorkshopRecorder(transform,explorer.WorkshopView,previous);
            explorer.SetWorkshopCamera(true);
            survival.SetWorkshopCameraEquipped(true);
        }

        private void Signal(string speaker, string text, string entry = null)
        {
            captions?.ShowSceneLine(speaker,text);
            channelSpeaker = speaker;
            channelUntil = Time.unscaledTime + 3.2f;
            if (entry != null) RecordWorkshopEvent(entry);
        }

        private void OnDestroy()
        {
            if (dressing?.Active == true) dressing.Cancel();
            recorder?.Dispose();
            if (recorder != null && explorer != null) explorer.SetWorkshopCamera(false);
            toolCase?.Dispose();
            if (survival != null) survival.SetWorkshopCameraEquipped(false);
        }

        public void RecordWorkshopEvent(string entry) => recorder?.Record(entry);
        public void UsePracticeModule()
        {
            if (heldToolId == "interruptor") ToggleTool("interruptor", practiceObject);
            moduleInCase = false;
            Inventory.Remove("interruptor");
            RecordWorkshopEvent("Interruptor anclado en el riel de práctica");
        }
        public bool ReturnPracticeModule()
        {
            if (!Inventory.TryStore("interruptor","Interruptor de práctica",WorkshopItemSize.Sleeve,equip: ToggleModule)) return false;
            moduleInCase = true;
            return true;
        }
    }
}
