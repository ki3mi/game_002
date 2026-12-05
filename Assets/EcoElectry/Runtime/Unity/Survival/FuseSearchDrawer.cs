using EcoElectry.Application.Survival;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoElectry.Unity.Survival
{
    [DisallowMultipleComponent]
    public sealed class FuseSearchDrawer : MonoBehaviour
    {
        [SerializeField] private Transform fuseSocket;
        [SerializeField] private Renderer frontPanel;

        private Vector3 closedPosition;
        private BoxCollider fuseCollider;
        private float travel;

        internal bool IsOpen { get; private set; }

        private void Awake() => closedPosition = transform.localPosition;

        internal void Toggle()
        {
            IsOpen = !IsOpen;
            if (IsOpen) frontPanel.shadowCastingMode = ShadowCastingMode.Off;
            GameplayAudio.Play(transform, GameplayAudio.Shared?.door, .22f, 4f);
        }

        private void Update()
        {
            float next = Mathf.MoveTowards(travel, IsOpen ? 1f : 0f, Time.deltaTime * 4f);
            if (Mathf.Approximately(next, travel)) return;

            travel = next;
            transform.localPosition = closedPosition + Vector3.back * (.34f * Mathf.SmoothStep(0f, 1f, travel));
            if (travel == 0f) frontPanel.shadowCastingMode = ShadowCastingMode.On;
            if (fuseCollider != null) fuseCollider.enabled = IsOpen && travel >= .85f;
        }

        internal void PlaceFuse(FuseRepairDefinition definition, FuseCartridge cartridge)
        {
            GameObject model = Instantiate(definition.Fuse, fuseSocket, false);
            model.name = "Fusible F-02";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * .24f;
            fuseCollider = model.AddComponent<BoxCollider>();
            fuseCollider.size = new Vector3(.86f, .25f, .26f);
            fuseCollider.enabled = false;
            var target = model.AddComponent<FuseRepairInteractable>();
            target.Configure(FuseRepairInteractable.Kind.Spare, definition);
            target.ClassroomFuse = cartridge;
        }
    }
}
