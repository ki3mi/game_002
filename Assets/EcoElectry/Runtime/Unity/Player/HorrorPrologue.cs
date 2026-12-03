using System.Linq;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Levels;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoElectry.Unity.Player
{
    [DefaultExecutionOrder(10)]
    [DisallowMultipleComponent, RequireComponent(typeof(HorrorCorridorExplorer))]
    public sealed class HorrorPrologue : MonoBehaviour
    {
        private static readonly Vector3 Corner = new(0f, 0f, 12.2f);
        private static readonly Vector3 BoardApproach = new(12.55f, 0f, 12.2f);
        private const float RevealTime = .18f;
        private const float DarkenTime = .065f;
        private const float HiddenTime = .07f;
        private const float CloseUpTime = .44f;
        private const float BlackoutTime = 2f;
        private const float AnomalyScale = 1.8f;
        private const float CloseUpDistance = 1.02f;

        [SerializeField] private Camera view;
        [SerializeField] private GameObject anomalyPrefab;
        [SerializeField] private AudioClip sting;
        [SerializeField] private AudioClip revealCue;
        [SerializeField] private Light exitLight;
        [SerializeField] private Material fluorescentTube;
        [SerializeField] private Material unlitTube;
        [SerializeField] private Vector3 apparitionPosition = new(7.55f, .04f, 12.2f);
        [SerializeField] private string introductionScene;

        private HorrorCorridorExplorer explorer;
        private CorridorSignalGlitch signal;
        private FilmGrain grain;
        private ColorAdjustments grading;
        private float revealExposure;
        private AudioSource ambience;
        private AudioSource impact;
        private AudioSource revealAudio;
        private IntroductionWaypoint guide;
        private Image blackout;
        private Vector3 localGaze;
        private float guideStartsAt;
        private Renderer[] exitTubes;
        private float exitLightIntensity;
        private bool tubesLit;
        private AudioSource exitAudio;
        private AudioSource fluorescentHum;
        private CorridorFlicker exitFlicker;
        private float cutLampAt = float.PositiveInfinity;
        private RouteStep route;
        private bool lookedAway;
        private bool reducedMotion;
        private Transform apparition;
        private Quaternion revealCameraRotation;
        private Light apparitionLight;
        private ScareShot shot;
        private float elapsed;
        private int introductionIndex;
        private AsyncOperation introductionLoad;

        private enum RouteStep { Corner, Board, Turn }
        private enum ScareShot { Reveal, Darken, Hidden, CloseUp, Blackout, Loading }

        private void Start()
        {
            explorer = GetComponent<HorrorCorridorExplorer>();
            introductionIndex = SceneUtility.GetBuildIndexByScenePath(introductionScene);
            if (view == null || anomalyPrefab == null || introductionIndex < 0)
            {
                Debug.LogError("El prólogo requiere cámara, prefab de anomalía y una introducción registrada en la compilación.", this);
                enabled = false;
                return;
            }

            Transform gaze = anomalyPrefab.transform.Find("Punto de mirada");
            localGaze = gaze != null ? gaze.localPosition * AnomalyScale : Vector3.up * 1.45f;
            signal = view.GetComponent<CorridorSignalGlitch>();
            ambience = view.GetComponent<AudioSource>();
            if (sting != null)
            {
                impact = gameObject.AddComponent<AudioSource>();
                impact.playOnAwake = false;
                impact.clip = sting;
            }
            if (revealCue != null)
            {
                revealAudio = gameObject.AddComponent<AudioSource>();
                revealAudio.playOnAwake = false;
                revealAudio.clip = revealCue;
            }
            Volume volume = view.GetComponentInChildren<Volume>();
            if (volume != null)
            {
                volume.profile.TryGet(out grain);
                volume.profile.TryGet(out grading);
            }
            var canvas = MaintenanceUi.CanvasFor(transform, "Guía del prólogo", 20);
            guide = new IntroductionWaypoint(canvas, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            guideStartsAt = Time.unscaledTime + 2f;
            blackout = MaintenanceUi.Tint(MaintenanceUi.Fill(canvas, "Corte a negro"), Color.black);
            blackout.gameObject.SetActive(false);
            PrepareExitLight();
        }

        private void PrepareExitLight()
        {
            if (exitLight == null || fluorescentTube == null || unlitTube == null) return;
            var housing = exitLight.transform.parent;
            exitTubes = housing.GetComponentsInChildren<Renderer>().Where(piece => piece.name == "Tubo").ToArray();
            exitLightIntensity = exitLight.intensity;
            exitFlicker = new CorridorFlicker(new Vector2(1.6f, 3.6f), Time.unscaledTime);
            exitAudio = exitLight.GetComponent<AudioSource>();
            fluorescentHum = GameplayAudio.Loop(exitLight.transform, GameplayAudio.Shared?.fluorescentHum, .55f, 10f);
            SetExitLight(exitLightIntensity, true);
        }

        private void UpdateExitLight(float now)
        {
            if (exitFlicker == null || !exitLight.enabled) return;
            bool reduced = MaintenanceUi.ReducedMotion;
            if (now >= cutLampAt)
            {
                SetExitLight(0f, false);
                exitLight.enabled = false;
                if (fluorescentHum != null) fluorescentHum.Stop();
                if (exitTubes.Length > 0) exitTubes[0].gameObject.SetActive(false);
                if (exitTubes.Length > 1) exitTubes[1].transform.localRotation *= Quaternion.Euler(0f, 0f, 8f);
                return;
            }

            if (float.IsPositiveInfinity(cutLampAt) && route != RouteStep.Corner && transform.position.x > .85f)
            {
                cutLampAt = now + .12f;
                SetExitLight(exitLightIntensity * (reduced ? .42f : 1.38f), true);
                if (exitAudio != null && exitAudio.clip != null)
                    exitAudio.PlayOneShot(exitAudio.clip, reduced ? .32f : .92f);
                return;
            }

            if (!float.IsPositiveInfinity(cutLampAt)) return;
            float flicker = exitFlicker.Sample(now);
            bool on = reduced || flicker < .47f;
            SetExitLight(exitLightIntensity * (reduced ? .84f : on ? Mathf.Lerp(1f, .29f, flicker) : .024f), on);
        }

        private void SetExitLight(float intensity, bool lit)
        {
            exitLight.intensity = intensity;
            if (fluorescentHum != null) fluorescentHum.volume = lit ? .55f : .06f;
            if (tubesLit == lit) return;
            tubesLit = lit;
            foreach (Renderer tube in exitTubes)
                tube.sharedMaterial = lit ? fluorescentTube : unlitTube;
        }

        private void LateUpdate()
        {
            if (shot == ScareShot.Loading) return;
            UpdateExitLight(Time.unscaledTime);
            if (apparition != null)
            {
                AdvanceScare(Time.unscaledDeltaTime);
                return;
            }

            if (explorer.IsImageMenuOpen || explorer.IsUsingSurvivalMenu)
            {
                guide.Hide();
                return;
            }

            if (route == RouteStep.Corner && Reached(Corner)) route = RouteStep.Board;
            if (route == RouteStep.Board && Reached(BoardApproach))
            {
                guide.Hide();
                route = RouteStep.Turn;
            }

            if (route == RouteStep.Turn)
            {
                guide.ShowInstruction("Mira detrás de ti");
                Vector3 towardApparition = apparitionPosition + localGaze - view.transform.position;
                lookedAway |= Vector3.Dot(view.transform.forward, towardApparition.normalized) < .35f;
                if (lookedAway && CanSeeApparition()) ShowApparition();
                return;
            }

            if (GamePreferences.Read(GamePreferences.Guidance, 1) == 0)
            {
                guide.Hide();
                return;
            }

            if (route == RouteStep.Corner)
            {
                if (Time.unscaledTime >= guideStartsAt)
                    guide.ShowMarker(view, Corner + Vector3.up * 1.15f, "Investigar", .48f);
            }
            else guide.ShowMarker(view, BoardApproach + Vector3.up * 1.15f, "Acércate a la pizarra");
        }

        private bool Reached(Vector3 position) =>
            Vector3.ProjectOnPlane(position - transform.position, Vector3.up).sqrMagnitude <= .85f * .85f;

        private bool CanSeeApparition()
        {
            Vector3 target = apparitionPosition + localGaze;
            Vector3 point = view.WorldToViewportPoint(target);
            if (point.z < 1f || point.x < .23f || point.x > .77f || point.y < .20f || point.y > .80f)
                return false;

            return !Physics.Linecast(view.transform.position, target, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void ShowApparition()
        {
            Vector3 towardCamera = Vector3.ProjectOnPlane(view.transform.position - apparitionPosition, Vector3.up);
            apparition = Instantiate(anomalyPrefab, apparitionPosition, Quaternion.LookRotation(towardCamera)).transform;
            apparition.localScale *= AnomalyScale;
            reducedMotion = MaintenanceUi.ReducedMotion;
            revealCameraRotation = view.transform.localRotation;
            explorer.enabled = false;
            HorrorCorridorExplorer.SetCursorLocked(true);
            guide.Hide();
            explorer.PresentBeam(false);
            LightApparition();
            if (ambience != null) ambience.volume *= .24f;
            ApplyScareSignal(.84f, .74f);
            if (revealAudio != null)
            {
                revealAudio.time = Mathf.Min(.48f, revealAudio.clip.length * .25f);
                revealAudio.volume = reducedMotion ? .28f : .66f;
                revealAudio.Play();
            }
            if (grading != null) revealExposure = grading.postExposure.value;
        }

        private void LightApparition()
        {
            var surface = new MaterialPropertyBlock();
            foreach (Renderer renderer in apparition.GetComponentsInChildren<Renderer>())
            {
                renderer.GetPropertyBlock(surface);
                surface.SetFloat("_Smoothness", .06f);
                surface.SetFloat("_Metallic", 0f);
                renderer.SetPropertyBlock(surface);
            }

            var key = new GameObject("Luz lateral de la aparición").AddComponent<Light>();
            apparitionLight = key;
            key.transform.SetParent(apparition, false);
            key.transform.localPosition = new Vector3(.38f, 1.02f, .89f);
            key.transform.localRotation = Quaternion.LookRotation(localGaze / AnomalyScale - key.transform.localPosition);
            key.type = LightType.Spot;
            key.color = new Color(.84f, .92f, 1f);
            key.intensity = 2.6f;
            key.range = 3.7f;
            key.spotAngle = 58f;
            key.innerSpotAngle = 40f;
            key.bounceIntensity = 0f;
        }

        private void AdvanceScare(float seconds)
        {
            elapsed += seconds;
            switch (shot)
            {
                case ScareShot.Reveal:
                    if (!reducedMotion)
                        view.transform.localRotation = revealCameraRotation * Quaternion.Euler(
                            Mathf.Sin(elapsed * 61f) * .38f, Mathf.Sin(elapsed * 47f) * .56f,
                            Mathf.Sin(elapsed * 76f) * .32f);
                    if (elapsed >= RevealTime) BeginShot(ScareShot.Darken);
                    break;
                case ScareShot.Darken:
                    float darkness = Mathf.SmoothStep(0f, 1f, elapsed / DarkenTime);
                    if (grading != null) grading.postExposure.Override(revealExposure - darkness * 1.2f);
                    SetBlackout(darkness);
                    if (elapsed >= DarkenTime) BeginShot(ScareShot.Hidden);
                    break;
                case ScareShot.Hidden when elapsed >= HiddenTime:
                    if (revealAudio != null) revealAudio.Stop();
                    if (!reducedMotion) BringApparitionClose();
                    apparitionLight.intensity = 11f;
                    if (grading != null) grading.postExposure.Override(revealExposure - .38f);
                    ApplyScareSignal(1f);
                    if (impact != null)
                    {
                        impact.volume = reducedMotion ? .43f : 1f;
                        impact.Play();
                    }
                    SetBlackout(0f);
                    BeginShot(ScareShot.CloseUp);
                    break;
                case ScareShot.CloseUp:
                    float settling = Mathf.Clamp01(elapsed / CloseUpTime);
                    ApplyScareSignal(Mathf.Lerp(1f, .84f, settling));
                    if (elapsed >= CloseUpTime)
                    {
                        SetBlackout(1f);
                        if (ambience != null) ambience.Stop();
                        introductionLoad = SceneManager.LoadSceneAsync(introductionIndex, LoadSceneMode.Single);
                        introductionLoad.allowSceneActivation = false;
                        BeginShot(ScareShot.Blackout);
                    }
                    break;
                case ScareShot.Blackout when elapsed >= BlackoutTime:
                    BeginShot(ScareShot.Loading);
                    introductionLoad.allowSceneActivation = true;
                    break;
            }
        }

        private void ApplyScareSignal(float interference, float darkSpecks = 0f)
        {
            if (signal != null)
            {
                signal.ScareInterference = reducedMotion ? .14f : interference;
                signal.DarkSpecks = reducedMotion ? 0f : darkSpecks;
            }
            if (!reducedMotion && grain != null) grain.intensity.Override(1f);
        }

        private void BringApparitionClose()
        {
            view.transform.localRotation = revealCameraRotation;
            Vector3 gaze = view.transform.position + view.transform.forward * CloseUpDistance;
            Vector3 towardPlayer = Vector3.ProjectOnPlane(view.transform.position - gaze, Vector3.up);
            Quaternion facing = Quaternion.LookRotation(towardPlayer);
            apparition.SetPositionAndRotation(gaze - facing * localGaze, facing);
        }

        private void SetBlackout(float opacity)
        {
            blackout.color = new Color(0f, 0f, 0f, opacity);
            blackout.gameObject.SetActive(opacity > 0f);
        }

        private void BeginShot(ScareShot next)
        {
            shot = next;
            elapsed = 0f;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.DrawWireSphere(Corner, .85f);
            Gizmos.DrawWireSphere(BoardApproach, .85f);
            Gizmos.DrawWireSphere(apparitionPosition + Vector3.up, .45f);
        }

    }
}
