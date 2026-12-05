using System;
using System.Collections.Generic;
using System.Linq;
using EcoElectry.Application.Survival;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public sealed class WorkshopInventory
    {
        public sealed class Item
        {
            public string Id { get; }
            public string Label { get; }
            public WorkshopItemSize Size { get; }
            public int Quantity { get; internal set; }
            public GameObject Visual { get; internal set; }
            internal int PerSlot { get; }
            internal Action Equip { get; set; }
            internal FuseCartridge Fuse { get; set; }
            internal bool? FuseReading { get; set; }

            internal Item(string id, string label, WorkshopItemSize size, int quantity, int perSlot, Action equip, GameObject visual)
            {
                Id = id;
                Label = label;
                Size = size;
                Quantity = quantity;
                PerSlot = perSlot;
                Equip = equip;
                Visual = visual;
            }
        }

        private readonly Dictionary<string, Item> items = new(StringComparer.Ordinal);
        public IEnumerable<Item> Items => items.Values;
        internal bool TryStoreFuse(FuseCartridge cartridge, GameObject model)
        {
            if (items.ContainsKey(cartridge.Id) ||
                !TryStore(cartridge.Id, $"Fusible {cartridge.Reference}", WorkshopItemSize.Pocket, visual: model)) return false;
            items[cartridge.Id].Fuse = cartridge;
            return true;
        }
        internal int Count(string id) => items.TryGetValue(id, out Item item) ? item.Quantity : 0;

        internal void TrySetFieldVisual(string id, GameObject visual, Action equip)
        {
            if (visual == null || !items.TryGetValue(id,out Item item)) return;
            item.Visual = visual;
            item.Equip = equip;
        }
        public int Capacity(WorkshopItemSize size) => size == WorkshopItemSize.Pocket ? 6 : size == WorkshopItemSize.Sleeve ? 4 : 6;
        public int Used(WorkshopItemSize size) => items.Values.Where(entry => entry.Size == size)
            .Sum(entry => Slots(entry.Quantity, entry.PerSlot));

        public bool TryStore(WorkshopItemDefinition definition, int quantity = 1, Action equip = null) =>
            definition != null && TryStore(definition.ItemId, definition.DisplayName, definition.Size, quantity, definition.StackLimit, equip, definition.Visual);

        internal bool TryStore(string id, string label, WorkshopItemSize size, int quantity = 1, int stackLimit = 1,
            Action equip = null, GameObject visual = null)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(label) || quantity < 1 || stackLimit < 1) return false;
            items.TryGetValue(id, out Item existing);
            if (existing != null && (existing.Size != size || existing.PerSlot != stackLimit)) return false;
            int used = Used(size) - (existing == null ? 0 : Slots(existing.Quantity, stackLimit));
            long total = (long)(existing?.Quantity ?? 0) + quantity;
            if (total > int.MaxValue || used + (long)Slots((int)total, stackLimit) > Capacity(size)) return false;
            if (existing == null) items.Add(id, new Item(id, label, size, quantity, stackLimit, equip, visual));
            else { existing.Quantity = (int)total; if (equip != null) existing.Equip = equip; }
            return true;
        }

        public bool Remove(string id, int quantity = 1)
        {
            if (string.IsNullOrEmpty(id) || quantity < 1 || !items.TryGetValue(id, out Item item) || item.Quantity < quantity) return false;
            item.Quantity -= quantity;
            if (item.Quantity == 0) items.Remove(id);
            return true;
        }

        public bool TryEquip(string id)
        {
            if (string.IsNullOrEmpty(id) || !items.TryGetValue(id, out Item item) || item.Equip == null) return false;
            item.Equip();
            return true;
        }

        internal void SetCount(string id, string name, WorkshopItemSize size, int count, int stackLimit = 1, Action equip = null)
        {
            if (items.TryGetValue(id, out Item item))
            {
                if (item.Quantity == count) return;
                if (item.Quantity > count) Remove(id, item.Quantity - count);
                else TryStore(id, name, size, count - item.Quantity, stackLimit, equip);
            }
            else if (count > 0) TryStore(id, name, size, count, stackLimit, equip);
        }

        private static int Slots(int amount, int stackLimit) => (amount - 1) / stackLimit + 1;
    }
}
