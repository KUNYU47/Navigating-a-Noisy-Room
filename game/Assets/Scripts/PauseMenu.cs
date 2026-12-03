using UnityEngine;

namespace NoisyRoom
{
    /// Pause menu (Esc): the conversations stop and resume from the same moment. Settings (all remembered,
    /// see Settings): master / voices / music volume, how much Wes's sample ducks the room, CRT strength and
    /// distortion, audio glitches, UI scale, speaker bubbles, clue alerts; plus restart the lounge, replay the
    /// headphone check and quit. Scrolls when the screen is short.
    public class PauseMenu : MonoBehaviour
    {
        GameFlow flow;
        Vector2 scroll;
        static readonly float[] Ducks = { 0f, -6f, -12f };
        static readonly float[] Scales = { 0.9f, 1f, 1.15f, 1.3f };
        void Awake() => flow = GetComponent<GameFlow>();

        void OnGUI()
        {
            if (Ui.Open != Ui.Overlay.Pause || flow == null) return;
            Ui.Canvas();
            GUI.depth = 1;
            Ui.Panel(680, 780, out var r);
            float inner = r.width - 2 * RetroStyle.Pad;
            GUILayout.BeginArea(new Rect(r.x + RetroStyle.Pad, r.y + RetroStyle.Pad, inner, r.height - 2 * RetroStyle.Pad));
            GUILayout.Label("Paused", RetroStyle.Title);
            GUILayout.Label("The conversations are stopped and carry on from here when you resume.", RetroStyle.Small);
            GUILayout.Space(RetroStyle.S2);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            float w = inner - 24;

            GUILayout.Label("Sound", RetroStyle.Heading2);
            float mv = Settings.MasterVolume;
            float nmv = Mathf.Round(RetroStyle.Slider("Master volume", mv, 0f, 1f, $"{Mathf.RoundToInt(mv * 100),3} %", w) * 20f) / 20f;
            if (nmv != mv) { Settings.MasterVolume = nmv; AudioListener.volume = nmv; SessionLog.Event("master_volume", $"{nmv:F2}"); }
            float vdb = Settings.VoicesDb;
            float nv = Mathf.Round(RetroStyle.Slider("Voices", vdb, -24f, 6f, $"{vdb,3:+0;-0;0} dB", w));
            if (nv != vdb) { Settings.VoicesDb = nv; SessionLog.Event("voices_db", $"{nv:F0}"); }
            float db = Mathf.Round(RetroStyle.Slider("Dance-floor music", flow.MusicDb, -24f, 10f, $"{flow.MusicDb,3:+0;-0;0} dB", w));
            if (db != flow.MusicDb) flow.MusicDb = db;
            float g = Settings.AudioGlitches;
            float ng = Mathf.Round(RetroStyle.Slider("Audio glitches (tape)", g, 0f, 1f, g <= 0 ? "off" : $"{Mathf.RoundToInt(g * 100),3} %", w) * 20f) / 20f;
            if (ng != g) { Settings.AudioGlitches = ng; SessionLog.Event("audio_glitches", $"{ng:F2}"); }
            GUILayout.Label("Room volume while Wes's sample plays", RetroStyle.Body);
            int di = System.Array.IndexOf(Ducks, Settings.DuckDb); if (di < 0) di = 1;
            int ndi = GUILayout.SelectionGrid(di, new[] { "0 dB", "-6 dB", "-12 dB" }, 3, RetroStyle.Choice, GUILayout.Height(RetroStyle.ButtonH), GUILayout.Width(w));
            if (ndi != di) { Settings.DuckDb = Ducks[ndi]; SessionLog.Event("duck_db", $"{Ducks[ndi]:F0}"); }
            GUILayout.Space(RetroStyle.Gap);
            if (GUILayout.Button("Reset sound to defaults", RetroStyle.ButtonSmall, GUILayout.Width(300), GUILayout.Height(RetroStyle.ButtonH)))
            {
                Settings.ResetSound(); AudioListener.volume = Settings.MasterVolume; flow.MusicDb = Settings.MusicDb;
                SessionLog.Event("sound", "reset to defaults");
            }
            GUILayout.Space(RetroStyle.S3);

            GUILayout.Label("Screen", RetroStyle.Heading2);
            float crt = Mathf.Round(RetroStyle.Slider("CRT screen effect", CrtEffect.Strength, 0f, 1f, $"{Mathf.RoundToInt(CrtEffect.Strength * 100),3} %", w) * 20f) / 20f;
            if (crt != CrtEffect.Strength) { CrtEffect.Strength = crt; SessionLog.Event("crt", $"{crt:F2}"); }
            float dis = Mathf.Round(RetroStyle.Slider("CRT distortion", CrtEffect.Distortion, 0f, 1f, $"{Mathf.RoundToInt(CrtEffect.Distortion * 100),3} %", w) * 20f) / 20f;
            if (dis != CrtEffect.Distortion) { CrtEffect.Distortion = dis; SessionLog.Event("crt_distortion", $"{dis:F2}"); }
            GUILayout.Label("Text size", RetroStyle.Body);
            int si = System.Array.IndexOf(Scales, Settings.UiScale); if (si < 0) si = 1;
            int nsi = GUILayout.SelectionGrid(si, new[] { "90 %", "100 %", "115 %", "130 %" }, 4, RetroStyle.Choice, GUILayout.Height(RetroStyle.ButtonH), GUILayout.Width(w));
            if (nsi != si) { Settings.UiScale = Scales[nsi]; SessionLog.Event("ui_scale", $"{Scales[nsi]:F2}"); }
            GUILayout.Space(RetroStyle.S3);

            GUILayout.Label("Help while you play", RetroStyle.Heading2);
            bool bub = GUILayout.Toggle(Settings.SpeakerBubbles, "  Speaker bubbles when close (within 2 m)", RetroStyle.Toggle);
            if (bub != Settings.SpeakerBubbles) { Settings.SpeakerBubbles = bub; SessionLog.Event("speaker_bubbles", bub ? "on" : "off"); }
            GUILayout.Label("Clue alerts (\"Something worth noting\" near a speaker)", RetroStyle.Body);
            int am = (int)SpeakerBubbles.Alerts;
            int nam = GUILayout.SelectionGrid(am, new[] { "Off", "Near", "Full" }, 3, RetroStyle.Choice, GUILayout.Height(RetroStyle.ButtonH), GUILayout.Width(w));
            if (nam != am) { SpeakerBubbles.Alerts = (SpeakerBubbles.AlertMode)nam; SessionLog.Event("clue_alerts", ((SpeakerBubbles.AlertMode)nam).ToString()); }
            GUILayout.Label("Near: also fires for misleading lines. Full: after you have found Wes, also points to him when he says something important.", RetroStyle.Small);
            GUILayout.EndScrollView();

            GUILayout.Space(RetroStyle.S2);
            if (GUILayout.Button("Resume (Esc)", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH))) flow.SetPaused(false);
            GUILayout.Space(RetroStyle.Gap);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restart the lounge", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH))) flow.RestartLounge();
            GUILayout.Space(RetroStyle.Gap);
            if (GUILayout.Button("Headphone check", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH))) flow.ReplayHeadphoneCheck();
            GUILayout.Space(RetroStyle.Gap);
            if (GUILayout.Button("Quit", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH))) { Settings.Save(); Application.Quit(); }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            Ui.EatMouse(r);
        }
    }
}
