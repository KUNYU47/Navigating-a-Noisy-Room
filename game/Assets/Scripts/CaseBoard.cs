using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NoisyRoom
{
    /// The case board by the entrance (E within 1.6 m): three questions with shuffled options, Submit,
    /// last score. 3/3 solves the case (GameFlow -> Solved).
    public class CaseBoard : MonoBehaviour
    {
        public class Question { public string text; public string[] options; public string correct; public int picked = -1; }
        public readonly List<Question> Questions = new List<Question>
        {
            new Question { text = "Where is the case now?", correct = "Stockroom by the fire exit",
                           options = new[] { "Stockroom by the fire exit", "DJ booth", "Coat check", "Kitchen" } },
            new Question { text = "When was it moved?", correct = "1:30 AM",
                           options = new[] { "1:30 AM", "Midnight", "2:15 AM", "1:00 AM" } },
            new Question { text = "What colour is the case?", correct = "Blue",
                           options = new[] { "Blue", "Red", "Green", "Yellow" } },
        };
        public int Attempts { get; private set; }
        public int LastScore { get; private set; } = -1;
        public float Reach = 1.6f;
        GameFlow flow;

        void Awake()
        {
            flow = GetComponent<GameFlow>();
            foreach (var q in Questions) q.options = q.options.OrderBy(_ => Random.value).ToArray();   // once per session
        }

        public bool Near()
        {
            if (flow == null || flow.caseBoard == null) return false;
            var a = flow.player.transform.position; var b = flow.caseBoard.position;
            a.y = b.y = 0;
            return Vector3.Distance(a, b) <= Reach;
        }

        public void Reset() { foreach (var q in Questions) q.picked = -1; LastScore = -1; Attempts = 0; }

        public void Submit()
        {
            Attempts++;
            LastScore = Questions.Count(q => q.picked >= 0 && q.options[q.picked] == q.correct);
            SessionLog.Event("answer", $"attempt {Attempts}; " + string.Join("; ", Questions.Select(q => q.picked >= 0 ? q.options[q.picked] : "-")) + $"; score {LastScore}");
            Objectives.Instance?.BoardSubmitted(LastScore);
            if (LastScore == 3) flow.CaseSolved();
            else Ui.Blip(flow.uiSource, false);
        }

        void OnGUI()
        {
            if (Ui.Open != Ui.Overlay.Board) return;
            Ui.Canvas();
            GUI.depth = 3;
            Ui.Panel(1000, 560, out var r);
            GUILayout.BeginArea(new Rect(r.x + RetroStyle.Pad, r.y + RetroStyle.Pad, r.width - 2 * RetroStyle.Pad, r.height - 2 * RetroStyle.Pad));
            GUILayout.Label("Case board", RetroStyle.Title);
            foreach (var q in Questions)
            {
                GUILayout.Space(RetroStyle.S2);
                GUILayout.Label(q.text, RetroStyle.Heading2);
                var labels = q.options.Select((o, i) => i == q.picked ? "> " + o + " <" : o).ToArray();   // not colour alone
                q.picked = GUILayout.SelectionGrid(q.picked, labels, 4, RetroStyle.Choice, GUILayout.Height(52));
            }
            GUILayout.Space(RetroStyle.S3);
            GUILayout.Label(LastScore >= 0 ? $"Last submission: {LastScore} of 3 correct." : " ", RetroStyle.Body);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (RetroStyle.Btn("Submit", RetroStyle.Button, Questions.All(q => q.picked >= 0), GUILayout.Height(RetroStyle.ButtonH))) Submit();
            GUILayout.Space(RetroStyle.Gap);
            if (GUILayout.Button("Back to the lounge (E)", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH))) Ui.Open = Ui.Overlay.None;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            Ui.EatMouse(r);
        }
    }
}
