using System.Collections.Generic;
using UnityEngine;

namespace NoisyRoom
{
    /// Proximity speech bubbles and clue alerts.
    ///
    /// Bubbles: a small "..." bubble (no name, no text) over a character ONLY while they are talking
    /// AND the player stands within 2 m of them, fading over 0.2 s. Never on the gray fillers. They are
    /// proximity-gated, so they never help find Wes from across the room (docs/01-architecture,
    /// "Do not show who is talking"). Setting: pause menu "Speaker bubbles when close" (default on).
    ///
    /// Clue alerts (setting Off / Near / Full, default Near):
    ///   Near - while ANY tagged line plays (true clues, the staff's explanations AND the decoys / lures
    ///          of Theo, Frank, Dre and Priya, and June's "detective" line) and the player is within 3 m of
    ///          that speaker, a slowly pulsing "!" (< 1 Hz, no flashing) at the top of the screen with
    ///          "Something worth noting" and a tiny "!" over the speaker. Decoys fire too, so the alert is
    ///          truth-neutral: it never tells Wes apart.
    ///   Full - in addition, only AFTER Wes has been correctly marked, while Wes says one of his clue lines
    ///          anywhere in the room, a pointer at the screen edge toward him: "Wes is saying something important".
    /// While an alert shows, N starts a note pre-filled with the time. Alert shows are logged by tag category.
    /// Clue alerts change the difficulty: research sessions record the setting (logged at start).
    public class SpeakerBubbles : MonoBehaviour
    {
        public const float BubbleRadius = 2.0f, AlertRadius = 3.0f;
        public enum AlertMode { Off, Near, Full }
        static AlertMode? testMode;
        public static AlertMode Alerts
        {
            get => testMode ?? (Settings.IsTest ? AlertMode.Near : (AlertMode)Mathf.RoundToInt(Mathf.Clamp(PlayerPrefs.GetFloat("clue_alerts", 1f), 0, 2)));
            set { if (Settings.IsTest) testMode = value; else PlayerPrefs.SetFloat("clue_alerts", (int)value); }
        }
        public static SpeakerBubbles Instance { get; private set; }
        /// Is a clue alert showing right now (Near or Full)? N then starts a time-stamped note.
        public bool AlertShowing => nearAlpha > 0.05f || pointerOn;
        public string NearAlertSpeaker { get; private set; }
        public bool PointerOn => pointerOn;
        public int BubbleShows { get; private set; }

        readonly Dictionary<string, float> alpha = new Dictionary<string, float>();
        readonly HashSet<string> wasOn = new HashSet<string>();
        float nearAlpha; bool pointerOn; string lastAlertKey;
        GameFlow flow;

        void Awake() { Instance = this; flow = GetComponent<GameFlow>(); }

        void Start() => SessionLog.Event("setting", $"clue_alerts {Alerts}; speaker_bubbles {Settings.SpeakerBubbles}");

        void Update()
        {
            var clock = SceneClock.Instance;
            bool live = flow != null && flow.state == GameFlow.State.Lounge && clock != null && clock.Started && !clock.Paused;
            double t = live ? clock.LoopTime : 0;
            float step = Time.unscaledDeltaTime / 0.2f;
            string near = null; string nearTag = null; float nearD = float.MaxValue;
            pointerOn = false;
            foreach (var kv in SpeechTimeline.Speakers)
            {
                SpeechTimeline.Line line = default;
                bool talking = live && SpeechTimeline.Current(kv.Key, t, out line);
                SpeechTimeline.Relative(flow.player, kv.Value, out float d, out _);
                bool on = talking && Settings.SpeakerBubbles && d <= BubbleRadius;
                alpha.TryGetValue(kv.Key, out float a);
                alpha[kv.Key] = Mathf.MoveTowards(a, on ? 1f : 0f, step);
                if (on && !wasOn.Contains(kv.Key)) BubbleShows++;
                if (on) wasOn.Add(kv.Key); else wasOn.Remove(kv.Key);
                if (talking && line.tag != null && Alerts != AlertMode.Off)
                {
                    if (d <= AlertRadius && d < nearD) { near = kv.Key; nearTag = line.tag; nearD = d; }
                    if (Alerts == AlertMode.Full && kv.Key == SpeechTimeline.Wes && line.tag.StartsWith("clue:")
                        && Objectives.Instance != null && Objectives.Instance.WesIdentified) pointerOn = true;
                }
            }
            NearAlertSpeaker = near;
            nearAlpha = Mathf.MoveTowards(nearAlpha, near != null ? 1f : 0f, step);
            string key = near != null ? $"near {Category(nearTag)}" : pointerOn ? "full wes" : null;
            if (key != null && key != lastAlertKey) SessionLog.Event("clue_alert", key);
            lastAlertKey = key;
        }

        /// "clue:where" -> "clue", "lure:colour" -> "lure"... (the category only, as logged).
        static string Category(string tag) => tag == null ? "" : tag.Split(':')[0];

        void OnDisable() => SessionLog.Event("bubbles", $"shown {BubbleShows} times");

        void OnGUI()
        {
            if (flow == null || flow.state != GameFlow.State.Lounge) return;
            Ui.Canvas();
            GUI.depth = 6;
            if (Ui.Open == Ui.Overlay.Help) return;   // the help list is drawn behind this component
            var old = GUI.color;
            foreach (var kv in alpha)
            {
                if (kv.Value <= 0.01f || !SpeechTimeline.Speakers.TryGetValue(kv.Key, out var tr)) continue;
                var p = Ui.WorldToCanvas(tr.position + new Vector3(0.35f, 0, 0.45f));
                if (p == null) continue;
                GUI.color = new Color(1, 1, 1, kv.Value);
                GUI.Box(new Rect(p.Value.x - 4, p.Value.y - 26, 46, 26), "...", RetroStyle.Bubble);
            }
            // clue alerts
            if (nearAlpha > 0.01f)
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 1.6f);   // 0.8 Hz, gentle
                GUI.color = new Color(1, 1, 1, nearAlpha * pulse);
                RetroStyle.KeyPrompt(new Rect(Ui.PlayCX - 220, Ui.TopBar + 6, 440, 40), RetroStyle.Alert, "N", "note", "!  Something worth noting");
                if (NearAlertSpeaker != null && SpeechTimeline.Speakers.TryGetValue(NearAlertSpeaker, out var tr))
                {
                    var p = Ui.WorldToCanvas(tr.position + new Vector3(-0.35f, 0, 0.45f));
                    if (p != null) GUI.Box(new Rect(p.Value.x - 18, p.Value.y - 34, 36, 32), "!", RetroStyle.Alert);
                }
            }
            if (pointerOn && SpeechTimeline.Speakers.TryGetValue(SpeechTimeline.Wes, out var wes))
            {
                GUI.color = Color.white;
                var p = Ui.WorldToCanvas(wes.position) ?? new Vector2(Ui.PlayCX, Ui.H / 2);
                // clamp to the playfield edge
                var c = new Vector2(Ui.PlayCX, Ui.H / 2);
                var dir = p - c;
                float sx = (Ui.W - Ui.PanelWidth) / 2 - 150, sy = Ui.H / 2 - Ui.BottomBar - 40;
                float k = Mathf.Min(1f, Mathf.Min(sx / Mathf.Max(1e-3f, Mathf.Abs(dir.x)), sy / Mathf.Max(1e-3f, Mathf.Abs(dir.y))));
                var at = c + dir * k;
                GUI.Box(new Rect(at.x - 200, at.y - 20, 400, 40), (dir.x >= 0 ? "Wes is saying something important  >" : "<  Wes is saying something important"), RetroStyle.Alert);
            }
            GUI.color = old;
        }
    }
}
