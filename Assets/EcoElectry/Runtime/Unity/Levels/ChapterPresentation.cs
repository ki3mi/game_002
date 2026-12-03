using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using static EcoElectry.Unity.Bootstrap.MaintenanceUi;

namespace EcoElectry.Unity.Levels
{
    internal sealed class ChapterPresentation : MonoBehaviour
    {
        private CanvasGroup title;
        private CanvasGroup fade;
        private TextMeshProUGUI heading;
        private Texture2D readability;
        private float shownAt;
        private bool transition;
        private bool showing;
        private IntroductionWaypoint guide;
        private HorrorCorridorExplorer explorer;
        private Camera view;
        private Transform landing;
        private float hintUntil;
        private float previousTimeScale = 1f;
        private bool routeVisible;
        private bool paused;
        private GUIStyle routeHint;

        internal static ChapterPresentation Attach(Transform parent)
        {
            var item = new GameObject("Presentación del capítulo");
            item.transform.SetParent(parent, false);
            return item.AddComponent<ChapterPresentation>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= PresentChapter;
            SceneManager.sceneLoaded += PresentChapter;
        }

        private static void PresentChapter(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            switch (scene.path)
            {
                case CampaignBootstrap.Scenes + "Level01.unity":
                    Attach(null).Show("Planta baja", true);
                    break;
                case CampaignBootstrap.Scenes + "Level02.unity":
                    var chapter = Attach(null);
                    chapter.Show("Piso superior", true);
                    chapter.SetupFloorGuide();
                    break;
            }
        }

        private void Awake()
        {
            var canvas = CanvasFor(transform, "Rótulos de capítulo", 18);
            var blackout = Fill(canvas, "Entrada");
            Tint(blackout, new Color32(18, 22, 19, 255));
            fade = blackout.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = 0;
            var location = Rect(canvas, "Lugar", Vector2.up, 0, -176, 820, 128);
            readability = Readability(false);
            ImageArt(Fill(location, "Contraste"), readability, new Color(1, 1, 1, .8f));
            heading = Display(Rect(location, "Nombre", Vector2.zero, 59, 14, 720, 100), "", 63, Paper);
            title = location.gameObject.AddComponent<CanvasGroup>();
            title.alpha = 0;
        }

        internal void Show(string name, bool fadeFromBlack)
        {
            heading.text = name;
            shownAt = Time.unscaledTime;
            transition = fadeFromBlack && !ReducedMotion;
            fade.alpha = transition ? 1 : 0;
            title.alpha = ReducedMotion ? 1 : 0;
            showing = true;
        }

        private void SetupFloorGuide()
        {
            explorer = FindAnyObjectByType<HorrorCorridorExplorer>();
            landing = GameObject.Find("UpperFloorLanding")?.transform;
            if (explorer == null) return;
            view = explorer.GetComponentInChildren<Camera>();
            if (view != null && landing != null)
                guide = new IntroductionWaypoint(CanvasFor(transform, "Orientación del piso superior", 19),
                    Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            hintUntil = Time.unscaledTime + 11f;
        }

        private void Update()
        {
            if (showing)
            {
                float age = Time.unscaledTime - shownAt;
                fade.alpha = transition ? 1 - Mathf.SmoothStep(0, 1, age / .55f) : 0f;
                title.alpha = ReducedMotion ? (age < 3.2f ? 1f : 0f) :
                    Mathf.SmoothStep(0, 1, (age - .12f) / .28f) * (1 - Mathf.SmoothStep(0, 1, (age - 2.8f) / .4f));
                if (age >= 3.2f) showing = false;
            }

            if (explorer == null || explorer.IsImageMenuOpen || explorer.IsUsingSurvivalMenu) return;
            var keys = Keyboard.current;
            if (keys?.pKey.wasPressedThisFrame == true || (paused && keys?.escapeKey.wasPressedThisFrame == true))
                SetPaused(!paused);
            if (paused || guide == null) return;
            if (keys?.hKey.wasPressedThisFrame == true) routeVisible = !routeVisible;
        }

        private void LateUpdate()
        {
            if (guide == null || landing == null) return;
            Vector3 offset = landing.position - explorer.transform.position;
            if (offset.sqrMagnitude < 3.25f) routeVisible = false;
            if (routeVisible && !paused && !explorer.IsImageMenuOpen && !explorer.IsUsingSurvivalMenu)
                guide.ShowMarker(view, landing.position + Vector3.up * .65f, $"Descanso de escalera · {Mathf.CeilToInt(offset.magnitude)} m");
            else guide.Hide();
        }

        private void OnGUI()
        {
            if (explorer == null || explorer.IsImageMenuOpen || explorer.IsUsingSurvivalMenu) return;
            if (!paused)
            {
                if (guide != null && Time.unscaledTime < hintUntil && !showing)
                {
                    routeHint ??= new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleLeft };
                    routeHint.normal.textColor = Paper;
                    ShadowLabel(new Rect(30, Screen.height - 130, 385, 30), "[H]  Marcar el descanso de escalera", routeHint);
                }
                return;
            }

            var row = PauseTitle("Turno en pausa");
            if (PauseLink(row, "Continuar  [P]")) SetPaused(false);
            row.y += 53;
            if (PauseLink(row, "Volver al menú principal"))
            {
                SetPaused(false);
                SceneManager.LoadSceneAsync(SceneUtility.GetBuildIndexByScenePath(CampaignBootstrap.StartupScene));
            }
        }

        private void SetPaused(bool value)
        {
            paused = value;
            if (paused) previousTimeScale = Time.timeScale;
            Time.timeScale = paused ? 0 : previousTimeScale;
            HorrorCorridorExplorer.SetCursorLocked(!paused);
        }

        private void OnDisable()
        {
            if (paused) SetPaused(false);
        }

        private void OnDestroy()
        {
            if (readability != null) Destroy(readability);
        }
    }
}
