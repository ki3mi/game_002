using System;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public sealed class Level01Fixture : MonoBehaviour
    {
        public enum Fault { None, Flicker, BurnedTube, BurnedCable, LooseCover, BurnedOutlet }

        [SerializeField] private int circuit;
        [SerializeField] private Fault fault;
        [SerializeField] private Light[] beams = Array.Empty<Light>();
        [SerializeField] private Renderer[] surfaces = Array.Empty<Renderer>();
        [SerializeField] private Material lit, unlit;
        [SerializeField] private Material burnt;
        [SerializeField] private GameObject repairedPart;
        [SerializeField] private GameObject damageDetail;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private Collider target;
        [SerializeField] private Renderer outletPlate;

        internal int Circuit => circuit;
        internal Fault InitialFault => fault;
        internal bool NeedsTube => fault is Fault.Flicker or Fault.BurnedTube;
        internal bool NeedsPliers => fault is Fault.BurnedCable or Fault.BurnedOutlet;
        internal bool Discovered { get; set; }
        internal bool Repaired { get; private set; }
        internal bool Tested { get; private set; }
        internal bool HasFault => fault != Fault.None && !Repaired;
        internal Vector3 Focus => target != null ? target.bounds.center : transform.position;
        internal Vector3 TubeCenter => surfaces.Length != 0 && surfaces[0] != null ? surfaces[0].bounds.center : Focus;
        internal Material RemovedTubeMaterial => burnt != null ? burnt : unlit;
        internal string Description => fault switch
        {
            Fault.Flicker => "Tubo intermitente",
            Fault.BurnedTube => "Tubo quemado",
            Fault.BurnedCable => "Cable quemado",
            Fault.LooseCover => "Tapa de canaleta suelta",
            Fault.BurnedOutlet => "Tomacorriente dañado",
            _ => "Fluorescente"
        };

        private bool powered;
        private bool? emitting;
        private float phase;
        private float nextSpark;
        private Material intactOutletPlate;

        private void Awake()
        {
            phase = Mathf.Repeat(transform.position.x * 2.13f + transform.position.z * 1.87f, 17f);
            nextSpark = Time.time + 1f + phase * .21f;
            if (repairedPart != null) repairedPart.SetActive(false);
            if (outletPlate != null) intactOutletPlate = outletPlate.sharedMaterial;
        }

        internal void SetOutletFault(bool damaged)
        {
            fault = damaged ? Fault.BurnedOutlet : Fault.None;
            if (outletPlate != null) outletPlate.sharedMaterial = damaged && burnt != null ? burnt : intactOutletPlate;
        }

        internal void SetPower(bool value)
        {
            powered = value;
            if (powered && Repaired) Tested = true;
            ApplyPower(Time.time);
        }

        internal void Repair(bool verified = false)
        {
            Repaired = true;
            Tested |= verified;
            if (outletPlate != null) outletPlate.sharedMaterial = intactOutletPlate;
            emitting = null;
            if (damageDetail != null) damageDetail.SetActive(false);
            if (sparks != null) sparks.Clear();
            if (repairedPart != null)
            {
                repairedPart.SetActive(true);
                foreach (Renderer surface in surfaces)
                    if (surface != null) surface.enabled = false;
            }
            ApplyPower(Time.time);
        }

        internal void SetTubeRemoved(bool removed)
        {
            if (surfaces.Length > 0 && surfaces[0] != null) surfaces[0].enabled = !removed;
            if (damageDetail != null) damageDetail.SetActive(HasFault && !removed);
        }

        internal void Tick(float now, Vector3 listener)
        {
            if (powered && fault == Fault.Flicker && !Repaired) ApplyPower(now);
            if (!powered || !HasFault || sparks == null || now < nextSpark) return;
            if ((listener - sparks.transform.position).sqrMagnitude > 110f) return;
            nextSpark = now + 2.1f + Mathf.PerlinNoise(now,phase) * 3.2f;
            if (!sparks.isPlaying) sparks.Play();
            sparks.Emit(Bootstrap.MaintenanceUi.ReducedMotion ? 1 : 5);
            GameplayAudio.Play(sparks.transform,GameplayAudio.Shared?.cableConnect,.19f,9f);
        }

        internal bool Reaches(Vector3 position)
        {
            if (emitting != true) return false;
            foreach (Light beam in beams)
            {
                if (beam == null || !beam.isActiveAndEnabled) continue;
                Vector3 delta = position - beam.transform.position;
                if (delta.sqrMagnitude <= beam.range * beam.range &&
                    (beam.type != LightType.Spot || Vector3.Dot(beam.transform.forward,delta.normalized) >=
                        Mathf.Cos(beam.spotAngle * .5f * Mathf.Deg2Rad))) return true;
            }
            return false;
        }

        private void ApplyPower(float now)
        {
            float flicker = Mathf.Repeat(now + phase, 4.7f);
            bool intermittent = flicker < 2.85f || flicker >= 3.38f && flicker < 3.78f;
            bool on = powered && (Repaired || fault is Fault.None or Fault.LooseCover ||
                fault == Fault.Flicker && intermittent);
            if (emitting == on) return;
            emitting = on;
            foreach (Light beam in beams)
                if (beam != null) beam.enabled = on;
            Material material = on ? lit : HasFault && burnt != null ? burnt : unlit;
            if (material == null) return;
            foreach (Renderer surface in surfaces)
                if (surface != null) surface.sharedMaterial = material;
        }
    }
}
