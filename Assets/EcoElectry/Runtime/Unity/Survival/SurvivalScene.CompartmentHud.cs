using System.Globalization;
using EcoElectry.Application.Survival;
using EcoElectry.Domain.Survival;
using EcoElectry.Unity.Bootstrap;
using UnityEngine;

namespace EcoElectry.Unity.Survival
{
    public sealed partial class SurvivalScene
    {
        private static readonly Color Bench = new Color32(37, 43, 38, 255);
        private static readonly Color Brass = MaintenanceUi.Brass;
        private static readonly Color RedLead = new(.84f, .30f, .24f);
        private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es");
        private readonly MultimeterFace meterFace = new();
        private readonly BatteryReferenceSheet referenceSheet = new();
        private GUIStyle tagStyle;
        private GUIStyle instructionStyle;
        private GUIStyle confirmMountStyle;

        private void DrawCompartmentInspection()
        {
            BatteryInspection inspection = session.Inspection;
            bool interactive = !paused && Time.timeScale > 0;
            Paint(new Rect(0, 0, Screen.width, Screen.height), new Color(.032f, .035f, .031f, .89f));

            float width = Mathf.Min(1540, Screen.width - 42);
            float height = Mathf.Min(822, Screen.height - 54);
            var frame = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
            Paint(frame, MaintenanceUi.Charcoal);
            Paint(new Rect(frame.x + 24, frame.y + 57, width - 48, 1), Rule);
            Paint(new Rect(frame.x + 24, frame.y + 57, 38, 2), Brass);
            GUI.Label(new Rect(frame.x + 24, frame.y + 13, width - 290, 34), "Linterna", titleStyle);
            GUI.Label(new Rect(frame.xMax - 262, frame.y + 18, 238, 22), "Arrastrar · Girar    /    Rueda · Acercar", noteStyle);

            float leftWidth = Mathf.Clamp(width * .195f, 145, 286);
            float rightWidth = Mathf.Clamp(width * .166f, 132, 248);
            var center = new Rect(frame.x + leftWidth, frame.y + 73, width - leftWidth - rightWidth, height - 163);
            float aspect = (float)preview.Texture.width / preview.Texture.height;
            float pictureWidth = Mathf.Min(center.width, center.height * aspect);
            var picture = new Rect(center.center.x - pictureWidth / 2, center.center.y - pictureWidth / aspect / 2,
                pictureWidth, pictureWidth / aspect);
            Paint(center, Bench);
            GUI.DrawTexture(picture, preview.Texture);
            DrawInspectionCorners(center);

            float instrumentHeight = Mathf.Max(95, Mathf.Min(380, center.height - 102));
            float instrumentWidth = Mathf.Min(leftWidth - 32, instrumentHeight * .66f);
            var instrument = new Rect(frame.x + (leftWidth - instrumentWidth) / 2, center.y + 10, instrumentWidth, instrumentHeight);
            MeterMode selectedMode = meterFace.Draw(instrument, inspection.Meter, interactive);
            if (selectedMode != inspection.Meter.Mode) inspection.Meter.SetMode(selectedMode);

            if (interactive && preview.HandlePointer(picture, out InspectionPreview.Hit selection, heldProbe.HasValue))
                InteractWithCompartment(selection);

            DrawLead(MultimeterFace.Port(instrument, 0), preview.ProjectCable(0, picture), new Color(.10f, .13f, .15f));
            DrawLead(MultimeterFace.Port(instrument, 1), preview.ProjectCable(1, picture), RedLead);
            DrawBatteryLabels(inspection, picture);
            if (inspection.Meter.GetContact(MeterProbe.Black).Cell == null)
                DrawTag(preview.ProjectDock(0, picture) + new Vector2(-4, 15), "COM −", heldProbe == MeterProbe.Black ? Brass : Ink, 52);
            if (inspection.Meter.GetContact(MeterProbe.Red).Cell == null)
                DrawTag(preview.ProjectDock(1, picture) + new Vector2(12, 15), "V/Ω +", heldProbe == MeterProbe.Red ? Brass : Ink, 56);

            var rail = new Rect(center.xMax + 13, center.y + 10, rightWidth - 27, center.height - 15);
            manualOpen = referenceSheet.Draw(rail, manualOpen, interactive);

            bool oldEnabled = GUI.enabled;
            GUI.enabled &= interactive;
            if (GUI.Button(new Rect(instrument.x, instrument.yMax + 13, instrument.width, 29), "Guardar puntas", MaintenanceUi.ButtonStyle)) StoreProbes();
            DrawMeterHint(new Rect(frame.x + 19, instrument.yMax + 48, leftWidth - 30, 42), inspection);
            instructionStyle ??= new GUIStyle(labelStyle) { fontSize = 15, alignment = TextAnchor.MiddleLeft };
            Paint(new Rect(frame.x + 24, center.yMax + 13, width - 48, 1), Rule);
            Paint(new Rect(frame.x + 24, center.yMax + 28, 3, 15), Brass);
            GUI.Label(new Rect(frame.x + 35, center.yMax + 19, width - 70, 34), HandlingHint(inspection), instructionStyle);

            float buttons = frame.yMax - 36;
            if (GUI.Button(new Rect(frame.x + 24, buttons, 139, 24), "Restablecer vista", MaintenanceUi.ButtonStyle)) preview.ResetView();
            if (GUI.Button(new Rect(frame.xMax - 309, buttons, 111, 25), "Cancelar · Esc", MaintenanceUi.ButtonStyle))
            {
                CloseInspection();
                GUI.enabled = oldEnabled;
                return;
            }
            GUI.enabled &= !preview.IsMovingCell && CanConfirmTutorialMount(inspection);
            var confirm = new Rect(frame.xMax - 191, buttons - 2, 167, 28);
            if (confirmMountStyle == null)
            {
                confirmMountStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                confirmMountStyle.normal.textColor = MaintenanceUi.Charcoal;
                confirmMountStyle.hover.textColor = MaintenanceUi.Charcoal;
                confirmMountStyle.active.textColor = MaintenanceUi.Charcoal;
            }
            Paint(confirm, GUI.enabled ? (confirm.Contains(Event.current.mousePosition) ? Ink : Brass) : Rule);
            if (GUI.Button(confirm, "Confirmar montaje", confirmMountStyle)) ConfirmCompartment();
            GUI.enabled = oldEnabled;
        }

        private static void DrawInspectionCorners(Rect rect)
        {
            Color edge = new(.65f, .61f, .48f, .68f);
            for (int horizontal = -1; horizontal <= 1; horizontal += 2)
            for (int vertical = -1; vertical <= 1; vertical += 2)
            {
                float x = horizontal < 0 ? rect.x + 4 : rect.xMax - 5;
                float y = vertical < 0 ? rect.y + 4 : rect.yMax - 5;
                Paint(new Rect(horizontal < 0 ? x : x - 9, y, 10, 1), edge);
                Paint(new Rect(x, vertical < 0 ? y : y - 9, 1, 10), edge);
            }
        }

        private void DrawBatteryLabels(BatteryInspection inspection, Rect picture)
        {
            GUI.Label(new Rect(picture.x + 16, picture.y + 5, picture.width - 32, 18), "Bandeja de baterías", centeredStyle);
            for (int i = 0; i < inspection.Tray.Count; i++)
            {
                BatteryCell cell = inspection.Tray[i];
                Vector2 labelPosition = preview.ProjectTray(i, picture) + new Vector2(0, 27);
                string caption = i < inspection.ReserveCount ? $"Repuesto {i + 1}" : $"Retirada {(char)('A' + i - inspection.ReserveCount)}";
                bool pick = tutorialMode && !tutorialMounted && selectedCell == null && cell != null &&
                    !CanConfirmTutorialMount(inspection);
                DrawTag(labelPosition, pick ? "1 · " + caption : caption,
                    pick || (cell != null && cell == selectedCell) ? Brass : Ink, pick ? 110 : 87);
                if (cell != null && inspection.Meter.TryGetReading(cell, out double volts))
                    DrawTag(labelPosition + new Vector2(0, -48), FormatVoltage(volts), Power, 56);
            }
            for (int i = 0; i < FlashlightState.SlotCount; i++)
            {
                BatteryCell cell = inspection.Slots[i];
                Vector2 position = preview.ProjectSlot(i, picture);
                string suffix = cell == null ? " · Libre" :
                    inspection.Meter.TryGetReading(cell, out double volts) ? $" · {FormatVoltage(volts)}" : "";
                float side = i == 0 ? 1 : -1;
                bool insert = tutorialMode && !tutorialMounted && cell == null && selectedCell != null;
                DrawTag(position + new Vector2(0, 29 * side), (insert ? "2 · " : "") + $"{(char)('A' + i)}{suffix}",
                    cell == null && selectedCell != null ? Brass : Ink, suffix.Length > 0 ? 90 : 24);
                if (!heldProbe.HasValue || cell == null || preview.IsMovingCell) continue;
                DrawTag(preview.ProjectTerminal(cell, BatteryTerminal.Negative, picture), "−", Ink, 16);
                DrawTag(preview.ProjectTerminal(cell, BatteryTerminal.Positive, picture), "+", Brass, 16);
            }
        }

        private void DrawTag(Vector2 point, string text, Color color, float width)
        {
            tagStyle ??= new GUIStyle(centeredStyle) { fontSize = 11, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            tagStyle.normal.textColor = color;
            var rect = new Rect(point.x - width / 2, point.y - 9, width, 18);
            MultimeterFace.Round(rect, new Color(.04f, .065f, .078f, .88f), 3);
            GUI.Label(rect, text, tagStyle);
        }

        private string HandlingHint(BatteryInspection inspection)
        {
            if (preview.IsMovingCell) return "Colocando batería…";
            if (heldProbe.HasValue) return "Pulsa un terminal visible de una batería instalada.";
            if (tutorialMode && !tutorialMounted)
            {
                if (CanConfirmTutorialMount(inspection)) return "3 · Pulsa «Confirmar montaje» para guardar las baterías.";
                if (selectedCell == null) return "1 · Haz clic en una batería de la bandeja.";
                string slot = inspection.Slots[0] == null ? "A" : "B";
                return $"2 · Haz clic en la ranura {slot}, marcada como libre.";
            }
            if (selectedCell != null)
                return inspection.Slots[0] != null && inspection.Slots[1] != null
                    ? "Retira una batería para liberar su ranura."
                    : "Elige una ranura libre.";
            return "Pulsa una batería para moverla o una punta para medir.";
        }

        private void DrawMeterHint(Rect rect, BatteryInspection inspection)
        {
            if (inspection.Meter.Display == MeterDisplay.WrongMode ||
                (inspection.Meter.Display == MeterDisplay.Off && inspection.CanMeasure))
            {
                GUI.Label(new Rect(rect.x, rect.y, 61, 18), "Selecciona", noteStyle);
                meterFace.DrawDc(new Rect(rect.x + 64, rect.y + 1, 23, 15), Brass, TextAnchor.MiddleLeft);
                GUI.Label(new Rect(rect.x + 89, rect.y, rect.width - 89, 18), "para comparar", noteStyle);
                GUI.Label(new Rect(rect.x, rect.y + 15, rect.width, 18), "baterías", noteStyle);
                return;
            }
            string hint = inspection.Meter.Display switch
            {
                MeterDisplay.ReversePolarity => "Corrige la polaridad para conservar la lectura.",
                MeterDisplay.SameTerminal => "Las dos puntas están en el mismo terminal.",
                MeterDisplay.Voltage => "La lectura queda junto a esta batería.",
                MeterDisplay.Stabilizing => "Mantén ambas puntas en contacto.",
                _ when !inspection.CanMeasure => "Instala dos baterías para comparar.",
                _ => "Pulsa una punta y después un terminal."
            };
            GUI.Label(rect, hint, noteStyle);
        }

        private static string FormatVoltage(double volts) => volts.ToString("0.00", Spanish) + " V";

        private static void DrawLead(Vector2 start, Vector2 end, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 a = start + new Vector2(9, 46);
            Vector2 b = end + new Vector2(-48, 34);
            Vector2 previous = start;
            for (int i = 1; i <= 23; i++)
            {
                float t = i / 23f;
                float u = 1 - t;
                Vector2 next = u * u * u * start + 3 * u * u * t * a + 3 * u * t * t * b + t * t * t * end;
                MultimeterFace.Segment(previous, next, new Color(.30f, .36f, .38f), 4.0f);
                MultimeterFace.Segment(previous, next, color, 2.65f);
                previous = next;
            }
        }
    }
}
