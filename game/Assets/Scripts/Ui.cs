using System.Collections.Generic;
using UnityEngine;

namespace NoisyRoom
{
    /// Shared UI plumbing: the 1280x800 virtual canvas, which overlay is open, typing, toasts,
    /// time formatting and timeline jumps. Every screen component (Hud, SidePanel, NotebookUI, TipsUI,
    /// CaseBoard, PauseMenu, TimelineUI, Marking) uses this so they agree on one state.
    public static class Ui
    {
        /// Reference canvas: the UI is laid out for 1280x800 and scaled to the screen height (or width on
        /// narrow screens), times the player's UI scale (90/100/115/130 %). The canvas then keeps the screen's
        /// aspect, so W and H vary: layouts use Ui.W / Ui.H, never fixed screen sizes.
        public const float RefW = 1280, RefH = 800;
        public enum Overlay { None, Notebook, Tips, Board, Help, Pause, MarkMenu }
        public static Overlay Open = Overlay.None;
        /// True while a text field has the keyboard (notes): walking and hotkeys are off.
        public static bool Typing;
        public static bool Paused => Open == Overlay.Pause;
        /// Width of the left side panel on the canvas (the camera is framed to the right of it).
        public const float PanelWidth = 300f;
        public const float TopBar = 40f, BottomBar = 64f;

        public static float Scale => Mathf.Min(Screen.height / RefH, Screen.width / RefW) * Settings.UiScale;
        public static float W => Screen.width / Scale;
        public static float H => Screen.height / Scale;
        /// Centre x of the playfield (the area right of the side panel).
        public static float PlayCX => PanelWidth + (W - PanelWidth) / 2;

        /// Puts IMGUI on the canvas (call at the start of OnGUI).
        public static void Canvas()
        {
            RetroStyle.Build();
            float s = Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        }

        /// Screen pixel (top-left origin) -> canvas position.
        public static Vector2 ToCanvas(Vector2 screenTopLeft) => screenTopLeft / Scale;

        /// A world point as a canvas position (for bubbles, tags, rings), or null if off screen.
        public static Vector2? WorldToCanvas(Vector3 world)
        {
            var cam = Cam;
            if (cam == null) return null;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0) return null;
            return ToCanvas(new Vector2(sp.x, Screen.height - sp.y));
        }

        static Camera cam;
        public static Camera Cam => cam != null ? cam : (cam = Object.FindFirstObjectByType<Camera>());

        /// A centred modal panel, clamped to the canvas (16 px margin) so it never runs off screen.
        public static void Panel(float w, float h, out Rect r)
        {
            w = Mathf.Min(w, W - 32); h = Mathf.Min(h, H - 32);
            r = new Rect((W - w) / 2, (H - h) / 2, w, h);
            GUI.Box(r, GUIContent.none, RetroStyle.Box);
            RetroStyle.Stripe(r);
        }

        // ---- toasts ----
        public static string ToastText;
        public static float ToastUntil;
        public static void Toast(string text, float seconds = 3f) { ToastText = text; ToastUntil = Time.unscaledTime + seconds; }

        public static string Fmt(double t) { int m = (int)(t / 60); int s = (int)(t % 60); return $"{m}:{s:00}"; }

        /// Moves the conversations to loop time t (the player stays put) and logs why.
        public static void JumpTo(double t, string why)
        {
            var clock = SceneClock.Instance;
            if (clock == null || !clock.Started) return;
            clock.Seek(t);
            SessionLog.Event("jump", $"{why} {t:F1}");
        }

        /// A short soft blip for objective changes and confirmations (2D UI source).
        public static void Blip(AudioSource src, bool good = true)
        {
            if (src == null) return;
            if (blipGood == null) { blipGood = MakeBlip(880f, 1320f); blipBad = MakeBlip(440f, 330f); }
            src.PlayOneShot(good ? blipGood : blipBad, 0.35f);
        }
        static AudioClip blipGood, blipBad;
        static AudioClip MakeBlip(float f0, float f1)
        {
            int sr = AudioSettings.outputSampleRate, n = sr / 5;
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n, f = Mathf.Lerp(f0, f1, t);
                d[i] = 0.25f * Mathf.Sin(2 * Mathf.PI * f * i / sr) * Mathf.Sin(Mathf.PI * t);
            }
            var c = AudioClip.Create("blip", n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }
    }

    /// The player's notes: one list of time-stamped lines (typed notes, bookmarks, marks), shown in the
    /// left side panel and read-only in the notebook. Kept for the session (pause and "restart the
    /// lounge" keep them); logged to the session log as they are added.
    public static class Notes
    {
        public enum Kind { Text, Bookmark, Mark }
        public class Line { public double t; public string text; public Kind kind; }
        public const int Max = 40;
        public static readonly List<Line> Lines = new List<Line>();

        public static bool Add(string text, Kind kind = Kind.Text, double? at = null)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return false;
            if (Lines.Count >= Max) { Ui.Toast($"Your notes are full ({Max} lines). Delete a line with its x.", 4f); return false; }
            var clock = SceneClock.Instance;
            double t = at ?? (clock != null && clock.Started ? clock.LoopTime : 0);
            Lines.Add(new Line { t = t, text = text, kind = kind });
            SessionLog.Event("note", $"{kind} [{Ui.Fmt(t)}] {text}");
            return true;
        }

        public static void Delete(int i) { if (i >= 0 && i < Lines.Count) { SessionLog.Event("note", $"delete [{Ui.Fmt(Lines[i].t)}] {Lines[i].text}"); Lines.RemoveAt(i); } }
        public static void Edit(int i, string text) { if (i >= 0 && i < Lines.Count && Lines[i].text != text) { Lines[i].text = text; SessionLog.Event("note", $"edit [{Ui.Fmt(Lines[i].t)}] {text}"); } }
        public static void Clear() { SessionLog.Event("note", $"clear ({Lines.Count} lines)"); Lines.Clear(); }
        public static IEnumerable<double> Bookmarks { get { foreach (var l in Lines) if (l.kind == Kind.Bookmark) yield return l.t; } }
    }
}
