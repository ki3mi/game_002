using EcoElectry.Unity.Bootstrap;
using UnityEngine;
using UnityEngine.UI;

namespace EcoElectry.Unity.Levels
{
    internal sealed class IntroductionWaypoint
    {
        private readonly RectTransform canvas;
        private readonly RectTransform marker;
        private readonly Text label;
        private readonly Text instruction;
        private readonly RectTransform arrow;
        private readonly RectTransform pin;
        private readonly CanvasGroup visibility;
        private readonly GameObject banner;
        private float shownAt;
        private int objective;
        private bool framed;
        internal bool ReachedWorkshop => objective >= 2;

        internal IntroductionWaypoint(RectTransform canvas, Font font)
        {
            this.canvas = canvas;
            marker = MaintenanceUi.Rect(canvas, "Objetivo temporal", new Vector2(.5f, .5f), 0, 0, 360, 89);
            marker.anchorMin = marker.anchorMax = marker.pivot = new Vector2(0.5f, 0.5f);
            visibility = marker.gameObject.AddComponent<CanvasGroup>();
            pin = MaintenanceUi.Rect(marker, "Mira sobre el objeto", Vector2.zero, 180, 29, 0, 0);
            pin.localRotation = Quaternion.Euler(0, 0, 45);
            Stroke(pin, -9, -9, 18, 2);
            Stroke(pin, -9, 7, 18, 2);
            Stroke(pin, -9, -7, 2, 14);
            Stroke(pin, 7, -7, 2, 14);
            Stroke(pin, -2, -2, 4, 4);
            arrow = MaintenanceUi.Rect(marker, "Fuera de campo", Vector2.zero, 180, 29, 0, 0);
            RectTransform left = Stroke(arrow, 0, 9, 14, 3);
            left.localRotation = Quaternion.Euler(0, 0, -132);
            RectTransform right = Stroke(arrow, 0, 9, 14, 3);
            right.localRotation = Quaternion.Euler(0, 0, -48);
            label = IntroductionDrivingCall.Label(marker, "Destino", font, 4, 47, 352, 34, 24, MaintenanceUi.Paper);
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            MaintenanceUi.ShadowText(label);
            var hint = MaintenanceUi.Rect(canvas, "Paso del tutorial", Vector2.up, 57, -110, 680, 52);
            banner = hint.gameObject;
            instruction = IntroductionDrivingCall.Label(hint, "Acción", font, 0, 0, 680, 52, 27, MaintenanceUi.Paper);
            instruction.resizeTextForBestFit = true;
            instruction.resizeTextMinSize = 19;
            instruction.resizeTextMaxSize = 27;
            MaintenanceUi.ShadowText(instruction);
            Hide();
        }

        private static RectTransform Stroke(Transform root, float x, float y, float width, float height)
        {
            var stroke = IntroductionDrivingCall.Plate(root, "Trazo", x, y, width, height, MaintenanceUi.Brass);
            MaintenanceUi.ShadowText(stroke.GetComponent<Image>(), 1);
            return stroke;
        }

        internal void Update(Camera view, Vector3 player, Transform booth, Transform plate, bool guardFinished)
        {
            if (view == null || objective >= 2) return;
            if (objective == 0 && guardFinished) objective = 1;
            Transform target = objective == 0 ? booth : plate;
            if (target == null)
            {
                objective++;
                Hide();
                return;
            }

            Vector3 approach = objective == 0
                ? GuardApproach(target)
                : target.position - target.parent.forward * 0.9f;
            float distance = Vector3.ProjectOnPlane(approach - player, Vector3.up).magnitude;
            if (distance <= 2.5f)
            {
                if (objective == 1) objective++;
                Hide();
                return;
            }

            Vector3 focus = objective == 0 ? approach + Vector3.up * 2.8f : target.position + Vector3.up * 0.55f;
            if (GamePreferences.Read(GamePreferences.Guidance, 1) != 0)
                ShowMarker(view, focus, (objective == 0 ? "Caseta" : "Mantenimiento M-01") + $" · {Mathf.CeilToInt(distance)} m");
            else Hide();
        }

        internal void ShowTutorial(Camera view, Vector3 position, string target, string step)
        {
            if (GamePreferences.Read(GamePreferences.Guidance, 1) != 0)
                ShowMarker(view, position, target);
            ShowInstruction(step);
        }

        internal void ShowInstruction(string step)
        {
            if (instruction.text != step) instruction.text = step;
            banner.SetActive(true);
        }

        internal void SetCameraFraming(bool active)
        {
            if (framed == active) return;
            framed = active;
            var area = (RectTransform)banner.transform;
            area.anchorMin = area.anchorMax = active ? Vector2.one : Vector2.up;
            area.anchoredPosition = active
                ? new Vector2(-WorkshopRecorder.FrameSide-732f,-WorkshopRecorder.FrameTop-80f)
                : new Vector2(57,-110);
            instruction.alignment = active ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        }

        internal void ShowMarker(Camera view, Vector3 positionInWorld, string text, float fadeSeconds = .16f)
        {
            Vector3 projected = view.WorldToViewportPoint(positionInWorld);
            Vector2 size = canvas.rect.size;
            if (size.x <= 390f || size.y <= 300f) return;
            Vector2 position = new((projected.x - .5f) * size.x, (projected.y - .5f) * size.y);
            float limitX = size.x * .5f - 198f;
            float limitTop = size.y * .5f - 133f;
            float limitBottom = size.y * .5f - 242f;
            if (projected.z <= 0f)
                position = new Vector2(position.x <= 0 ? limitX : -limitX, -limitBottom);
            var pinned = new Vector2(Mathf.Clamp(position.x, -limitX, limitX),
                Mathf.Clamp(position.y, -limitBottom, limitTop));
            marker.anchoredPosition = pinned;
            Vector2 direction = projected.z > 0 ? position - pinned : position;
            bool offscreen = direction.sqrMagnitude >= 1f;
            pin.gameObject.SetActive(!offscreen);
            arrow.gameObject.SetActive(offscreen);
            if (offscreen)
                arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
            if (label.text != text)
            {
                label.text = text;
                label.fontSize = 24;
                float available = label.rectTransform.rect.width;
                if (label.preferredWidth > available)
                    label.fontSize = Mathf.Max(17, Mathf.FloorToInt(24 * available / label.preferredWidth));
            }
            if (!marker.gameObject.activeSelf)
            {
                shownAt = Time.unscaledTime;
                marker.gameObject.SetActive(true);
            }
            visibility.alpha = MaintenanceUi.ReducedMotion ? 1f : Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - shownAt) / fadeSeconds);
        }

        internal static Vector3 GuardApproach(Transform booth) => booth.TransformPoint(0.3f, 0f, -3.25f);

        internal void Hide()
        {
            if (marker != null) marker.gameObject.SetActive(false);
            if (banner != null) banner.SetActive(false);
        }

        internal void Complete()
        {
            objective = 2;
            Hide();
        }
    }
}
