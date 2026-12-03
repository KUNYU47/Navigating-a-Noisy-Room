using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NoisyRoom
{
    /// Scaffolded tips (H). Each track goes from a general strategy to a narrower nudge, one step per
    /// request, and never states an answer. Steps with a time m:ss get "Jump m:ss" buttons (one second
    /// early, so the line is heard from its start; the player stays put). Times come from the cue sheet
    /// (script/cues.csv) and were checked against the stems (onsets within 0.1 s).
    public class TipsUI : MonoBehaviour
    {
        class TipTrack { public string title; public string[] steps; public int shown; public bool folded; }
        readonly List<TipTrack> tips = new List<TipTrack>
        {
            new TipTrack { title = "Finding Wes", steps = new[] {
                "Open the notebook (Tab) and press Play to hear Wes's voice. Describe it to yourself: how high or low is it, how smooth or rough, how fast? That ticks your first objective.",
                "Walk up to a conversation and turn to face it, so it sits in front of you instead of off to one side. Listen for a few seconds before you move on.",
                "One man in the middle of the room sounds a lot like Wes, but his voice is smooth and he talks fast. Wes is rougher and slower.",
                "Try the conversations along the walls, away from the centre of the lounge.",
                "Wes talks about a man he saw tonight around 0:16, and again around 1:03. Jump there with the timeline and listen at the conversations near the walls.",
                "When you are sure, face him from close by and press M, then \"This is Wes\". The objective only ticks if you picked the right voice.",
            } },
            new TipTrack { title = "Making sense of Wes's clues", steps = new[] {
                "Wes never says an answer straight out. Once you have marked him, stay close and face him: the objectives tick each clue you hear. Missed one? Step back with the timeline (, and .).",
                "Each of his clues points to something only the people who work here would know.",
                "Who works in this club? Find the staff at the bar and by the entrance, and listen to what they say about tonight.",
                "Match each clue to one member of staff: one clue is a person's name, one is a moment in the night, and one is something the door staff hand out.",
                // Wes's clue lines (cue sheet anchors): where 0:45 / 3:15, when 1:35 / 4:05, colour 2:25 / 4:42
                "Wes's clue about WHERE the case went comes at about 0:45, and again at about 3:15.",
                "His clue about WHEN it was moved comes at about 1:35, and again at about 4:05.",
                "His clue about its COLOUR comes at about 2:25, and again at about 4:42.",
                // staff lines about tonight (bar: p3_bar 1:22 where, 2:52 when; entrance: p4_bnc 1:50 colour, p4_coa 3:28 when)
                "The staff talk about tonight's details around 1:22 and 2:52 (at the bar) and around 1:50 and 3:28 (by the entrance).",
            } },
            new TipTrack { title = "Checking your answers", steps = new[] {
                "For each answer on the case board, ask yourself: whose voice did I hear it from?",
                "Did it come from Wes himself, or from someone who only sounds like him?",
                "Names that sound alike are easy to mix up. Check that the name you followed is exactly the one Wes said.",
                "Some staff talk about other nights, other guests or other things, like taxis. Keep only the detail that fits what Wes saw tonight.",
            } },
        };
        public int Used => tips.Sum(t => t.shown);
        static readonly System.Text.RegularExpressions.Regex Stamp = new System.Text.RegularExpressions.Regex(@"\b(\d):(\d\d)\b");
        Vector2 scroll;

        public void ShowAll(bool all) { foreach (var t in tips) t.shown = all ? t.steps.Length : 0; }
        public void FoldAll(bool folded) { foreach (var t in tips) t.folded = folded; }

        void OnGUI()
        {
            if (Ui.Open != Ui.Overlay.Tips) return;
            Ui.Canvas();
            GUI.depth = 3;
            Ui.Panel(1000, 700, out var r);
            float inner = r.width - 2 * RetroStyle.Pad;
            GUILayout.BeginArea(new Rect(r.x + RetroStyle.Pad, r.y + RetroStyle.Pad, inner, r.height - 2 * RetroStyle.Pad));
            GUILayout.Label("Tips", RetroStyle.Title);
            GUILayout.Label("Ask for one step at a time. Each step narrows things down a little; none of them gives an answer away.", RetroStyle.Small);
            GUILayout.Space(RetroStyle.S2);
            scroll = GUILayout.BeginScrollView(scroll);
            float textBase = inner - 40;
            foreach (var t in tips)
            {
                GUILayout.Space(RetroStyle.S2);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{t.title}  ({t.shown}/{t.steps.Length})", RetroStyle.Heading2, GUILayout.Width(inner - 320));
                GUILayout.FlexibleSpace();
                // hides / shows the steps revealed so far (nothing to fold before the first step)
                if (RetroStyle.Btn(t.folded ? "Open" : "Fold", RetroStyle.ButtonSmall, t.shown > 0, GUILayout.Width(84), GUILayout.Height(RetroStyle.ButtonH)))
                    t.folded = !t.folded;
                GUILayout.Space(RetroStyle.Gap);
                if (RetroStyle.Btn(t.shown == 0 ? "First step" : "Next step", RetroStyle.Button, t.shown < t.steps.Length, GUILayout.Width(170), GUILayout.Height(RetroStyle.ButtonH)))
                {
                    t.shown++;
                    t.folded = false;
                    SessionLog.Event("tip", $"{t.title} step {t.shown}");
                }
                GUILayout.EndHorizontal();
                for (int i = 0; i < t.shown && !t.folded; i++)
                {
                    var stamps = Stamp.Matches(t.steps[i]);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{i + 1}.", RetroStyle.Body, GUILayout.Width(28));
                    GUILayout.Label(t.steps[i], RetroStyle.Paragraph, GUILayout.Width(textBase - 28 - stamps.Count * 116));
                    foreach (System.Text.RegularExpressions.Match mt in stamps)
                    {
                        double at = int.Parse(mt.Groups[1].Value) * 60 + int.Parse(mt.Groups[2].Value);
                        if (GUILayout.Button("Jump " + mt.Value, RetroStyle.ButtonSmall, GUILayout.Width(108), GUILayout.Height(RetroStyle.ButtonH)))
                            Ui.JumpTo(System.Math.Max(0, at - 1), $"tip {t.title} step {i + 1}");
                    }
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndScrollView();
            GUILayout.Space(RetroStyle.S2);
            if (GUILayout.Button("Close (H)", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH))) Ui.Open = Ui.Overlay.None;
            GUILayout.EndArea();
            Ui.EatMouse(r);
        }
    }
}
