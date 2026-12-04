using EcoElectry.Unity.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EcoElectry.Unity.Levels
{
    public sealed partial class Level01Maintenance
    {
        private const float LadderHeight = 2.22f;
        private const float HighestTread = 1.78f;
        private const float ClimbOffset = .63f;
        private readonly Collider[] ladderHits = new Collider[32];
        private BoxCollider ladderSolid;
        private bool carryingLadder;
        private float climbHeight, climbDistance;
        private Vector3 ladderStart;
        private string LadderPrompt => carryingLadder ? "[E]  Colocar escalera" : explorer.OnWorkshopLadder
            ? "[W/S]  Subir o bajar   [R]  Bajarse" : LadderNearby ? "[R]  Subir a la escalera" : null;
        private bool LadderNearby => !carryingLadder &&
            (ladder.TransformPoint(0, 0, ClimbOffset) - explorer.transform.position).sqrMagnitude < 1.15f * 1.15f;

        private void PickLadder()
        {
            if (explorer.PropGrip == null || carryingLadder || explorer.OnWorkshopLadder) return;
            carryingLadder = true;
            ladderStart = ladder.position;
            SetLadderCollisions(false);
            survival.StowFieldTool();
            explorer.SetPracticeGrip(HandGripKind.Bottle, ladderGrip);
            GameplayAudio.Play(ladder, GameplayAudio.Shared?.partPickup, .43f, 4f);
        }

        private void TickLadder(Keyboard keys)
        {
            if (carryingLadder)
            {
                CarryLadder(keys?.eKey.wasPressedThisFrame == true);
                return;
            }
            if (keys?.rKey.wasPressedThisFrame == true)
            {
                if (explorer.OnWorkshopLadder) LeaveLadder();
                else if (LadderNearby)
                {
                    climbHeight = 0f;
                    climbDistance = 0f;
                    explorer.ResetMovement();
                    explorer.OnWorkshopLadder = true;
                }
            }
            if (!explorer.OnWorkshopLadder) return;

            float input = keys == null ? 0f : (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f);
            float previousHeight = climbHeight;
            climbHeight = Mathf.Clamp(climbHeight + input * Time.deltaTime * 1.08f, 0f, HighestTread);
            Vector3 point = ladder.TransformPoint(0f, climbHeight, ClimbOffset + climbHeight * .11f);
            Vector3 position = explorer.transform.position;
            Vector3 desired = Vector3.MoveTowards(position, point, Time.deltaTime * 2.65f);
            explorer.MoveOnWorkshopLadder(desired);
            Vector3 moved = explorer.transform.position - position;
            if (Mathf.Abs(moved.y) < .001f && Mathf.Abs(climbHeight - position.y + ladder.position.y) > .2f)
                climbHeight = Mathf.Max(0f, explorer.transform.position.y - ladder.position.y);
            climbDistance += Mathf.Abs(moved.y);
            if (climbDistance >= .29f)
            {
                climbDistance -= .29f;
                GameplayAudio.Play(ladder, GameplayAudio.Shared?.partInstall, .23f, 4f);
            }
            float gripY = climbHeight + .84f;
            Vector3 left = ladder.TransformPoint(-.20f, Mathf.Min(LadderHeight, gripY + .1f), .19f);
            Vector3 right = ladder.TransformPoint(.20f, Mathf.Min(LadderHeight, gripY), .19f);
            explorer.SetWorkshopPose(.72f, .06f, left, right);
            if (climbHeight <= .001f && previousHeight <= .001f && input < 0f) LeaveLadder();
        }

        private void LeaveLadder()
        {
            explorer.OnWorkshopLadder = false;
            explorer.SetWorkshopPose(0f, 0f, null, null);
            explorer.ResetMovement();
        }

        private void CarryLadder(bool place)
        {
            Transform wrist = explorer.PropGrip;
            if (wrist == null) return;
            Quaternion rotation = Quaternion.Euler(16f, explorer.transform.eulerAngles.y + 88f, 0f);
            Vector3 wanted = wrist.position - rotation * ladderGrip.localPosition;
            Vector3 player = explorer.transform.position;
            Vector3 blockage = wanted - player;
            if (blockage.sqrMagnitude > .01f && explorer.TryAimHit(
                new Ray(player + Vector3.up * .85f, blockage.normalized), blockage.magnitude,
                QueryTriggerInteraction.Ignore, out _))
                wanted = player + Vector3.up * .09f + explorer.transform.right * .12f;
            ladder.SetPositionAndRotation(Vector3.Lerp(ladder.position,wanted,1f - Mathf.Exp(-Time.deltaTime * 19f)),rotation);
            explorer.CarryProp(ladderGrip);
            if (!place) return;

            Vector3 center = player + explorer.transform.forward * 1.23f;
            if (!explorer.TryAimHit(new Ray(center + Vector3.up * .5f,Vector3.down),1.4f,
                QueryTriggerInteraction.Ignore,out RaycastHit floor) || floor.normal.y < .92f ||
                Mathf.Abs(floor.point.y - player.y) > .35f)
            {
                survival.ShowWorkshopNotice("Busca suelo plano para apoyar la escalera.");
                return;
            }
            Quaternion facing = Quaternion.LookRotation(-explorer.transform.forward,Vector3.up);
            int hits = Physics.OverlapBoxNonAlloc(floor.point + Vector3.up * 1.12f, new Vector3(.32f,1.08f,.48f),
                ladderHits,facing,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                Transform other = ladderHits[i].transform;
                if (other.IsChildOf(ladder) || other.IsChildOf(explorer.transform)) continue;
                survival.ShowWorkshopNotice("Deja espacio alrededor de la escalera.");
                return;
            }
            ladder.SetPositionAndRotation(floor.point,facing);
            SetLadderCollisions(true);
            carryingLadder = false;
            explorer.SetPracticeGrip(HandGripKind.None);
            GameplayAudio.Play(ladder, GameplayAudio.Shared?.partInstall, .39f, 4f);
        }

        private void ReleaseLadderForAttack()
        {
            if (explorer.OnWorkshopLadder) LeaveLadder();
            if (!carryingLadder) return;
            carryingLadder = false;
            explorer.SetPracticeGrip(HandGripKind.None);
            ladder.SetPositionAndRotation(ladderStart,Quaternion.identity);
            SetLadderCollisions(true);
        }

        private void SetLadderCollisions(bool active)
        {
            ladderTarget.enabled = active;
            if (ladderSolid != null) ladderSolid.enabled = active;
        }
    }
}
