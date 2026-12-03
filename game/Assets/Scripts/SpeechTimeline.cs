using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NoisyRoom
{
    /// Who is talking when, in loop time (0-300 s): Resources/speech_intervals.txt, written by
    /// tools/speech_intervals.py from script/cues.csv and the real clip lengths, checked against the stems.
    /// Used by the proximity speech bubbles, the objectives, clue alerts, audio glitches and crowd events.
    /// Speaker ids are the cue-sheet ids (WIT = Wes, MIA, DEC = Theo, JUN, BAR = Rosa, REG = Frank,
    /// BNC = Dre, COA = Priya). Nothing here is ever shown to the player directly.
    public static class SpeechTimeline
    {
        public struct Line { public string speaker; public float start, end; public string tag; }

        static Dictionary<string, List<Line>> lines;
        static Dictionary<string, Transform> speakers;
        public const string Wes = "WIT";

        static void Load()
        {
            if (lines != null) return;
            lines = new Dictionary<string, List<Line>>();
            var ta = Resources.Load<TextAsset>("speech_intervals");
            if (ta == null) { Debug.LogError("[SpeechTimeline] Resources/speech_intervals.txt missing"); return; }
            foreach (var raw in ta.text.Split('\n'))
            {
                var l = raw.Trim();
                if (l.Length == 0 || l.StartsWith("#")) continue;
                var p = l.Split(' ');
                var line = new Line
                {
                    speaker = p[0],
                    start = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture),
                    end = float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture),
                    tag = p.Length > 3 && p[3] != "-" ? p[3] : null,
                };
                if (!lines.TryGetValue(line.speaker, out var list)) lines[line.speaker] = list = new List<Line>();
                list.Add(line);
            }
        }

        /// The speaker objects in the scene ("Speakers/WIT_Wes" ...), found once per scene.
        public static IReadOnlyDictionary<string, Transform> Speakers
        {
            get
            {
                if (speakers == null || speakers.Values.Any(t => t == null))
                {
                    speakers = new Dictionary<string, Transform>();
                    var root = GameObject.Find("Speakers");
                    if (root != null)
                        foreach (Transform t in root.transform) speakers[t.name.Split('_')[0]] = t;
                }
                return speakers;
            }
        }

        public static IEnumerable<string> Ids { get { Load(); return lines.Keys; } }

        /// The line this speaker is saying at loop time t, if any.
        public static bool Current(string speaker, double t, out Line line)
        {
            Load();
            line = default;
            if (!lines.TryGetValue(speaker, out var list)) return false;
            float tt = (float)(((t % SceneClock.LoopSeconds) + SceneClock.LoopSeconds) % SceneClock.LoopSeconds);
            foreach (var l in list) if (tt >= l.start && tt < l.end) { line = l; return true; }
            return false;
        }

        public static bool Speaking(string speaker, double t) => Current(speaker, t, out _);

        /// Start times ("0:45 and 3:15") of a speaker's lines with this tag, for the recap on the solved screen.
        public static string Times(string speaker, string tag)
        {
            Load();
            if (!lines.TryGetValue(speaker, out var list)) return "";
            return string.Join(" and ", list.Where(l => l.tag == tag).OrderBy(l => l.start).Select(l => Ui.Fmt(l.start)));
        }

        /// Does any tagged line (clue, decoder, lure...) overlap [t0, t1]?
        public static bool AnyTagged(double t0, double t1)
        {
            Load();
            for (double t = t0; t <= t1; t += 0.05)
                foreach (var id in lines.Keys)
                    if (Current(id, t, out var l) && l.tag != null) return true;
            return false;
        }

        /// Is a tagged line spoken within `radius` metres of `pos` during [t0, t1]?
        public static bool TaggedNear(Vector3 pos, float radius, double t0, double t1)
        {
            Load();
            foreach (var kv in Speakers)
            {
                var d = kv.Value.position - pos; d.y = 0;
                if (d.magnitude > radius) continue;
                for (double t = t0; t <= t1; t += 0.05)
                    if (Current(kv.Key, t, out var l) && l.tag != null) return true;
            }
            return false;
        }

        /// Horizontal distance and angle off the player's facing (degrees) to a speaker.
        public static void Relative(PlayerMover player, Transform target, out float dist, out float angle)
        {
            var d = target.position - player.transform.position; d.y = 0;
            dist = d.magnitude;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            angle = Mathf.Abs(Mathf.DeltaAngle(player.FacingYaw, yaw));
        }
    }
}
