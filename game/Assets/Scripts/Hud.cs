using UnityEngine;

namespace NoisyRoom
{
    /// Always-on lounge HUD: the key line and lounge time (top right), toasts (top of the playfield),
    /// the "Press E" prompt at the board, the conversation timeline (bottom; drag or 5 s steps; the
    /// player's own bookmarks as ticks, never where lines or clues are) and the controls overlay (?).
    /// Nothing here ever shows who is talking.
    public class Hud : MonoBehaviour
    {
        public const float SkipSeconds = 5f;
        GameFlow flow;
        bool scrubbing; float scrubValue;
        Texture2D tick;
        GUIStyle right;
        void Awake() => flow = GetComponent<GameFlow>();

        void Update()
        {
            if (scrubbing && !Input.GetMouseButton(0)) { scrubbing = false; Ui.JumpTo(scrubValue, "timeline"); }
        }

        void OnGUI()
        {
            if (flow == null || flow.state != GameFlow.State.Lounge) return;
            Ui.Canvas();
            GUI.depth = 7;
            if (right == null) { right = new GUIStyle(RetroStyle.Small) { alignment = TextAnchor.UpperRight, wordWrap = false }; }
            float lt = flow.LoungeTime;
            GUI.Label(new Rect(Ui.PanelWidth, 10, Ui.W - Ui.PanelWidth - 16, 26),
                      $"Tab notebook   M mark   N note   H tips   ? keys   Esc pause    {(int)(lt / 60),2}:{(int)(lt % 60):00}", right);
            if (!string.IsNullOrEmpty(Ui.ToastText) && Time.unscaledTime < Ui.ToastUntil)
                GUI.Box(new Rect(Ui.PlayCX - 360, Ui.TopBar + 52, 720, 56), Ui.ToastText, RetroStyle.Box);
            if (Ui.Open == Ui.Overlay.None && flow.Board.Near())
                GUI.Box(new Rect(Ui.PlayCX - 170, Ui.H - Ui.BottomBar - 100, 340, RetroStyle.ButtonH), "Press E to open the case board", RetroStyle.Box);
            if (Ui.Open != Ui.Overlay.Pause && Ui.Open != Ui.Overlay.Board) Timeline();
            if (Ui.Open == Ui.Overlay.Help) Help();
        }

        void Timeline()
        {
            var clock = SceneClock.Instance;
            if (clock == null || !clock.Started) return;
            float w = Mathf.Min(820, Ui.W - Ui.PanelWidth - 32);
            var r = new Rect(Ui.PlayCX - w / 2, Ui.H - Ui.BottomBar + 6, w, Ui.BottomBar - 12);
            GUI.Box(r, GUIContent.none, RetroStyle.Box);
            double now = scrubbing ? scrubValue : clock.LoopTime;
            if (GUI.Button(new Rect(r.x + 8, r.y + 4, 84, r.height - 8), "<< 5s", RetroStyle.ButtonSmall)) clock.Skip(-SkipSeconds);
            var bar = new Rect(r.x + 104, r.y + r.height / 2 - 10, r.width - 104 - 96 - 150, 20);
            if (tick == null) tick = RetroStyle.Solid(RetroStyle.Orange);
            foreach (var b in Notes.Bookmarks)
                GUI.DrawTexture(new Rect(bar.x + 5 + (float)(b / SceneClock.LoopSeconds) * (bar.width - 10) - 1.5f, bar.y - 8, 3, 10), tick);
            float v = GUI.HorizontalSlider(bar, (float)now, 0f, (float)SceneClock.LoopSeconds);
            if (Mathf.Abs(v - (float)now) > 0.01f) { scrubbing = true; scrubValue = v; }
            GUI.Label(new Rect(bar.xMax + 12, r.y + r.height / 2 - 12, 140, 26), $"{Ui.Fmt(now),5} / 5:00", RetroStyle.Mono);
            if (GUI.Button(new Rect(r.xMax - 92, r.y + 4, 84, r.height - 8), "5s >>", RetroStyle.ButtonSmall)) clock.Skip(SkipSeconds);
        }

        static readonly (string key, string what)[] Keys =
        {
            ("WASD / arrows", "walk; you face where you walk (the small arrow)"),
            ("Shift + arrows", "turn on the spot"),
            ("Ctrl + arrows", "walk slowly"),
            ("M", "mark the person you face (is it Wes?)"),
            ("N", "type a note (Enter adds it, Esc stops)"),
            ("B", "bookmark this moment (a note + a tick on the timeline)"),
            (", and .", "rewind / skip 5 s (or drag the timeline)"),
            ("Tab", "notebook: Wes's voice sample, questions, notes"),
            ("H", "tips, one step at a time"),
            ("O", "show / hide objectives and notes"),
            ("E", "case board (stand by it, at the entrance)"),
            ("Esc", "pause and settings"),
            ("F3", "CRT screen effect on / off"),
            ("?", "this list"),
        };

        GUIStyle keyStyle;
        void Help()
        {
            if (keyStyle == null) keyStyle = new GUIStyle(RetroStyle.Body) { font = RetroStyle.MonoBold, normal = { textColor = RetroStyle.Amber } };
            Ui.Panel(900, 640, out var r);
            GUILayout.BeginArea(new Rect(r.x + RetroStyle.Pad, r.y + RetroStyle.Pad, r.width - 2 * RetroStyle.Pad, r.height - 2 * RetroStyle.Pad));
            GUILayout.Label("Controls", RetroStyle.Title);
            GUILayout.Space(RetroStyle.S2);
            foreach (var k in Keys)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(k.key, keyStyle, GUILayout.Width(230));
                GUILayout.Label(k.what, RetroStyle.Body);
                GUILayout.EndHorizontal();
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close (?)", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH))) Ui.Open = Ui.Overlay.None;
            GUILayout.EndArea();
        }
    }
}
