using EcoElectry.Unity.Bootstrap;
using UnityEngine;

namespace EcoElectry.Unity.Survival
{
    public sealed partial class SurvivalScene
    {
        private static readonly Color Surface = MaintenanceUi.Dark;
        private static readonly Color Rule = new Color32(84, 96, 82, 255);
        private static readonly Color Ink = MaintenanceUi.Paper;
        private static readonly Color Muted = MaintenanceUi.Muted;
        private static readonly Color Power = MaintenanceUi.Brass;
        private static readonly Color Alarm = new Color32(213, 132, 97, 255);
        private GUIStyle titleStyle;
        private GUIStyle labelStyle;
        private GUIStyle noteStyle;
        private GUIStyle centeredStyle;
        private GUIStyle instrumentStyle;
        private GUIStyle fearStyle;
        private GUIStyle inspectionButton, inspectionHint, inspectionText;

        private void OnGUI()
        {
            if (!IsReady || explorer.PrologueControlsRestricted ||
                explorer.IsImageMenuOpen || (tutorialMode && !tutorialStarted && !paused) ||
                gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) return;
            if (externalMenu)
            {
                fieldEquipment?.DrawInventoryPage();
                return;
            }
            PrepareStyles();
            if (session.IsDefeated || loading)
            {
                DrawResult();
                return;
            }
            if (session.IsInspecting) DrawCompartmentInspection();
            else if (openCase != null) DrawCaseInspection();
            else if (repairView != RepairView.None) DrawRepair();
            else if (!string.IsNullOrEmpty(inspectedPart))
            {
                Rect panel = ModalRect(190);
                DrawInspectionFrame(panel,"Repuestos del taller");
                GUI.Label(new Rect(panel.x + 23,panel.y + 73,panel.width - 46,63),inspectedPart,inspectionText);
                if (InspectionButton(new Rect(panel.xMax - 140,panel.yMax - 46,117,34),"Cerrar  [Esc]")) CloseInspection();
            }
            if (!Inspecting) DrawStatus();
            if (paused) DrawPause();
        }

        internal bool HasFieldMap => corridorMaintenance != null;
        internal void SelectFieldLedger(bool revisions) => corridorMaintenance?.SelectLedger(revisions);
        internal void OpenFieldMap(bool revisions) => fieldEquipment?.OpenMap(revisions);

        internal void DrawInventoryPage(Levels.WorkshopToolCase menu)
        {
            if (menu.ReadingSupplyNote)
            {
                if (DrawSupplyNoteReader("‹  Documentos  [Esc]")) menu.CloseDocument();
            }
            else if (menu.ActiveTab == Levels.WorkshopToolCase.Tab.Map)
                corridorMaintenance?.DrawInventoryMap(menu.ContentViewport);
        }

        private void PrepareStyles()
        {
            if (titleStyle != null && titleStyle.fontSize == 29) return;
            titleStyle = new GUIStyle(GUI.skin.label) { font = MaintenanceUi.PrintFont, fontSize = 29, alignment = TextAnchor.MiddleLeft };
            titleStyle.normal.textColor = Ink;
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = true };
            labelStyle.normal.textColor = Ink;
            noteStyle = new GUIStyle(labelStyle) { fontSize = 12 };
            noteStyle.normal.textColor = Muted;
            centeredStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleCenter };
            instrumentStyle = new GUIStyle(labelStyle) { fontSize = 18, fontStyle = FontStyle.Bold };
            fearStyle = new GUIStyle(instrumentStyle) { alignment = TextAnchor.MiddleRight };
            inspectionButton = new GUIStyle(GUIStyle.none)
                { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            inspectionHint = new GUIStyle(noteStyle) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
            inspectionText = new GUIStyle(labelStyle) { fontSize = 16, alignment = TextAnchor.UpperLeft };
        }

        private void DrawStatus()
        {
            if (tutorialMode && !equipped)
            {
                if (aimedFlashlight) DrawAction("E  Recoger linterna");
                return;
            }

            float visorScale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
            float bottom = Screen.height - (workshopCameraEquipped ? 151f * visorScale : 106f);
            float margin = workshopCameraEquipped ? (Levels.WorkshopRecorder.FrameSide+23f) * visorScale : 29f;
            if (workshopCameraEquipped || !tutorialMode && corridorMaintenance == null) DrawBatteryStatus(bottom,margin);
            if (tutorialMode)
            {
                string task = !tutorialMounted ? "Tab  Estuche · selecciona la linterna para montar la batería." :
                    !tutorialLightTried ? "F  Prueba la linterna." :
                    tutorialTasks ? "F: luz · Tab: baterías · E: inspecciona una caja del estante" : "J  Tareas del taller";
                MaintenanceUi.ShadowLabel(new Rect(margin, workshopCameraEquipped ? bottom - 28 : bottom + 54, 467, 27), task, labelStyle);
            }

            if (!tutorialMode && flashlightMode == FlashlightMode.Survival && session.ShowFear)
            {
                float fear = (float)session.Fear;
                MaintenanceUi.ShadowLabel(new Rect(Screen.width - 185, 24, 152, 29), $"Miedo {Mathf.RoundToInt(fear)} %", fearStyle);
                float needle = Screen.width - 148 + 111 * fear / 100;
                Paint(new Rect(Screen.width - 149, 55, 115, 2), new Color(0f, 0f, 0f, .8f));
                Paint(new Rect(needle, 51, 3, 8), Alarm);
            }

            if (Time.unscaledTime < messageUntil)
            {
                var notice = new Rect((Screen.width - 572) * .5f, Screen.height - 72, 572, 39);
                MaintenanceUi.ShadowLabel(notice, message, centeredStyle);
            }

            if (paused || Inspecting || explorer.IsImageMenuOpen) return;
            if (repair != null && corridorMaintenance == null)
            {
                MaintenanceUi.ShadowLabel(new Rect(29, bottom - 31, 355, 25),
                    MaintenanceUi.FormatKeyHints(repair.Completed ? "[J]  Caja de fusibles reparada" : "[J]  Caja de fusibles"), labelStyle);
            }
            string prompt = aimedRepair != null ? RepairPrompt(aimedRepair) :
                aimedBattery != null && aimedBattery.Available ? "E  Recoger batería" :
                aimedCase != null ? "E  Inspeccionar caja" : !string.IsNullOrEmpty(aimedPart) ? "E  Inspeccionar repuesto" : null;
            if (prompt == null) return;
            DrawAction(prompt);
        }

        private void DrawBatteryStatus(float bottom, float margin)
        {
            string batteryStatus = session.TotalCharge <= 0 ? "Linterna agotada" :
                !flashlightHeld ? "Linterna guardada" : session.HasBeam ? "Linterna encendida" : "Linterna apagada";
            MaintenanceUi.ShadowLabel(new Rect(margin, bottom, 221, 27), batteryStatus, instrumentStyle);

            for (int i = 0; i < 2; i++)
            {
                float x = margin + 2 + 77 * i;
                float amount = (float)(session.GetSlot(i)?.Charge ?? 0);
                var battery = new Rect(x + 17, bottom + 34, 43, 10);
                MaintenanceUi.ShadowLabel(new Rect(x, bottom + 28, 19, 24), i == 0 ? "A" : "B", noteStyle);
                Paint(new Rect(battery.x - 1, battery.y - 1, battery.width + 2, battery.height + 2), MaintenanceUi.Charcoal);
                Paint(new Rect(battery.x + 1, battery.y + 1, battery.width - 2, battery.height - 2),
                    session.ActiveSlot == i ? Muted : Rule);
                Paint(new Rect(battery.x + 2, battery.y + 2, battery.width - 4, battery.height - 4), Surface);
                Paint(new Rect(battery.x + 2, battery.y + 2, (battery.width - 4) * amount, battery.height - 4), Power);
                Paint(new Rect(battery.xMax, battery.y + 3, 2, 4), Muted);
            }
            MaintenanceUi.ShadowLabel(new Rect(margin, bottom + 56, 260, 25),MaintenanceUi.FormatKeyHints(
                tutorialMode || fieldEquipment != null ? "[F] Luz    [Tab] Estuche" :
                    $"[F] Luz    [Tab] Repuestos ({session.Inventory.Count})"), labelStyle);
        }

        private void DrawAction(string prompt)
        {
            MaintenanceUi.DrawAction(prompt);
        }

        private void DrawCaseInspection()
        {
            float width = Mathf.Min(1150, Screen.width - 32);
            float height = Mathf.Min(590, Screen.height - 40);
            var panel = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
            DrawInspectionFrame(panel, openCase.Title);
            float sideWidth = Mathf.Min(330, width * .36f);
            var modelArea = new Rect(panel.x + 22, panel.y + 75, width - sideWidth - 53, height - 158);
            float aspect = (float)preview.Texture.width / preview.Texture.height;
            float previewWidth = Mathf.Min(modelArea.width, modelArea.height * aspect);
            var picture = new Rect(modelArea.center.x - previewWidth / 2, modelArea.center.y - previewWidth / aspect / 2,
                previewWidth, previewWidth / aspect);
            MultimeterFace.Round(modelArea, new Color(.045f, .064f, .088f, .38f), 12);
            GUI.DrawTexture(picture, preview.Texture);
            GUI.Label(new Rect(panel.x + 23, modelArea.yMax + 6, modelArea.width, 23),
                "Arrastra para girar · Usa la rueda para acercar", inspectionHint);
            if (!paused && preview.HandlePointer(picture, out InspectionPreview.Hit hit) &&
                hit.Kind == InspectionPreview.TargetKind.Latch && !openCase.IsOpen)
                UnlatchInspectedCase();

            bool wasEnabled = GUI.enabled;
            GUI.enabled &= !paused;
            if (InspectionButton(new Rect(panel.x + 22, panel.yMax - 53, 157, 38), "Centrar vista")) preview.ResetView();
            if (InspectionButton(new Rect(panel.xMax - 159, panel.yMax - 53, 135, 38), "Volver  [Esc]")) CloseInspection();
            if (openCase != null)
            {
                Rect rail = new(panel.xMax - sideWidth - 21, modelArea.y, sideWidth, modelArea.height);
                GUI.Label(new Rect(rail.x, rail.y + 4, rail.width, 33),
                    openCase.IsOpen ? "Contenido" : "Cierre de la caja", titleStyle);
                Paint(new Rect(rail.x, rail.y + 48, rail.width, 1), Rule);
                string context = !openCase.IsOpen ? "Pulsa el cierre metálico del modelo o usa el botón para abrir la tapa." :
                    openCase.Battery != null && openCase.Battery.Available ? "Puedes guardar esta batería como repuesto para la linterna." :
                    "Ya puedes volver al taller.";
                string description = openCase.Description;
                GUI.Label(new Rect(rail.x, rail.y + 58, rail.width, 100), string.IsNullOrEmpty(description)
                    ? context : description + "\n\n" + context, inspectionText);
                Rect action = new(rail.x, rail.yMax - 49, rail.width, 47);
                if (!openCase.IsOpen)
                {
                    if (InspectionButton(action, "Abrir caja", true)) UnlatchInspectedCase();
                }
                else if (openCase.Battery != null && openCase.Battery.Available)
                {
                    if (InspectionButton(action, "Guardar batería", true) && Collect(openCase.Battery)) CloseInspection();
                }
                else GUI.Label(action, "La caja está vacía.", inspectionHint);
            }
            GUI.enabled = wasEnabled;
        }

        private void UnlatchInspectedCase()
        {
            openCase.Open(session);
            preview.SetCaseOpen(true, openCase.Battery != null && openCase.Battery.Available);
        }

        private void DrawInspectionFrame(Rect frame, string title)
        {
            Paint(new Rect(0, 0, Screen.width, Screen.height), new Color(.02f, .028f, .040f, .36f));
            MaintenanceUi.DrawCaseSurface(frame);
            GUI.Label(new Rect(frame.x + 23, frame.y + 9, frame.width - 46, 46), title, titleStyle);
            Paint(new Rect(frame.x + 23, frame.y + 60, frame.width - 46, 1), Rule);
            Paint(new Rect(frame.x + 23, frame.y + 60, 61, 2), Power);
        }

        private bool InspectionButton(Rect rect, string text, bool primary = false)
        {
            bool hover = GUI.enabled && rect.Contains(Event.current.mousePosition);
            Color fill = primary ? Power : MaintenanceUi.CaseTray;
            if (!GUI.enabled) fill = new Color32(54, 60, 70, 88);
            else if (hover) fill = Color.Lerp(fill, Ink, .19f);
            MultimeterFace.Round(rect, fill, 6);
            if (!primary) Paint(new Rect(rect.x + 8,rect.yMax - 2,rect.width - 16,1),MaintenanceUi.CaseSeam);
            inspectionButton.normal.textColor = inspectionButton.hover.textColor =
                inspectionButton.active.textColor = !GUI.enabled ? Muted : primary ? MaintenanceUi.Charcoal : Ink;
            inspectionButton.richText = !primary;
            return GUI.Button(rect,primary ? text : MaintenanceUi.FormatKeyHints(text),inspectionButton);
        }

        private void DrawPause()
        {
            var row = MaintenanceUi.PauseTitle("Turno en pausa");
            if (MaintenanceUi.PauseLink(row, "Continuar  [Esc]")) SetPaused(false);
            row.y += 53;
            if (continuationScene.Length > 0)
            {
                if (MaintenanceUi.PauseLink(row, "Continuar a planta baja")) LoadScene(continuationScene, false);
                row.y += 53;
            }
            if (MaintenanceUi.PauseLink(row, "Volver al menú principal"))
                LoadScene(CampaignBootstrap.StartupScene, false);
        }

        private void DrawResult()
        {
            Paint(new Rect(0, 0, Screen.width, Screen.height), new Color(.012f, .017f, .023f, .97f));
            var panel = ModalRect(148);
            Paint(panel, Surface);
            Paint(new Rect(panel.x, panel.y, panel.width, 3), Alarm);
            GUILayout.BeginArea(new Rect(panel.x + 16, panel.y + 9, panel.width - 32, panel.height - 18));
            GUILayout.Label(loading ? "Cargando…" : "Te has desmayado", titleStyle);
            if (!loading && GUILayout.Button("Reintentar", MaintenanceUi.ButtonStyle, GUILayout.Height(32))) LoadScene(gameObject.scene.path, true);
            if (Time.unscaledTime < messageUntil && !loading) GUILayout.Label(message, noteStyle);
            GUILayout.EndArea();
        }

        private static Rect ModalRect(float height) => new((Screen.width - 350) * .5f, (Screen.height - height) * .5f, 350, height);

        private static void Paint(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
