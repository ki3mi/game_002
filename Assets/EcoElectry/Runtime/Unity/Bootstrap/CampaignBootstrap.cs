using System.Collections;
using EcoElectry.Unity.Survival;
using EcoElectry.Unity.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static EcoElectry.Unity.Bootstrap.MaintenanceUi;

namespace EcoElectry.Unity.Bootstrap
{
    [DisallowMultipleComponent]
    public sealed partial class CampaignBootstrap : MonoBehaviour
    {
        [SerializeField] private string firstLevelScenePath;
        [SerializeField] private Camera workshopCamera;
        [SerializeField] private Light benchLamp;
        [SerializeField] private GameObject windowShadow;

        internal const string Scenes = "Assets/EcoElectry/Content/Scenes/";
        internal const string StartupScene = Scenes + "Startup.unity";
        private static readonly Vector2 LeftMiddle = new(0f, .5f);
        private RectTransform canvas;
        private RectTransform page;
        private CanvasGroup pageGroup;
        private CanvasGroup curtain;
        private EventSystem events;
        private Button firstButton;
        private AudioSource feedback;
        private AudioClip click;
        private Texture2D shadeTexture;
        private Page current;
        private bool loading;
        private float openedAt;
        private float nextAnomaly;
        private float anomalyUntil;
        private float anomalyStart;
        private WorkshopBroadcast broadcast;
        private Vector3 cameraOrigin;
        private Quaternion cameraRotation;

        private enum Page { Home, Chapters, Settings, Controls, Credits, Quit, Character }
        private string pendingChapter;
        private Page characterReturnPage;

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            canvas = CanvasFor(transform, "Interfaz del menú", 10, true);
            var input = new GameObject("Entrada del menú", typeof(EventSystem), typeof(InputSystemUIInputModule));
            input.transform.SetParent(transform, false);
            events = input.GetComponent<EventSystem>();
            events.sendNavigationEvents = true;
            var shade = Fill(canvas, "Sombra para lectura").gameObject.AddComponent<RawImage>();
            shade.texture = shadeTexture = CreateShade();
            shade.raycastTarget = false;
            if (workshopCamera != null)
            {
                cameraOrigin = workshopCamera.transform.localPosition;
                cameraRotation = workshopCamera.transform.localRotation;
            }
            nextAnomaly = Time.unscaledTime + Random.Range(14f, 25f);
            feedback = gameObject.AddComponent<AudioSource>();
            feedback.playOnAwake = false;
            click = CreateClick();
            Show(Page.Home);
            var fade = Fill(canvas, "Fundido de carga");
            Tint(fade, new Color32(18, 22, 19, 255));
            curtain = fade.gameObject.AddComponent<CanvasGroup>();
            curtain.alpha = 0;
            curtain.blocksRaycasts = false;
            broadcast = new WorkshopBroadcast(transform, canvas, windowShadow, benchLamp);
            broadcast.SetPage(page);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            float age = now - openedAt;
            float settle = ReducedMotion ? 0f : Mathf.Pow(1f - Mathf.Clamp01(age / .34f), 3f);
            pageGroup.alpha = ReducedMotion ? 1f : Mathf.SmoothStep(0f, 1f, age / .18f);
            page.anchoredPosition = new Vector2(0f, -380f - 15f * settle);
            page.localRotation = Quaternion.Euler(0, 0, -.7f * settle);
            if (workshopCamera != null)
            {
                float drift = ReducedMotion ? 0f : Mathf.Sin(now * .31f);
                float rise = ReducedMotion ? 0f : Mathf.Sin(now * .18f);
                workshopCamera.transform.localPosition = cameraOrigin + new Vector3(.13f * drift, .038f * rise, .07f * rise);
                workshopCamera.transform.localRotation = cameraRotation * Quaternion.Euler(.19f * rise, .50f * drift, 0);
            }
            bool canDisturb = !loading && current == Page.Home && Atmosphere;
            if (canDisturb && now >= nextAnomaly)
            {
                anomalyStart = now;
                anomalyUntil = now + Random.Range(.94f, 1.08f);
                nextAnomaly = now + Random.Range(26f, 51f);
            }
            bool disturbed = canDisturb && now < anomalyUntil;
            float signalAge = now - anomalyStart;
            broadcast?.Apply(disturbed, now, signalAge >= .13f && signalAge < .81f);
            malePortrait?.Render();
            femalePortrait?.Render();
            if (loading || choosingCharacter || current == Page.Home) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true || Gamepad.current?.buttonEast.wasPressedThisFrame == true)
                Back();
        }

        private void OnDestroy()
        {
            if (shadeTexture != null) Destroy(shadeTexture);
            if (click != null) Destroy(click);
            broadcast?.Dispose();
            ReleaseCharacterPreviews();
        }

        private void Show(Page target)
        {
            if (loading) return;
            ReleaseCharacterPreviews();
            if (page != null)
            {
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
            }
            current = target;
            if (target == Page.Home && nextAnomaly <= Time.unscaledTime)
                nextAnomaly = Time.unscaledTime + Random.Range(14f, 25f);
            firstButton = null;
            openedAt = Time.unscaledTime;
            page = Rect(canvas, target.ToString(), LeftMiddle, 0, -380, 720, 760);
            pageGroup = page.gameObject.AddComponent<CanvasGroup>();
            if (target == Page.Home) BuildHome();
            else BuildSheet(target);
            broadcast?.SetPage(page);
            pageGroup.alpha = ReducedMotion ? 1f : 0f;
            if (curtain != null) curtain.transform.SetAsLastSibling();
            events.SetSelectedGameObject(firstButton != null ? firstButton.gameObject : null);
        }

        private void Back()
        {
            if (current == Page.Character)
            {
                Show(characterReturnPage);
                return;
            }
            bool returnToControlsSettings = current == Page.Controls && controlsFromSettings;
            controlsFromSettings = false;
            Show(returnToControlsSettings ? Page.Settings : Page.Home);
        }

        private static readonly Color32 RedInk = new(117, 55, 44, 255);
        private static readonly Color32 PrintedInk = new(54, 65, 53, 255);

        private void BuildHome()
        {
            RectTransform order = PaperSheet(page, 78, 76, 548, 659, -.85f);
            Display(Rect(order, "Título · primera línea", Vector2.zero, 62, 529, 426, 93), "JUST A", 60, PrintedInk);
            Display(Rect(order, "Título · segunda línea", Vector2.zero, 59, 464, 437, 97), "WIRING JOB?", 64, RedInk);
            Text(Rect(order, "Horario", Vector2.zero, 64, 431, 395, 33), "Turno de noche", 23, PrintedInk);

            ImageArt(Rect(order, "Croquis de la instalación", Vector2.zero, 55, 245, 429, 177),
                Resources.Load<Texture2D>("WorkshopUi/CroquisElectrico"), Color.white);

            var start = ActionTarget(order, 65, 102, 416, 109, "Iniciar turno", () => AskCharacter(firstLevelScenePath), RedInk);
            Display(Rect(start, "Acción", Vector2.zero, 0, 3, 366, 104), "Iniciar turno", 65, RedInk);
            Tint(Rect(start, "Trazo de flecha", Vector2.zero, 367, 53, 23, 2), RedInk);
            Tint(Rect(start, "Punta superior", Vector2.zero, 381, 61, 13, 2), RedInk)
                .transform.localRotation = Quaternion.Euler(0, 0, -45);
            Tint(Rect(start, "Punta inferior", Vector2.zero, 381, 45, 13, 2), RedInk)
                .transform.localRotation = Quaternion.Euler(0, 0, 45);
            Link(order, 65, 44, 177, 48, "Capítulos", () => Show(Page.Chapters), PrintedInk, 25);

            Link(page, 101, 14, 100, 46, "Ajustes", () => Show(Page.Settings), Paper);
            Link(page, 224, 14, 111, 46, "Controles", () => Show(Page.Controls), Paper);
            Link(page, 360, 14, 102, 46, "Créditos", () => Show(Page.Credits), Paper);
            Link(page, 483, 14, 75, 46, "Salir", () => Show(Page.Quit), Paper);
        }

        private static RectTransform PaperSheet(Transform parent, int x, int y, int width, int height, float angle = 0)
        {
            var sheet = Rect(parent, "Documento", Vector2.zero, x, y, width, height);
            sheet.localRotation = Quaternion.Euler(0, 0, angle);
            var paper = Resources.Load<Texture2D>("WorkshopUi/OrdenPapel");
            if (paper != null) ImageArt(Fill(sheet, "Papel de la orden"), paper, Color.white);
            else Tint(Fill(sheet, "Papel de la orden"), Parchment);
            return sheet;
        }

        private void BuildSheet(Page target)
        {
            var sheet = PaperSheet(page, 83, 50, 595, 685);
            string title = target switch
            {
                Page.Chapters => "Capítulos",
                Page.Settings => "Ajustes",
                Page.Controls => "Controles",
                Page.Credits => "Créditos",
                Page.Character => "Personaje",
                _ => "Salir del juego"
            };
            Display(Rect(sheet, "Título", Vector2.zero, 63, 517, 485, 100), title, 73, PrintedInk);

            switch (target)
            {
                case Page.Chapters:
                    ChapterEntry(sheet, 424, "00", "Llegada al colegio", "Level00-Introduction.unity");
                    ChapterEntry(sheet, 329, "01", "Planta baja", "Level01.unity");
                    ChapterEntry(sheet, 234, "02", "Piso superior", "Level02.unity");
                    SheetText(sheet, "Cada capítulo inicia una partida independiente.", 65, 141, 460, 46, 20);
                    break;
                case Page.Settings:
                    BuildSettings(sheet);
                    break;
                case Page.Controls:
                    ControlRow(sheet, 464, "W A S D  /  RATÓN", "Moverse, conducir y mirar");
                    ControlRow(sheet, 410, "CTRL + W", "Sprint normal");
                    ControlRow(sheet, 356, "MAYÚS + W", "Sprint rápido");
                    ControlRow(sheet, 302, "E", "Interactuar y responder la llamada");
                    ControlRow(sheet, 248, "F  /  TAB", "Linterna e inventario");
                    ControlRow(sheet, 194, "ESC  /  B", "Pausa e imagen, según el nivel");
                    ControlRow(sheet, 140, "H", "Marcar el descanso de escalera");
                    break;
                case Page.Credits:
                    Display(Rect(sheet, "Equipo", Vector2.zero, 65, 438, 460, 47), "Equipo del proyecto", 34, PrintedInk);
                    SheetText(sheet, "Diseño, desarrollo, arte 3D, animación y sonido", 67, 390, 455, 42, 23);
                    Display(Rect(sheet, "Recursos", Vector2.zero, 65, 310, 460, 47), "Recursos integrados", 34, PrintedInk);
                    SheetText(sheet, "Unity · AllSky Free · Fantasy Forest", 67, 262, 455, 42, 23);
                    SheetText(sheet, "Alegreya · Huerta Tipográfica", 67, 222, 455, 36, 21);
                    SheetText(sheet, "Elevator Bossa Nova · Bensound", 67, 180, 455, 36, 21);
                    break;
                case Page.Quit:
                    SheetText(sheet, "¿Quieres cerrar el juego?", 65, 420, 461, 57, 29);
                    Link(sheet, 65, 320, 226, 72, "Cerrar juego", Quit, RedInk, 32);
                    break;
                case Page.Character:
                    BuildCharacterChoices(sheet);
                    break;
            }
            Link(sheet, 65, 62, 112, 48, "Volver", Back, PrintedInk);
        }

        private void ChapterEntry(Transform sheet, int y, string index, string name, string scene)
        {
            RectTransform entry = ActionTarget(sheet, 63, y, 465, 76, name, () => AskCharacter(Scenes + scene), RedInk);
            Display(Rect(entry, "Número de capítulo", Vector2.zero, 1, 6, 80, 68), index, 52, RedInk);
            Display(Rect(entry, "Lugar", Vector2.zero, 104, 8, 358, 64), name, 37, PrintedInk);
        }

        private static TextMeshProUGUI SheetText(Transform sheet, string label, int x, int y, int w, int h, int size,
            bool bold = false) => Text(Rect(sheet, label, Vector2.zero, x, y, w, h), label, size, PrintedInk, bold);

        private static void ControlRow(RectTransform sheet, int y, string keys, string action)
        {
            Text(Rect(sheet, "Teclas", Vector2.zero, 65, y, 181, 43), keys, 17, RedInk, true);
            SheetText(sheet, action, 243, y, 304, 43, 21);
            Tint(Rect(sheet, "Renglón", Vector2.zero, 65, y, 467, 1), new Color32(165, 149, 116, 255));
        }

        private void Link(Transform parent, int x, int y, int width, int height, string label, System.Action action,
            Color ink, int size = 23)
        {
            var hit = ActionTarget(parent, x, y, width, height, label, action, ink);
            Text(Rect(hit, "Acción", Vector2.zero, 0, 2, width, height), label, size, ink);
        }

        private RectTransform ActionTarget(Transform parent, int x, int y, int width, int height, string label,
            System.Action action, Color ink)
        {
            var hit = Rect(parent, label, Vector2.zero, x, y, width, height);
            Tint(hit, Color.clear).raycastTarget = true;
            var rule = Tint(Rect(hit, "Subrayado de foco", Vector2.zero, 0, 1, width, 2), Color.white);
            var button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = rule;
            button.colors = new ColorBlock
            {
                normalColor = new Color(ink.r, ink.g, ink.b, .09f),
                highlightedColor = ink,
                selectedColor = ink,
                pressedColor = new Color(ink.r, ink.g, ink.b, .62f),
                disabledColor = Color.clear,
                colorMultiplier = 1f,
                fadeDuration = ReducedMotion ? 0f : .11f
            };
            button.onClick.AddListener(() =>
            {
                if (loading) return;
                feedback.PlayOneShot(click, .25f);
                action();
            });
            if (firstButton == null) firstButton = button;
            return hit;
        }

        private void AskCharacter(string scenePath)
        {
            pendingChapter = scenePath;
            characterReturnPage = current;
            Show(Page.Character);
        }

        private void Play(string scenePath, FirstPersonAvatar.BodyVariant character)
        {
            int buildIndex = SceneUtility.GetBuildIndexByScenePath(scenePath);
            if (buildIndex < 0)
            {
                Debug.LogError($"La escena {scenePath} debe estar incluida en la compilación.", this);
                return;
            }
            FirstPersonAvatar.Select(character);
            StartCoroutine(LoadChapter(buildIndex));
        }

        private IEnumerator LoadChapter(int buildIndex)
        {
            loading = true;
            broadcast?.Apply(false, 0, false);
            pageGroup.interactable = false;
            var fade = curtain.GetComponent<Image>();
            fade.raycastTarget = true;
            curtain.blocksRaycasts = true;
            float elapsed = 0f;
            while (!ReducedMotion && elapsed < .35f)
            {
                elapsed += Time.unscaledDeltaTime;
                curtain.alpha = Mathf.SmoothStep(0f, 1f, elapsed / .35f);
                yield return null;
            }
            curtain.alpha = 1f;
            SurvivalRun.StartNew();
            SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
        }

        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            UnityEngine.Application.Quit();
#endif
        }

        private static Texture2D CreateShade()
        {
            var image = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < image.width; i++)
            {
                float alpha = .72f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.27f, .58f, i / 127f)));
                image.SetPixel(i, 0, new Color(.075f, .092f, .075f, alpha));
            }
            image.Apply(false, true);
            return image;
        }

        private static AudioClip CreateClick()
        {
            const int rate = 24000;
            var samples = new float[1000];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                samples[i] = .24f * Mathf.Sin(960f * Mathf.PI * t) * Mathf.Exp(-130f * t)
                    * Mathf.Clamp01(i / 34f);
            }
            var clip = AudioClip.Create("Pulsador de banco", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
