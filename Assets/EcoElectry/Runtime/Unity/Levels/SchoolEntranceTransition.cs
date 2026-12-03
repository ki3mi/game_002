using System.Collections;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Player;
using EcoElectry.Unity.Survival;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace EcoElectry.Unity.Levels
{
    internal sealed class SchoolEntranceTransition
    {
        private const string DefaultSchool = "Assets/EcoElectry/Content/Scenes/Level01.unity";
        private readonly Transform door, left, right;
        private readonly Quaternion leftClosed, rightClosed;
        private readonly int destination;
        private float swing;
        private bool open;
        internal bool Entering { get; private set; }

        internal SchoolEntranceTransition(Transform marker,string scene)
        {
            destination = SceneUtility.GetBuildIndexByScenePath(string.IsNullOrEmpty(scene) ? DefaultSchool : scene);
            door = marker.Find("Puertas acristaladas de entrada");
            if (door == null) return;
            left = door.Find("Bisagra izquierda");
            right = door.Find("Bisagra derecha");
            if (left == null || right == null) return;
            leftClosed = left.localRotation;
            rightClosed = right.localRotation;
            foreach (MonoBehaviour control in door.GetComponentsInChildren<MonoBehaviour>())
                control.enabled = false;
        }

        internal void Tick(HorrorCorridorExplorer explorer,IntroductionWaypoint guide,WorkshopTraining training,SurvivalScene survival)
        {
            if (Entering || !explorer.CanReach || training.InventoryOpen) return;
            if (!survival.CollectedDepartureBattery)
            {
                Transform supplies = training.transform.Find("Almacenamiento y electricidad/Estantería de repuestos/Caja de suministros");
                GuideTo(supplies, "Suministros", "Recoge la batería de la caja de suministros.");
                return;
            }
            int missing = training.MissingDepartureFuses;
            if (missing > 0)
            {
                GuideTo(training.NextDepartureFuse, "Fusibles F-02",
                    $"Recoge los fusibles F-02 del estante ({3 - missing}/3).");
                return;
            }
            if (door == null || left == null || right == null)
            {
                guide.ShowInstruction("Dirígete a la entrada principal del colegio.");
                return;
            }
            Vector3 local = door.InverseTransformPoint(explorer.transform.position);
            if (open)
            {
                swing = Mathf.MoveTowards(swing,1f,Time.deltaTime*2.7f);
                left.localRotation = leftClosed * Quaternion.Euler(0,-93f*swing,0);
                right.localRotation = rightClosed * Quaternion.Euler(0,93f*swing,0);
                if (swing >= .8f && Mathf.Abs(local.x) < 1.18f && local.z >= .16f && local.z < 1f)
                    Enter(guide,training,survival);
            }
            if (Entering) return;
            guide.ShowTutorial(explorer.WorkshopView,door.TransformPoint(0,1.48f,-.12f),"Entrada principal",
                open ? "Cruza la puerta para entrar al colegio." : "Ve a la entrada principal y pulsa E para abrir.");
            if (open || !explorer.TryAimHit(explorer.AimRay,2.7f,QueryTriggerInteraction.Collide,out RaycastHit hit) ||
                !hit.transform.IsChildOf(door)) return;
            explorer.FocusHand(hit.transform,hit.point);
            if (Keyboard.current?.eKey.wasPressedThisFrame == true)
                explorer.InteractWithHand(() => { open = true; GameplayAudio.PlayDoor(door); });

            void GuideTo(Transform target, string label, string instruction)
            {
                if (target != null) guide.ShowTutorial(explorer.WorkshopView,target.position,label,instruction);
                else guide.ShowInstruction(instruction);
            }
        }

        private void Enter(IntroductionWaypoint guide,WorkshopTraining training,SurvivalScene survival)
        {
            if (destination < 0) return;
            Entering = true;
            SurvivalRun.CutSupply();
            training.RetainEquipment();
            survival.SetExternalMenu(true);
            HorrorCorridorExplorer.SetCursorLocked(true);
            guide.Hide();
            var transition = new GameObject("Fundido de entrada al colegio").AddComponent<SchoolSceneFade>();
            transition.Begin(destination);
        }
    }

    internal sealed class SchoolSceneFade : MonoBehaviour
    {
        internal void Begin(int destination)
        {
            DontDestroyOnLoad(gameObject);
            StartCoroutine(FadeTo(destination));
        }

        private IEnumerator FadeTo(int destination)
        {
            RectTransform canvas = MaintenanceUi.CanvasFor(transform,"Fundido",500);
            var layer = MaintenanceUi.Tint(MaintenanceUi.Fill(canvas,"Negro"),Color.black);
            var cover = canvas.gameObject.AddComponent<CanvasGroup>();
            cover.alpha = 0f;
            layer.raycastTarget = true;
            for (float t=0;t<.45f;t+=Time.unscaledDeltaTime)
            {
                cover.alpha = Mathf.SmoothStep(0f,1f,t/.45f);
                yield return null;
            }
            cover.alpha = 1f;
            var load = SceneManager.LoadSceneAsync(destination,LoadSceneMode.Single);
            if (load != null) yield return load;
            var equipment = FindAnyObjectByType<SurvivalScene>();
            if (equipment != null && equipment.IsReady) equipment.SetExternalMenu(true);
            yield return new WaitForSecondsRealtime(.22f);
            for (float t=0;t<.4f;t+=Time.unscaledDeltaTime)
            {
                cover.alpha = 1f-Mathf.SmoothStep(0f,1f,t/.4f);
                yield return null;
            }
            if (equipment != null && equipment.IsReady) equipment.SetExternalMenu(false);
            Destroy(gameObject);
        }
    }
}
