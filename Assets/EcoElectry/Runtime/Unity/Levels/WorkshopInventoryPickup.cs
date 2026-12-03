using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    [DisallowMultipleComponent]
    public sealed class WorkshopInventoryPickup : MonoBehaviour
    {
        [SerializeField] private WorkshopItemDefinition item;
        [SerializeField, Min(1)] private int quantity = 1;

        internal WorkshopItemDefinition Item => item;
        internal int Quantity => quantity;

        internal void Configure(WorkshopItemDefinition definition) => item = definition;

        internal bool TryCollect(WorkshopInventory inventory, System.Action equip)
        {
            if (!inventory.TryStore(item,quantity,equip)) return false;
            gameObject.SetActive(false);
            return true;
        }
    }
}
