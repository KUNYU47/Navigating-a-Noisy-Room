using UnityEngine;

namespace NoisyRoom
{
    /// Notebook (Tab): Wes's voice sample with Play / Stop (opening the notebook is silent and does not
    /// turn the room down; only playing the sample ducks the room, by Settings.DuckDb), the three
    /// questions, hints, and the notes read-only (they are edited in the left side panel). Closing the
    /// notebook stops the sample.
    public class NotebookUI : MonoBehaviour
    {
        GameFlow flow;
        Vector2 scroll;
        void Awake() => flow = GetComponent<GameFlow>();

        void OnGUI()
        {
            if (Ui.Open != Ui.Overlay.Notebook || flow == null) return;
            Ui.Canvas();
            GUI.depth = 3;
            Ui.Panel(900, 680, out var r);
            float inner = r.width - 2 * RetroStyle.Pad;
            GUILayout.BeginArea(new Rect(r.x + RetroStyle.Pad, r.y + RetroStyle.Pad, inner, r.height - 2 * RetroStyle.Pad));
            GUILayout.Label("Notebook", RetroStyle.Title);
            GUILayout.Label("Wes's voice sample", RetroStyle.Heading2);
            GUILayout.Label("Two short recordings of Wes. The room is turned down while they play. Both have to play to the end once for your first objective.", RetroStyle.Paragraph);
            GUILayout.BeginHorizontal();
            bool playing = flow.ReferencePlaying;
            if (GUILayout.Button(playing ? "Playing..." : "Play Wes's voice", RetroStyle.Button, GUILayout.Width(260), GUILayout.Height(RetroStyle.ButtonH)) && !playing) flow.PlayReference();
            GUILayout.Space(RetroStyle.Gap);
            if (RetroStyle.Btn("Stop", RetroStyle.Button, playing, GUILayout.Width(120), GUILayout.Height(RetroStyle.ButtonH))) flow.StopReference();
            GUILayout.EndHorizontal();
            GUILayout.Space(RetroStyle.S3);
            GUILayout.Label("To find out", RetroStyle.Heading2);
            GUILayout.Label("1. Where is the case now?\n2. When was it moved?\n3. What colour is it?", RetroStyle.Body);
            if (flow.Hint1Shown) GUILayout.Label("Hint: " + GameFlow.Hint1, RetroStyle.Paragraph);
            if (flow.Hint2Shown) GUILayout.Label("Hint: " + GameFlow.Hint2, RetroStyle.Paragraph);
            GUILayout.Space(RetroStyle.S3);
            GUILayout.Label($"Your notes ({Notes.Lines.Count}) - edit them in the left panel. Click a time to jump there.", RetroStyle.Small);
            RetroStyle.KeyRow("N", "type a note", 0, RetroStyle.Small);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            foreach (var l in Notes.Lines)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Ui.Fmt(l.t), RetroStyle.LineButton, GUILayout.Width(56), GUILayout.Height(26))) Ui.JumpTo(l.t, "notebook");
                GUILayout.Label(l.text, RetroStyle.Line, GUILayout.Width(inner - 90));
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Tips (H)", RetroStyle.Button, GUILayout.Width(160), GUILayout.Height(RetroStyle.ButtonH))) { flow.StopReference(); Ui.Open = Ui.Overlay.Tips; }
            GUILayout.Space(RetroStyle.Gap);
            if (GUILayout.Button("Close (Tab)", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH))) flow.CloseOverlay();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            Ui.EatMouse(r);
        }
    }
}
