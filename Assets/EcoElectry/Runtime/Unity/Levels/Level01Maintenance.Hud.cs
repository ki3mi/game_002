using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Survival;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EcoElectry.Unity.Levels
{
    public sealed partial class Level01Maintenance
    {
        private static readonly Color Trace = MaintenanceUi.CaseSeam;
        private static readonly Color FaultMark = new Color32(221, 138, 113, 255);
        private static readonly Color DoneMark = new Color32(159, 207, 176, 255);
        private static readonly Color Pencil = new Color32(36, 34, 33, 240);
        private static readonly Color InkRed = new Color32(145, 50, 43, 242);
        private static readonly Color InkBlue = new Color32(44, 74, 99, 235);
        private static readonly Color Grid = new(.75f, .81f, .76f, .07f);
        private RectTransform hud, taskLine, vitalLine, sanityLine;
        private TextMeshProUGUI objective, fearReading, sanityReading;
        private Image fearFill, sanityFill;
        private GUIStyle mapTitle, mapText, mapNote, sketchNote, ledgerTitle, ledgerButton;
        private Texture2D planPaper;
        private Vector2 scroll;
        private readonly List<Rect> sketchLabels = new();
        private Rect[] inkRooms;
        private int[] zoneLabels;
        private string lastObjective;
        private string interactionHint;
        private bool framed;

        private void BuildHud()
        {
            hud = MaintenanceUi.CanvasFor(transform, "Orden de mantenimiento", 18);
            planPaper = Resources.Load<Texture2D>("WorkshopUi/OrdenPapel");
            inkRooms = new Rect[tiles.Length];
            zoneLabels = new int[circuitNames.Length];
            waypoint = new IntroductionWaypoint(hud, MaintenanceUi.PrintFont);
            taskLine = MaintenanceUi.Rect(hud, "Objetivo del turno", Vector2.one, -682, -105, 605, 39);
            objective = Label(taskLine, "Objetivo", "", 22);
            objective.richText = true;
            objective.alignment = TextAlignmentOptions.Right;
            vitalLine = MaintenanceUi.Rect(hud, "Lectura de miedo", Vector2.one, -416, -140, 338, 34);
            (fearReading, fearFill) = Meter(vitalLine, "Miedo", FaultMark);
            sanityLine = MaintenanceUi.Rect(hud, "Lectura de cordura", Vector2.one, -416, -171, 338, 34);
            (sanityReading, sanityFill) = Meter(sanityLine, "Cordura", MaintenanceUi.Brass);
            RefreshHud();
        }

        private static TextMeshProUGUI Label(RectTransform parent, string name, string value, int size, bool bold = false)
        {
            TextMeshProUGUI text = MaintenanceUi.Text(MaintenanceUi.Fill(parent,name), value, size, MaintenanceUi.Paper, bold);
            MaintenanceUi.ShadowText(text, 1);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        private static (TextMeshProUGUI Label, Image Fill) Meter(RectTransform row, string caption, Color color)
        {
            var label = Label(MaintenanceUi.Rect(row, "Rótulo", Vector2.zero, 0, 0, 160, 32), caption, caption, 19);
            MaintenanceUi.Tint(MaintenanceUi.Rect(row, "Escala", Vector2.zero, 160, 14, 177, 4), new Color(0, 0, 0, .68f));
            return (label, MaintenanceUi.Tint(MaintenanceUi.Rect(row, "Nivel", Vector2.zero, 160, 14, 177, 4), color));
        }

        private void SetHudVisible(bool value)
        {
            if (hud != null && hud.gameObject.activeSelf != value) hud.gameObject.SetActive(value);
        }

        private void RefreshHud()
        {
            bool cameraOn = survival.WorkshopCameraEquipped;
            if (cameraOn != framed)
            {
                framed = cameraOn;
                SetRightInset(taskLine, 605, 39, 94, 107);
                SetRightInset(vitalLine, 338, 34, 94, 140);
                SetRightInset(sanityLine, 338, 34, 94, 171);
            }
            string task = objectiveText ?? "";
            if (task != lastObjective)
            {
                lastObjective = task;
                objective.text = MaintenanceUi.FormatKeyHints("[J]  " + task + "    [M]  Mapa");
            }
            vitalLine.gameObject.SetActive(fear > .01f || sanityStarted);
            sanityLine.gameObject.SetActive(sanityStarted);
            MeterLevel(fearReading, fearFill, "Miedo", fear);
            if (sanityStarted) MeterLevel(sanityReading, sanityFill, "Cordura", sanity);

            if (workingFixture != null || workingCable != null)
            {
                waypoint.Hide();
                interactionHint = actionPrompt;
            }
            else if (observed != null)
            {
                waypoint.ShowMarker(view, observed.Focus, DistanceLabel(observed.Description,observed.Focus));
                int progress = Mathf.RoundToInt(100f * scanProgress / ScanSeconds);
                interactionHint = progress == 0 ? "[Q]  Mantén para registrar" : $"[Q]  Registrando · {progress} %";
            }
            else
            {
                if (objectiveTarget != null && GamePreferences.Read(GamePreferences.Guidance, 1) != 0 &&
                    (objectiveTarget.position - explorer.transform.position).sqrMagnitude > 9f)
                {
                    Vector3 destination = objectiveTarget.position + (objectiveTarget == controlRoom || objectiveTarget == upperExit
                        ? Vector3.up * .42f : Vector3.zero);
                    string name = objectiveTarget == controlRoom ? "Limpieza" :
                        objectiveTarget == upperExit ? "Segundo piso" : "Avería registrada";
                    waypoint.ShowMarker(view,destination,DistanceLabel(name,destination));
                }
                else waypoint.Hide();
                interactionHint = actionPrompt ?? LadderPrompt;
            }
        }

        private string DistanceLabel(string label, Vector3 position) =>
            $"{label} · {Mathf.CeilToInt(Vector3.Distance(explorer.Eyes.position,position))} m";

        private static void SetRightInset(RectTransform rt, float width, float height, float side, float top)
        {
            rt.anchoredPosition = new Vector2(-width - side, -top);
            rt.sizeDelta = new Vector2(width, height);
        }

        private static void MeterLevel(TextMeshProUGUI label, Image line, string caption, float level)
        {
            label.SetText(caption == "Miedo" ? "Miedo   {0:0} %" : "Cordura   {0:0} %", level);
            line.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 177f * level / 100f);
        }

        private void OnGUI()
        {
            if (attackTime >= 0f) { DrawGameOver(); return; }
            if (!mapOpen)
            {
                if (hud != null && hud.gameObject.activeInHierarchy)
                    MaintenanceUi.DrawAction(interactionHint);
                return;
            }
            PrepareMapStyle();
            Matrix4x4 saved = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1220f, Screen.height / 780f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1140f * scale) * .5f,
                (Screen.height - 704f * scale) * .5f),Quaternion.identity,Vector3.one * scale);
            MaintenanceUi.Paint(new Rect(-Screen.width / scale,-Screen.height / scale,3 * Screen.width / scale,
                3 * Screen.height / scale),new Color(.01f,.017f,.026f,.50f));
            Rect page = new(0,0,1140,704);
            MaintenanceUi.DrawCaseSurface(page);
            GUI.Label(new Rect(30,21,861,62),journalOpen ? "Cuaderno de turno" : "Mapa de mantenimiento",mapTitle);
            if (LedgerLink(new Rect(33,84,164,28),"[M] Mapa",!journalOpen)) journalOpen = false;
            if (LedgerLink(new Rect(212,84,164,28),"[J] Revisiones",journalOpen)) journalOpen = true;
            if (GUI.Button(new Rect(953,39,149,43),"Cerrar  [Esc]",MaintenanceUi.ButtonStyle))
            {
                SetMap(false);
                GUI.matrix = saved;
                return;
            }
            Rule(new Rect(32,121,1076,1),Trace);
            Rule(new Rect(758,143,1,493),Trace);
            if (journalOpen) DrawTurnLedger(new Rect(43,146,680,484));
            else DrawPlan(new Rect(40,143,681,503));
            DrawJobList(new Rect(784,148,321,486));
            Rule(new Rect(32,650,1076,1),Trace);
            GUI.Label(new Rect(36,663,704,30),journalOpen
                ? "Selecciona una avería para seguirla en el pasillo."
                : "Trazo negro  Pared    ·    Arco  Puerta    ·    Círculo rojo  Avería    ·    Chinche  Tu posición",mapNote);
            GUI.Label(new Rect(787,663,310,30),$"Estuche    {CarriedTubes:00} tubos    ·    {survival.WorkshopFuseCount:00} F-02",mapText);
            GUI.matrix = saved;
        }

        private void PrepareMapStyle()
        {
            if (mapTitle != null && mapTitle.fontSize == 46) return;
            mapTitle = new GUIStyle(GUI.skin.label) { font = MaintenanceUi.PrintFont, fontSize = 46, wordWrap = false };
            mapTitle.normal.textColor = MaintenanceUi.Paper;
            mapText = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            mapText.normal.textColor = MaintenanceUi.Paper;
            mapNote = new GUIStyle(mapText) { fontSize = 15, richText = true };
            mapNote.normal.textColor = MaintenanceUi.Muted;
            sketchNote = new GUIStyle(mapText)
                { font = MaintenanceUi.PrintFont, fontSize = 19, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            sketchNote.normal.textColor = Pencil;
            ledgerTitle = new GUIStyle(mapTitle) { fontSize = 27 };
            ledgerButton = new GUIStyle(mapText) { alignment = TextAnchor.MiddleLeft, wordWrap = false, richText = true };
            ledgerButton.hover.textColor = MaintenanceUi.Brass;
        }

        private void DrawPlan(Rect area)
        {
            if (planPaper != null) GUI.DrawTexture(area,planPaper,ScaleMode.StretchToFill,true);
            else Rule(area,MaintenanceUi.Parchment);
            area = new Rect(area.x+32,area.y+33,area.width-67,area.height-65);
            Color chalk = new Color(.23f,.29f,.37f,.044f);
            for (float x = area.x; x < area.xMax; x += 19) Rule(new Rect(x,area.y,1,area.height),chalk);
            for (float y = area.y; y < area.yMax; y += 19) Rule(new Rect(area.x,y,area.width,1),chalk);
            Vector3 current = origin.InverseTransformPoint(explorer.transform.position);
            var extent = new Rect(current.x-7.5f,current.z-8.5f,15f,17f);
            for (int i = 0; i < tiles.Length; i++)
                if (visited[i]) Expand(tiles[i].Floor.min,tiles[i].Floor.max);
            foreach (Level01Fixture fixture in fixtures)
            {
                if (!fixture.Discovered) continue;
                Vector3 local = origin.InverseTransformPoint(fixture.Focus);
                var point = new Vector2(local.x,local.z);
                Expand(point - Vector2.one,point + Vector2.one);
            }
            float density = Mathf.Min((area.width - 48f) / extent.width,(area.height - 34f) / extent.height);
            Vector2 Plot(Vector2 p) => area.center + new Vector2(p.x - extent.center.x,extent.center.y - p.y) * density;
            void Expand(Vector2 min, Vector2 max) => extent = Rect.MinMaxRect(Mathf.Min(extent.xMin,min.x),
                Mathf.Min(extent.yMin,min.y),Mathf.Max(extent.xMax,max.x),Mathf.Max(extent.yMax,max.y));

            System.Array.Fill(zoneLabels,-1);
            sketchLabels.Clear();
            for (int i = 0; i < tiles.Length; i++)
            {
                inkRooms[i] = default;
                if (!visited[i]) continue;
                Rect floor = tiles[i].Floor;
                Vector2 point = Plot(new Vector2(floor.xMin,floor.yMax));
                Rect shape = new(point, floor.size * density);
                if (Event.current.type == EventType.Repaint)
                    inkProgress[i] = MaintenanceUi.ReducedMotion ? 1f :
                        Mathf.MoveTowards(inkProgress[i],1f,Time.unscaledDeltaTime * 2.8f);
                shape.width *= inkProgress[i];
                inkRooms[i] = shape;
                bool powered = controls.IsPowered(tiles[i].Circuit);
                Rule(shape,powered ? new Color(.38f,.36f,.33f,.12f) : new Color(.31f,.28f,.26f,.26f));
                int circuit = tiles[i].Circuit;
                int label = zoneLabels[circuit];
                if (label < 0 || shape.width * shape.height > inkRooms[label].width * inkRooms[label].height)
                    zoneLabels[circuit] = i;
            }
            DrawMapArchitecture(area.center,extent.center,density);
            for (int circuit = 0; circuit < zoneLabels.Length; circuit++)
            {
                int index = zoneLabels[circuit];
                if (index < 0 || inkProgress[index] < .95f) continue;
                Rect room = inkRooms[index];
                DrawZoneCaption(area,room,circuitNames[circuit]);
            }
            foreach (Level01Fixture fixture in fixtures)
            {
                if (!fixture.Discovered) continue;
                Vector3 local = origin.InverseTransformPoint(fixture.Focus);
                Vector2 point = Plot(new Vector2(local.x,local.z));
                InkCircle(point,fixture.Tested ? InkBlue : InkRed,!fixture.Repaired,fixture == trackedFixture);
            }
            if (hasSeenControl)
            {
                Vector3 control = origin.InverseTransformPoint(controlRoom.position);
                Vector2 point = Plot(new Vector2(control.x,control.z));
                Rule(new Rect(point.x-3,point.y-3,6,6),InkBlue);
                GUI.Label(new Rect(point.x-86,point.y+7,97,30),"Limpieza",sketchNote);
            }
            Vector2 player = Plot(new Vector2(current.x,current.z));
            if (area.Contains(player)) DrawThumbtack(player);
            GUI.Label(new Rect(area.x+8,area.y+5,96,30),"↑  Norte",sketchNote);
        }

        private bool MapContains(Vector2 point)
        {
            foreach (Rect room in inkRooms) if (room.Contains(point)) return true;
            return false;
        }

        private void DrawZoneCaption(Rect area,Rect room,string label)
        {
            float width = sketchNote.CalcSize(new GUIContent(label)).x + 4f;
            const float height = 30f;
            for (int side = 0; side < 4; side++)
            {
                bool horizontal = side < 2;
                bool positive = (side & 1) == 0;
                Vector2 ray = horizontal ? new Vector2(positive ? 1f : -1f,0f) : new Vector2(0f,positive ? 1f : -1f);
                Vector2 start = room.center + Vector2.Scale(room.size * .5f,ray);
                Vector2 end = start + ray * 10f;
                Rect caption = new(end.x - (horizontal ? (positive ? 0f : width) : width * .5f),
                    end.y - (horizontal ? height * .5f : positive ? 0f : height),width,height);
                if (!area.Contains(caption.min) || !area.Contains(caption.max) ||
                    MapContains(caption.center) || MapContains(caption.min + Vector2.one * 3f) ||
                    MapContains(caption.max - Vector2.one * 3f) || sketchLabels.Exists(name => name.Overlaps(caption))) continue;
                PencilStroke(start + ray * 2f,end,1f,Pencil,1f);
                GUI.Label(caption,label,sketchNote);
                sketchLabels.Add(caption);
                return;
            }
            if (room.width < width + 8f || room.height < 36f) return;
            Rect inside = new(room.center.x - width * .5f,room.y + 3f,width,height);
            if (sketchLabels.Exists(name => name.Overlaps(inside))) return;
            GUI.Label(inside,label,sketchNote);
            sketchLabels.Add(inside);
        }

        private static void PencilStroke(Vector2 start,Vector2 end,float t,Color ink,float width)
        {
            Vector2 tip = Vector2.Lerp(start,end,Mathf.Clamp01(t));
            Vector2 delta = tip - start;
            float angle = Mathf.Atan2(delta.y,delta.x) * Mathf.Rad2Deg;
            // Rotate in coordinates local to the canvas instead of compensating for its screen scale.
            Matrix4x4 matrix = GUI.matrix;
            GUI.matrix = matrix * Matrix4x4.TRS(start,Quaternion.Euler(0f,0f,angle),Vector3.one);
            Rule(new Rect(0f,-width * .5f,delta.magnitude,width),ink);
            GUI.matrix = matrix;
        }

        private static void InkCircle(Vector2 center,Color color,bool crossed,bool selected)
        {
            const int segments = 19;
            float radius = selected ? 10f : 7.5f;
            Vector2 previous = center + Vector2.right * radius;
            for (int i=1;i<=segments;i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                float edge = radius + Mathf.Sin(i * 1.83f) * .65f;
                Vector2 next = center + new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)) * edge;
                PencilStroke(previous,next,1f,color,selected ? 2.8f : 2.1f);
                previous = next;
            }
            if (crossed) PencilStroke(center + new Vector2(-6f,5f),center + new Vector2(6f,-6f),1f,color,2.2f);
        }

        private static void DrawThumbtack(Vector2 point)
        {
            PencilStroke(point + new Vector2(1,-3),point+new Vector2(7,-11),1f,new Color32(88,67,44,255),2f);
            MultimeterFace.Round(new Rect(point.x-4,point.y-13,14,12),new Color32(92,68,38,105),6);
            MultimeterFace.Round(new Rect(point.x-7,point.y-16,14,12),new Color32(135,88,46,255),6);
            MultimeterFace.Round(new Rect(point.x-6,point.y-16,11,8),new Color32(217,165,84,255),4);
            Rule(new Rect(point.x-3,point.y-15,5,1),new Color32(248,212,129,255));
        }

        private void DrawTurnLedger(Rect area)
        {
            int faultCount = 0, knownCount = 0, checkedCount = 0;
            foreach (var fixture in fixtures)
            {
                if (fixture.InitialFault == Level01Fixture.Fault.None) continue;
                faultCount++;
                if (fixture.Discovered) knownCount++;
                if (fixture.Tested) checkedCount++;
            }
            GUI.Label(new Rect(area.x+10,area.y+4,area.width-28,31),
                $"{knownCount}/{faultCount} registradas     ·     {checkedCount}/{faultCount} verificadas",mapText);
            Rule(new Rect(area.x+12,area.y+39,area.width-26,1),Trace);
            DrawLedgerEntry(area,48,"Caja mural · Limpieza",survival.FieldFuseRepaired ? "Cerrada y comprobada" :
                $"{survival.FieldFusesMeasured}/3 fusibles verificados · {survival.FieldFuseNextStep}",survival.FieldFuseRepaired);
            DrawLedgerEntry(area,176,"Alumbrado por pasillos",
                "Registra cada avería con [Q], aísla el circuito y restablece la corriente para comprobar la reparación.",checkedCount == faultCount);
            DrawLedgerEntry(area,304,"Acceso al segundo piso",
                ExitReady ? "Sube por el pasadizo y abre la puerta cortafuego." :
                "Pendiente. Termina la caja mural y comprueba los circuitos reparados.",ExitReady);
        }

        private void DrawLedgerEntry(Rect area,float offset,string title,string description,bool passed)
        {
            float y = area.y + offset;
            Color mark = passed ? DoneMark : MaintenanceUi.Brass;
            InkCircle(new Vector2(area.x+19,y+27),mark,false,false);
            if (passed) PencilStroke(new Vector2(area.x+14,y+27),new Vector2(area.x+23,y+22),1,mark,2);
            GUI.Label(new Rect(area.x+45,y+10,area.width-56,41),title,ledgerTitle);
            GUI.Label(new Rect(area.x+47,y+52,area.width-68,56),MaintenanceUi.FormatKeyHints(description),mapNote);
            Rule(new Rect(area.x+47,y+112,area.width-69,1),Trace);
        }

        private bool LedgerLink(Rect rect,string caption,bool active)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            Rule(new Rect(rect.x,rect.yMax-1,rect.width,active ? 2 : 1),active || hover ? MaintenanceUi.Brass : Trace);
            return GUI.Button(rect,MaintenanceUi.FormatKeyHints(caption),ledgerButton);
        }

        private void DrawJobList(Rect area)
        {
            GUI.Label(new Rect(area.x,area.y,area.width,42),"Siguiente paso",ledgerTitle);
            GUI.Label(new Rect(area.x,area.y+39,area.width,40),objectiveText ?? "",mapNote);
            int found = 0;
            foreach (Level01Fixture fixture in fixtures) if (fixture.Discovered) found++;
            Rule(new Rect(area.x,area.y+83,area.width,1),Trace);
            GUI.Label(new Rect(area.x,area.y+90,area.width,27),$"Averías registradas  ·  {found}",mapText);
            Rect list = new(area.x,area.y+123,area.width,area.height-123);
            if (found == 0)
            {
                GUI.Label(new Rect(list.x,list.y,list.width,85),"Mira una avería visible y mantén Q para marcarla en el mapa.",mapText);
                return;
            }
            scroll = GUI.BeginScrollView(list,scroll,new Rect(0,0,list.width-18,found*58));
            float y = 0;
            foreach (Level01Fixture fixture in fixtures)
            {
                if (!fixture.Discovered) continue;
                Pin(new Vector2(11,y+16),fixture.Tested ? DoneMark : fixture.Repaired ? MaintenanceUi.Brass : FaultMark,
                    !fixture.Repaired);
                if (GUI.Button(new Rect(26,y+1,list.width-40,24),
                    fixture.Description + (fixture == trackedFixture ? "   ↗" : ""),ledgerButton))
                    trackedFixture = trackedFixture == fixture ? null : fixture;
                string state = fixture.Tested ? "Comprobada" : fixture.Repaired ? "Pendiente de prueba" :
                    controls.IsPowered(fixture.Circuit) ? "Aislar circuito" : "Lista para reparar";
                GUI.Label(new Rect(26,y+26,list.width-46,21),$"{circuitNames[fixture.Circuit]} · {state}",mapNote);
                Rule(new Rect(27,y+53,list.width-49,1),Grid);
                y += 58;
            }
            GUI.EndScrollView();
        }

        private static void Pin(Vector2 p, Color tint, bool crossed)
        {
            MultimeterFace.Round(new Rect(p.x-7,p.y-7,14,14),tint,7);
            MultimeterFace.Round(new Rect(p.x-5,p.y-5,10,10),MaintenanceUi.CaseLining,5);
            if (!crossed) return;
            for (int i = -4; i <= 4; i++)
                Rule(new Rect(p.x+i-1,p.y-i-1,1.8f,1.8f),tint);
        }

        private static void Rule(Rect rect, Color tint) => MaintenanceUi.Paint(rect,tint);
    }
}
