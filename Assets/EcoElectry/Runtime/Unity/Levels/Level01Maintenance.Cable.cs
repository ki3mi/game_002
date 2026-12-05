using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public sealed partial class Level01Maintenance
    {
        [SerializeField] private WorkshopItemDefinition pliers, insulatingTape;
        private Level01Fixture workingCable;

        private bool CableToolsReady => survival.HasFieldTool(pliers);

        private bool InCableWorkingPosition(Level01Fixture fixture) =>
            explorer.OnWorkshopLadder && climbHeight >= .65f &&
            Vector3.Distance(explorer.Eyes.position, fixture.Focus) < 1.52f &&
            Vector3.Dot(explorer.AimRay.direction, (fixture.Focus - explorer.Eyes.position).normalized) > .29f;

        private bool CanWorkCable(Level01Fixture fixture) =>
            fixture != null && fixture.NeedsPliers &&
            fixture.Discovered && fixture.HasFault && !controls.IsPowered(fixture.Circuit) &&
            CableToolsReady && (fixture.InitialFault == Level01Fixture.Fault.BurnedOutlet
                ? Vector3.Distance(explorer.Eyes.position, fixture.Focus) < Reach
                : InCableWorkingPosition(fixture));

        private void BeginCableWork(Level01Fixture fixture)
        {
            if (!explorer.CanReach || !CanWorkCable(fixture)) return;
            bool outlet = fixture.InitialFault == Level01Fixture.Fault.BurnedOutlet;
            if (!survival.OpenCableRepair(pliers.Visual, fixture.transform, () => CompleteCableWork(fixture), outlet)) return;
            workingCable = fixture;
            observed = null;
            scanProgress = 0f;
            waypoint.Hide();
            SetHudVisible(false);
        }

        private void TickCableWork()
        {
            if (!survival.CableRepairOpen || (!workingCable.Repaired && !CanWorkCable(workingCable)))
            {
                EndCableWork();
                return;
            }
            if (survival.IsPaused) return;
            AdvanceFear();
            if (attackTime >= 0f) EndCableWork();
        }

        private bool CompleteCableWork(Level01Fixture fixture)
        {
            if (workingCable != fixture || !CanWorkCable(fixture)) return false;
            fixture.Repair(verified: true);
            return true;
        }

        private void EndCableWork()
        {
            workingCable = null;
            if (survival != null && survival.CableRepairOpen) survival.CloseWorkshopInspection();
        }
    }
}
