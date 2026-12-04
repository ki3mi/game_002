using System.Text.RegularExpressions;
using EcoElectry.Unity.Survival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EcoElectry.Unity.Bootstrap
{
    public static class MaintenanceUi
    {
        public static readonly Color32 Charcoal = new(37, 39, 36, 255);
        public static readonly Color32 Dark = new(32, 41, 36, 249);
        public static readonly Color32 Paper = new(232, 229, 220, 255);
        public static readonly Color32 Parchment = new(216, 208, 186, 255);
        public static readonly Color32 Green = new(118, 132, 119, 255);
        public static readonly Color32 Brass = new(225, 191, 125, 255);
        public static readonly Color32 Muted = new(199, 203, 190, 255);
        internal static readonly Color32 CaseShell = new(26, 32, 39, 165);
        internal static readonly Color32 CaseRim = new(172, 174, 168, 112);
        internal static readonly Color32 CaseLining = new(20, 24, 30, 205);
        internal static readonly Color32 CaseTray = new(89, 98, 110, 51);
        internal static readonly Color32 CaseSeam = new(200, 200, 184, 67);
        private static readonly Regex KeyHint = new(@"\[[A-Za-z]+(?:/[A-Za-z]+)*\]", RegexOptions.Compiled);
        private static GUIStyle actionStyle;
        private static GUIStyle keyStyle;
        private static GUIStyle buttonStyle;
        private static GUIStyle pauseHeading;
        private static GUIStyle pauseLink;
        private static TMP_FontAsset displayAsset;

        internal static Font PrintFont => Resources.Load<Font>("WorkshopUi/Alegreya-Regular");

        internal static TextMeshProUGUI Display(RectTransform rect, string content, int size, Color color)
        {
            var text = Text(rect, content, size, color);
            if (displayAsset == null)
                displayAsset = Resources.Load<TMP_FontAsset>("WorkshopUi/Alegreya SDF");
            if (displayAsset != null)
            {
                text.font = displayAsset;
                text.fontSharedMaterial = displayAsset.material;
            }
            return text;
        }

        internal static void ImageArt(RectTransform rect, Texture texture, Color color)
        {
            var art = rect.gameObject.AddComponent<RawImage>();
            art.texture = texture;
            art.color = color;
            art.raycastTarget = false;
        }

        internal static Texture2D Readability(bool vertical = true)
        {
            var texture = new Texture2D(vertical ? 1 : 64, vertical ? 64 : 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            Color[] pixels = new Color[64];
            for (int i = 0; i < pixels.Length; i++)
            {
                float t = i / 63f;
                float opacity = 1 - Mathf.SmoothStep(0, 1, t);
                pixels[i] = new Color(.06f, .056f, .044f, opacity);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        internal static void ShadowText(Graphic graphic, int strength = 2)
        {
            var outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, .83f);
            outline.effectDistance = new Vector2(strength, -strength);
        }

        internal static GUIStyle ButtonStyle
        {
            get
            {
                if (buttonStyle != null) return buttonStyle;
                buttonStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 14, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleCenter,
                    border = new RectOffset(0, 0, 0, 1)
                };
                SetButtonState(buttonStyle.normal, new Color(1f, 1f, 1f, .28f), Paper);
                SetButtonState(buttonStyle.hover, Brass, Paper);
                SetButtonState(buttonStyle.focused, Brass, Paper);
                SetButtonState(buttonStyle.active, Paper, Brass);
                return buttonStyle;
            }
        }

        private static void SetButtonState(GUIStyleState state, Color color, Color letters)
        {
            var pixel = new Texture2D(1, 3) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
            pixel.SetPixels(new[] { color, Color.clear, Color.clear });
            pixel.Apply(false, true);
            state.background = pixel;
            state.textColor = letters;
        }

        internal static bool ReducedMotion => GamePreferences.Read(GamePreferences.Movement, 0) != 0;
        internal static bool Atmosphere => GamePreferences.Read(GamePreferences.Anomalies, 1) != 0;

        internal static RectTransform CanvasFor(Transform parent, string name, int order, bool interactive = false)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            obj.transform.SetParent(parent, false);
            var canvas = obj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = obj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1600, 900);
            if (interactive) obj.AddComponent<GraphicRaycaster>();
            return (RectTransform)obj.transform;
        }

        internal static RectTransform Rect(Transform parent, string name, Vector2 anchor, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        internal static RectTransform Fill(Transform parent, string name)
        {
            var rect = Rect(parent, name, Vector2.zero, 0, 0, 0, 0);
            rect.anchorMax = Vector2.one;
            return rect;
        }

        internal static Image Tint(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static TextMeshProUGUI Text(RectTransform rect, string content, int size, Color color, bool bold = false)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.color = color;
            text.richText = false;
            text.raycastTarget = false;
            return text;
        }

        public static void Paint(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        internal static string FormatKeyHints(string text) =>
            KeyHint.Replace(text, "<color=#E1BF7D><b>$0</b></color>");

        internal static void DrawCaseSurface(Rect rect)
        {
            MultimeterFace.Round(rect, CaseRim, 17);
            MultimeterFace.Round(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2),
                CaseLining, 16);
            MultimeterFace.Round(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4),
                CaseShell, 15);
        }

        internal static void ShadowLabel(Rect rect, string value, GUIStyle style)
        {
            Color color = GUI.contentColor;
            GUI.contentColor = new Color(0, 0, 0, .95f);
            GUI.Label(new Rect(rect.x - 1, rect.y + 1, rect.width, rect.height), value, style);
            GUI.Label(new Rect(rect.x + 1, rect.y + 2, rect.width, rect.height), value, style);
            GUI.contentColor = color;
            GUI.Label(rect, value, style);
        }

        internal static Rect PauseTitle(string title)
        {
            Paint(new Rect(0, 0, Screen.width, Screen.height), new Color(.065f, .059f, .044f, .82f));
            float width = Mathf.Min(680f, Screen.width - 46f);
            var field = new Rect((Screen.width - width) * .5f, Screen.height * .5f - 119f, width, 89f);
            pauseHeading ??= new GUIStyle(GUI.skin.label) { font = PrintFont, fontSize = 70, alignment = TextAnchor.MiddleLeft };
            pauseHeading.normal.textColor = Paper;
            GUI.Label(field, title, pauseHeading);
            Paint(new Rect(field.x + 4, field.yMax + 8, 73, 2), Brass);
            return new Rect(field.x + 4, field.yMax + 25, field.width - 8, 47);
        }

        internal static bool PauseLink(Rect rect, string label)
        {
            if (pauseLink == null)
            {
                pauseLink = new GUIStyle(GUI.skin.label) { fontSize = 25, alignment = TextAnchor.MiddleLeft };
                pauseLink.normal.textColor = Paper;
                pauseLink.hover.textColor = Brass;
                pauseLink.active.textColor = Brass;
                pauseLink.focused.textColor = Brass;
            }
            if (rect.Contains(Event.current.mousePosition))
                Paint(new Rect(rect.x + 3, rect.yMax - 4, Mathf.Min(rect.width, pauseLink.CalcSize(new GUIContent(label)).x), 1), Brass);
            return GUI.Button(rect, label, pauseLink);
        }

        public static void DrawAction(string prompt)
        {
            if (string.IsNullOrWhiteSpace(prompt)) return;
            actionStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleLeft, richText = true };
            keyStyle ??= new GUIStyle(actionStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            actionStyle.normal.textColor = Paper;
            keyStyle.normal.textColor = Brass;

            if (prompt.StartsWith("E ")) prompt = "[E] " + prompt.Substring(2).TrimStart(' ', '·', '-');
            Match keyMatch = KeyHint.Match(prompt);
            string keyText = keyMatch.Success && keyMatch.Index == 0 ? keyMatch.Value : "";
            string action = FormatKeyHints(prompt.Substring(keyText.Length).TrimStart());
            float scale = Mathf.Clamp(Screen.height / 770f, .85f, 1.6f);
            float keyWidth = keyText.Length == 0 ? 0f : keyStyle.CalcSize(new GUIContent(keyText)).x + 6f;
            float width = actionStyle.CalcSize(new GUIContent(action)).x + keyWidth;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var panel = new Rect((Screen.width / scale - width) * .5f, Screen.height / scale * .5f + 24f, width, 35f);
            if (keyWidth > 0) ShadowLabel(new Rect(panel.x,panel.y,keyWidth - 3f,35), keyText, keyStyle);
            ShadowLabel(new Rect(panel.x + keyWidth, panel.y, width - keyWidth, 35), action, actionStyle);
            GUI.matrix = previous;
        }
    }
}
