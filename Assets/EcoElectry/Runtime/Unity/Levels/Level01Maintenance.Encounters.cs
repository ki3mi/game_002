using System.Collections.Generic;
using EcoElectry.Unity.Bootstrap;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    internal enum AnomalySpecies { Vigia, Susurrador, Parca }

    public sealed partial class Level01Maintenance
    {
        private const float SusurradorReach = 1.28f;
        private const float SusurradorReticleRadius = .13f;
        private const float ParcaGazeSeconds = .9f;
        private static readonly float[] GroundTurns = { 0f, 35f, -35f, 75f, -75f };
        private static readonly float[] CeilingTurns = { 0f, 36f, -36f, 78f, -78f, 120f, -120f };
        private readonly HashSet<AnomalySpecies> encounteredAnomalies = new();
        private readonly AnomalySpecies[] encounterOrder = { AnomalySpecies.Susurrador,AnomalySpecies.Parca,AnomalySpecies.Vigia };
        private CorridorCreatureRig creature;
        private AnomalySpecies activeSpecies;
        private bool encounterActive, retreating;
        private int encounterIndex;
        private float nextEncounter, encounterTime, gaze, blockedFor, retreatTime;
        private Vector3 ceilingPoint, ceilingNormal, travelDirection;

        private Vector3 VigiaFace => anomaly.position + anomaly.up * (vigiaRenderer != null
            ? Mathf.Max(.7f,vigiaRenderer.bounds.size.y * .91f) : 2.2f);

        private void AdvanceEncounters(float dt)
        {
            signal.GrainInterference = MaintenanceUi.ReducedMotion ? .2f : .49f;
            signal.DarkSpecks = MaintenanceUi.ReducedMotion ? .08f : .36f;
            if (!encounterActive)
            {
                if (anomaly != null) anomaly.gameObject.SetActive(false);
                if (Time.time < nextEncounter) return;
                // A ceiling-free room can defer the crawler. Keep the other two encounters available.
                for (int attempt = 0; attempt < encounterOrder.Length; attempt++)
                {
                    AnomalySpecies species = encounterOrder[encounterIndex++ % encounterOrder.Length];
                    if (TryStartEncounter(species)) return;
                }
                nextEncounter = Time.time + 2.1f;
                return;
            }

            encounterTime += dt;
            Vector3 face = activeSpecies == AnomalySpecies.Vigia ? VigiaFace : creature.FaceCenter;
            RegisterSighting(activeSpecies,face);
            switch (activeSpecies)
            {
                case AnomalySpecies.Susurrador: AdvanceSusurrador(dt); break;
                case AnomalySpecies.Parca: AdvanceParca(dt); break;
                default: AdvanceVigia(dt); break;
            }
        }

        private bool TryStartEncounter(AnomalySpecies species)
        {
            Vector3 point;
            if (species == AnomalySpecies.Susurrador)
            {
                if (!TryPosition(9f,4.6f,out point) || !TryCeiling(point + Vector3.up * 1.7f,3.3f,out RaycastHit roof))
                    return false;
                ceilingPoint = roof.point;
                ceilingNormal = roof.normal;
                point = ceilingPoint + ceilingNormal * .51f;
            }
            else
            {
                float offset = species == AnomalySpecies.Parca ? (Random.value < .5f ? -55f : 55f) : 0f;
                if (!TryPosition(9f,4.4f,out point,directionOffset:offset)) return false;
            }
            travelDirection = Vector3.ProjectOnPlane(explorer.transform.position - point,Vector3.up).normalized;
            if (travelDirection.sqrMagnitude < .01f) travelDirection = -explorer.transform.forward;
            if (species == AnomalySpecies.Vigia)
            {
                if (!ShowEntity(point)) return false;
            }
            else
            {
                creature = CorridorCreatureRig.Create(transform,species == AnomalySpecies.Susurrador);
                if (creature == null) return false;
                creature.Place(point,Quaternion.LookRotation(travelDirection,Vector3.up));
                creature.Pose(0f,ceilingPoint,ceilingNormal,species == AnomalySpecies.Susurrador,0f,explorer.Eyes.position);
            }

            activeSpecies = species;
            encounterActive = true;
            retreating = false;
            encounterTime = gaze = blockedFor = retreatTime = 0f;
            Transform source = species == AnomalySpecies.Vigia ? anomaly : creature.Root;
            GameplayAudio.Play(source,reveal,species == AnomalySpecies.Susurrador ? .39f : .16f,12f);
            return true;
        }

        private void AdvanceSusurrador(float dt)
        {
            Vector3 player = explorer.transform.position;
            Vector3 toward = Vector3.ProjectOnPlane(player - creature.Root.position,Vector3.up);
            if (!retreating && (explorer.FlashlightReaches(creature.FaceCenter,creature.FaceRadius) ||
                explorer.FlashlightReaches(creature.VisualBounds.center,.32f)))
            {
                retreating = true;
                retreatTime = blockedFor = 0f;
                GameplayAudio.Play(creature.Root,reveal,.37f,10f);
            }
            if (!retreating && toward.sqrMagnitude < SusurradorReach * SusurradorReach &&
                creature.FaceCenter.y > explorer.Eyes.position.y &&
                FaceOverlapsReticle(creature.FaceCenter,creature.FaceRadius,SusurradorReticleRadius))
            {
                Strike(AnomalySpecies.Susurrador,creature.Root,creature.Face,"Miraste el rostro cuando estaba sobre ti.");
                return;
            }

            if (retreating) retreatTime += dt;
            Vector3 direction = toward.sqrMagnitude > .02f ? toward.normalized : travelDirection;
            if (retreating) direction = -direction;
            float speed = retreating ? 7.5f : toward.magnitude > .6f ? 2.36f : 0f;
            if (speed > 0f && TryClimb(direction,speed,dt,out Vector3 advanced))
            {
                blockedFor = 0f;
                travelDirection = advanced;
            }
            else if (speed > 0f) blockedFor += dt;
            creature.Pose(speed > 0f && blockedFor <= 0f ? speed : 0f,ceilingPoint,ceilingNormal,true,dt,
                retreating ? (Vector3?)null : explorer.Eyes.position);
            if (retreating && (retreatTime >= 2.3f || blockedFor >= .75f) ||
                blockedFor >= 4f || encounterTime >= 32f || toward.sqrMagnitude > 18f * 18f)
                FinishEncounter();
        }

        private bool TryClimb(Vector3 direction,float speed,float dt,out Vector3 advanced)
        {
            Vector3 position = creature.Root.position;
            foreach (float degrees in CeilingTurns)
            {
                Vector3 stepDirection = Quaternion.Euler(0f,degrees,0f) * direction;
                float step = Mathf.Min(.28f,speed * dt);
                if (step <= .0001f) break;
                if (explorer.TryAimHit(new Ray(position,stepDirection),step + .38f,
                        QueryTriggerInteraction.Ignore,out _)) continue;
                Vector3 from = ceilingPoint + stepDirection * step + ceilingNormal * 1f;
                if (!TryCeiling(from,1.55f,out RaycastHit roof) || Mathf.Abs(roof.point.y - ceilingPoint.y) > .38f)
                    continue;
                ceilingPoint = roof.point;
                ceilingNormal = roof.normal;
                Quaternion facing = Quaternion.LookRotation(stepDirection,Vector3.up);
                creature.Place(ceilingPoint + ceilingNormal * .51f,
                    Quaternion.RotateTowards(creature.Root.rotation,facing,360f * dt));
                advanced = stepDirection;
                return true;
            }
            advanced = default;
            return false;
        }

        private bool TryCeiling(Vector3 floor,float range,out RaycastHit roof) =>
            explorer.TryAimHit(new Ray(floor,Vector3.up),range,QueryTriggerInteraction.Ignore,out roof) &&
            Vector3.Dot(roof.normal,Vector3.down) >= .74f;

        private void AdvanceParca(float dt)
        {
            creature.Pose(0f,Vector3.zero,Vector3.up,false,dt,explorer.Eyes.position);
            float distance = Vector3.Distance(explorer.transform.position,creature.Root.position);
            Vector3 face = creature.FaceCenter;
            bool inSight = ClearSight(explorer.Eyes.position,face,creature.FaceRadius);
            if (encounterTime > 1.08f)
            {
                Vector3 torso = creature.VisualBounds.center;
                bool steady = FaceOverlapsReticle(face,creature.FaceRadius,.115f) ||
                    FaceOverlapsReticle(torso,.22f,.115f);
                gaze = steady ? gaze + dt : Mathf.MoveTowards(gaze,0f,dt * 3f);
                if (explorer.FlashlightReaches(face,creature.FaceRadius) ||
                    explorer.FlashlightReaches(torso,.30f))
                    Strike(AnomalySpecies.Parca,creature.Root,creature.Face,"Iluminaste a la Parca.");
                else if (distance < 1.62f && (inSight || ClearSight(explorer.Eyes.position,torso,.16f)))
                    Strike(AnomalySpecies.Parca,creature.Root,creature.Face,"Te acercaste demasiado a la Parca.");
                else if (gaze >= ParcaGazeSeconds)
                    Strike(AnomalySpecies.Parca,creature.Root,creature.Face,"Sostuviste la mirada demasiado tiempo.");
            }
            if (attackTime >= 0f) return;
            blockedFor = inSight ? 0f : blockedFor + dt;
            if (encounterTime >= 29f || distance > 15f || (encounterTime > 7f && blockedFor > 2.6f))
                FinishEncounter();
        }

        private void AdvanceVigia(float dt)
        {
            Vector3 player = explorer.transform.position;
            Vector3 offset = player - anomaly.position;
            Vector3 direction = Vector3.ProjectOnPlane(offset,Vector3.up).normalized;
            if (encounterTime > .78f && offset.magnitude < 1.14f && ClearSight(explorer.Eyes.position,VigiaFace,.16f))
            {
                Strike(AnomalySpecies.Vigia,anomaly,null,"El Vigía te alcanzó.");
                return;
            }
            blockedFor += dt;
            foreach (float turn in GroundTurns)
            {
                Vector3 forward = Quaternion.Euler(0f,turn,0f) * direction;
                float step = 2.9f * dt;
                Vector3 chest = anomaly.position + Vector3.up * .98f;
                if (forward.sqrMagnitude < .01f ||
                    explorer.TryAimHit(new Ray(chest,forward),step + .39f,QueryTriggerInteraction.Ignore,out _) ||
                    !explorer.TryAimHit(new Ray(chest + forward * step,Vector3.down),1.4f,
                        QueryTriggerInteraction.Ignore,out RaycastHit floor) || floor.normal.y < .74f) continue;
                anomaly.SetPositionAndRotation(floor.point,Quaternion.RotateTowards(anomaly.rotation,
                    Quaternion.LookRotation(forward),310f * dt));
                blockedFor = 0f;
                break;
            }
            if (blockedFor > 3.8f || encounterTime > 29f || offset.sqrMagnitude > 20f * 20f)
                FinishEncounter();
        }

        private void Strike(AnomalySpecies species,Transform assailant,Transform face,string cause)
        {
            encounteredAnomalies.Add(species);
            BeginAttack(species,assailant,face,cause);
        }

        private void FinishEncounter()
        {
            if (creature != null)
            {
                creature.Root.gameObject.SetActive(false);
                Destroy(creature.Root.gameObject);
                creature = null;
            }
            if (anomaly != null) anomaly.gameObject.SetActive(false);
            encounterActive = false;
            nextEncounter = Time.time + Random.Range(4.8f,8f);
        }
    }
}
