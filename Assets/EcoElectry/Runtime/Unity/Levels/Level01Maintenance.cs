using System;
using System.Collections.Generic;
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
        [SerializeField] private Transform upperExit;
        [SerializeField] private MonoBehaviour upperDoor;
        [SerializeField] private Collider stairBlocker;

        private const float ScanSeconds = .8f;
        private const float Reach = 2.4f;
        private bool[] visited;
        private float[] inkProgress;
        private Camera view;
        private IntroductionWaypoint waypoint;
        private Level01Fixture observed;
        private Level01Fixture trackedFixture;
        private float scanProgress;
        private int CarriedTubes => survival.FieldTubeCount;
        private bool hasSeenControl, journalOpen, leavingLevel;
        private string actionPrompt;
        private string objectiveText;
        private Transform objectiveTarget;

        private void Start()
        {
            view = explorer.WorkshopView;
            visited = new bool[tiles.Length];
            inkProgress = new float[tiles.Length];
            ladderSolid = Array.Find(ladder.GetComponents<BoxCollider>(), box => !box.isTrigger);
            controls.Changed += RefreshPower;
            ChooseOutletFaults();
            RefreshPower();
            CacheMapArchitecture();
            BuildHud();
            PrepareThreat();
        }

        private void OnDestroy()
        {
            if (bodyDragMaterial != null) Destroy(bodyDragMaterial);
            if (controls != null) controls.Changed -= RefreshPower;
            if (workingFixture != null) EndTubeWork(false);
            if (workingCable != null) EndCableWork();
        }

        private void RefreshPower()
        {
            foreach (Level01Fixture fixture in fixtures)
                fixture.SetPower(controls.IsPowered(fixture.Circuit));
        }

        private void ChooseOutletFaults()
        {
            var outlets = new List<Level01Fixture>();
            foreach (Level01Fixture fixture in fixtures)
                if (fixture.InitialFault == Level01Fixture.Fault.BurnedOutlet) outlets.Add(fixture);
            for (int i = 0; i < outlets.Count; i++)
            {
                int selected = i < 2 ? UnityEngine.Random.Range(i, outlets.Count) : i;
                (outlets[i], outlets[selected]) = (outlets[selected], outlets[i]);
                outlets[i].SetOutletFault(i < 2);
            }
        }

        private void LateUpdate()
        {
            if (view == null || gameObject.scene != SceneManager.GetActiveScene()) return;
            if (leavingLevel) return;
            foreach (Level01Fixture fixture in fixtures) fixture.Tick(Time.time, explorer.Eyes.position);
            if (AdvanceAttack()) return;
            Keyboard keys = Keyboard.current;
            if (workingFixture != null)
            {
                TickTubeWork(keys?.escapeKey.wasPressedThisFrame == true);
                return;
            }
            if (workingCable != null)
            {
                TickCableWork();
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
                survival.OpenFieldMap(false);
                return;
            }
            if (keys?.jKey.wasPressedThisFrame == true)
            {
                survival.OpenFieldMap(true);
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
            UpdateUpperExit();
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
            survival.ShowWorkshopNotice($"{observed.Description} registrado en el mapa.");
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
            if (!explorer.OnWorkshopLadder && hit.transform.IsChildOf(ladder))
            {
                Offer(hit, LadderNearby ? "Recoger escalera   [R]  Subir" : "Recoger escalera", pressed, PickLadder);
                return;
            }
            WorkshopInventoryPickup tool = hit.collider.GetComponentInParent<WorkshopInventoryPickup>();
            if (tool != null && (tool.Item == pliers || tool.Item == insulatingTape))
            {
                Offer(hit, "Recoger " + tool.Item.DisplayName.ToLowerInvariant(), pressed, () =>
                {
                    if (!tool.isActiveAndEnabled) return;
                    if (!survival.CollectFieldTool(tool))
                    {
                        survival.ShowWorkshopNotice("No hay espacio para la herramienta en el estuche.");
                        return;
                    }
                    explorer.ShowHeldItem(tool.Item.Visual);
                    GameplayAudio.Play(transform,GameplayAudio.Shared?.partPickup,.4f);
                });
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
            if (upperExit != null && hit.transform.IsChildOf(upperExit) && !ExitReady)
            {
                actionPrompt = "Completa las revisiones para abrir el piso superior";
                return;
            }
            if (fixture == null || !fixture.HasFault) return;
            if (!fixture.Discovered) return;
            if (controls.IsPowered(fixture.Circuit))
            {
                actionPrompt = $"Corta el circuito de {circuitNames[fixture.Circuit]}";
                return;
            }
            if (fixture.NeedsTube && !InTubeWorkingPosition(fixture))
            {
                actionPrompt = "Coloca la escalera bajo el fluorescente y sube";
                return;
            }
            bool needsLadder = !fixture.NeedsTube && fixture.Focus.y - origin.position.y >= 2.55f;
            if (needsLadder && (!explorer.OnWorkshopLadder || climbHeight < .65f))
            {
                actionPrompt = "Usa la escalera para alcanzar la canaleta";
                return;
            }
            if (fixture.NeedsTube && CarriedTubes == 0)
            {
                actionPrompt = "Recoge un tubo en Limpieza";
                return;
            }
            if (fixture.NeedsPliers && !CableToolsReady)
            {
                actionPrompt = "Recoge el alicate en Limpieza";
                return;
            }
            if (fixture.InitialFault == Level01Fixture.Fault.BurnedCable && !InCableWorkingPosition(fixture))
            {
                actionPrompt = "Acerca la escalera al tramo quemado";
                return;
            }
            string action = fixture.InitialFault switch
            {
                Level01Fixture.Fault.BurnedOutlet => "Inspeccionar tomacorriente",
                Level01Fixture.Fault.BurnedCable => "Inspeccionar cable quemado",
                _ => fixture.NeedsTube ? "Cambiar tubo" : "Ajustar tapa de canaleta"
            };
            Offer(hit, action, pressed, () =>
            {
                if (!fixture.HasFault || controls.IsPowered(fixture.Circuit)) return;
                if (needsLadder && (!explorer.OnWorkshopLadder || climbHeight < .65f)) return;
                if (fixture.NeedsTube)
                {
                    BeginTubeWork(fixture);
                    return;
                }
                if (fixture.NeedsPliers)
                {
                    BeginCableWork(fixture);
                    return;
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
                else if ((fixture.NeedsTube && CarriedTubes == 0) ||
                    (fixture.NeedsPliers && !CableToolsReady)) needsStock ??= fixture;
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
                    recorded != null ? $"Aísla · {circuitNames[recorded.Circuit]}" :
                    needsStock.NeedsTube ? "Recoge tubos de repuesto en Limpieza" : "Recoge el alicate en Limpieza";
                objectiveTarget = controlRoom;
            }
            else if (outstanding != 0) objectiveText = "Explora y registra las averías con Q";
            else if (!survival.FieldFuseRepaired)
            {
                objectiveText = "Termina la caja mural de fusibles";
                objectiveTarget = controlRoom;
            }
            else
            {
                objectiveText = "Sube al segundo piso";
                objectiveTarget = upperExit;
            }
            if (trackedFixture != null && !trackedFixture.Tested)
            {
                objectiveText = trackedFixture.Repaired ? $"Comprueba · {circuitNames[trackedFixture.Circuit]}" :
                    $"Seguimiento · {trackedFixture.Description.ToLowerInvariant()}";
                objectiveTarget = trackedFixture.Repaired || controls.IsPowered(trackedFixture.Circuit)
                    ? controlRoom : trackedFixture.transform;
            }
        }

        internal void SelectLedger(bool revisions) => journalOpen = revisions;
        internal bool HandlesEscape => workingFixture != null || workingCable != null || attackTime >= 0f;

        private bool ExitReady
        {
            get
            {
                if (!survival.FieldFuseRepaired) return false;
                foreach (Level01Fixture fixture in fixtures)
                    if (fixture.InitialFault != Level01Fixture.Fault.None && !fixture.Tested) return false;
                return true;
            }
        }

        private void UpdateUpperExit()
        {
            if (upperExit == null || upperDoor == null || stairBlocker == null) return;
            bool ready = ExitReady;
            stairBlocker.enabled = !ready;
            upperDoor.enabled = ready;
            if (!ready) return;
            Vector3 local = upperExit.InverseTransformPoint(explorer.transform.position);
            if (Mathf.Abs(local.x) > .50f || Mathf.Abs(local.y) > .52f || local.z < .16f || local.z > .65f) return;
            int index = SceneUtility.GetBuildIndexByScenePath("Assets/EcoElectry/Content/Scenes/Level02.unity");
            if (index < 0) return;
            leavingLevel = true;
            survival.RetainFieldEquipment();
            survival.SetExternalMenu(true);
            HorrorCorridorExplorer.SetCursorLocked(true);
            waypoint.Hide();
            SetHudVisible(false);
            new GameObject("Fundido · Segundo piso").AddComponent<SchoolSceneFade>().Begin(index);
        }
    }
}
