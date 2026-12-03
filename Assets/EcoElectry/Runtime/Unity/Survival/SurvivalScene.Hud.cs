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
        private Vector2 panelScroll;

        private void OnGUI()
        {
            if (!IsReady || externalMenu || explorer.IsImageMenuOpen || (tutorialMode && !tutorialStarted) ||
                gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) return;
            PrepareStyles();
            if (session.IsDefeated || loading)
            {
                DrawResult();
                return;
            }
            if (session.IsInspecting) DrawCompartmentInspection();
            else if (openCase != null) DrawCaseInspection();
            else if (repairView != RepairView.None) DrawRepair();
            else if (inspectedPart != null)
            {
                Rect panel = ModalRect(138);
                Paint(panel, Surface);
                GUI.Label(new Rect(panel.x + 15, panel.y + 9, panel.width - 30, 32), "Repuestos del taller", titleStyle);
                GUI.Label(new Rect(panel.x + 15, panel.y + 48, panel.width - 30, 53), inspectedPart, labelStyle);
                if (GUI.Button(new Rect(panel.xMax - 106, panel.yMax - 31, 90, 24), "Esc · Salir", MaintenanceUi.ButtonStyle)) CloseInspection();
            }
            if (!Inspecting) DrawStatus();
            if (paused) DrawPause();
        }

        private void PrepareStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { font = MaintenanceUi.PrintFont, fontSize = 29, alignment = TextAnchor.MiddleLeft };
            titleStyle.normal.textColor = Ink;
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            labelStyle.normal.textColor = Ink;
            noteStyle = new GUIStyle(labelStyle) { fontSize = 12 };
            noteStyle.normal.textColor = Muted;
            centeredStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleCenter };
            instrumentStyle = new GUIStyle(labelStyle) { fontSize = 18, fontStyle = FontStyle.Bold };
            fearStyle = new GUIStyle(instrumentStyle) { alignment = TextAnchor.MiddleRight };
        }

        private void DrawStatus()
        {
            if (tutorialMode && !equipped)
            {
                if (aimedFlashlight) DrawAction("E  Recoger linterna");
                return;
            }

            float bottom = Screen.height - 96;
            string batteryStatus = session.TotalCharge <= 0 ? "Linterna agotada" : session.IsInspecting
                ? "Compartimento abierto" : session.HasBeam ? "Linterna encendida" : "Linterna apagada";
            MaintenanceUi.ShadowLabel(new Rect(29, bottom, 221, 27), batteryStatus, instrumentStyle);

            for (int i = 0; i < 2; i++)
            {
                float x = 31 + 77 * i;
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
            MaintenanceUi.ShadowLabel(new Rect(29, bottom + 56, 260, 25),
                $"[F] Luz    [I] Repuestos ({session.Inventory.Count})", labelStyle);
            if (tutorialMode)
            {
                string task = !tutorialMounted ? "I  Abre el compartimento y monta las dos baterías." :
                    !tutorialLightTried ? "F  Prueba la linterna." :
                    tutorialTasks ? "F: luz · I: baterías · E: inspecciona una caja del estante" : "J  Tareas del taller";
                MaintenanceUi.ShadowLabel(new Rect(29, bottom - 35, 467, 27), task, labelStyle);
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
            if (repair != null)
            {
                MaintenanceUi.ShadowLabel(new Rect(29, bottom - 31, 355, 25),
                    repair.Completed ? "[J]  Caja de fusibles reparada" : "[J]  Caja de fusibles", labelStyle);
            }
            string prompt = aimedRepair != null ? RepairPrompt(aimedRepair.Type) :
                aimedBattery != null && aimedBattery.Available ? "E  Recoger batería" :
                aimedCase != null ? "E  Inspeccionar caja" : aimedPart != null ? "E  Inspeccionar repuesto" : null;
            if (prompt == null) return;
            DrawAction(prompt);
        }

        private void DrawAction(string prompt)
        {
            MaintenanceUi.DrawAction(prompt);
        }

        private void DrawCaseInspection()
        {
            Paint(new Rect(0, 0, Screen.width, Screen.height), new Color(.011f, .021f, .027f, .89f));
            float width = Mathf.Min(1040, Screen.width - 32);
            float height = Mathf.Min(502, Screen.height - 118);
            var panel = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
            Paint(panel, Surface);
            Paint(new Rect(panel.x, panel.y, width, 2), Power);
            GUI.Label(new Rect(panel.x + 17, panel.y + 10, width - 36, 33), openCase.Title, titleStyle);
            GUI.Label(new Rect(panel.x + 17, panel.y + 47, width - 36, 22), "Arrastra para girar · Rueda para acercar", noteStyle);

            float sideWidth = Mathf.Min(342, width * .46f);
            var modelArea = new Rect(panel.x + 16, panel.y + 69, width - sideWidth - 36, height - 116);
            float aspect = (float)preview.Texture.width / preview.Texture.height;
            float previewWidth = Mathf.Min(modelArea.width, modelArea.height * aspect);
            var picture = new Rect(modelArea.center.x - previewWidth / 2, modelArea.center.y - previewWidth / aspect / 2,
                previewWidth, previewWidth / aspect);
            Paint(modelArea, new Color(.062f, .093f, .11f));
            GUI.DrawTexture(picture, preview.Texture);
            if (!paused && preview.HandlePointer(picture, out InspectionPreview.Hit hit) &&
                hit.Kind == InspectionPreview.TargetKind.Latch && !openCase.IsOpen)
            {
                openCase.Open(session);
                preview.SetCaseOpen(true, openCase.Battery != null && openCase.Battery.Available);
            }

            bool wasEnabled = GUI.enabled;
            GUI.enabled &= !paused;
            if (GUI.Button(new Rect(panel.x + 16, panel.yMax - 37, 137, 26), "Restablecer vista", MaintenanceUi.ButtonStyle)) preview.ResetView();
            if (GUI.Button(new Rect(panel.xMax - 149, panel.yMax - 37, 132, 26), "Volver · Esc", MaintenanceUi.ButtonStyle)) CloseInspection();
            if (openCase != null)
            {
                GUILayout.BeginArea(new Rect(panel.xMax - sideWidth - 14, panel.y + 66, sideWidth, height - 111));
                panelScroll = GUILayout.BeginScrollView(panelScroll);
                DrawCaseOptions();
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }
            GUI.enabled = wasEnabled;
        }

        private void DrawCaseOptions()
        {
            if (!string.IsNullOrEmpty(openCase.Description)) GUILayout.Label(openCase.Description, noteStyle);
            if (!openCase.IsOpen) GUILayout.Label("Gira la caja y pulsa el cierre metálico para abrirla.", labelStyle);
            else if (openCase.Battery != null && openCase.Battery.Available)
            {
                if (GUILayout.Button("Recoger batería", MaintenanceUi.ButtonStyle, GUILayout.Height(30)) && Collect(openCase.Battery)) CloseInspection();
            }
            else GUILayout.Label("La caja está vacía.", labelStyle);
        }

        private void DrawPause()
        {
            var row = MaintenanceUi.PauseTitle("Turno en pausa");
            if (MaintenanceUi.PauseLink(row, "Continuar  [P]")) SetPaused(false);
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
