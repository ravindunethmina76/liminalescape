using UnityEngine;

namespace LiminalEscape
{
    // Full-screen menu art uses a fixed 1920x1080 layout. The gameplay HUD is
    // intentionally independent of this class.
    public static class MenuArt
    {
        const float Width = 1920f;
        const float Height = 1080f;

        static float Scale => Mathf.Min(Screen.width / Width, Screen.height / Height);
        static float Left => (Screen.width - Width * Scale) * .5f;
        static float Top => (Screen.height - Height * Scale) * .5f;

        public static Rect Place(float x, float y, float width, float height)
        {
            return new Rect(Left + x * Scale, Top + y * Scale, width * Scale, height * Scale);
        }

        public static Texture2D Get(string name) => Resources.Load<Texture2D>("UI/" + name);

        public static void Background(string name, bool white = false)
        {
            Color old = GUI.color;
            GUI.color = white ? Color.white : Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var texture = Get(name);
            if (texture) GUI.DrawTexture(Place(0, 0, Width, Height), texture, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        public static bool Button(string name, Rect layout, string fallback, bool selected = false, bool dark = false)
        {
            Rect rect = Place(layout.x, layout.y, layout.width, layout.height);
            var texture = Get(name);
            if (!texture) return GUI.Button(rect, fallback);

            bool hover = rect.Contains(Event.current.mousePosition);
            Color old = GUI.color;
            if (hover || selected)
            {
                GUI.color = dark ? new Color(0f, 0f, 0f, .08f) : new Color(1f, 1f, 1f, .12f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
            }
            GUI.color = dark ? Color.black : hover || selected ? Color.white : new Color(.82f, .82f, .82f);
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
            GUI.color = old;
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        public static void Label(string value, Rect layout, bool dark = false, int size = 30)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Max(12, Mathf.RoundToInt(size * Scale)),
                wordWrap = true,
                normal = { textColor = dark ? Color.black : Color.white }
            };
            GUI.Label(Place(layout.x, layout.y, layout.width, layout.height), value, style);
        }
    }
}
