using System;
using EcoElectry.Application.Survival;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Levels;
using EcoElectry.Unity.Player;
using UnityEngine;

namespace EcoElectry.Unity.Survival
{
    public sealed partial class SurvivalScene
    {
        private enum CableTool { None, Pliers, Roll, Driver }

        private CableRepair cableRepair;
        private OutletRepair outletRepair;
        private CableTool cableTool;
        private Texture pliersThumbnail;
        private Transform cableAudioAnchor;
        private Func<bool> completeCable;
        private bool cableComplete;
        private GUIStyle cableManualTitle, cableManualText;

        internal bool CableRepairOpen => repairView == RepairView.Cable;

        internal bool OpenCableRepair(GameObject pliers, Transform audioAnchor, Func<bool> complete, bool outlet)
        {
            if (!IsReady || BlocksExplorerInput) return false;
            outletRepair = outlet ? new OutletRepair() : null;
            cableRepair = outletRepair?.Cable ?? new CableRepair();
            cableRepair.Meter.ContinuityReached += ConfirmCableContinuity;
            cableTool = CableTool.None;
            cableComplete = false;
            completeCable = complete;
            cableAudioAnchor = audioAnchor;
            fuseTools ??= new WorkshopCaseModels(12f);
            pliersThumbnail = fuseTools.Thumbnail(pliers, "alicate");
            if (outlet) driverModel = fuseTools.Thumbnail(repairDefinition?.Screwdriver, "destornillador");
            heldProbe = null;
            repairView = RepairView.Cable;
            GetPreview().ShowCableRepair(outlet);
            HorrorCorridorExplorer.SetCursorLocked(false);
            return true;
        }

        private void ConfirmCableContinuity()
        {
            if (cableComplete || !cableRepair.Verified) return;
            PlayContinuityTone();
            if (outletRepair == null) FinishWiringRepair();
        }

        private void FinishWiringRepair()
        {
            if (cableComplete || !completeCable()) return;
            cableComplete = true;
            ShowWorkshopNotice(outletRepair == null ? "Reparación de cable comprobada y registrada." :
                "Tomacorriente reparado y registrado.");
        }

        private void CloseCableRepair()
        {
            cableRepair.Meter.ContinuityReached -= ConfirmCableContinuity;
            StowRepairProbes();
            cableRepair = null;
            outletRepair = null;
            completeCable = null;
            cableAudioAnchor = null;
        }

        private void DrawCableRepair()
        {
            float width = Mathf.Min(Screen.width - 28f, 1220f);
            float height = Mathf.Min(Screen.height - 28f, 590f);
            var panel = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
            if (!DrawRepairHeader(panel, outletRepair == null ? "Cable quemado" : "Tomacorriente dañado")) return;

            const float pad = 17f;
            float sidebarWidth = Mathf.Clamp(width * .235f, 176f, 268f);
            float meterWidth = Mathf.Min(Mathf.Min(width * .20f, 226f), (height - 155f) / 1.42f);
            float top = panel.y + 79f;
            var meter = new Rect(panel.x + pad, top, meterWidth, meterWidth * 1.42f);
            var sidebar = new Rect(panel.xMax - pad - sidebarWidth, top, sidebarWidth, height - 96f);
            var tray = new Rect(meter.xMax + pad, top, sidebar.x - meter.xMax - pad * 2f, height - 166f);
            float sceneWidth = Mathf.Min(tray.width, tray.height * preview.Texture.width / preview.Texture.height);
            float sceneHeight = sceneWidth * preview.Texture.height / preview.Texture.width;
            var scene = new Rect(tray.center.x - sceneWidth * .5f, tray.center.y - sceneHeight * .5f, sceneWidth, sceneHeight);
            MultimeterFace.Round(tray, preview.BackgroundColor, 7);
            GUI.DrawTexture(scene, preview.Texture, ScaleMode.StretchToFill, false);

            bool canManipulate = !paused && !cableComplete && !preview.IsMovingRepairPart;
            FuseMeter meterState = cableRepair.Meter;
            MeterMode mode = meterFace.Draw(meter, meterState, canManipulate);
            if (canManipulate) meterState.SetMode(mode);
            DrawFuseLeads(panel, meter, scene);
            GUI.enabled = canManipulate;
            if (InspectionButton(new Rect(meter.x, meter.yMax + 9, meter.width, 31), "Guardar puntas"))
                StowRepairProbes();
            DrawCableTools(sidebar);

            GUI.enabled = !paused;
            if (!paused && preview.HandlePointer(scene, out var hit, heldProbe.HasValue) &&
                canManipulate && hit.Kind != InspectionPreview.TargetKind.None)
                InteractWithCable(hit);
            if (Event.current.type == EventType.Repaint)
            {
                if (outletRepair == null) DrawCableTags(scene);
                else DrawOutletTags(scene);
            }

            GUI.Label(new Rect(tray.x + 2, tray.yMax + 8, tray.width - 4, 40), CableHint(), labelStyle);
            GUI.Label(new Rect(tray.x + 2, panel.yMax - 34, tray.width - 109, 23),
                "Arrastra para girar · Rueda para acercar", noteStyle);
            if (GUI.Button(new Rect(tray.xMax - 97, panel.yMax - 35, 97, 24), "Centrar vista", MaintenanceUi.ButtonStyle))
                preview.ResetView();
        }

        private void DrawCableTools(Rect area)
        {
            float toolsBottom;
            if (outletRepair != null)
            {
                DrawCableTool(new Rect(area.x, area.y, area.width, 36f), CableTool.Pliers, "Alicate", true);
                DrawCableTool(new Rect(area.x, area.y + 41f, area.width, 36f), CableTool.Driver, "Destornillador", true);
                DrawCableTool(new Rect(area.x, area.y + 82f, area.width, 36f), CableTool.Roll, "Rollo de cable", true);
                toolsBottom = area.y + 118f;
            }
            else
            {
                float tileWidth = (area.width - 7f) * .5f;
                var left = new Rect(area.x, area.y, tileWidth, 81f);
                var right = new Rect(left.xMax + 7f, left.y, tileWidth, left.height);
                DrawCableTool(left, CableTool.Pliers, "Alicate");
                DrawCableTool(right, CableTool.Roll, "Rollo de cable");
                toolsBottom = left.yMax;
            }
            GUI.enabled = true;

            cableManualTitle ??= new GUIStyle(titleStyle) { fontSize = 21 };
            cableManualText ??= new GUIStyle(labelStyle) { fontSize = 14 };
            float available = area.yMax - toolsBottom - 13f;
            var paper = new Rect(area.x, toolsBottom + 13f, area.width, Mathf.Min(available, outletRepair == null ? 274f : 310f));
            Paint(new Rect(paper.x + 2, paper.y + 3, paper.width, paper.height), new Color(.05f, .06f, .07f, .62f));
            Paint(paper, new Color(.86f, .82f, .70f));
            cableManualTitle.normal.textColor = cableManualText.normal.textColor = MaintenanceUi.Charcoal;
            float x = paper.x + 10f;
            float w = paper.width - 20f;
            GUI.Label(new Rect(x, paper.y + 4, w, 28), "Manual de reparación", cableManualTitle);
            Paint(new Rect(x, paper.y + 35, w, 1), new Color(.43f, .48f, .37f));
            string[] steps = outletRepair == null ? WorkshopManual.CableRepair.Steps : WorkshopManual.OutletRepairSteps;
            float y = paper.y + 42f;
            for (int i = 0; i < steps.Length; i++)
            {
                bool done = outletRepair == null
                    ? i == 0 ? cableRepair.BothTrimmed : i == 1 ? cableRepair.BridgeInstalled : cableComplete
                    : OutletStepDone(i);
                string step = (done ? "✓  " : $"{i + 1}.  ") + steps[i];
                float h = cableManualText.CalcHeight(new GUIContent(step), w);
                GUI.Label(new Rect(x, y, w, h), step, cableManualText);
                y += h + (paper.height >= 230f ? 12f : 4f);
            }
            if (y + 44f > paper.yMax) return;
            Paint(new Rect(x, y + 3, w, 1), new Color(.43f, .48f, .37f));
            GUI.Label(new Rect(x, y + 9, w, 36), "<b>0 Ω</b>  Continuidad    <b>OL</b>  Abierto", cableManualText);
        }

        private void DrawCableTool(Rect tile, CableTool tool, string name, bool compact = false)
        {
            bool selected = tool == cableTool;
            Texture toolImage = tool == CableTool.Driver ? driverModel : pliersThumbnail;
            if (!DrawRepairToolTile(tile, name, selected, toolImage, tool == CableTool.Roll, compact)) return;
            StowRepairProbes();
            cableTool = selected ? CableTool.None : tool;
        }

        private bool DrawRepairToolTile(Rect tile, string name, bool selected, Texture toolImage, bool roll = false, bool compact = false)
        {
            bool hover = GUI.enabled && tile.Contains(Event.current.mousePosition);
            MultimeterFace.Round(tile, selected ? new Color(.30f, .26f, .19f) :
                hover ? Surface : MaintenanceUi.CaseTray, 7);
            Paint(new Rect(tile.x + 7, tile.yMax - 2, tile.width - 14, 1), selected ? Power : Rule);
            var icon = compact ? new Rect(tile.x + 9, tile.y + 2, 61, tile.height - 4) :
                new Rect(tile.x + 8, tile.y + 2, tile.width - 16, tile.height - 28);
            if (roll) DrawCableRoll(icon.center, compact ? .70f : 1f);
            else if (toolImage != null) GUI.DrawTexture(icon, toolImage, ScaleMode.ScaleToFit, true);
            Rect label = compact ? new Rect(icon.xMax + 6f, tile.y + 4, tile.xMax - icon.xMax - 12, tile.height - 8) :
                new Rect(tile.x, tile.yMax - 24, tile.width, 22);
            GUI.Label(label, name, compact ? labelStyle : centeredStyle);
            return GUI.Button(tile, new GUIContent("", name), GUIStyle.none);
        }

        private static void DrawCableRoll(Vector2 center, float scale)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color jacket = new(.35f, .53f, .47f);
            for (int turn = 0; turn < 3; turn++)
            {
                float radius = (13f + turn * 4f) * scale;
                Vector2 last = center + new Vector2(radius, 0);
                for (int edge = 1; edge <= 24; edge++)
                {
                    float angle = edge * Mathf.PI * 2f / 24f;
                    Vector2 next = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * .79f);
                    MultimeterFace.Segment(last, next, jacket, 3);
                    last = next;
                }
            }
            MultimeterFace.Segment(center + new Vector2(20, 1) * scale, center + new Vector2(32, 7) * scale, jacket, 3);
            MultimeterFace.Segment(center + new Vector2(32, 7) * scale, center + new Vector2(36, 9) * scale, Power, 2);
        }

        private void InteractWithCable(InspectionPreview.Hit hit)
        {
            if (outletRepair != null)
            {
                if (InteractWithOutlet(hit) || !outletRepair.CoverRemoved || outletRepair.Measured) return;
            }
            FuseMeter meter = cableRepair.Meter;
            if (hit.Kind == InspectionPreview.TargetKind.Probe)
            {
                cableTool = CableTool.None;
                var probe = (MeterProbe)hit.Index;
                meter.Lift(probe);
                heldProbe = heldProbe == probe ? null : probe;
                return;
            }
            if (hit.Kind != InspectionPreview.TargetKind.CableEnd) return;
            int end = hit.Terminal;
            if (heldProbe.HasValue && meter.TryContact(heldProbe.Value, 0, end))
            {
                heldProbe = null;
            }
            else if (cableTool == CableTool.Pliers && (outletRepair?.TryTrim(end) ?? cableRepair.TryTrim(end)))
            {
                preview.CutCableTip(end, !MaintenanceUi.ReducedMotion);
                GameplayAudio.Play(cableAudioAnchor, GameplayAudio.Shared?.partInstall, .42f, 5f);
            }
            else if (cableTool == CableTool.Roll && (outletRepair?.TryJoin(end) ?? cableRepair.TryJoin(end)))
            {
                preview.ConnectCableEnd(end);
                GameplayAudio.Play(cableAudioAnchor, GameplayAudio.Shared?.cableConnect, .51f, 5f);
            }
        }

        private void DrawCableTags(Rect scene)
        {
            for (int end = 0; end < 2; end++)
            {
                bool target = heldProbe.HasValue || (cableTool == CableTool.Pliers && !cableRepair.IsTrimmed(end)) ||
                    (cableTool == CableTool.Roll && cableRepair.BothTrimmed && !cableRepair.IsJoined(end));
                DrawRepairTag(preview.ProjectCableEnd(end, scene) + Vector2.up * -23,
                    end == 0 ? "Izquierdo" : "Derecho", target ? Power : Ink, 69, scene);
            }
        }

        private string CableHint()
        {
            if (cableComplete) return "<b>Reparación completa</b> · Continuidad confirmada. Avería comprobada.";
            if (outletRepair != null && OutletHint() is string outletHint) return outletHint;
            FuseMeter meter = cableRepair.Meter;
            if (heldProbe.HasValue) return "Haz clic en un extremo para apoyar la punta.";
            if (meter.Display == MeterDisplay.SameTerminal) return "Coloca una punta en cada extremo del cable.";
            if (meter.Display == MeterDisplay.OpenCircuit) return "OL · Circuito abierto. Completa el empalme y vuelve a medir.";
            if (!cableRepair.BothTrimmed)
                return cableTool == CableTool.Pliers ? "Haz clic en cada extremo quemado para recortarlo." :
                    "Selecciona el alicate para recortar las dos puntas quemadas.";
            if (!cableRepair.BridgeInstalled)
                return cableTool == CableTool.Roll ? "Haz clic en ambos extremos para instalar el tramo nuevo." :
                    "Selecciona el rollo para reconectar los extremos recortados.";
            return "Pon el selector en CONT. y conecta una punta del multímetro a cada extremo.";
        }
    }
}
