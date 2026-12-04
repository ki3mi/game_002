using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public sealed partial class Level01Maintenance
    {
        [SerializeField] private WorkshopItemDefinition pliers, insulatingTape;
        private Level01Fixture workingCable;
        private float cableElapsed;
        private int cablePhase;

        private bool CableToolsReady => survival.HasFieldTool(pliers) && survival.HasFieldTool(insulatingTape);

        private bool CanWorkCable(Level01Fixture fixture) =>
            explorer.CanReach && explorer.OnWorkshopLadder && climbHeight >= .65f &&
            Vector3.Distance(explorer.Eyes.position,fixture.Focus) < 1.52f &&
            Vector3.Dot(explorer.AimRay.direction,(fixture.Focus - explorer.Eyes.position).normalized) > .29f &&
            fixture.Discovered && fixture.HasFault && !controls.IsPowered(fixture.Circuit) && CableToolsReady;

        private void BeginCableWork(Level01Fixture fixture)
        {
            if (!CanWorkCable(fixture)) return;
            workingCable = fixture;
            cableElapsed = 0f;
            cablePhase = 0;
            observed = null;
            explorer.EquipWorkshopTool(pliers.Visual);
        }

        private void TickCableWork(bool cancel)
        {
            if (cancel || !CanWorkCable(workingCable))
            {
                EndCableWork(false);
                return;
            }
            AdvanceFear();
            if (attackTime >= 0f)
            {
                EndCableWork(false);
                return;
            }
            cableElapsed += Time.deltaTime;
            Vector3 front = Vector3.ProjectOnPlane(workingCable.Focus - explorer.Eyes.position,Vector3.up).normalized;
            if (front.sqrMagnitude < .01f) front = explorer.transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up,front);
            Vector3 splice = workingCable.Focus - front * .16f - Vector3.up * .14f;
            Vector3 left = splice - side * .15f - front * .06f;
            Vector3 right = splice + side * .12f - front * .13f;
            float weight = Ease(cableElapsed / .48f) * (1f - Ease((cableElapsed - 3.15f) / .37f));
            if (cableElapsed < 1.42f)
            {
                float cut = Ease((cableElapsed - .53f) / .40f);
                right += (front * .05f - side * .055f) * cut;
                if (cableElapsed >= .91f && cablePhase == 0)
                {
                    cablePhase = 1;
                    GameplayAudio.Play(workingCable.transform,GameplayAudio.Shared?.partInstall,.42f,5f);
                }
                actionPrompt = "Preparando el empalme con el alicate";
            }
            else
            {
                if (cablePhase < 2)
                {
                    cablePhase = 2;
                    explorer.EquipWorkshopTool(insulatingTape.Visual);
                }
                float wrap = Ease((cableElapsed - 1.42f) / 1.64f);
                float turn = wrap * 2f * Mathf.PI * 2f;
                right = splice + side * Mathf.Lerp(.085f,.015f,wrap) +
                    (front * Mathf.Cos(turn) * .065f + Vector3.up * Mathf.Sin(turn) * .076f) - front * .09f;
                actionPrompt = "Aislando el empalme con cinta";
            }
            var guidingHand = new WorkshopHandPose(front,Vector3.up,.51f,.68f);
            var workingHand = new WorkshopHandPose(front,side,.72f);
            explorer.SetWorkshopPose(weight,.01f,left,right,guidingHand,workingHand);
            RefreshHud();
            if (cableElapsed >= 3.52f) EndCableWork(true);
        }

        private void EndCableWork(bool repaired)
        {
            Level01Fixture fixture = workingCable;
            workingCable = null;
            if (explorer != null)
            {
                if (survival != null) survival.RestoreFieldToolVisual();
                explorer.SetWorkshopPose(0f,0f,null,null);
            }
            if (!repaired || fixture == null) return;
            fixture.Repair();
            GameplayAudio.Play(fixture.transform,GameplayAudio.Shared?.partInstall,.54f,5f);
            survival.ShowWorkshopNotice("Empalme aislado. Restablece el circuito para comprobarlo.");
        }
    }
}
