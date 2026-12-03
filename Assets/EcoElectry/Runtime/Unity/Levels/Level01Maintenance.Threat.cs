using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoElectry.Unity.Levels
{
    public sealed partial class Level01Maintenance
    {
        [SerializeField] private GameObject anomalyPrefab;
        [SerializeField] private Shader signalShader;
        [SerializeField] private AudioClip heartbeat, maleBreath, femaleBreath, reveal, scream;
        private float fear, sanity = 100f;
        private bool sanityStarted;
        private float lightSampleIn, nextVisit, visitEnds, nextPursuitPosition;
        private bool inLight;
        private AudioSource pulseSource, breathSource;
        private Transform anomaly;
        private CorridorSignalGlitch signal;
        private float attackTime = -1f;
        private Vector3 fallingFrom, fallingTo;
        private Quaternion cameraFrom, cameraTo;
        private Image blackout;
        private bool leaving;

        private void PrepareThreat()
        {
            pulseSource = BodyAudio(heartbeat, false);
            bool female = FirstPersonAvatar.Load()?.UsesFemalePrefab == true;
            breathSource = BodyAudio(female ? femaleBreath : maleBreath, true);
            signal = view.GetComponent<CorridorSignalGlitch>();
            if (signal == null)
            {
                signal = view.gameObject.AddComponent<CorridorSignalGlitch>();
                signal.ConfigureExternal(signalShader);
            }
        }

        private AudioSource BodyAudio(AudioClip clip, bool breath)
        {
            if (clip == null) return null;
            var anchor = new GameObject(breath ? "Respiración en tensión" : "Latido del casco");
            anchor.transform.SetParent(transform,false);
            AudioSource audio = anchor.AddComponent<AudioSource>();
            audio.clip = clip;
            audio.loop = true;
            audio.playOnAwake = false;
            audio.volume = 0f;
            if (!breath)
            {
                var lowPass = anchor.AddComponent<AudioLowPassFilter>();
                lowPass.cutoffFrequency = 740f;
            }
            return audio;
        }

        private void AdvanceFear()
        {
            float dt = Time.deltaTime;
            lightSampleIn -= dt;
            if (lightSampleIn <= 0f)
            {
                lightSampleIn = .16f;
                inLight = SampleLight();
            }
            fear = Mathf.MoveTowards(fear,inLight ? 0f : 100f,dt * (inLight ? 6.3f : 2.5f));
            if (fear >= 100f) sanityStarted = true;
            if (sanityStarted && sanity > 0f)
            {
                if (inLight) sanity = Mathf.Min(100f,sanity + dt * 2.1f);
                else if (fear >= 100f) sanity = Mathf.Max(0f,sanity - dt * 3.1f);
            }

            float tension = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(30f,100f,fear));
            ControlSound(pulseSource, tension * .55f, .84f + .27f * tension);
            ControlSound(breathSource,tension * .25f,.94f + .12f * tension);
            if (MaintenanceUi.ReducedMotion) explorer.SetFieldFatigue(Vector3.zero);
            else explorer.SetFieldFatigue(new Vector3(Mathf.Sin(Time.time * 2.1f),0f,Mathf.Sin(Time.time * 1.43f)) * tension * .62f);
            if (sanity <= 0f) Chase();
            else Visit(fear >= 100f && !inLight);
        }

        private bool SampleLight()
        {
            if (survival.WorkshopLightOn) return true;
            Vector3 point = explorer.transform.position + Vector3.up * 1.15f;
            foreach (Level01Fixture fixture in fixtures)
            {
                if (!fixture.Reaches(point)) continue;
                Vector3 toLight = fixture.Focus - point;
                float distance = toLight.magnitude;
                if (distance < .05f || !explorer.TryAimHit(new Ray(point,toLight.normalized),
                    Mathf.Max(0f,distance - .13f),QueryTriggerInteraction.Ignore,out _)) return true;
            }
            return false;
        }

        private static void ControlSound(AudioSource audio, float volume, float pitch)
        {
            if (audio == null) return;
            if (volume > .001f && !audio.isPlaying) audio.Play();
            audio.pitch = pitch;
            audio.volume = Mathf.MoveTowards(audio.volume,volume,Time.deltaTime * .65f);
            if (volume <= .001f && audio.volume <= .001f && audio.isPlaying) audio.Stop();
        }

        private void Visit(bool allowed)
        {
            if (anomaly != null)
            {
                if (allowed && Time.time < visitEnds &&
                    Vector3.Distance(explorer.transform.position,anomaly.position) > 1.85f) return;
                anomaly.gameObject.SetActive(false);
            }
            if (!allowed)
            {
                signal.GrainInterference = signal.DarkSpecks = 0f;
                nextVisit = 0f;
                return;
            }
            signal.GrainInterference = MaintenanceUi.ReducedMotion ? .12f : .38f;
            signal.DarkSpecks = MaintenanceUi.ReducedMotion ? .04f : .26f;
            if (Time.time < nextVisit) return;
            nextVisit = Time.time + 1.3f;
            if (!TryPosition(5.6f,3.2f,out Vector3 point)) return;
            ShowEntity(point);
            visitEnds = Time.time + 2.4f;
            nextVisit = Time.time + UnityEngine.Random.Range(8f,14f);
            if (reveal != null) GameplayAudio.Play(anomaly,reveal,.15f,10f);
        }

        private bool TryPosition(float far, float near, out Vector3 point)
        {
            Vector3 start = explorer.transform.position + Vector3.up;
            Vector3 forward = explorer.transform.forward;
            for (int i = 0; i < 8; i++)
            {
                int octave = (i + 1) / 2;
                float angle = i == 7 ? 180f : octave * (i % 2 == 0 ? -38f : 38f);
                Vector3 direction = Quaternion.Euler(0f,angle,0f) * forward;
                float reach = far;
                if (explorer.TryAimHit(new Ray(start,direction),far,QueryTriggerInteraction.Ignore,out RaycastHit wall))
                    reach = wall.distance - .7f;
                if (reach < near) continue;
                Vector3 top = start + direction * reach + Vector3.up * .35f;
                if (!explorer.TryAimHit(new Ray(top,Vector3.down),2f,QueryTriggerInteraction.Ignore,out RaycastHit ground) ||
                    ground.normal.y < .78f || Mathf.Abs(ground.point.y - explorer.transform.position.y) > .6f) continue;
                point = ground.point;
                return true;
            }
            point = default;
            return false;
        }

        private void ShowEntity(Vector3 position)
        {
            Vector3 facing = Vector3.ProjectOnPlane(explorer.transform.position - position,Vector3.up);
            Quaternion rotation = facing.sqrMagnitude > .01f ? Quaternion.LookRotation(facing) : Quaternion.identity;
            if (anomaly == null && anomalyPrefab != null)
            {
                anomaly = Instantiate(anomalyPrefab,position,rotation,transform).transform;
                foreach (Collider collider in anomaly.GetComponentsInChildren<Collider>()) collider.enabled = false;
            }
            if (anomaly == null) return;
            anomaly.SetPositionAndRotation(position,rotation);
            anomaly.gameObject.SetActive(true);
        }

        private void Chase()
        {
            signal.GrainInterference = MaintenanceUi.ReducedMotion ? .2f : .66f;
            signal.DarkSpecks = MaintenanceUi.ReducedMotion ? .08f : .56f;
            Vector3 player = explorer.transform.position;
            bool present = anomaly != null && anomaly.gameObject.activeSelf;
            if (present)
            {
                Vector3 offset = player - anomaly.position;
                Vector3 flat = Vector3.ProjectOnPlane(offset,Vector3.up);
                float distance = flat.magnitude;
                if (offset.magnitude < 1.12f)
                {
                    BeginAttack();
                    return;
                }
                if (distance > .1f && !explorer.TryAimHit(new Ray(anomaly.position + Vector3.up,flat.normalized),
                    distance,QueryTriggerInteraction.Ignore,out _))
                {
                    anomaly.rotation = Quaternion.LookRotation(flat);
                    anomaly.position += flat.normalized * (Mathf.Min(distance,Time.deltaTime * 3.65f));
                    return;
                }
            }
            if (Time.time < nextPursuitPosition) return;
            nextPursuitPosition = Time.time + 2.2f;
            if (TryPosition(4.8f,1.75f,out Vector3 point)) ShowEntity(point);
            else if (TryPosition(2.15f,.75f,out point)) ShowEntity(point);
        }

        private void BeginAttack()
        {
            ReleaseLadderForAttack();
            if (pulseSource != null) pulseSource.Stop();
            if (breathSource != null) breathSource.Stop();
            survival.SetExternalMenu(true);
            explorer.BeginFieldFall();
            explorer.PresentBeam(false);
            HorrorCorridorExplorer.SetCursorLocked(true);
            SetHudVisible(false);
            var fade = MaintenanceUi.CanvasFor(transform,"Grabación interrumpida",150);
            blackout = MaintenanceUi.Tint(MaintenanceUi.Fill(fade,"Oscurecimiento"),Color.clear);
            fallingFrom = view.transform.position;
            cameraFrom = view.transform.rotation;
            Vector3 player = explorer.transform.position;
            fallingTo = player + Vector3.up * .17f;
            Vector3 toward = anomaly.position - fallingTo;
            cameraTo = Quaternion.LookRotation(toward.normalized) * Quaternion.Euler(0f,0f,73f);
            foreach (Renderer model in anomaly.GetComponentsInChildren<Renderer>())
            {
                var properties = new MaterialPropertyBlock();
                model.GetPropertyBlock(properties);
                properties.SetFloat("_Smoothness",.06f);
                properties.SetFloat("_Metallic",0f);
                model.SetPropertyBlock(properties);
            }
            var rim = new GameObject("Luz residual de la grabación").AddComponent<Light>();
            rim.transform.SetParent(anomaly,false);
            rim.transform.localPosition = new Vector3(.45f,.89f,-.52f);
            rim.type = LightType.Point;
            rim.range = 3.1f;
            rim.intensity = 1.4f;
            rim.color = new Color(1f,.74f,.66f);
            if (scream != null) GameplayAudio.Play(anomaly,scream,MaintenanceUi.ReducedMotion ? .36f : .85f,8f);
            attackTime = 0f;
        }

        private bool AdvanceAttack()
        {
            if (attackTime < 0f) return false;
            attackTime += Time.unscaledDeltaTime;
            bool reduced = MaintenanceUi.ReducedMotion;
            if (attackTime < 1.1f)
            {
                float drop = Mathf.SmoothStep(0f,1f,attackTime / .87f);
                if (!reduced)
                {
                    explorer.PoseFieldFall(drop);
                    float bump = Mathf.Sin(attackTime * 49f) * (1f - drop) * 1.3f;
                    view.transform.SetPositionAndRotation(Vector3.Lerp(fallingFrom,fallingTo,drop),
                        Quaternion.Slerp(cameraFrom,cameraTo,drop) * Quaternion.Euler(0f,bump,0f));
                }
                else blackout.color = new Color(0f,0f,0f,drop * .62f);
                signal.ScareInterference = reduced ? .16f : .88f;
            }
            else if (attackTime < 2.65f)
            {
                blackout.color = Color.clear;
                signal.TelevisionSnow = reduced ? .38f : 1f;
            }
            else
            {
                blackout.color = Color.black;
                signal.TelevisionSnow = 0f;
                signal.ScareInterference = 0f;
                if (Cursor.lockState != CursorLockMode.None) HorrorCorridorExplorer.SetCursorLocked(false);
            }
            return true;
        }

        private void DrawGameOver()
        {
            if (attackTime < 2.65f || leaving) return;
            // The blackout is a canvas so the static and the final menu have an explicit handoff.
            blackout.gameObject.SetActive(false);
            MaintenanceUi.Paint(new Rect(0,0,Screen.width,Screen.height),Color.black);
            Rect row = MaintenanceUi.PauseTitle("Señal perdida");
            if (MaintenanceUi.PauseLink(row,"Reintentar Level01")) EndRun(gameObject.scene.buildIndex);
            row.y += 53;
            if (MaintenanceUi.PauseLink(row,"Volver al menú")) EndRun(SceneUtility.GetBuildIndexByScenePath(CampaignBootstrap.StartupScene));
        }

        private void EndRun(int index)
        {
            if (index < 0 || leaving) return;
            leaving = true;
            SceneManager.LoadSceneAsync(index,LoadSceneMode.Single);
        }
    }
}
