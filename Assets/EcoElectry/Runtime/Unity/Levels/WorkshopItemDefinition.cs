using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public enum WorkshopItemSize { Pocket, Sleeve, Wearable }

    [CreateAssetMenu(menuName = "EcoElectry/Equipo del estuche")]
    public sealed class WorkshopItemDefinition : ScriptableObject
    {
        [SerializeField] private string itemId;
        [SerializeField] private string displayName;
        [SerializeField] private WorkshopItemSize size;
        [SerializeField, Min(1)] private int stackLimit = 1;
        [SerializeField] private GameObject visual;

        public string ItemId => itemId;
        public string DisplayName => displayName;
        public WorkshopItemSize Size => size;
        public int StackLimit => Mathf.Max(1, stackLimit);
        public GameObject Visual => visual;
    }
}
