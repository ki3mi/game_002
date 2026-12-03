using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Survival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EcoElectry.Unity.Levels
{
    public sealed partial class Level01Maintenance
    {
        private static readonly Color Smoke = new(.045f, .058f, .073f, .91f);
        private static readonly Color Trace = new(.66f, .69f, .65f, .55f);
        private static readonly Color FaultMark = new Color32(221, 138, 113, 255);
        private static readonly Color DoneMark = new Color32(159, 207, 176, 255);
        private static readonly Color Grid = new(.75f, .81f, .76f, .07f);
        private RectTransform hud, taskLine, vitalLine, sanityLine;
        private TextMeshProUGUI objective, prompt, fearReading, sanityReading;
        private Image fearFill, sanityFill;
        private GUIStyle mapTitle, mapText, mapNote, mapSmall;
        private Vector2 scroll;
        private string lastObjective;
        private bool framed;

        private void BuildHud()
        {
            hud = MaintenanceUi.CanvasFor(transform, "Orden de mantenimiento", 18);
            waypoint = new IntroductionWaypoint(hud, MaintenanceUi.PrintFont);
            taskLine = MaintenanceUi.Rect(hud, "Objetivo del turno", Vector2.one, -682, -105, 605, 39);
            objective = Label(taskLine, "Objetivo", "", 24, true);
            objective.alignment = TextAlignmentOptions.Right;
            vitalLine = MaintenanceUi.Rect(hud, "Lectura de miedo", Vector2.one, -416, -140, 338, 34);
            (fearReading, fearFill) = Meter(vitalLine, "Miedo", FaultMark);
            sanityLine = MaintenanceUi.Rect(hud, "Lectura de cordura", Vector2.one, -416, -171, 338, 34);
            (sanityReading, sanityFill) = Meter(sanityLine, "Cordura", MaintenanceUi.Brass);
            RectTransform action = MaintenanceUi.Rect(hud, "Interacción de mantenimiento", new Vector2(.5f, .5f),
                -285, -86, 570, 41);
            prompt = Label(action, "Indicación", "", 24, true);
            prompt.alignment = TextAlignmentOptions.Center;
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
                objective.text = "[M]  " + task;
            }
            vitalLine.gameObject.SetActive(fear > .01f || sanityStarted);
            sanityLine.gameObject.SetActive(sanityStarted);
            MeterLevel(fearReading, fearFill, "Miedo", fear);
            if (sanityStarted) MeterLevel(sanityReading, sanityFill, "Cordura", sanity);

            if (observed != null)
            {
                waypoint.ShowMarker(view, observed.Focus, observed.Description);
                int progress = Mathf.RoundToInt(100f * scanProgress / ScanSeconds);
                prompt.text = progress == 0 ? "[Q]  Mantén para registrar" : $"Registrando · {progress} %";
            }
            else
            {
                if (objectiveTarget != null && GamePreferences.Read(GamePreferences.Guidance, 1) != 0 &&
                    (objectiveTarget.position - explorer.transform.position).sqrMagnitude > 9f)
                    waypoint.ShowMarker(view, objectiveTarget == controlRoom
                        ? controlRoom.position + Vector3.up * .42f : objectiveTarget.position,
                        objectiveTarget == controlRoom ? "Limpieza" : "Avería registrada");
                else waypoint.Hide();
                prompt.text = actionPrompt ?? LadderPrompt ?? "";
            }
        }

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
            if (!mapOpen) return;
            PrepareMapStyle();
            Matrix4x4 saved = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1220f, Screen.height / 780f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1140f * scale) * .5f,
                (Screen.height - 704f * scale) * .5f),Quaternion.identity,Vector3.one * scale);
            MaintenanceUi.Paint(new Rect(-Screen.width / scale,-Screen.height / scale,3 * Screen.width / scale,
                3 * Screen.height / scale),new Color(.01f,.017f,.026f,.50f));
            Rect page = new(0,0,1140,704);
            MultimeterFace.Round(page,Smoke,20);
            GUI.Label(new Rect(30,21,861,62),"Croquis de mantenimiento",mapTitle);
            GUI.Label(new Rect(33,85,560,24),"PLANTA BAJA   /   ALUMBRADO",mapNote);
            if (GUI.Button(new Rect(953,39,149,43),"Cerrar  [Esc]",MaintenanceUi.ButtonStyle))
            {
                SetMap(false);
                GUI.matrix = saved;
                return;
            }
            Rule(new Rect(32,121,1076,1),Trace);
            Rule(new Rect(758,143,1,493),Trace);
            DrawPlan(new Rect(40,147,681,493));
            DrawJobList(new Rect(784,148,321,486));
            Rule(new Rect(32,650,1076,1),Trace);
            GUI.Label(new Rect(36,663,704,30),"Círculo tachado  Avería registrada    ·    Punto claro  Posición actual",mapNote);
            GUI.Label(new Rect(787,663,310,30),$"Tubos de repuesto en el estuche   {CarriedTubes:00}",mapText);
            GUI.matrix = saved;
        }

        private void PrepareMapStyle()
        {
            if (mapTitle != null && mapTitle.fontSize == 46) return;
            mapTitle = new GUIStyle(GUI.skin.label) { font = MaintenanceUi.PrintFont, fontSize = 46, wordWrap = false };
            mapTitle.normal.textColor = MaintenanceUi.Paper;
            mapText = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            mapText.normal.textColor = MaintenanceUi.Paper;
            mapNote = new GUIStyle(mapText) { fontSize = 14 };
            mapNote.normal.textColor = MaintenanceUi.Muted;
            mapSmall = new GUIStyle(mapNote) { fontSize = 12 };
        }

        private void DrawPlan(Rect area)
        {
            for (float x = area.x; x < area.xMax; x += 19) Rule(new Rect(x,area.y,1,area.height),Grid);
            for (float y = area.y; y < area.yMax; y += 19) Rule(new Rect(area.x,y,area.width,1),Grid);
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

            for (int i = 0; i < tiles.Length; i++)
            {
                if (!visited[i]) continue;
                Rect floor = tiles[i].Floor;
                Vector2 point = Plot(new Vector2(floor.xMin,floor.yMax));
                Rect shape = new(point, floor.size * density);
                bool powered = controls.IsPowered(tiles[i].Circuit);
                Rule(shape, powered ? new Color(.61f,.66f,.53f,.27f) : new Color(.36f,.45f,.52f,.26f));
                Rule(new Rect(shape.x,shape.y,shape.width,1),Trace);
                Rule(new Rect(shape.x,shape.yMax,shape.width,1),Trace);
                Rule(new Rect(shape.x,shape.y,1,shape.height),Trace);
                Rule(new Rect(shape.xMax,shape.y,1,shape.height),Trace);
            }
            foreach (Level01Fixture fixture in fixtures)
            {
                if (!fixture.Discovered) continue;
                Vector3 local = origin.InverseTransformPoint(fixture.Focus);
                Vector2 point = Plot(new Vector2(local.x,local.z));
                Pin(point,fixture.Tested ? DoneMark : fixture.Repaired ? MaintenanceUi.Brass : FaultMark,
                    !fixture.Repaired);
            }
            if (hasSeenControl)
            {
                Vector3 control = origin.InverseTransformPoint(controlRoom.position);
                Vector2 point = Plot(new Vector2(control.x,control.z));
                Rule(new Rect(point.x-3,point.y-3,6,6),MaintenanceUi.Brass);
                GUI.Label(new Rect(point.x-76,point.y+7,84,24),"Limpieza",mapSmall);
            }
            Vector2 player = Plot(new Vector2(current.x,current.z));
            if (area.Contains(player)) MultimeterFace.Round(new Rect(player.x-4,player.y-4,8,8),MaintenanceUi.Paper,4);
            GUI.Label(new Rect(area.x+8,area.y+5,96,24),"↑  Norte",mapNote);
        }

        private void DrawJobList(Rect area)
        {
            GUI.Label(new Rect(area.x,area.y,area.width,27),"Orden de trabajo",mapText);
            GUI.Label(new Rect(area.x,area.y+30,area.width,42),objectiveText ?? "",mapNote);
            int found = 0;
            foreach (Level01Fixture fixture in fixtures) if (fixture.Discovered) found++;
            Rect list = new(area.x,area.y+78,area.width,area.height-78);
            if (found == 0)
            {
                GUI.Label(new Rect(list.x,list.y,list.width,85),"Mira una avería visible y mantén Q para marcarla en el croquis.",mapText);
                return;
            }
            scroll = GUI.BeginScrollView(list,scroll,new Rect(0,0,list.width-18,found*58));
            float y = 0;
            foreach (Level01Fixture fixture in fixtures)
            {
                if (!fixture.Discovered) continue;
                Pin(new Vector2(11,y+16),fixture.Tested ? DoneMark : fixture.Repaired ? MaintenanceUi.Brass : FaultMark,
                    !fixture.Repaired);
                GUI.Label(new Rect(26,y+1,list.width-48,23),fixture.Description,mapText);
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
            MultimeterFace.Round(new Rect(p.x-5,p.y-5,10,10),Smoke,5);
            if (!crossed) return;
            for (int i = -4; i <= 4; i++)
                Rule(new Rect(p.x+i-1,p.y-i-1,1.8f,1.8f),tint);
        }

        private static void Rule(Rect rect, Color tint) => MaintenanceUi.Paint(rect,tint);
    }
}
