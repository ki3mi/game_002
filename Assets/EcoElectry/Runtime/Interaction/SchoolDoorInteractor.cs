using PuertaAssets;
using EcoElectry.Unity.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EcoElectry.Unity.Interaction
{
    [DefaultExecutionOrder(10)]
    [DisallowMultipleComponent, RequireComponent(typeof(CharacterController))]
    public sealed class SchoolDoorInteractor : MonoBehaviour
    {
        [SerializeField] private Camera view = null;
        [SerializeField, Min(.1f)] private float reach = 2.25f;

        private CharacterController explorer;
        private PuertaInteractable door;
        private HorrorCorridorExplorer player;

        private void Awake()
        {
            explorer = GetComponent<CharacterController>();
            player = GetComponent<HorrorCorridorExplorer>();
        }

        private void LateUpdate()
        {
            door = null;
            if (view == null || Cursor.lockState != CursorLockMode.Locked || Time.timeScale <= 0f)
                return;

            Ray aim = view.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
            if (!Physics.Raycast(aim, out RaycastHit hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
                return;

            door = hit.collider.GetComponentInParent<PuertaInteractable>();
            // The trigger across the opening also lets the player close a door from either side.
            if (door == null && hit.collider.isTrigger)
                door = hit.collider.GetComponentInChildren<PuertaInteractable>();

            if (door == null || !door.isActiveAndEnabled) return;
            PuertaInteractable target = door;
            Vector3 point = hit.point;
            player?.FocusHand(hit.transform, point);
            if (Keyboard.current?.eKey.wasPressedThisFrame != true) return;
            void MoveDoor()
            {
                if (target == null || !target.isActiveAndEnabled ||
                    Vector3.Distance(view.transform.position, point) > reach + .25f) return;
                target.Interact(explorer);
                GameplayAudio.PlayDoor(target.transform);
            }
            if (player != null) player.InteractWithHand(MoveDoor);
            else MoveDoor();
        }

        private void OnGUI()
        {
            if (door == null || !door.isActiveAndEnabled)
                return;

            Bootstrap.MaintenanceUi.DrawAction(door.InteractionPrompt);
        }
    }
}
