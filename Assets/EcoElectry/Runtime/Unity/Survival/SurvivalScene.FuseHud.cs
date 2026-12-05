using EcoElectry.Application.Survival;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Levels;
using UnityEngine;

namespace EcoElectry.Unity.Survival
{
    public sealed partial class SurvivalScene
    {
        private WorkshopCaseModels fuseTools;
        private Texture driverModel;

        private void DrawRepair()
        {
            GUI.enabled = !paused;
            if (repairView == RepairView.Box) DrawFuseWorkbench();
            else if (repairView == RepairView.LooseFuse) DrawLooseFuse();
            else if (repairView == RepairView.Note) DrawLooseSupplyNote();
            else DrawRepairNotes();
            GUI.enabled = true;
        }

        private void DrawFuseWorkbench()
        {
            const float pad = 14;
            float width = Mathf.Min(Screen.width - 28, 1500);
            float height = Mathf.Min(Screen.height - 82, 790);
            var panel = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
            if (!DrawRepairHeader(panel, "Caja de fusibles · Limpieza")) return;
            GUI.Label(new Rect(panel.x + 24, panel.y + 67, width - 48, 23), RepairStatus(), noteStyle);

            float sidebarWidth = Mathf.Clamp(width * .213f, 158, 272);
            float instrumentWidth = Mathf.Clamp(width * .22f, 132, 285);
            var sidebar = new Rect(panel.xMax - pad - sidebarWidth, panel.y + 99, sidebarWidth, height - 117);
            var center = new Rect(panel.x + pad + instrumentWidth + 10, panel.y + 99,
                sidebar.x - (panel.x + pad + instrumentWidth + 10) - 12, height - 112);
            float viewHeight = Mathf.Min(center.height - 86, center.width * 660 / 960);
            var scene = new Rect(center.x, center.y + Mathf.Max(0, (center.height - 86 - viewHeight) * .5f), center.width, viewHeight);
            MultimeterFace.Round(new Rect(center.x, center.y, center.width, center.height - 80),
                MaintenanceUi.CaseTray, 12);
            GUI.DrawTexture(scene, preview.Texture, ScaleMode.StretchToFill, false);

            float driverHeight = Mathf.Clamp(height * .12f, 53f, 88f);
            float meterWidth = Mathf.Min(instrumentWidth, (height - 214f) / 1.42f);
            var meter = new Rect(panel.x + pad, scene.y + 2, meterWidth, meterWidth * 1.42f);
            MeterMode selectedMode = meterFace.Draw(meter, repair.Meter, !paused && repair.SupplyCut);
            if (!paused && repair.SupplyCut) repair.Meter.SetMode(selectedMode);
            DrawLead(MultimeterFace.Port(meter, 0), preview.ProjectCable(0, scene), new Color(.10f, .13f, .15f));
            DrawLead(MultimeterFace.Port(meter, 1), preview.ProjectCable(1, scene), RedLead);

            GUI.enabled = !paused && repair.SupplyCut && !repair.Completed && !preview.IsMovingRepairPart;
            float actions = meter.yMax + 13;
            if (InspectionButton(new Rect(meter.x, actions, instrumentWidth, 35), "Guardar puntas")) StowRepairProbes();
            if (!repair.CoverOn && repair.DiagnosedOpen >= 0 &&
                (repair.Position(FuseRepair.SlotCount) == FusePosition.Inventory ||
                 repair.Position(FuseRepair.SlotCount) == FusePosition.World && (MeasuredSpare != null || session.WorkshopFuseCount > 0)) &&
                InspectionButton(new Rect(meter.x, actions + 42, instrumentWidth, 35),
                    repair.Position(FuseRepair.SlotCount) == FusePosition.World
                    ? "Cargar F-02 del estuche" : "Repuesto al banco", true))
                StageWorkshopFuse();

            DrawDriver(new Rect(sidebar.x + 9, sidebar.y, sidebar.width - 9, driverHeight));
            GUI.enabled = !paused;
            if (!paused && preview.HandlePointer(scene, out var hit, heldProbe.HasValue)) InteractWithFuseBox(hit);
            if (Event.current.type == EventType.Repaint) DrawFuseTags(scene);
            GUI.Label(new Rect(center.x + 5, center.yMax - 65, center.width - 10, 39),
                string.IsNullOrEmpty(repairFeedback) ? WorkbenchHint() : repairFeedback, labelStyle);
            GUI.Label(new Rect(center.x + 5, center.yMax - 27, center.width - 110, 21),
                "Clic para manipular · Arrastra para girar · Rueda para acercar", noteStyle);
            if (GUI.Button(new Rect(center.xMax - 103, center.yMax - 29, 103, 24), "Centrar vista", MaintenanceUi.ButtonStyle))
                preview.ResetView();
            DrawFuseSheet(new Rect(sidebar.x, sidebar.y + driverHeight + 12, sidebar.width, sidebar.height - driverHeight - 12));
            if (driverEquipped && Event.current.type == EventType.Repaint && scene.Contains(Event.current.mousePosition))
            {
                Vector2 cursor = Event.current.mousePosition;
                GUI.DrawTexture(new Rect(cursor.x + 4, cursor.y + 4, 112, 60), driverModel, ScaleMode.ScaleToFit, true);
            }
        }

        private void DrawDriver(Rect tray)
        {
            if (driverModel == null) return;
            Rect prop = new(tray.x + 8,tray.y,tray.width - 16,tray.height - 17);
            bool hover = GUI.enabled && tray.Contains(Event.current.mousePosition);
            if (hover || driverEquipped)
                Paint(new Rect(tray.x + 4,tray.yMax - 1,tray.width - 8,1),Power);
            if (!driverEquipped) GUI.DrawTexture(prop,driverModel,ScaleMode.ScaleToFit,true);
            GUI.Label(new Rect(tray.x + 4,tray.yMax - 21,tray.width - 8,21),
                driverEquipped ? "En mano · clic para guardar" : "Destornillador · clic para tomar",noteStyle);
            if (!GUI.Button(tray,GUIContent.none,GUIStyle.none)) return;
            driverEquipped = !driverEquipped;
            StowRepairProbes();
            repairFeedback = "";
        }

        private void DrawFuseTags(Rect scene)
        {
            if (!repair.CoverOn)
                for (int slot = 0; slot < FuseRepair.SlotCount; slot++)
                    if (repair.At((FusePosition)slot) < 0)
                        DrawRepairTag(preview.ProjectFuseSeat(slot, scene) + new Vector2(0, -15),
                            $"Ranura {(char)('A' + slot)}", Ink, 67, scene);

            for (int i = 0; i < repair.Cartridges.Count; i++)
            {
                FusePosition position = repair.Position(i);
                if (position is not (FusePosition.Bench or FusePosition.Tray)) continue;
                bool measured = repair.TryGetReading(i, out bool conducts);
                string name = PartName(i);
                string tag = measured ? $"{name} · {(conducts ? "OK" : "OL")}" : name;
                DrawRepairTag(preview.ProjectFuse(i, scene) + new Vector2(0, 25), tag, measured && !conducts ? Alarm : Power,
                    i == FuseRepair.SlotCount ? 94 : 57, scene);
                if (position != FusePosition.Bench) continue;
                for (int end = 0; end < 2; end++)
                    DrawRepairTag(preview.ProjectFuseTerminal(i, end, scene) + new Vector2(0, -18),
                        $"{end + 1}", Brass, 17, scene);
            }
            if (repair.Meter.GetContact(MeterProbe.Black) == null)
                DrawRepairTag(preview.ProjectDock(0, scene) + new Vector2(-2, 20), "COM", heldProbe == MeterProbe.Black ? Brass : Ink, 38, scene);
            if (repair.Meter.GetContact(MeterProbe.Red) == null)
                DrawRepairTag(preview.ProjectDock(1, scene) + new Vector2(9, 20), "V/Ω", heldProbe == MeterProbe.Red ? Brass : Ink, 38, scene);
            for (int i = 0; i < FuseRepair.ScrewCount; i++)
                if (driverEquipped && repair.CoverOn && !preview.IsMovingRepairPart &&
                    (repair.IsFastened(i) || repair.ReadyToClose))
                    DrawScrewOutline(preview.ProjectScrew(i, scene), scene);
                else if (!repair.IsFastened(i))
                    DrawRepairTag(preview.ProjectScrewRest(i, scene) + new Vector2(0, 14),
                        $"T{i + 1}", Muted, 21, scene);
        }

        private static void DrawScrewOutline(Vector2 point, Rect scene)
        {
            const float radius = 11f;
            var rect = new Rect(point.x - radius, point.y - radius, radius * 2, radius * 2);
            if (!scene.Contains(rect.min) || !scene.Contains(rect.max)) return;
            Color stroke = Brass;
            stroke.a = MaintenanceUi.ReducedMotion ? .85f : .62f + .27f * Mathf.Sin(Time.unscaledTime * 7f);
            Paint(new Rect(rect.x, rect.y, rect.width, 2), stroke);
            Paint(new Rect(rect.x, rect.yMax - 2, rect.width, 2), stroke);
            Paint(new Rect(rect.x, rect.y, 2, rect.height), stroke);
            Paint(new Rect(rect.xMax - 2, rect.y, 2, rect.height), stroke);
        }

        private void DrawLooseFuse()
        {
            float width = Mathf.Min(Screen.width - 36, 1040);
            float height = Mathf.Min(Screen.height - 66, 655);
            var panel = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
            if (!DrawRepairHeader(panel, inspectedFuse.Label)) return;
            float instrumentWidth = Mathf.Min(width * .29f, (height - 157) / 1.42f);
            var meter = new Rect(panel.x + 22, panel.y + 86, instrumentWidth, instrumentWidth * 1.42f);
            float viewWidth = panel.xMax - meter.xMax - 48f;
            float viewHeight = Mathf.Min(height - 162, viewWidth * 660f / 960f);
            var scene = new Rect(meter.xMax + 24, panel.y + 86, viewWidth, viewHeight);
            GUI.DrawTexture(scene, preview.Texture, ScaleMode.StretchToFill, false);
            MeterMode mode = meterFace.Draw(meter, looseFuseMeter, !paused);
            if (!paused) looseFuseMeter.SetMode(mode);
            DrawLead(MultimeterFace.Port(meter, 0), preview.ProjectCable(0, scene), new Color(.10f,.13f,.15f));
            DrawLead(MultimeterFace.Port(meter, 1), preview.ProjectCable(1, scene), RedLead);
            if (InspectionButton(new Rect(meter.x, meter.yMax + 10, meter.width, 35), "Guardar puntas")) StowRepairProbes();
            if (!paused && preview.HandlePointer(scene, out var hit, heldProbe.HasValue))
            {
                if (hit.Kind == InspectionPreview.TargetKind.Probe)
                {
                    MeterProbe probe = (MeterProbe)hit.Index;
                    looseFuseMeter.Lift(probe);
                    heldProbe = heldProbe == probe ? null : probe;
                }
                else if (heldProbe.HasValue && hit.Kind == InspectionPreview.TargetKind.FuseTerminal &&
                    looseFuseMeter.TryContact(heldProbe.Value, 0, hit.Terminal)) heldProbe = null;
            }
            if (Event.current.type == EventType.Repaint)
            {
                for (int i = 0; i < 2; i++)
                {
                    DrawRepairTag(preview.ProjectFuseTerminal(0, i, scene) + Vector2.up * -18, $"{i + 1}", Brass, 18, scene);
                    if (looseFuseMeter.GetContact((MeterProbe)i) == null)
                        DrawRepairTag(preview.ProjectDock(i, scene) + Vector2.up * 20, i == 0 ? "COM" : "V/Ω",
                            heldProbe == (MeterProbe)i ? Brass : Ink, 42, scene);
                }
            }
            string hint = inspectedFuse.FuseReading switch
            {
                false => "OL · Circuito abierto. Se descartará al volver al estuche.",
                true => "Continuidad confirmada. El fusible está listo para usar.",
                _ => "Pon el multímetro en continuidad. Coloca una punta en cada terminal."
            };
            GUI.Label(new Rect(scene.x, scene.yMax + 12, scene.width, 44), hint, labelStyle);
        }

        private void DrawRepairTag(Vector2 point, string text, Color color, float width, Rect scene)
        {
            if (scene.Contains(point)) DrawTag(point, text, color, width);
        }

        private void DrawFuseSheet(Rect area)
        {
            if (InspectionButton(new Rect(area.x + 17, area.y + 1, area.width - 17, 38),
                taskSheetOpen ? "Cerrar referencias" : "Abrir referencias"))
                taskSheetOpen = !taskSheetOpen;
            if (!taskSheetOpen)
            {
                DrawRepairLog(area.x, area.y + 42, area.width);
                return;
            }
            var manual = new Rect(area.x, area.y + 38, area.width, 224);
            Paint(manual, new Color(.83f, .81f, .69f));
            GUIStyle document = new(labelStyle);
            document.normal.textColor = new Color(.138f, .177f, .149f);
            float x = manual.x + 12;
            float w = manual.width - 24;
            GUI.Label(new Rect(x, manual.y + 10, w, 32), "Ficha de mantenimiento", document);
            for (int i = 0; i < FuseRepair.SlotCount; i++)
                GUI.Label(new Rect(x, manual.y + 40 + i * 24, w, 23),
                    $"{(char)('A' + i)}     {repair.RequiredReference(i)}", document);
            Paint(new Rect(x, manual.y + 117, w, 1), new Color(.43f, .48f, .37f));
            GUI.Label(new Rect(x, manual.y + 129, w, 83),
                "Selector en continuidad\nPitido = continuidad\nOL = circuito abierto", document);
        }

        private bool DrawRepairHeader(Rect panel, string title)
        {
            DrawInspectionFrame(panel, title);
            if (!InspectionButton(new Rect(panel.xMax - 157, panel.y + 12, 133, 39), "Volver  [Esc]")) return true;
            CloseInspection(returnToInventory: true);
            return false;
        }

        private void DrawRepairNotes()
        {
            bool journal = repairView == RepairView.Journal;
            float width = Mathf.Min(Screen.width - 36, journal ? 520 : 906);
            float height = Mathf.Min(Screen.height - 105, journal ? 424 : 566);
            var panel = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
            string title = repairView switch
            {
                RepairView.Journal => "Tareas de mantenimiento",
                RepairView.Inventory => "Inventario · fusible de repuesto",
                _ => "Caja de repuestos · Limpieza"
            };
            if (!DrawRepairHeader(panel, title)) return;
            if (journal)
            {
                GUI.Label(new Rect(panel.x + 23, panel.y + 75, width - 46, 23),
                    repair.Completed ? RepairStatus() : "Cuarto de Limpieza · Revisar la caja mural de fusibles", labelStyle);
                DrawRepairLog(panel.x + 23, panel.y + 106, width - 46);
                if (repair.ClueRead && repair.Position(FuseRepair.SlotCount) == FusePosition.World &&
                    session.WorkshopFuseCount > 0 &&
                    GUI.Button(new Rect(panel.x + 17, panel.yMax - 52, width - 34, 34),
                        $"Usar F-02 del estuche ({session.WorkshopFuseCount})", MaintenanceUi.ButtonStyle) &&
                    repair.TryUseWorkshopFuse())
                {
                    fieldEquipment?.SyncFieldFuses();
                    ShowRepairView(RepairView.Inventory);
                    return;
                }
                if (repair.Position(FuseRepair.SlotCount) == FusePosition.Inventory &&
                    GUI.Button(new Rect(panel.x + 17, panel.yMax - 52, width - 34, 34), "Inspeccionar fusible del inventario", MaintenanceUi.ButtonStyle))
                    ShowRepairView(RepairView.Inventory);
                return;
            }

            float sideWidth = Mathf.Clamp(panel.width * .31f, 174, 268);
            var model = new Rect(panel.x + 23, panel.y + 73, panel.width - sideWidth - 68, panel.height - 142);
            MultimeterFace.Round(model, MaintenanceUi.CaseTray, 12);
            float available = Mathf.Min(model.height, model.width * 660 / 960);
            float pictureWidth = available * 960 / 660;
            var picture = new Rect(model.center.x - pictureWidth * .5f, model.center.y - available * .5f, pictureWidth, available);
            GUI.DrawTexture(picture, preview.Texture, ScaleMode.StretchToFill, false);
            if (!paused && preview.HandlePointer(picture, out var hit) && repairView == RepairView.Spares &&
                hit.Kind == InspectionPreview.TargetKind.Latch)
            {
                OpenSpareCaseLatch();
                return;
            }
            var note = new Rect(model.xMax + 24, model.y + 47, sideWidth, 160);
            GUI.Label(new Rect(note.x, model.y, sideWidth, 38), repairView == RepairView.Spares ? "Cerradura" : "Referencia", titleStyle);
            GUI.Label(new Rect(model.x, model.yMax + 6, model.width, 26), "Arrastra para girar · Rueda para acercar", inspectionHint);
            if (InspectionButton(new Rect(model.x, panel.yMax - 45, 147, 35), "Centrar vista")) preview.ResetView();
            if (repairView == RepairView.Spares)
            {
                GUI.Label(note, "Haz clic en la cerradura de la caja para abrirla.", inspectionText);
            }
            else
            {
                GUI.Label(new Rect(note.x, note.y, note.width, 26), "Gira la pieza para leer la referencia impresa.", noteStyle);
                if (InspectionButton(new Rect(note.x, note.y + 56, 150, 39), "Volver a tareas"))
                    ShowRepairView(RepairView.Journal);
            }
        }

        private void DrawRepairLog(float x, float y, float width)
        {
            GUI.Label(new Rect(x, y, width, 25), "Lecturas guardadas", labelStyle);
            for (int i = 0; i < repair.Cartridges.Count; i++)
            {
                bool tested = repair.TryGetReading(i, out bool conducts);
                string value = tested ? conducts ? "0 Ω · Continuidad" : "OL · Abierto" : "Pendiente";
                var row = new Rect(x, y + 32 + i * 27, width, 24);
                Paint(new Rect(row.x, row.yMax, row.width, 1), Rule);
                GUI.Label(new Rect(x + 5, row.y + 2, width - 10, 20), $"{PartName(i)}  ·  {value}", noteStyle);
            }
            if (repair.ClueRead)
                GUI.Label(new Rect(x, y + 149, width, 85), repair.Completed ? "Caja cerrada. El suministro sigue cortado." :
                    repairDefinition.Clue, noteStyle);
        }

        private string RepairStatus() => repair.Completed ? "Completada · suministro cortado" :
            repair.SupplyCut ? "Suministro cortado · tablero de Mantenimiento" : "Corte de suministro pendiente";

        private string WorkbenchHint()
        {
            if (repair.Completed) return "Encargo terminado. La caja quedó cerrada y el colegio sigue sin suministro.";
            if (!repair.SupplyCut) return "Comprueba el corte en el tablero de Mantenimiento.";
            if (heldProbe.HasValue) return "Haz clic en un extremo metálico del fusible situado en el banco.";
            if (repair.CoverOn)
            {
                if (repair.ReadyToClose) return driverEquipped ? "Haz clic en las cuatro fijaciones para cerrar la caja." :
                    "Toma el destornillador a la derecha para cerrar la caja.";
                for (int i = 0; i < FuseRepair.ScrewCount; i++)
                    if (repair.IsFastened(i)) return driverEquipped ? "Haz clic en los tornillos resaltados." :
                        "Toma el destornillador a la derecha para retirar las fijaciones.";
                return "Haz clic en la tapa para retirarla.";
            }
            if (repair.ReadyToClose) return "Haz clic en la tapa retirada para cerrar la caja.";
            int open = repair.DiagnosedOpen;
            if (open >= 0 && repair.Position(FuseRepair.SlotCount) == FusePosition.World)
                return MeasuredSpare != null || session.WorkshopFuseCount > 0
                    ? $"Fusible abierto · {repair.Cartridges[open].Reference}. Carga un F-02 del estuche en el banco y mide su continuidad."
                    : $"Fusible abierto · {repair.Cartridges[open].Reference}. " +
                        (repair.ClueRead ? "Busca el repuesto en los casilleros de las aulas." : "Revisa la caja de repuestos de Limpieza.");
            if (repair.At(FusePosition.Bench) >= 0)
                return "En continuidad, haz clic en cada punta y luego en un extremo distinto. Para montar, haz clic en su ranura vacía.";
            return "Haz clic en un fusible para llevarlo al banco de pruebas.";
        }

        private static string PartName(int index) => index == FuseRepair.SlotCount ? "Repuesto" : $"{(char)('A' + index)}";
    }
}
