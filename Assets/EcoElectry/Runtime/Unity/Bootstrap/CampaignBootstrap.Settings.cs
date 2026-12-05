using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static EcoElectry.Unity.Bootstrap.MaintenanceUi;

namespace EcoElectry.Unity.Bootstrap
{
    public sealed partial class CampaignBootstrap
    {
        private enum SettingsSection { Audio, Graphics, Gameplay, Controls }
        private SettingsSection section;
        private bool controlsFromSettings;

        private void BuildSettings(RectTransform sheet)
        {
            SettingsTab(sheet, 65, 84, "Audio", SettingsSection.Audio);
            SettingsTab(sheet, 157, 100, "Gráficos", SettingsSection.Graphics);
            SettingsTab(sheet, 265, 117, "Jugabilidad", SettingsSection.Gameplay);
            SettingsTab(sheet, 391, 127, "Controles", SettingsSection.Controls);
            switch (section)
            {
                case SettingsSection.Audio:
                    Gauge(sheet, 389, "Volumen general", GamePreferences.Master, 0f, 1f);
                    Gauge(sheet, 264, "Música del menú", GamePreferences.Music, 0f, 1f);
                    break;
                case SettingsSection.Graphics:
                    Choice(sheet, 417, "Modo de pantalla", GamePreferences.Window,
                        Screen.fullScreenMode == FullScreenMode.Windowed ? 1 : 0, "Pantalla completa", "Ventana");
                    Choice(sheet, 324, "Límite de cuadros", GamePreferences.FrameRate, 0, "Según monitor", "30 FPS", "60 FPS", "120 FPS", "Sin límite");
                    Choice(sheet, 231, "Grano en primera persona", GamePreferences.Grain, 0, "Según la escena", "Apagado", "25 %", "50 %", "75 %", "100 %");
                    Choice(sheet, 143, "Iluminación", GamePreferences.AtmosphereQuality, GamePreferences.DefaultLighting,
                        "Original", "Ligera", "Alta");
                    SheetText(sheet, "El grano se aplica al entrar en una escena.", 66, 90, 463, 42, 18);
                    break;
                case SettingsSection.Gameplay:
                    Choice(sheet, 417, "Waypoints del tutorial", GamePreferences.Guidance, 1, "Ocultos", "Visibles");
                    Choice(sheet, 324, "Movimiento de cámara", GamePreferences.Movement, 0, "Normal", "Reducido");
                    Choice(sheet, 231, "Sucesos del menú", GamePreferences.Anomalies, 1, "Apagados", "Activos");
                    SheetText(sheet, "Movimiento reducido limita el vaivén y los efectos de cámara.", 66, 154, 463, 54, 18);
                    break;
                case SettingsSection.Controls:
                    Gauge(sheet, 395, "Sensibilidad del ratón", GamePreferences.Mouse, .3f, 2f);
                    Gauge(sheet, 298, "Sensibilidad del mando", GamePreferences.Controller, .3f, 2f);
                    Choice(sheet, 225, "Mirada vertical", GamePreferences.Invert, 0, "Normal", "Invertida");
                    Choice(sheet, 156, "Correr", GamePreferences.Sprint, 0, "Mantener", "Alternar");
                    Link(sheet, 265, 62, 225, 48, "Consultar teclas", () =>
                    {
                        controlsFromSettings = true;
                        Show(Page.Controls);
                    }, PrintedInk);
                    break;
            }
        }

        private void SettingsTab(RectTransform sheet, int x, int width, string label, SettingsSection target)
        {
            var control = ActionTarget(sheet, x, 478, width, 43, label, () =>
            {
                section = target;
                Show(Page.Settings);
            }, target == section ? RedInk : PrintedInk);
            Text(Rect(control, "Acción", Vector2.zero, 0, 2, width, 43), label, 21, target == section ? RedInk : PrintedInk);
            if (target != section) return;
            firstButton = control.GetComponent<Button>();
            Tint(Rect(sheet, "Pestaña activa", Vector2.zero, x + 3, 475, width - 9, 2), RedInk);
        }

        private void Choice(RectTransform sheet, int y, string label, string key, int fallback, params string[] choices)
        {
            int currentValue = Mathf.Clamp(GamePreferences.Read(key, fallback), 0, choices.Length - 1);
            TextMeshProUGUI value = null;
            var hit = ActionTarget(sheet, 66, y, 459, 49, label, () =>
            {
                currentValue = (currentValue + 1) % choices.Length;
                GamePreferences.Write(key, currentValue);
                value.text = choices[currentValue];
            }, RedInk);
            SheetText(hit, label, 0, 3, 264, 43, 21, true);
            value = Text(Rect(hit, "Valor", Vector2.zero, 258, 4, 173, 42), choices[currentValue], 20, RedInk);
            value.alignment = TextAlignmentOptions.MidlineRight;
            Text(Rect(hit, "Cambiar", Vector2.zero, 442, 4, 16, 42), ">", 21, RedInk);
        }

        private void Gauge(RectTransform sheet, int y, string label, string key, float min, float max)
        {
            SheetText(sheet, label, 66, y + 31, 456, 37, 23, true);
            var amount = Text(Rect(sheet, "Valor", Vector2.zero, 376, y - 4, 130, 46), "", 23, RedInk, true);
            amount.alignment = TextAlignmentOptions.MidlineRight;
            var marks = new Image[10];
            for (int i = 0; i < marks.Length; i++)
                marks[i] = Tint(Rect(sheet, "Nivel " + (i + 1), Vector2.zero, 123 + 19 * i, y + 8, 11, 14 + i * 2), PrintedInk);
            void Refresh()
            {
                float value = Mathf.Clamp(GamePreferences.Read(key, 1f), min, max);
                amount.text = $"{Mathf.RoundToInt(value * 100f)} %";
                int level = Mathf.RoundToInt(Mathf.InverseLerp(min, max, value) * marks.Length);
                for (int i = 0; i < marks.Length; i++)
                    marks[i].color = i < level ? RedInk : new Color32(169, 154, 122, 255);
            }
            void Adjust(float step)
            {
                float next = Mathf.Clamp(Mathf.Round((GamePreferences.Read(key, 1f) + step) * 10f) / 10f, min, max);
                GamePreferences.Write(key, next);
                Refresh();
            }
            var less = ActionTarget(sheet, 70, y - 5, 45, 46, "Reducir " + label, () => Adjust(-.1f), RedInk);
            var more = ActionTarget(sheet, 326, y - 5, 45, 46, "Aumentar " + label, () => Adjust(.1f), RedInk);
            Text(Fill(less, "Menos"), "-", 31, RedInk);
            Text(Fill(more, "Más"), "+", 31, RedInk);
            Refresh();
        }
    }
}
