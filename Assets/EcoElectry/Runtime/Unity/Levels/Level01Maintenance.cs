using System;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Player;
using EcoElectry.Unity.Survival;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace EcoElectry.Unity.Levels
{
    [DefaultExecutionOrder(15)]
    public sealed partial class Level01Maintenance : MonoBehaviour
    {
        [Serializable]
        private struct MapTile
        {
            public Rect Floor;
            public int Circuit;
        }

        [SerializeField] private HorrorCorridorExplorer explorer;
        [SerializeField] private SurvivalScene survival;
        [SerializeField] private Level01CircuitControls controls;
        [SerializeField] private Level01Fixture[] fixtures;
        [SerializeField] private string[] circuitNames;
        [SerializeField] private MapTile[] tiles;
        [SerializeField] private Transform origin, controlRoom, ladder, ladderGrip;
        [SerializeField] private Collider ladderTarget;
        [SerializeField] private GameObject[] spares;
        [SerializeField] private GameObject tube;

        private const float ScanSeconds = .8f;
        private const float Reach = 2.4f;
        private bool[] visited;
        private Camera view;
        private IntroductionWaypoint waypoint;
        private Level01Fixture observed;
        private float scanProgress;
        private int CarriedTubes => survival.FieldTubeCount;
        private bool hasSeenControl, mapOpen;
        private string actionPrompt;
        private string objectiveText;
        private Transform objectiveTarget;

        private void Start()
        {
            view = explorer.WorkshopView;
            visited = new bool[tiles.Length];
            controls.Changed += RefreshPower;
            RefreshPower();
            BuildHud();
            PrepareThreat();
        }

        private void OnDestroy()
        {
            if (controls != null) controls.Changed -= RefreshPower;
        }

        private void RefreshPower()
        {
            foreach (Level01Fixture fixture in fixtures)
                fixture.SetPower(controls.IsPowered(fixture.Circuit));
        }

        private void LateUpdate()
        {
            if (view == null || gameObject.scene != SceneManager.GetActiveScene()) return;
            foreach (Level01Fixture fixture in fixtures) fixture.Tick(Time.time);
            if (AdvanceAttack()) return;
            Keyboard keys = Keyboard.current;
            if (mapOpen)
            {
                if (keys != null && (keys.mKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame))
                    SetMap(false);
                return;
            }

            bool active = explorer.CanReach && survival.IsReady;
            SetHudVisible(active);
            if (!active)
            {
                waypoint.Hide();
                observed = null;
                scanProgress = 0;
                return;
            }
            DiscoverFloor();
            if (keys?.mKey.wasPressedThisFrame == true)
            {
                SetMap(true);
                return;
            }

            AdvanceFear();
            if (attackTime >= 0f) return;
            bool wasCarrying = carryingLadder;
            TickLadder(keys);
            SelectObservation(keys?.qKey.isPressed == true);
            actionPrompt = null;
            if (!wasCarrying && explorer.TryAimHit(explorer.AimRay, Reach, QueryTriggerInteraction.Collide, out RaycastHit hit))
                OfferAction(hit, keys?.eKey.wasPressedThisFrame == true);
            UpdateObjective();
            RefreshHud();
        }

        private void DiscoverFloor()
        {
            Vector3 local = origin.InverseTransformPoint(explorer.transform.position);
            Vector2 point = new(local.x, local.z);
            for (int i = 0; i < tiles.Length; i++)
                if (!visited[i] && tiles[i].Floor.Contains(point)) visited[i] = true;
            Vector3 delta = explorer.transform.position - controlRoom.position;
            if (Mathf.Abs(delta.y) < 2f && new Vector2(delta.x,delta.z).sqrMagnitude <= 2.3f * 2.3f)
                hasSeenControl = true;
        }

        private void SelectObservation(bool scanning)
        {
            Ray ray = explorer.AimRay;
            Level01Fixture next = null;
            float best = .982f;
            foreach (Level01Fixture fixture in fixtures)
            {
                if (!fixture.HasFault || fixture.Discovered) continue;
                Vector3 delta = fixture.Focus - ray.origin;
                float distance = delta.magnitude;
                if (distance < .03f) continue;
                Vector3 direction = delta / distance;
                float alignment = Vector3.Dot(direction, ray.direction);
                if (alignment <= best) continue;
                if (!explorer.TryAimHit(new Ray(ray.origin, direction), distance + .12f,
                    QueryTriggerInteraction.Collide, out RaycastHit hit) ||
                    hit.collider.GetComponentInParent<Level01Fixture>() != fixture) continue;
                best = alignment;
                next = fixture;
            }
            if (next != observed || !scanning || best < .995f) scanProgress = 0f;
            observed = next;
            if (observed == null || !scanning || best < .995f) return;
            scanProgress += Time.deltaTime;
            if (scanProgress < ScanSeconds) return;
            observed.Discovered = true;
            survival.ShowWorkshopNotice($"{observed.Description} registrado en el croquis.");
            GameplayAudio.Play(transform, GameplayAudio.Shared?.panelVerify, .3f);
            observed = null;
            scanProgress = 0f;
        }

        private void OfferAction(RaycastHit hit, bool pressed)
        {
            if (carryingLadder) return;
            if (controls.TryGetControl(hit.collider, out string caption, out Action toggle))
            {
                Offer(hit, caption, pressed, toggle);
                return;
            }
            if (!explorer.OnWorkshopLadder && hit.collider == ladderTarget)
            {
                Offer(hit, LadderNearby ? "Recoger escalera   [R]  Subir" : "Recoger escalera", pressed, PickLadder);
                return;
            }
            foreach (GameObject spare in spares)
            {
                if (!hit.transform.IsChildOf(spare.transform)) continue;
                Offer(hit, "Recoger tubo de repuesto", pressed, () =>
                {
                    if (!spare.activeSelf) return;
                    if (!survival.StoreFieldTube(tube))
                    {
                        survival.ShowWorkshopNotice("Las fundas están llenas.");
                        return;
                    }
                    explorer.ShowHeldItem(tube);
                    spare.SetActive(false);
                    GameplayAudio.Play(transform, GameplayAudio.Shared?.partPickup, .45f);
                });
                return;
            }
            Level01Fixture fixture = hit.collider.GetComponentInParent<Level01Fixture>();
            if (fixture == null || !fixture.HasFault) return;
            if (!fixture.Discovered) return;
            if (controls.IsPowered(fixture.Circuit))
            {
                actionPrompt = $"Corta el circuito de {circuitNames[fixture.Circuit]}";
                return;
            }
            if (fixture.NeedsTube && !explorer.OnWorkshopLadder && fixture.Focus.y - explorer.Eyes.position.y > 1.35f)
            {
                actionPrompt = "Coloca la escalera bajo el fluorescente";
                return;
            }
            if (fixture.NeedsTube && CarriedTubes == 0)
            {
                actionPrompt = "Recoge un tubo en Limpieza";
                return;
            }
            Offer(hit, fixture.NeedsTube ? "Cambiar tubo" : fixture.InitialFault == Level01Fixture.Fault.BurnedCable
                ? "Sustituir tramo de cable" : "Ajustar tapa de canaleta", pressed, () =>
            {
                if (!fixture.HasFault || controls.IsPowered(fixture.Circuit)) return;
                if (fixture.NeedsTube)
                {
                    if (!survival.UseFieldTube()) return;
                    explorer.ShowHeldItem(tube);
                }
                fixture.Repair();
                GameplayAudio.Play(transform, GameplayAudio.Shared?.partInstall, .55f);
                survival.ShowWorkshopNotice("Reparación hecha. Restablece el circuito para comprobarla.");
            });
        }

        private void Offer(RaycastHit hit, string label, bool pressed, Action use)
        {
            actionPrompt = "[E]  " + label;
            explorer.FocusHand(hit.transform, hit.point);
            if (pressed) explorer.InteractWithHand(use);
        }

        private void UpdateObjective()
        {
            objectiveTarget = null;
            if (!hasSeenControl)
            {
                objectiveText = "Localiza los tableros en Limpieza";
                objectiveTarget = controlRoom;
                return;
            }
            int outstanding = 0;
            Level01Fixture isolated = null, recorded = null, awaitingTest = null, needsStock = null;
            foreach (Level01Fixture fixture in fixtures)
            {
                if (fixture.InitialFault == Level01Fixture.Fault.None || fixture.Tested) continue;
                outstanding++;
                if (!fixture.Discovered) continue;
                if (fixture.Repaired) awaitingTest ??= fixture;
                else if (fixture.NeedsTube && CarriedTubes == 0) needsStock ??= fixture;
                else if (controls.IsPowered(fixture.Circuit)) recorded ??= fixture;
                else isolated ??= fixture;
            }
            if (isolated != null)
            {
                objectiveText = $"Repara · {isolated.Description.ToLowerInvariant()}";
                objectiveTarget = isolated.transform;
            }
            else if (awaitingTest != null || recorded != null || needsStock != null)
            {
                objectiveText = awaitingTest != null ? $"Comprueba · {circuitNames[awaitingTest.Circuit]}" :
                    recorded != null ? $"Aísla · {circuitNames[recorded.Circuit]}" : "Recoge tubos de repuesto en Limpieza";
                objectiveTarget = controlRoom;
            }
            else objectiveText = outstanding == 0 ? "Alumbrado comprobado" : "Explora y registra las averías con Q";
        }

        private void SetMap(bool open)
        {
            mapOpen = open;
            observed = null;
            scanProgress = 0f;
            waypoint.Hide();
            survival.SetExternalMenu(open);
            SetHudVisible(!open);
        }
    }
}
