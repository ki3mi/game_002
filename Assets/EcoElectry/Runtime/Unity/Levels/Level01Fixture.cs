using System;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public sealed class Level01Fixture : MonoBehaviour
    {
        public enum Fault { None, Flicker, BurnedTube, BurnedCable, LooseCover }

        [SerializeField] private int circuit;
        [SerializeField] private Fault fault;
        [SerializeField] private Light[] beams = Array.Empty<Light>();
        [SerializeField] private Renderer[] surfaces = Array.Empty<Renderer>();
        [SerializeField] private Material lit, unlit;
        [SerializeField] private GameObject repairedPart;
        [SerializeField] private Collider target;

        internal int Circuit => circuit;
        internal Fault InitialFault => fault;
        internal bool NeedsTube => fault is Fault.Flicker or Fault.BurnedTube;
        internal bool Discovered { get; set; }
        internal bool Repaired { get; private set; }
        internal bool Tested { get; private set; }
        internal bool HasFault => fault != Fault.None && !Repaired;
        internal Vector3 Focus => target != null ? target.bounds.center : transform.position;
        internal string Description => fault switch
        {
            Fault.Flicker => "Tubo intermitente",
            Fault.BurnedTube => "Tubo quemado",
            Fault.BurnedCable => "Cable quemado",
            Fault.LooseCover => "Tapa de canaleta suelta",
            _ => "Fluorescente"
        };

        private bool powered;
        private bool? emitting;
        private float phase;

        private void Awake()
        {
            phase = Mathf.Repeat(transform.position.x * 2.13f + transform.position.z * 1.87f, 17f);
            if (repairedPart != null) repairedPart.SetActive(false);
        }

        internal void SetPower(bool value)
        {
            powered = value;
            if (powered && Repaired) Tested = true;
            ApplyPower(Time.time);
        }

        internal void Repair()
        {
            Repaired = true;
            if (repairedPart != null)
            {
                repairedPart.SetActive(true);
                foreach (Renderer surface in surfaces)
                    if (surface != null) surface.enabled = false;
            }
            ApplyPower(Time.time);
        }

        internal void Tick(float now)
        {
            if (powered && fault == Fault.Flicker && !Repaired) ApplyPower(now);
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
            bool on = powered && (Repaired || fault is Fault.None or Fault.LooseCover ||
                fault == Fault.Flicker && Mathf.PerlinNoise(now * 9f, phase) > .42f);
            if (emitting == on) return;
            emitting = on;
            foreach (Light beam in beams)
                if (beam != null) beam.enabled = on;
            Material material = on ? lit : unlit;
            if (material == null) return;
            foreach (Renderer surface in surfaces)
                if (surface != null) surface.sharedMaterial = material;
        }
    }
}
