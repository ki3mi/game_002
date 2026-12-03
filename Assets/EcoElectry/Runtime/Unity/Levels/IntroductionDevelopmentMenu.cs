using EcoElectry.Unity.Bootstrap;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    internal static class IntroductionDevelopmentMenu
    {
        internal const int ChangeView = 3;
        internal const int Close = 4;
        internal const int SkipTutorial = 5;

        private static readonly Color Ink = new Color32(38, 39, 32, 255);
        private static readonly Color Note = new Color32(79, 73, 58, 255);
        private static readonly Color Mark = new Color32(116, 53, 38, 255);
        private static readonly Color Rule = new Color32(79, 73, 58, 95);
        private static Texture2D paper;
        private static GUIStyle title, section, link, note, footer;

        internal static int Draw(bool thirdPerson, bool canChangeView)
        {
            PrepareStyles();
            const float width = 418f, height = 496f;
            float scale = Mathf.Min(1.1f, (Screen.width - 32f) / width, (Screen.height - 32f) / height);
            float x = Mathf.Min(Screen.width * .06f, Screen.width - width * scale - 16f);
            float y = (Screen.height - height * scale) * .5f;
            Matrix4x4 original = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(x, y, 0), Quaternion.identity, Vector3.one * scale) * original;
            try
            {
                var sheet = new Rect(0, 0, width, height);
                if (paper != null) GUI.DrawTexture(sheet, paper);
                else MaintenanceUi.Paint(sheet, MaintenanceUi.Parchment);

                GUI.Label(new Rect(34, 30, 346, 51), "Desarrollo", title);
                MaintenanceUi.Paint(new Rect(34, 87, 346, 1), Rule);
                GUI.Label(new Rect(34, 100, 346, 27), "Saltar a", section);

                if (Checkpoint(135, "Estacionamiento", "Llegada al colegio")) return 0;
                if (Checkpoint(187, "Sala de mantenimiento", "Entrada al taller")) return 1;
                if (Checkpoint(239, "Tutorial", "Banco de indumentaria")) return 2;
                if (Checkpoint(291, "Tutorial Skip", "Equipo puesto · entrada al colegio")) return SkipTutorial;

                MaintenanceUi.Paint(new Rect(34, 354, 346, 1), Rule);
                GUI.Label(new Rect(34, 363, 346, 26), "Perspectiva", section);
                string view = thirdPerson ? "Ver en primera persona" : "Ver en tercera persona";
                if (canChangeView)
                {
                    if (TextLink(new Rect(34, 389, 346, 34), view, link)) return ChangeView;
                }
                else GUI.Label(new Rect(34, 393, 346, 24), "Disponible al bajar de la camioneta", note);

                MaintenanceUi.Paint(new Rect(34, 436, 346, 1), Rule);
                GUI.Label(new Rect(254, 443, 126, 29), "L  /  Esc", footer);
                return TextLink(new Rect(34, 443, 140, 29), "Cerrar", footer) ? Close : -1;
            }
            finally
            {
                GUI.matrix = original;
            }
        }

        private static bool Checkpoint(float y, string name, string detail)
        {
            GUI.Label(new Rect(54, y + 28, 310, 20), detail, note);
            MaintenanceUi.Paint(new Rect(35, y + 15, 7, 1), Mark);
            return TextLink(new Rect(54, y, 324, 33), name, link);
        }

        private static bool TextLink(Rect rect, string text, GUIStyle style)
        {
            bool over = rect.Contains(Event.current.mousePosition);
            if (over)
            {
                float underline = style.CalcSize(new GUIContent(text)).x;
                MaintenanceUi.Paint(new Rect(rect.x, rect.yMax - 3f, underline, 1f), Mark);
            }
            return GUI.Button(rect, text, style);
        }

        private static void PrepareStyles()
        {
            if (title != null) return;
            paper = Resources.Load<Texture2D>("WorkshopUi/OrdenPapel");
            title = Type(45, Ink);
            section = Type(19, Mark);
            link = Type(25, Ink);
            note = Type(16, Note);
            footer = Type(18, Note);
        }

        private static GUIStyle Type(int size, Color color)
        {
            var style = new GUIStyle
            {
                font = MaintenanceUi.PrintFont,
                fontSize = size,
                alignment = TextAnchor.MiddleLeft
            };
            style.normal.textColor = color;
            style.hover.textColor = Mark;
            style.active.textColor = Mark;
            style.focused.textColor = Mark;
            return style;
        }
    }
}
