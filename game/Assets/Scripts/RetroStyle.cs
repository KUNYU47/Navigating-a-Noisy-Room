using System.Collections.Generic;
using UnityEngine;

namespace NoisyRoom
{
    /// The one source of UI design tokens (cassette-futurism terminal look) for every IMGUI screen.
    ///
    /// Type scale (px on the virtual canvas, see Ui): 14 caption / 16 body / 18 emphasis and buttons /
    /// 22 section headings / 30 titles. Nothing player-facing is smaller than 14; body is 16+.
    /// Spacing grid 4/8/16/24; buttons at least 44 px high with 8 px gaps; panel padding 24.
    /// Fonts are bundled (Resources/Fonts, SIL OFL 1.1) so text looks the same on Windows and Mac:
    /// IBM Plex Mono for titles, labels, buttons and numbers (tabular by nature), IBM Plex Sans for
    /// long paragraphs. Line spacing ~1.4x comes from the fonts' metrics plus 2 px paragraph margins.
    /// Colours (WCAG contrast, computed): on the panel ink #1b120c amber #ffb347 10.4:1, amber-light
    /// #ffd59a 13.4:1, beige #d9cba8 11.5:1, mustard #e3a83b 8.7:1, orange #e8742a 6.1:1; buttons: ink on
    /// beige 11.5:1, on hover 13.4:1, on orange (pressed / picked) 6.1:1; disabled #a89a80 on #3a2f24 4.7:1;
    /// amber-light on the 90 % side panel over a white-hot lamp 8.6:1. Teal (3.2:1) is never used for text.
    /// Checked states use a symbol ([x]), never colour alone.
    /// Styles are built once and cached; nothing here allocates per frame.
    public static class RetroStyle
    {
        public static readonly Color Ink = Hex(0x1b120c), Umber = Hex(0x3d2817), Rust = Hex(0xa2401e),
            Orange = Hex(0xe8742a), Mustard = Hex(0xe3a83b), Beige = Hex(0xd9cba8), Teal = Hex(0x2f6f68),
            Amber = Hex(0xffb347), AmberLight = Hex(0xffd59a), DisabledText = Hex(0xa89a80), DisabledFill = Hex(0x3a2f24);

        // ---- tokens ----
        public const int Caption = 14, BodySize = 16, Emph = 18, Heading = 22, TitleSize = 30;
        public const float S1 = 4, S2 = 8, S3 = 16, S4 = 24, ButtonH = 44, Gap = 8, Pad = 24;

        public static GUIStyle Title, Heading2, Body, Paragraph, Small, Button, ButtonSmall, Box, Choice, Notes, Mono,
            Tag, Bubble, Alert, PanelBox, Line, LineButton, Value, Toggle, Check, Key, KeyText;
        public static Font MonoFont, MonoBold, SansFont;

        static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        /// A small texture with a solid fill and a border, used 9-sliced so the border stays crisp.
        static Texture2D Framed(Color fill, Color edge, int edgePx)
        {
            const int n = 16;
            var t = new Texture2D(n, n) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    t.SetPixel(x, y, x < edgePx || y < edgePx || x >= n - edgePx || y >= n - edgePx ? edge : fill);
            t.Apply();
            return t;
        }

        public static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        static GUIStyle Text(Font f, int size, Color c, bool wrap = true, TextAnchor a = TextAnchor.UpperLeft)
        {
            var s = new GUIStyle(GUI.skin.label) { font = f, fontSize = size, wordWrap = wrap, alignment = a, richText = false,
                clipping = TextClipping.Overflow, margin = new RectOffset(0, 0, 2, 2), padding = new RectOffset(0, 0, 1, 1) };
            s.normal.textColor = c;
            return s;
        }

        public static void Build()
        {
            if (Title != null) return;
            MonoFont = Resources.Load<Font>("Fonts/IBMPlexMono-Regular");
            MonoBold = Resources.Load<Font>("Fonts/IBMPlexMono-SemiBold") ?? MonoFont;
            SansFont = Resources.Load<Font>("Fonts/IBMPlexSans-Regular") ?? MonoFont;

            Title = Text(MonoBold, TitleSize, Amber, true, TextAnchor.UpperCenter);
            Heading2 = Text(MonoBold, Heading, Amber);
            Body = Text(MonoFont, BodySize + 1, AmberLight);
            Paragraph = Text(SansFont, Emph, AmberLight);              // long text reads better in the sans
            Small = Text(MonoFont, Caption + 1, Beige);
            Mono = Text(MonoFont, BodySize, AmberLight, false);
            Value = Text(MonoFont, BodySize, AmberLight, false, TextAnchor.UpperRight);
            Line = Text(SansFont, Caption + 1, AmberLight);
            Check = Text(MonoFont, BodySize, Beige);

            Box = new GUIStyle(GUI.skin.box) { font = MonoFont, fontSize = BodySize, wordWrap = true, alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(4, 4, 4, 4), padding = new RectOffset(12, 12, 8, 8) };
            Box.normal.background = Framed(new Color(Ink.r, Ink.g, Ink.b, 0.96f), Beige, 2);
            Box.normal.textColor = AmberLight;

            Button = new GUIStyle(GUI.skin.button) { font = MonoBold, fontSize = Emph, wordWrap = true, border = new RectOffset(4, 4, 4, 4),
                padding = new RectOffset(12, 12, 6, 6), margin = new RectOffset(4, 4, 4, 4), fixedHeight = 0 };
            Button.normal.background = Framed(Beige, Umber, 2);
            Button.hover.background = Framed(Color.Lerp(Beige, Color.white, 0.3f), Orange, 3);     // visible hover / focus
            Button.focused.background = Button.hover.background;
            Button.active.background = Framed(Orange, Umber, 2);
            Button.normal.textColor = Button.hover.textColor = Button.focused.textColor = Button.active.textColor = Ink;
            ButtonSmall = new GUIStyle(Button) { font = MonoFont, fontSize = Caption + 1, padding = new RectOffset(8, 8, 4, 4) };
            LineButton = new GUIStyle(ButtonSmall) { fontSize = Caption, padding = new RectOffset(4, 4, 2, 2), margin = new RectOffset(2, 2, 2, 2) };

            // answer buttons: the picked option is lit orange and marked with "> <"
            Choice = new GUIStyle(Button);
            Choice.onNormal.background = Choice.onHover.background = Choice.onActive.background = Framed(Orange, Ink, 3);
            Choice.onNormal.textColor = Choice.onHover.textColor = Choice.onActive.textColor = Ink;

            Toggle = new GUIStyle(GUI.skin.toggle) { font = MonoFont, fontSize = BodySize, padding = new RectOffset(26, 4, 4, 4) };
            Toggle.normal.textColor = Toggle.hover.textColor = Toggle.onNormal.textColor = Toggle.onHover.textColor = AmberLight;

            // notes field: amber on a dark screen, like typing on a terminal
            Notes = new GUIStyle(GUI.skin.textField) { font = SansFont, fontSize = BodySize, wordWrap = true,
                padding = new RectOffset(8, 8, 6, 6), border = new RectOffset(4, 4, 4, 4) };
            Notes.normal.background = Notes.hover.background = Framed(new Color(0.05f, 0.03f, 0.02f, 1f), Umber, 2);
            Notes.focused.background = Notes.onFocused.background = Framed(new Color(0.08f, 0.05f, 0.03f, 1f), Orange, 2);
            Notes.normal.textColor = Notes.hover.textColor = Notes.focused.textColor = Notes.onFocused.textColor = AmberLight;

            // small tags and bubbles over characters, alerts, the side panel
            Tag = new GUIStyle(Box) { font = MonoBold, fontSize = Caption, padding = new RectOffset(4, 4, 2, 2) };
            Tag.normal.background = Framed(new Color(Ink.r, Ink.g, Ink.b, 0.92f), Mustard, 1);
            Tag.normal.textColor = Mustard;
            Bubble = new GUIStyle(Box) { font = MonoBold, fontSize = BodySize, padding = new RectOffset(2, 2, 0, 4) };
            Bubble.normal.background = Framed(new Color(Beige.r, Beige.g, Beige.b, 0.95f), Umber, 2);
            Bubble.normal.textColor = Ink;
            Alert = new GUIStyle(Box) { font = MonoBold, fontSize = BodySize, wordWrap = false, padding = new RectOffset(8, 8, 6, 6) };
            Alert.normal.background = Framed(new Color(Ink.r, Ink.g, Ink.b, 0.94f), Orange, 2);
            Alert.normal.textColor = Amber;
            // the side panel sits over the dance floor's coloured lights: a near-solid backing keeps 4.5:1+
            PanelBox = new GUIStyle(Box);
            PanelBox.normal.background = Framed(new Color(Ink.r, Ink.g, Ink.b, 0.9f), new Color(Beige.r, Beige.g, Beige.b, 0.7f), 1);

            // keycaps in control hints: amber on umber, with a thicker lower edge like a physical key
            Key = new GUIStyle(GUI.skin.box) { font = MonoBold, fontSize = Caption + 1, wordWrap = false, richText = false,
                alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow,
                border = new RectOffset(3, 3, 3, 4), padding = new RectOffset(7, 7, 0, 2), margin = new RectOffset(0, 0, 2, 2) };
            Key.normal.background = Keycap(Umber, Amber);
            Key.normal.textColor = Amber;
            KeyText = new GUIStyle(Body) { alignment = TextAnchor.MiddleLeft, wordWrap = false };

            // disabled buttons: still readable (4.7:1), clearly not clickable
            disabled = Framed(DisabledFill, Umber, 2);
        }

        static Texture2D disabled;
        /// Draw a button that may be disabled, with the readable disabled look (4.7:1).
        public static bool Btn(string text, GUIStyle style, bool enabled, params GUILayoutOption[] opts)
        {
            if (enabled) return GUILayout.Button(text, style, opts);
            var s = DisabledVariant(style);
            GUILayout.Box(text, s, opts);
            return false;
        }
        static GUIStyle disButton, disSmall, disLine;
        static GUIStyle DisabledVariant(GUIStyle style)
        {
            ref GUIStyle slot = ref disButton;
            if (style == ButtonSmall) slot = ref disSmall; else if (style == LineButton) slot = ref disLine;
            if (slot == null)
            {
                slot = new GUIStyle(style);
                slot.normal.background = slot.hover.background = slot.active.background = disabled;
                slot.normal.textColor = slot.hover.textColor = slot.active.textColor = DisabledText;
                slot.alignment = TextAnchor.MiddleCenter;
            }
            return slot;
        }

        /// A labelled slider row with a fixed-width value column (no jitter when the value changes).
        public static float Slider(string label, float v, float lo, float hi, string valueText, float width)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, Body, GUILayout.Width(width - 110));
            GUILayout.Label(valueText, Value, GUILayout.Width(100));
            GUILayout.EndHorizontal();
            float r = GUILayout.HorizontalSlider(v, lo, hi, GUILayout.Height(22), GUILayout.Width(width));
            GUILayout.Space(S2);
            return r;
        }

        // ---- keycaps ----
        public const float KeyH = 24;
        const float KeyGap = 6;
        struct KeyPart { public GUIContent text; public bool cap; public float width; }
        static readonly Dictionary<string, KeyPart[]> keyParts = new Dictionary<string, KeyPart[]>();
        static readonly Dictionary<string, (GUIContent content, float width)> keyWords = new Dictionary<string, (GUIContent, float)>();
        static readonly GUIContent colon = new GUIContent(":");

        static Texture2D Keycap(Color fill, Color edge)
        {
            var t = Framed(fill, edge, 2);
            for (int x = 0; x < t.width; x++) t.SetPixel(x, 2, edge);   // row 0 is the bottom
            t.Apply();
            return t;
        }

        /// "Shift + arrows" -> [Shift] + [arrows]. Words between keys (+ / and or) are plain text. Cached.
        static KeyPart[] Parts(string keys)
        {
            if (keyParts.TryGetValue(keys, out var parts)) return parts;
            var words = keys.Split(' ');
            parts = new KeyPart[words.Length];
            for (int i = 0; i < words.Length; i++)
            {
                var c = new GUIContent(words[i]);
                bool cap = !(words[i] == "+" || words[i] == "/" || words[i] == "and" || words[i] == "or");
                parts[i] = new KeyPart { text = c, cap = cap, width = Mathf.Ceil(cap ? Mathf.Max(KeyH, Key.CalcSize(c).x) : KeyText.CalcSize(c).x) };
            }
            keyParts[keys] = parts;
            return parts;
        }

        /// Width of the keycaps for `keys` drawn on one line.
        public static float KeysWidth(string keys)
        {
            var parts = Parts(keys);
            float w = KeyGap * (parts.Length - 1);
            foreach (var p in parts) w += p.width;
            return w;
        }

        /// Draws keycaps inline at (x, y); returns the x where they end.
        public static float DrawKeys(float x, float y, string keys)
        {
            var parts = Parts(keys);
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0) x += KeyGap;
                GUI.Label(new Rect(x, y, parts[i].width, KeyH), parts[i].text, parts[i].cap ? Key : KeyText);
                x += parts[i].width;
            }
            return x;
        }

        /// One control per line: keycaps, a colon, the description (wraps). keyWidth lines up the descriptions of several rows.
        public static void KeyRow(string keys, string what, float keyWidth = 0, GUIStyle text = null)
        {
            float w = Mathf.Max(keyWidth, KeysWidth(keys) + 20);
            GUILayout.BeginHorizontal();
            var r = GUILayoutUtility.GetRect(w, KeyH + 4, GUILayout.Width(w), GUILayout.Height(KeyH + 4));
            float end = DrawKeys(r.x, r.y + 2, keys);
            GUI.Label(new Rect(end + 3, r.y + 2, 12, KeyH), colon, KeyText);
            GUILayout.BeginVertical();
            GUILayout.Space(2);
            GUILayout.Label(what, text ?? Body);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        static (GUIContent content, float width) Word(string s)
        {
            if (keyWords.TryGetValue(s, out var w)) return w;
            var c = new GUIContent(s);
            return keyWords[s] = (c, Mathf.Ceil(KeyText.CalcSize(c).x));
        }

        /// A one-line prompt box: optional lead text, keycaps, ": what", centred in r.
        public static void KeyPrompt(Rect r, GUIStyle box, string keys, string what, string lead = "")
        {
            GUI.Box(r, GUIContent.none, box);
            var before = Word(lead); var after = Word(what);
            float gap = lead.Length > 0 ? 20 : 0, y = r.y + (r.height - KeyH) / 2;
            float x = r.x + (r.width - (before.width + gap + KeysWidth(keys) + 22 + after.width)) / 2;
            if (lead.Length > 0) GUI.Label(new Rect(x, y, before.width, KeyH), before.content, KeyText);
            x = DrawKeys(x + before.width + gap, y, keys);
            GUI.Label(new Rect(x + 3, y, 12, KeyH), colon, KeyText);
            GUI.Label(new Rect(x + 22, y, after.width, KeyH), after.content, KeyText);
        }

        static Texture2D[] stripes;

        /// The four-colour stripe across the top of a panel.
        public static void Stripe(Rect r)
        {
            if (stripes == null) stripes = new[] { Solid(Mustard), Solid(Orange), Solid(Rust), Solid(Umber) };
            float h = 4f;
            for (int i = 0; i < stripes.Length; i++)
                GUI.DrawTexture(new Rect(r.x + 2, r.y + 2 + i * h, r.width - 4, h), stripes[i]);
        }
    }
}
