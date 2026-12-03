using System.Collections.Generic;
using UnityEngine;

namespace NoisyRoom
{
    /// Marking people (M). When the player stands within 2.5 m of one of the eight named characters
    /// (never a gray filler) and faces them within 60 degrees, a faint ring shows around them and the
    /// prompt "M: mark this person". The menu offers "This is Wes" (the only mark the game checks),
    /// "Maybe Wes (?)", "Not Wes (X)" and "Clear mark". Personal marks show as small tags above people.
    /// Proximity alone never completes anything: the player has to decide from the voice.
    /// Every mark is logged (speaker id, kind, correct, loop time); wrong "This is Wes" marks on Theo,
    /// the sound-alike, are research data (Broadbent-style filtering by voice).
    public class Marking : MonoBehaviour
    {
        public enum Mark { None, Maybe, NotWes, Wes }
        public const float Reach = 2.5f, Angle = 60f;
        public static Marking Instance { get; private set; }
        public readonly Dictionary<string, Mark> Marks = new Dictionary<string, Mark>();
        public string Candidate { get; private set; }
        public int Attempts { get; private set; }

        // where each person is, said without naming anyone (used in the automatic note line)
        static readonly Dictionary<string, string> Where = new Dictionary<string, string>
        {
            ["WIT"] = "the person in the right-wall booth (top seat)", ["MIA"] = "the person in the right-wall booth (bottom seat)",
            ["DEC"] = "the person at the middle high table (left)", ["JUN"] = "the person at the middle high table (right)",
            ["BAR"] = "the person behind the bar", ["REG"] = "the person on the stool at the bar",
            ["BNC"] = "the person by the entrance rope", ["COA"] = "the person at the coat check",
        };

        GameFlow flow;
        Texture2D ring;
        string menuFor;

        void Awake() { Instance = this; flow = GetComponent<GameFlow>(); }

        void Update()
        {
            Candidate = null;
            if (flow == null || flow.state != GameFlow.State.Lounge || Ui.Open != Ui.Overlay.None) return;
            float best = float.MaxValue;
            foreach (var kv in SpeechTimeline.Speakers)
            {
                SpeechTimeline.Relative(flow.player, kv.Value, out float d, out float a);
                // prefer the person straight ahead over a slightly nearer one off to the side
                float score = d * (1f + a / Angle);
                if (d <= Reach && a <= Angle && score < best) { best = score; Candidate = kv.Key; }
            }
        }

        /// M pressed (GameFlow routes the key).
        public void OpenMenu()
        {
            if (Candidate == null) { Ui.Toast("Stand close to someone and face them, then press M to mark them.", 3f); return; }
            menuFor = Candidate;
            Ui.Open = Ui.Overlay.MarkMenu;
        }

        public void Apply(string id, Mark m)
        {
            if (string.IsNullOrEmpty(id) || !Where.ContainsKey(id)) return;
            var clock = SceneClock.Instance;
            double t = clock != null && clock.Started ? clock.LoopTime : 0;
            var obj = Objectives.Instance;
            if (m == Mark.Wes)
            {
                Attempts++;
                bool ok = obj != null && obj.CheckWesMark(id);
                SessionLog.Event("mark", $"{id} wes {(ok ? "correct" : "incorrect")} attempt {Attempts} loop {t:F1}");
                if (ok)
                {
                    Marks[id] = Mark.Wes;
                    Notes.Add($"marked {Where[id]} as Wes", Notes.Kind.Mark, t);
                }
                else
                {
                    Ui.Toast("That doesn't sound like the voice in your sample. Compare them again.", 4f);
                    Ui.Blip(flow.uiSource, false);
                    Notes.Add($"{Where[id]} is not Wes (checked)", Notes.Kind.Mark, t);
                    Marks[id] = Mark.NotWes;
                }
                return;
            }
            SessionLog.Event("mark", $"{id} {m} loop {t:F1}");
            if (m == Mark.None) { Marks.Remove(id); return; }
            Marks[id] = m;
            Notes.Add($"marked {Where[id]} as {(m == Mark.Maybe ? "maybe Wes" : "not Wes")}", Notes.Kind.Mark, t);
        }

        void OnGUI()
        {
            if (flow == null || flow.state != GameFlow.State.Lounge) return;
            Ui.Canvas();
            GUI.depth = 5;
            if (Ui.Open == Ui.Overlay.Help) return;   // the help list is drawn behind this component
            if (ring == null) ring = MakeRing();
            // personal tags above people
            foreach (var kv in Marks)
            {
                if (!SpeechTimeline.Speakers.TryGetValue(kv.Key, out var tr)) continue;
                var p = Ui.WorldToCanvas(tr.position + new Vector3(0, 0, 0.55f));
                if (p == null) continue;
                string tag = kv.Value == Mark.Wes ? "WES" : kv.Value == Mark.Maybe ? "?" : "X";
                var r = new Rect(p.Value.x - 22, p.Value.y - 30, 44, 22);
                GUI.Box(r, tag, RetroStyle.Tag);
            }
            // ring + prompt for the person in front of the player
            if (Candidate != null && Ui.Open == Ui.Overlay.None && SpeechTimeline.Speakers.TryGetValue(Candidate, out var c))
            {
                var p = Ui.WorldToCanvas(c.position);
                if (p != null)
                {
                    float px = Ui.Cam != null ? 0.75f * Screen.height / (2f * Ui.Cam.orthographicSize) / Ui.Scale : 40f;
                    var old = GUI.color; GUI.color = new Color(1f, 0.75f, 0.35f, 0.8f);
                    GUI.DrawTexture(new Rect(p.Value.x - px, p.Value.y - px, 2 * px, 2 * px), ring);
                    GUI.color = old;
                }
                RetroStyle.KeyPrompt(new Rect(Ui.PlayCX - 150, Ui.H - Ui.BottomBar - 56, 300, 38), RetroStyle.Box, "M", "mark this person");
            }
            if (Ui.Open == Ui.Overlay.MarkMenu && menuFor != null) DrawMenu();
        }

        void DrawMenu()
        {
            Ui.Panel(480, 380, out var r);
            GUILayout.BeginArea(new Rect(r.x + 30, r.y + 30, r.width - 60, r.height - 50));
            GUILayout.Label("Mark this person", RetroStyle.Title);
            GUILayout.Label("Only \"This is Wes\" is checked. The others are just your own reminders.", RetroStyle.Small);
            GUILayout.Space(8);
            Mark? pick = null;
            if (GUILayout.Button("This is Wes", RetroStyle.Button, GUILayout.Height(44))) pick = Mark.Wes;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Maybe Wes (?)", RetroStyle.Button, GUILayout.Height(40))) pick = Mark.Maybe;
            if (GUILayout.Button("Not Wes (X)", RetroStyle.Button, GUILayout.Height(40))) pick = Mark.NotWes;
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Clear mark", RetroStyle.Button, GUILayout.Height(40))) pick = Mark.None;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Cancel (M / Esc)", RetroStyle.Button, GUILayout.Height(40))) Close();
            GUILayout.EndArea();
            Ui.EatMouse(r);
            if (pick != null) { Apply(menuFor, pick.Value); Close(); }
        }

        public void Close() { menuFor = null; if (Ui.Open == Ui.Overlay.MarkMenu) Ui.Open = Ui.Overlay.None; }

        static Texture2D MakeRing()
        {
            const int n = 96;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.9f) / 0.06f);
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return t;
        }
    }
}
