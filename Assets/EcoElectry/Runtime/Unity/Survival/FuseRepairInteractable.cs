using EcoElectry.Application.Survival;
using UnityEngine;

namespace EcoElectry.Unity.Survival
{
    [DisallowMultipleComponent]
    public sealed class FuseRepairInteractable : MonoBehaviour
    {
        internal enum Kind { Box, Spares, Spare, Drawer, DamagedSpare }

        internal static readonly Quaternion OpenSupplyLid = Quaternion.Euler(111f, 0f, 0f);

        [SerializeField] private Kind kind;
        [SerializeField] private FuseRepairDefinition definition;

        internal Kind Type => kind;
        internal FuseRepairDefinition Definition => definition;
        internal FuseCartridge ClassroomFuse { get; set; }

        internal void Configure(Kind type, FuseRepairDefinition repairDefinition)
        {
            kind = type;
            definition = repairDefinition;
        }

        internal void OpenSupplyCase() => transform.Find("Tapa").localRotation = OpenSupplyLid;
    }
}
