using System.Linq;
using EcoElectry.Application.Survival;
using EcoElectry.Unity.Player;
using UnityEngine;

namespace EcoElectry.Unity.Survival
{
    public sealed partial class SurvivalScene
    {
        private enum RepairView { None, Box, Spares, Note, Journal, Inventory, LooseFuse, Cable }

        [SerializeField] private FuseRepairDefinition repairDefinition;
        [SerializeField] private FuseRepairInteractable spareCase;
        [SerializeField] private FuseSearchDrawer[] fuseDrawers;

        private FuseRepair repair;
        private Levels.WorkshopInventory.Item inspectedFuse;
        private FuseMeter looseFuseMeter;
        private FuseRepairInteractable aimedRepair;
        private RepairView repairView;
        private bool driverEquipped;
        private bool taskSheetOpen;
        private string repairFeedback;
        private AudioClip continuityClip;
        private AudioSource continuityAudio;

        private void PrepareRepair()
        {
            if (repairDefinition == null) return;
            repair = repairDefinition.Enter(session);
            if (repair.ClueRead) spareCase?.OpenSupplyCase();
            PlaceClassroomFuses();
        }

        private void PlaceClassroomFuses()
        {
            if (fuseDrawers == null || fuseDrawers.Length == 0) return;

            // A scene reload keeps the hiding places for the current run.
            var random = new System.Random(SurvivalRun.FuseSearchSeed);
            var workingDrawer = fuseDrawers[random.Next(fuseDrawers.Length)];
            PlaceClassroomFuse(workingDrawer, 0);

            var classrooms = fuseDrawers.Where(drawer => drawer.transform.parent != workingDrawer.transform.parent)
                .GroupBy(drawer => drawer.transform.parent).Select(group => group.ToArray()).ToList();
            for (int i = 0; i < 3 && classrooms.Count > 0; i++)
            {
                int room = random.Next(classrooms.Count);
                var drawers = classrooms[room];
                PlaceClassroomFuse(drawers[random.Next(drawers.Length)], i + 1);
                classrooms.RemoveAt(room);
            }
        }

        private void PlaceClassroomFuse(FuseSearchDrawer drawer, int index)
        {
            string id = $"{repair.Spare.Id}-aula-{index}";
            if (!repair.ClassroomFuseCollected(id) && (index != 0 || repair.WorldSpareAvailable))
                drawer.PlaceFuse(repairDefinition, new FuseCartridge(id, repair.Spare.Reference, index == 0));
        }

        internal bool FieldFuseRepaired => repair == null || repair.Completed;
        internal int FieldFusesMeasured => repair == null ? 0 : CountInstalledReadings();
        internal string FieldFuseNextStep => repair == null ? "" : WorkbenchHint();

        private int CountInstalledReadings()
        {
            int count = 0;
            for (int position = 0; position < FuseRepair.SlotCount; position++)
            {
                int cartridge = repair.At((FusePosition)position);
                if (cartridge >= 0 && repair.TryGetReading(cartridge,out bool conducts) && conducts) count++;
            }
            return count;
        }

        private string RepairPrompt(FuseRepairInteractable target) => target.Type switch
        {
            FuseRepairInteractable.Kind.Box => "E  Inspeccionar caja de fusibles",
            FuseRepairInteractable.Kind.Spares => repair.ClueRead ? "E  Leer nota de repuestos" : "E  Inspeccionar caja de repuestos",
            FuseRepairInteractable.Kind.Drawer => target.GetComponent<FuseSearchDrawer>().IsOpen
                ? "E  Cerrar casillero" : "E  Abrir casillero",
            _ => "E  Recoger fusible"
        };

        private void InteractRepairWorld(FuseRepairInteractable target)
        {
            if (target == null || !target.isActiveAndEnabled) return;
            switch (target.Type)
            {
                case FuseRepairInteractable.Kind.Box:
                    ShowRepairView(RepairView.Box);
                    break;
                case FuseRepairInteractable.Kind.Spares:
                    ShowRepairView(repair.ClueRead ? RepairView.Note : RepairView.Spares);
                    break;
                case FuseRepairInteractable.Kind.Drawer:
                    target.GetComponent<FuseSearchDrawer>().Toggle();
                    break;
                case FuseRepairInteractable.Kind.DamagedSpare:
                case FuseRepairInteractable.Kind.Spare:
                    if (target.ClassroomFuse is FuseCartridge cartridge)
                    {
                        if (fieldEquipment?.Inventory.TryStoreFuse(cartridge, repairDefinition.Fuse) != true)
                        {
                            Notify("No hay espacio en el bolsillo del estuche.");
                            break;
                        }
                        repair.MarkClassroomFuseCollected(cartridge.Id);
                        Notify("Fusible guardado. Puedes medirlo en el estuche.");
                    }
                    else if (repair.TryStoreWorkshopSpare())
                    {
                        fieldEquipment?.SyncFieldFuses();
                        Notify("F-02 añadido al estuche.");
                    }
                    else break;
                    explorer.ShowHeldItem(target.gameObject);
                    GameplayAudio.Play(transform, GameplayAudio.Shared?.partPickup, .54f);
                    target.gameObject.SetActive(false);
                    break;
            }
        }

        internal bool InspectInventoryFuse(Levels.WorkshopInventory.Item item)
        {
            if (item?.Fuse == null || item.Visual == null || fieldEquipment == null) return false;
            fieldEquipment.SetInventory(false);
            inspectedFuse = item;
            looseFuseMeter = new FuseMeter(item.Fuse, conducts => item.FuseReading = conducts);
            looseFuseMeter.ContinuityReached += PlayContinuityTone;
            repairView = RepairView.LooseFuse;
            GetPreview().ShowLooseFuse(item.Visual, item.Fuse);
            HorrorCorridorExplorer.SetCursorLocked(false);
            return true;
        }

        internal bool HasSupplyNote => repair?.ClueRead == true;

        private void OpenSpareCaseLatch()
        {
            if (repairView != RepairView.Spares) return;
            repair.ReadClue();
            spareCase.OpenSupplyCase();
            GameplayAudio.Play(spareCase.transform, GameplayAudio.Shared?.door, .22f, 4f);
            ShowRepairView(RepairView.Note);
        }

        private void ShowRepairView(RepairView next)
        {
            if (repairView == RepairView.Box) StowRepairProbes();
            repairView = next;
            repairFeedback = "";
            taskSheetOpen = false;
            switch (next)
            {
                case RepairView.Box:
                    GetPreview().ShowFuseBox(repairDefinition, repair);
                    fuseTools ??= new Levels.WorkshopCaseModels(12f);
                    driverModel = fuseTools.Thumbnail(repairDefinition.Screwdriver,"destornillador");
                    repair.Meter.ContinuityReached -= PlayContinuityTone;
                    repair.Meter.ContinuityReached += PlayContinuityTone;
                    break;
                case RepairView.Spares:
                    GetPreview().ShowSpares(repairDefinition);
                    break;
                case RepairView.Inventory:
                    GetPreview().ShowSpareFuse(repairDefinition, repair.Spare);
                    break;
                default:
                    preview?.Hide();
                    break;
            }
            HorrorCorridorExplorer.SetCursorLocked(false);
        }

        private void CloseRepair()
        {
            if (repairView == RepairView.None) return;
            if (repairView == RepairView.Cable) CloseCableRepair();
            if (looseFuseMeter != null)
            {
                looseFuseMeter.ContinuityReached -= PlayContinuityTone;
                if (inspectedFuse.FuseReading == false)
                {
                    fieldEquipment.Inventory.Remove(inspectedFuse.Id);
                    Notify("Fusible sin continuidad descartado.");
                }
                looseFuseMeter = null;
                inspectedFuse = null;
            }
            if (repair != null) repair.Meter.ContinuityReached -= PlayContinuityTone;
            StowRepairProbes();
            driverEquipped = false;
            repairView = RepairView.None;
        }

        private void StowRepairProbes()
        {
            (cableRepair?.Meter ?? looseFuseMeter ?? repair?.Meter)?.StoreProbes();
            heldProbe = null;
            if (continuityAudio != null) continuityAudio.Stop();
        }

        private void PlayContinuityTone()
        {
            if (continuityClip == null)
            {
                const int rate = 24000;
                var samples = new float[rate / 6];
                for (int i = 0; i < samples.Length; i++)
                {
                    float envelope = Mathf.Clamp01(Mathf.Min(i, samples.Length - i - 1) / 188f);
                    samples[i] = .35f * envelope * Mathf.Sin(2f * Mathf.PI * 1780f * i / rate);
                }
                continuityClip = AudioClip.Create("Continuidad", samples.Length, 1, rate, false);
                continuityClip.SetData(samples, 0);
                continuityAudio = gameObject.AddComponent<AudioSource>();
                continuityAudio.playOnAwake = false;
                continuityAudio.spatialBlend = 0;
            }
            continuityAudio.PlayOneShot(continuityClip);
        }

        private void InteractWithFuseBox(InspectionPreview.Hit hit)
        {
            if (preview.IsMovingRepairPart || repair.Completed || hit.Kind == InspectionPreview.TargetKind.None) return;
            repairFeedback = "";
            if (!repair.SupplyCut)
            {
                repairFeedback = "Comprueba el corte en el tablero de Mantenimiento antes de intervenir.";
                return;
            }

            if (hit.Kind == InspectionPreview.TargetKind.Probe)
            {
                driverEquipped = false;
                var probe = (MeterProbe)hit.Index;
                repair.Meter.Lift(probe);
                heldProbe = heldProbe == probe ? null : probe;
                return;
            }

            if (heldProbe.HasValue)
            {
                if (hit.Kind == InspectionPreview.TargetKind.FuseTerminal &&
                    repair.Meter.TryContact(heldProbe.Value, hit.Index, hit.Terminal))
                    heldProbe = null;
                else repairFeedback = "Apoya la punta en un extremo metálico del fusible del banco.";
                return;
            }

            switch (hit.Kind)
            {
                case InspectionPreview.TargetKind.Screw:
                    if (!repair.CoverOn) repairFeedback = "Coloca la tapa antes de fijarla.";
                    else if (!driverEquipped) repairFeedback = "Equipa el destornillador para girar el tornillo.";
                    else if (repair.TryTurnScrew(hit.Index))
                    {
                        preview.MoveScrew(hit.Index, repair.IsFastened(hit.Index));
                        if (repair.Completed) GameplayAudio.Play(transform, GameplayAudio.Shared?.panelVerify, .46f);
                    }
                    else repairFeedback = "Retira la tapa y revisa los fusibles.";
                    break;
                case InspectionPreview.TargetKind.Cover:
                    if (repair.TryMoveCover())
                    {
                        driverEquipped = false;
                        preview.MoveCover(repair);
                    }
                    else repairFeedback = repair.CoverOn ? "Retira los cuatro tornillos para liberar la tapa." :
                        "Monta los tres fusibles compatibles y comprobados antes de cerrar.";
                    break;
                case InspectionPreview.TargetKind.FuseSlot:
                    MountFuse(hit.Index);
                    break;
                case InspectionPreview.TargetKind.Fuse:
                case InspectionPreview.TargetKind.FuseTerminal:
                    SelectFuse(hit.Index);
                    break;
            }
        }

        private void SelectFuse(int index)
        {
            if (preview.IsMovingRepairPart || repair.Completed || !repair.SupplyCut) return;
            var previous = repair.Position(index);
            if (previous == FusePosition.Bench) return;
            int bench = repair.At(FusePosition.Bench);
            if (repair.TryMoveToBench(index))
            {
                StowRepairProbes();
                preview.MoveFuse(index, previous, bench, repair);
                repairFeedback = "";
            }
            else repairFeedback = "Retira la tapa para acceder al banco de pruebas.";
        }

        private void StageWorkshopFuse()
        {
            if (preview.IsMovingRepairPart) return;
            if (repair.Position(FuseRepair.SlotCount) == FusePosition.World && !TryStageSpare())
            {
                repairFeedback = "Comprueba el fusible abierto con el multímetro antes de preparar el repuesto.";
                return;
            }
            fieldEquipment?.SyncFieldFuses();
            SelectFuse(FuseRepair.SlotCount);
        }

        private Levels.WorkshopInventory.Item MeasuredSpare => fieldEquipment?.Inventory.Items
            .FirstOrDefault(item => item.FuseReading == true && item.Fuse?.Reference == repair.Spare.Reference);

        private bool TryStageSpare()
        {
            var spare = MeasuredSpare;
            if (spare == null) return repair.TryUseWorkshopFuse();
            return repair.TryUseMeasuredSpare(spare.Fuse) && fieldEquipment.Inventory.Remove(spare.Id);
        }

        private void MountFuse(int slot)
        {
            int index = repair.At(FusePosition.Bench);
            FuseMountResult result = repair.TryMount(slot);
            repairFeedback = result switch
            {
                FuseMountResult.Incompatible => $"La ranura {(char)('A' + slot)} requiere {repair.RequiredReference(slot)}.",
                FuseMountResult.Unverified => "Mide la continuidad de este fusible antes de instalarlo.",
                FuseMountResult.Open => "El fusible está abierto. Déjalo en la bandeja y monta un repuesto sano.",
                FuseMountResult.Blocked => "Coloca primero un fusible en el banco de pruebas.",
                _ => ""
            };
            if (result != FuseMountResult.Mounted) return;
            StowRepairProbes();
            preview.MoveFuse(index, FusePosition.Bench, -1, repair);
            GameplayAudio.Play(transform, GameplayAudio.Shared?.partInstall, .66f);
        }
    }
}
