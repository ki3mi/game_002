using EcoElectry.Unity.Bootstrap;
using UnityEngine;

namespace EcoElectry.Unity.Survival
{
    public sealed partial class SurvivalScene
    {
        private RenderTexture softPaper;
        [System.NonSerialized] private GUIStyle noteHeading, noteBody, paperWriting;
        [System.NonSerialized] private GUIContent noteTranscript;

        private void DrawLooseSupplyNote()
        {
            if (DrawSupplyNoteReader("Cerrar  [Esc]")) CloseInspection();
        }

        private bool DrawSupplyNoteReader(string closeLabel)
        {
            if (!HasSupplyNote) return false;

            float scale = Mathf.Min(Screen.width / 1080f, Screen.height / 900f);
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            if (Event.current.type == EventType.Repaint)
            {
                PrepareNoteStyle();
                MaintenanceUi.Paint(new Rect(0, 0, width, height), new Color(.015f, .017f, .022f, .64f));
                var center = new Vector2(width * .5f, height * .48f);
                DrawNotePaper(new Rect(center.x - 192, center.y - 242, 378, 483), -9f, new Color32(48, 46, 42, 255));
                DrawNotePaper(new Rect(center.x - 177, center.y - 259, 381, 500), 3f, new Color32(60, 57, 49, 255));
                DrawNotePaper(new Rect(center.x - 198, center.y - 255, 385, 502), 10f, new Color32(78, 73, 61, 255), true);

                const float textWidth = 462;
                float textHeight = noteBody.CalcHeight(noteTranscript, textWidth);
                float left = center.x - textWidth * .5f;
                float top = center.y - (textHeight + 54f) * .5f;
                MaintenanceUi.Paint(new Rect(left + 4, top + 3, 30, 2), MaintenanceUi.Brass);
                MaintenanceUi.ShadowLabel(new Rect(left, top + 12, textWidth, 39), "Repuestos de Limpieza", noteHeading);
                GUI.Label(new Rect(left, top + 54, textWidth, textHeight + 4), noteTranscript, noteBody);
            }

            bool close = MaintenanceUi.PauseLink(new Rect(width - 283, height - 70, 253, 42), closeLabel);
            GUI.matrix = previous;
            return close;
        }

        private void PrepareNoteStyle()
        {
            if (noteBody != null && !string.IsNullOrEmpty(noteTranscript?.text)) return;

            noteHeading = new GUIStyle(GUI.skin.label) { font = MaintenanceUi.PrintFont, fontSize = 28 };
            noteHeading.normal.textColor = MaintenanceUi.Paper;
            noteBody = new GUIStyle(GUI.skin.label) { fontSize = 24, wordWrap = true, richText = true };
            noteBody.normal.textColor = MaintenanceUi.Paper;
            paperWriting = new GUIStyle(noteBody) { font = MaintenanceUi.PrintFont,
                fontSize = 23, fontStyle = FontStyle.Italic, richText = false };
            paperWriting.normal.textColor = Color.white;
            paperWriting.hover.textColor = Color.white;
            noteTranscript = new GUIContent(repairDefinition.Clue.Replace("F-02", "<color=#F0CE86><b>F-02</b></color>")
                .Replace("casilleros de las aulas", "<color=#F0CE86><b>casilleros de las aulas</b></color>")
                .Replace("fusibles dañados", "<color=#F0CE86><b>fusibles dañados</b></color>")
                .Replace(". Parece", ".\n\nParece").Replace(". Hay", ".\n\nHay"));
            if (softPaper != null) return;
            var paper = Resources.Load<Texture2D>("WorkshopUi/OrdenPapel");
            if (paper != null)
            {
                softPaper = new RenderTexture(36, 48, 0) { name = "Papel desenfocado de la nota",
                    filterMode = FilterMode.Bilinear };
                var active = RenderTexture.active;
                Graphics.Blit(paper, softPaper);
                RenderTexture.active = active;
            }
        }

        private void DrawNotePaper(Rect paper, float rotation, Color color, bool front = false)
        {
            var previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(rotation, paper.center);
            MaintenanceUi.Paint(new Rect(paper.x + 5, paper.y + 7, paper.width, paper.height), new Color(0f, 0f, 0f, .28f));
            MaintenanceUi.Paint(paper, color);
            if (front && softPaper != null)
            {
                Color tint = GUI.color;
                GUI.color = new Color(.40f, .36f, .31f, .43f);
                GUI.DrawTexture(paper, softPaper, ScaleMode.StretchToFill);
                GUI.color = tint;
            }
            if (front)
            {
                Color tint = GUI.color;
                GUI.color = new Color(.09f, .08f, .07f, .14f);
                var writing = new Rect(paper.x + 44, paper.y + 58, paper.width - 88, paper.height - 116);
                GUI.Label(writing, repairDefinition.Clue, paperWriting);
                writing.position += new Vector2(1.6f, 1.2f);
                GUI.Label(writing, repairDefinition.Clue, paperWriting);
                writing.position -= new Vector2(3.2f, .8f);
                GUI.Label(writing, repairDefinition.Clue, paperWriting);
                GUI.color = tint;
            }
            GUI.matrix = previous;
        }
    }
}
