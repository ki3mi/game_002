using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    [DisallowMultipleComponent]
    public sealed class WorkshopInventoryPickup : MonoBehaviour
    {
        [SerializeField] private WorkshopItemDefinition item;
        [SerializeField, Min(1)] private int quantity = 1;
        private bool departureSupply;

        internal WorkshopItemDefinition Item => item;
        internal int Quantity => quantity;
        internal bool DepartureSupply => departureSupply;

        internal void Configure(WorkshopItemDefinition definition, bool departureSupply = false)
        {
            item = definition;
            this.departureSupply = departureSupply;
        }

        internal bool TryCollect(WorkshopInventory inventory, System.Action equip)
        {
            if (!inventory.TryStore(item,quantity,equip)) return false;
            gameObject.SetActive(false);
            return true;
        }
    }
}
