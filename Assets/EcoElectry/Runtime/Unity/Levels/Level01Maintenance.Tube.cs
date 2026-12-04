using EcoElectry.Unity.Bootstrap;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public sealed partial class Level01Maintenance
    {
        private const float TubeServiceTime = 3.2f;
        private Level01Fixture workingFixture;
        private Transform servicingTube;
        private Material[] servicingFinishes;
        private Renderer servicingGlass;
        private float workElapsed;
        private int serviceStep;

        private bool InTubeWorkingPosition(Level01Fixture fixture)
        {
            if (!explorer.OnWorkshopLadder || climbHeight < .78f) return false;
            Vector3 delta = fixture.TubeCenter - explorer.Eyes.position;
            return Mathf.Abs(delta.y) < .84f && new Vector2(delta.x,delta.z).sqrMagnitude < 1.55f * 1.55f;
        }

        private void BeginTubeWork(Level01Fixture fixture)
        {
            if (workingFixture != null || !fixture.Discovered || !fixture.HasFault || controls.IsPowered(fixture.Circuit) ||
                !InTubeWorkingPosition(fixture) || CarriedTubes <= 0) return;
            workingFixture = fixture;
            serviceStep = 0;
            workElapsed = 0f;
            observed = null;
            survival.StowFieldTool();
            servicingTube = Instantiate(tube,fixture.TubeCenter,fixture.transform.rotation,transform).transform;
            foreach (Collider part in servicingTube.GetComponentsInChildren<Collider>(true)) part.enabled = false;
            foreach (Renderer part in servicingTube.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = part.sharedMaterials;
                int glass = System.Array.FindIndex(materials,m => m != null && m.name.Contains("Difusor"));
                if (glass < 0) continue;
                servicingGlass = part;
                servicingFinishes = materials;
                var removed = (Material[])materials.Clone();
                if (fixture.RemovedTubeMaterial != null) removed[glass] = fixture.RemovedTubeMaterial;
                part.sharedMaterials = removed;
                break;
            }
            servicingTube.gameObject.SetActive(false);
        }

        private void TickTubeWork(bool cancel)
        {
            if (cancel || !explorer.CanReach || !workingFixture.HasFault ||
                !InTubeWorkingPosition(workingFixture) || controls.IsPowered(workingFixture.Circuit))
            {
                EndTubeWork(false);
                return;
            }
            AdvanceFear();
            if (attackTime >= 0f)
            {
                EndTubeWork(false);
                return;
            }
            workElapsed += Time.deltaTime;
            Vector3 socket = workingFixture.TubeCenter;
            Quaternion rotation = workingFixture.transform.rotation;
            Transform eyes = explorer.Eyes;
            Vector3 mid = eyes.position + eyes.forward * .66f;
            Vector3 lower = mid - eyes.up * .32f;
            bool reduced = MaintenanceUi.ReducedMotion;
            if (workElapsed < .62f)
            {
                float reach = Ease(workElapsed / .62f);
                SetTubePose(socket,rotation,reach);
                actionPrompt = "Gira el tubo para soltarlo";
            }
            else if (workElapsed < 1.61f)
            {
                if (serviceStep == 0)
                {
                    workingFixture.SetTubeRemoved(true);
                    servicingTube.gameObject.SetActive(true);
                    GameplayAudio.Play(workingFixture.transform,GameplayAudio.Shared?.partPickup,.38f,6f);
                    serviceStep = 1;
                }
                float t = Ease((workElapsed - .62f) / .99f);
                Vector3 pose = Vector3.Lerp(socket,lower,t);
                SetTubePose(pose,rotation * Quaternion.Euler(reduced ? 0f : -28f * t,0f,12f * t),1f - .25f * t);
                actionPrompt = "Retirando el tubo averiado";
            }
            else
            {
                if (serviceStep == 1)
                {
                    if (servicingGlass != null) servicingGlass.sharedMaterials = servicingFinishes;
                    GameplayAudio.Play(explorer.transform,GameplayAudio.Shared?.partPickup,.23f,4f);
                    serviceStep = 2;
                }
                float t = Ease((workElapsed - 1.61f) / 1.27f);
                Vector3 pose = Vector3.Lerp(lower,socket,t);
                SetTubePose(pose,rotation * Quaternion.Euler(22f * (1f - t),0f,-9f * (1f - t)),1f);
                actionPrompt = workElapsed < 2.89f ? "Encajando el tubo nuevo" : "Asegurando los contactos";
            }
            RefreshHud();
            if (workElapsed >= TubeServiceTime) EndTubeWork(survival.UseFieldTube());
        }

        private static float Ease(float fraction) => Mathf.SmoothStep(0f,1f,Mathf.Clamp01(fraction));

        private void SetTubePose(Vector3 center, Quaternion rotation, float influence)
        {
            servicingTube.SetPositionAndRotation(center,rotation);
            Vector3 axis = rotation * Vector3.right;
            if (Vector3.Dot(axis,explorer.transform.right) < 0f) axis = -axis;
            explorer.SetWorkshopPose(influence,.01f,center - axis * .22f,center + axis * .22f);
        }

        private void EndTubeWork(bool installed)
        {
            Level01Fixture fixture = workingFixture;
            if (servicingTube != null) Destroy(servicingTube.gameObject);
            workingFixture = null;
            servicingTube = null;
            servicingGlass = null;
            servicingFinishes = null;
            if (fixture == null) return;
            fixture.SetTubeRemoved(false);
            if (explorer != null) explorer.SetWorkshopPose(0f,0f,null,null);
            if (!installed)
            {
                if (isActiveAndEnabled && survival != null) survival.ShowWorkshopNotice("Cambio interrumpido. El repuesto sigue en el estuche.");
                return;
            }
            fixture.Repair();
            GameplayAudio.Play(fixture.transform,GameplayAudio.Shared?.partInstall,.62f,6f);
            survival.ShowWorkshopNotice("Tubo instalado. Restablece el circuito para verificarlo.");
        }
    }
}
