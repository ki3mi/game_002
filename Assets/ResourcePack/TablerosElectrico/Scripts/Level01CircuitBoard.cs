using System;
using EcoElectry.Unity.Levels;
using UnityEngine;

namespace TablerosEnergia
{
    public sealed class Level01CircuitBoard : Level01CircuitControls
    {
        [SerializeField] private ModularBoard general, interior;
        [SerializeField] private BoardSlot generalFeed;
        [SerializeField] private BoardSlot[] branches;
        [SerializeField] private string[] labels;
        [SerializeField] private AudioClip outage;
        [SerializeField] private Material branchMark;
        private TextMesh[] branchPlates;
        private BoardDoorInteractable generalDoor, interiorDoor;

        public override event Action Changed;

        private void Start()
        {
            foreach (BoardSlot slot in branches) Install(slot);
            foreach (BoardSlot slot in general.Slots)
                if (slot.Role is BoardSlotRole.Main or BoardSlotRole.Terminals || slot == generalFeed) Install(slot);
            foreach (BoardSlot slot in interior.Slots)
                if (slot.Role is BoardSlotRole.Differential or BoardSlotRole.Terminals) Install(slot);
            general.SetExternalSupply(true, true);
            interior.ConnectFeed(general, generalFeed.SlotId);
            generalDoor = general.GetComponentInChildren<BoardDoorInteractable>();
            interiorDoor = interior.GetComponentInChildren<BoardDoorInteractable>();
            branchPlates = new TextMesh[branches.Length];
            for (int i = 0; i < branches.Length; i++)
            {
                string plate = $"{i + 1:00}  {labels[i]}";
                branchPlates[i] = branches[i].transform.Find(plate)?.GetComponent<TextMesh>();
                if (branchPlates[i] != null)
                {
                    branchPlates[i].color = new Color32(35,50,64,255);
                    branchPlates[i].characterSize = .012f;
                }
                if (branchMark == null || branches[i].InstalledObject == null) continue;
                foreach (MeshRenderer mark in branches[i].InstalledObject.GetComponentsInChildren<MeshRenderer>())
                    if (mark.name.EndsWith("_MarcaNominal",StringComparison.Ordinal)) mark.sharedMaterial = branchMark;
            }
            UpdateBranchPlates();
            general.Changed += OnBoardChanged;
            interior.Changed += OnBoardChanged;
            Changed?.Invoke();
        }

        private void OnDestroy()
        {
            if (general != null) general.Changed -= OnBoardChanged;
            if (interior != null) interior.Changed -= OnBoardChanged;
        }

        private void OnBoardChanged(ModularBoard _) => Changed?.Invoke();

        private void UpdateBranchPlates()
        {
            if (branchPlates == null) return;
            for (int i = 0; i < branchPlates.Length; i++)
            {
                var door = branches[i].Board == general ? generalDoor : interiorDoor;
                if (branchPlates[i] != null) branchPlates[i].gameObject.SetActive(door == null || door.IsOpen);
            }
        }

        private static void Install(BoardSlot slot)
        {
            if (!slot.IsOccupied) slot.TryInstall(slot.AcceptedPart);
            slot.SwitchControl?.SetState(true);
        }

        public override bool IsPowered(int circuit) =>
            circuit >= 0 && circuit < branches.Length && branches[circuit].IsEnergized;

        public override bool TryGetControl(Collider target, out string caption, out Action use)
        {
            caption = null;
            use = null;
            if (!target.transform.IsChildOf(transform)) return false;
            var door = target.GetComponentInParent<BoardDoorInteractable>();
            if (door != null)
            {
                caption = door.IsOpen ? "Cerrar tablero" : "Abrir tablero";
                use = () =>
                {
                    door.Toggle();
                    UpdateBranchPlates();
                    EcoElectry.Unity.GameplayAudio.PlayDoor(door.transform);
                };
                return true;
            }
            var slot = target.GetComponentInParent<BoardSlot>();
            if (slot?.SwitchControl == null) return false;
            int index = Array.IndexOf(branches, slot);
            string label = index >= 0 ? labels[index] : slot == generalFeed ? "Alimentación · luces interiores" : slot.DisplayName;
            caption = (slot.RequestedOn ? "Cortar · " : "Restablecer · ") + label;
            use = () =>
            {
                bool cutsFeed = slot.IsEnergized && slot.RequestedOn &&
                    (slot == generalFeed || slot.Role is BoardSlotRole.Main or BoardSlotRole.Differential);
                slot.SwitchControl.ToggleState();
                EcoElectry.Unity.GameplayAudio.PlayBoardSwitch(slot.SwitchControl.transform,cutsFeed ? outage : null);
            };
            return true;
        }
    }
}
