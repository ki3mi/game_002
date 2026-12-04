using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Player;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public sealed partial class Level01Maintenance
    {
        [SerializeField] private GameObject anomalyPrefab;
        [SerializeField] private Shader signalShader;
        [SerializeField] private AudioClip heartbeat, maleBreath, femaleBreath, reveal, scream;
        private float fear, sanity = 100f;
        private bool sanityStarted;
        private float lightSampleIn, nextVisit, visitEnds;
        private bool inLight;
        private AudioSource pulseSource, breathSource;
        private Transform anomaly;
        private Renderer vigiaRenderer;
        private Vector3 anomalyScale;
        private CorridorSignalGlitch signal;

        private void PrepareThreat()
        {
            if (Random.value < .5f) (encounterOrder[0],encounterOrder[1]) = (encounterOrder[1],encounterOrder[0]);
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
            if (sanity <= 0f) AdvanceEncounters(dt);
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
                if (anomaly.gameObject.activeSelf && allowed && Time.time < visitEnds &&
                    Vector3.Distance(explorer.transform.position,anomaly.position) > 5.2f)
                {
                    RegisterSighting(AnomalySpecies.Vigia,VigiaFace);
                    return;
                }
                anomaly.gameObject.SetActive(false);
            }
            if (!allowed)
            {
                signal.GrainInterference = signal.DarkSpecks = 0f;
                return;
            }
            signal.GrainInterference = MaintenanceUi.ReducedMotion ? .12f : .38f;
            signal.DarkSpecks = MaintenanceUi.ReducedMotion ? .04f : .26f;
            if (Time.time < nextVisit) return;
            nextVisit = Time.time + UnityEngine.Random.Range(8f,14f);
            if (UnityEngine.Random.value >= .5f || !TryPosition(14f,7f,out Vector3 point,true)) return;
            if (!ShowEntity(point, true)) return;
            visitEnds = Time.time + 2.4f;
            RegisterSighting(AnomalySpecies.Vigia,VigiaFace);
            if (reveal != null) GameplayAudio.Play(anomaly,reveal,.15f,10f);
        }

        private bool TryPosition(float far, float near, out Vector3 point, bool wholeFigure = false,
            float directionOffset = 0f)
        {
            Vector3 start = explorer.transform.position + Vector3.up;
            Vector3 forward = Quaternion.Euler(0f,directionOffset,0f) * explorer.transform.forward;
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
                if (wholeFigure)
                {
                    Vector3 head = ground.point + Vector3.up * 2.48f;
                    Vector3 sight = head - start;
                    if (explorer.TryAimHit(new Ray(ground.point + Vector3.up * .10f,Vector3.up),2.55f,
                            QueryTriggerInteraction.Ignore,out _) ||
                        explorer.TryAimHit(new Ray(start,sight.normalized),sight.magnitude,
                            QueryTriggerInteraction.Ignore,out _)) continue;
                }
                point = ground.point;
                return true;
            }
            point = default;
            return false;
        }

        private bool ShowEntity(Vector3 position, bool apparition = false)
        {
            Vector3 facing = Vector3.ProjectOnPlane(explorer.transform.position - position,Vector3.up);
            Quaternion rotation = facing.sqrMagnitude > .01f ? Quaternion.LookRotation(facing) : Quaternion.identity;
            if (anomaly == null && anomalyPrefab != null)
            {
                anomaly = Instantiate(anomalyPrefab,position,rotation,transform).transform;
                anomalyScale = anomaly.localScale;
                vigiaRenderer = anomaly.GetComponentInChildren<Renderer>();
                foreach (Collider collider in anomaly.GetComponentsInChildren<Collider>()) collider.enabled = false;
            }
            if (anomaly == null) return false;
            anomaly.localScale = anomalyScale * (apparition ? 1.07f : 1f);
            anomaly.SetPositionAndRotation(position,rotation);
            anomaly.gameObject.SetActive(true);
            return true;
        }
    }
}
