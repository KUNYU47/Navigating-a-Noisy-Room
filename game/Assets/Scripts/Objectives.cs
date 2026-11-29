using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NoisyRoom
{
    /// Mission objectives (drawn at the top of the left side panel), unlocked step by step:
    ///   1  Listen to Wes's voice sample (both reference clips played to the end once)
    ///   2  Identify Wes by his voice and mark him (M) - only a correct mark completes it
    ///   3  Hear Wes's three clues (where / when / colour)          - exists only after 2
    ///   4  Find who can explain Wes's clues (where / when / colour) - exists after one tick of 3
    ///   5  Answer the case board (E at the board)
    /// A sub-tick of 3/4 needs the line to play while the player is within 3 m of the speaker and facing
    /// within 75 degrees (lines from script/cues.csv tags via SpeechTimeline). Objective 3 cannot exist
    /// before Wes is identified, otherwise its ticks would reveal who Wes is. Nothing here names a
    /// speaker other than Wes, and no text gives an answer.
    public class Objectives : MonoBehaviour
    {
        public static Objectives Instance { get; private set; }
        public const float HearRadius = 3f, HearAngle = 75f;

        public bool SampleHeard { get; private set; }
        public bool WesIdentified { get; private set; }
        public int WrongMarks { get; private set; }
        public readonly HashSet<string> ClueHeard = new HashSet<string>();     // where / when / colour from Wes
        public readonly HashSet<string> DecodeHeard = new HashSet<string>();   // where / when / colour from the staff
        public int BoardScore = -1;
        public bool Solved => BoardScore == 3;
        readonly bool[] refHeard = new bool[2];
        static readonly string[] Parts = { "where", "when", "colour" };

        GameFlow flow;

        void Awake() { Instance = this; flow = GetComponent<GameFlow>(); }

        /// Called by GameFlow's reference player when clip i has played to its end.
        public void ReferenceClipFinished(int i)
        {
            if (i < 0 || i >= refHeard.Length) return;
            refHeard[i] = true;
            if (!SampleHeard && refHeard.All(x => x)) { SampleHeard = true; Done("1 sample heard", "Objective done: you know Wes's voice."); }
        }

        /// Called by Marking when the player marks someone as Wes.
        public bool CheckWesMark(string speakerId)
        {
            bool ok = speakerId == SpeechTimeline.Wes;
            if (ok && !WesIdentified) { WesIdentified = true; Done("2 Wes identified", "That's him. Now listen to what he knows."); }
            else if (!ok) WrongMarks++;
            return ok;
        }

        public void BoardSubmitted(int score)
        {
            bool was = Solved;
            BoardScore = score;
            if (!was && Solved) Done("5 case board", "Case board: all three answers are right.");
        }

        void Done(string what, string toast)
        {
            var clock = SceneClock.Instance;
            SessionLog.Event("objective", $"{what} at loop {(clock != null && clock.Started ? clock.LoopTime : 0):F1}");
            Ui.Toast(toast, 3.5f);
            Ui.Blip(flow != null ? flow.uiSource : null);
        }

        void Update()
        {
            if (flow == null || flow.state != GameFlow.State.Lounge || !WesIdentified) return;
            var clock = SceneClock.Instance;
            if (clock == null || !clock.Started || clock.Paused) return;
            double t = clock.LoopTime;
            // 3: Wes's own clue lines
            Hear(SpeechTimeline.Wes, t, "clue:", ClueHeard, "3 Wes's clue");
            // 4: the staff who explain them (only once at least one of Wes's clues is heard)
            if (ClueHeard.Count > 0)
                foreach (var id in new[] { "BAR", "COA", "BNC" })
                    Hear(id, t, "decode:", DecodeHeard, "4 explained");
        }

        void Hear(string id, double t, string prefix, HashSet<string> set, string what)
        {
            if (!SpeechTimeline.Current(id, t, out var line) || line.tag == null || !line.tag.StartsWith(prefix)) return;
            string part = line.tag.Substring(prefix.Length);
            if (set.Contains(part) || !SpeechTimeline.Speakers.TryGetValue(id, out var tr)) return;
            SpeechTimeline.Relative(flow.player, tr, out float d, out float a);
            if (d > HearRadius || a > HearAngle) return;
            set.Add(part);
            string label = part == "colour" ? "COLOUR" : part.ToUpperInvariant();
            Done($"{what} {part}", prefix == "clue:" ? $"You heard Wes's clue about {label}." : $"Someone explained the {label} clue.");
        }

        /// The checklist as (text, done, indent) rows for the side panel; only unlocked objectives.
        public IEnumerable<(string text, bool done, bool sub)> Rows()
        {
            yield return ("Listen to Wes's voice sample (Tab, Play)", SampleHeard, false);
            yield return ("Identify Wes by his voice and mark him (M)" + (WrongMarks > 0 ? $"  - wrong marks: {WrongMarks}" : ""), WesIdentified, false);
            if (WesIdentified)
            {
                yield return ("Hear Wes's three clues", ClueHeard.Count == 3, false);
                foreach (var p in Parts) yield return (Label(p), ClueHeard.Contains(p), true);
            }
            if (ClueHeard.Count > 0)
            {
                yield return ("Find who can explain Wes's clues", DecodeHeard.Count == 3, false);
                foreach (var p in Parts) yield return (Label(p), DecodeHeard.Contains(p), true);
            }
            yield return ("Answer the case board (E at the board)" + (BoardScore >= 0 ? $"  - last: {BoardScore}/3" : ""), Solved, false);
        }

        static string Label(string p) => p == "where" ? "where" : p == "when" ? "when" : "colour";
    }
}
