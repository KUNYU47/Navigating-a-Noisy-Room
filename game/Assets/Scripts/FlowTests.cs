using System.Collections;
using System.Linq;
using UnityEngine;

namespace NoisyRoom
{
    /// Automated play-throughs (part of GameFlow).
    ///   -flowtest <dir>  drives the whole game like a player and logs [FlowTest] checks + screenshots
    ///   -uitest <dir>    opens every screen at several resolutions and UI scales and saves screenshots
    public partial class GameFlow
    {
        void StartTests()
        {
            var args = System.Environment.GetCommandLineArgs();
            int ft = System.Array.IndexOf(args, "-flowtest");
            if (ft >= 0) StartCoroutine(FlowTest(ft + 1 < args.Length ? args[ft + 1] : "flowtest"));
            int ut = System.Array.IndexOf(args, "-uitest");
            if (ut >= 0) StartCoroutine(UiTest(ut + 1 < args.Length ? args[ut + 1] : "uitest"));
        }

        int shot;
        IEnumerator Shot(string dir, string name, float wait = 0.8f)
        {
            yield return new WaitForSecondsRealtime(wait);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"{++shot:00}_{name}.png"));
            yield return new WaitForSecondsRealtime(0.4f);
        }

        void Place(float x, float y, float tx, float ty)
        {
            var target = new Vector3(tx, 0, -ty);
            var p = new Vector3(x, player.transform.position.y, -y);
            var d = target - p;
            player.Teleport(p, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        }

        static void Check(string what, bool ok) => Debug.Log($"[FlowTest] {what}: {(ok ? "PASS" : "FAIL")}");

        IEnumerator FlowTest(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            yield return Shot(dir, "headphones");
            AnswerTone(!hpLeft);                       // wrong on purpose: must reset
            Check($"wrong ear resets (trial {hpTrial}, message shown)", hpTrial == 0 && hpMessage.Length > 0);
            AnswerTone(hpLeft); AnswerTone(hpLeft);
            Check("two correct ears -> briefing", state == State.Briefing);
            Check("briefing does not play the sample by itself", !ReferencePlaying);
            yield return Shot(dir, "briefing");
            EnterLounge();
            yield return new WaitForSecondsRealtime(1.5f);

            // ---- notebook opens silently; Play / Stop; full play ticks objective 1 ----
            Toggle(Ui.Overlay.Notebook);
            yield return new WaitForSecondsRealtime(0.6f);
            Check($"notebook opens silently (sample playing {ReferencePlaying}, room {RoomDb:F1} dB)", !ReferencePlaying && Mathf.Abs(RoomDb) < 0.5f);
            yield return Shot(dir, "notebook");
            PlayReference();
            yield return new WaitForSecondsRealtime(0.8f);
            Check($"Play ducks the room to {Settings.DuckDb} dB (room {RoomDb:F1})", ReferencePlaying && Mathf.Abs(RoomDb - Settings.DuckDb) < 1f);
            StopReference();
            yield return new WaitForSecondsRealtime(0.8f);
            Check($"Stop stops the sample (room back to {RoomDb:F1} dB)", !ReferencePlaying && RoomDb > -1f);
            PlayReference();
            float len = referenceClips.Where(c => c != null).Sum(c => c.length) + 2f;
            yield return new WaitForSecondsRealtime(len);
            var obj = Objectives.Instance;
            Check("objective 1 ticks after both clips played", obj.SampleHeard);
            CloseOverlay();
            Check("objectives 3 and 4 do not exist before Wes is marked", !obj.Rows().Any(r => r.text.StartsWith("Hear Wes") || r.text.StartsWith("Find who")));

            // ---- clue alerts: Near fires on a lure line too; Full never points at Wes before he is marked ----
            SpeakerBubbles.Alerts = SpeakerBubbles.AlertMode.Near;
            Place(8.0f, 6.4f, 8.0f, 5.0f);                    // 1.4 m south of Theo, facing him
            Ui.JumpTo(29.6, "flowtest");                       // Theo's lure line at 0:30
            yield return new WaitForSecondsRealtime(1.4f);
            var sb = SpeakerBubbles.Instance;
            Check($"Near alert fires on Theo's lure line (speaker {sb.NearAlertSpeaker})", sb.NearAlertSpeaker == "DEC" && sb.AlertShowing);
            yield return Shot(dir, "alert_and_bubble_near_theo", 0.2f);
            SpeakerBubbles.Alerts = SpeakerBubbles.AlertMode.Full;
            Place(6f, 9f, 7.4f, 9.9f);                         // far from Wes
            Ui.JumpTo(44.6, "flowtest");                       // Wes's clue line at 0:45
            yield return new WaitForSecondsRealtime(1.4f);
            Check("Full does not point at Wes before he is marked", !sb.PointerOn);

            // ---- marking: a wrong mark on Theo, then the right one on Wes ----
            Place(8.0f, 6.4f, 8.0f, 5.0f);
            yield return new WaitForSecondsRealtime(0.3f);
            var mk = Marking.Instance;
            Check($"mark candidate in front of Theo ({mk.Candidate})", mk.Candidate == "DEC");
            mk.Apply(mk.Candidate, Marking.Mark.Wes);
            Check($"wrong mark rejected (wrong marks {obj.WrongMarks})", !obj.WesIdentified && obj.WrongMarks == 1);
            Place(13.4f, 4.0f, 14.8f, 4.0f);                   // 1.4 m west of Wes, facing him
            Ui.JumpTo(40, "flowtest");
            yield return new WaitForSecondsRealtime(0.4f);
            Check($"mark candidate in front of Wes ({mk.Candidate})", mk.Candidate == "WIT");
            yield return Shot(dir, "mark_prompt_and_objectives", 0.3f);
            mk.OpenMenu();
            yield return Shot(dir, "mark_menu", 0.3f);
            mk.Apply("WIT", Marking.Mark.Wes); mk.Close();
            Check("correct mark identifies Wes", obj.WesIdentified);
            Check("objective 3 exists after Wes is marked", obj.Rows().Any(r => r.text.StartsWith("Hear Wes")));

            // ---- objective 3 ticks near Wes during his WHERE clue; Near alert fires on it too ----
            SpeakerBubbles.Alerts = SpeakerBubbles.AlertMode.Near;
            Ui.JumpTo(44.6, "flowtest");
            yield return new WaitForSecondsRealtime(2.0f);
            Check($"objective 3 ticks WHERE near Wes ({string.Join(",", obj.ClueHeard)})", obj.ClueHeard.Contains("where"));
            Check($"Near alert fires on Wes's clue line ({sb.NearAlertSpeaker})", sb.NearAlertSpeaker == "WIT");
            Check("objective 4 exists after one clue", obj.Rows().Any(r => r.text.StartsWith("Find who")));
            yield return Shot(dir, "objectives_after_clue", 0.2f);
            SpeakerBubbles.Alerts = SpeakerBubbles.AlertMode.Full;
            Place(6f, 9f, 7.4f, 9.9f);
            Ui.JumpTo(94.6, "flowtest");                       // Wes's WHEN clue at 1:35, player far away
            yield return new WaitForSecondsRealtime(1.4f);
            Check("Full points at Wes after he is marked", sb.PointerOn);
            yield return Shot(dir, "full_pointer", 0.2f);
            SpeakerBubbles.Alerts = SpeakerBubbles.AlertMode.Near;

            // ---- notes: two typed notes, a bookmark, a timestamp jump ----
            SidePanel.Instance.TypeNote("Rough slow voice in the right booth");
            Ui.JumpTo(120, "flowtest");
            yield return new WaitForSecondsRealtime(0.3f);
            SidePanel.Instance.TypeNote("Staff at the bar mention the fire exit?");
            Notes.Add("bookmark", Notes.Kind.Bookmark);
            double t0 = Notes.Lines.First(l => l.kind == Notes.Kind.Text).t;
            Ui.JumpTo(t0, "note");
            yield return new WaitForSecondsRealtime(0.3f);
            Check($"notes: {Notes.Lines.Count} lines, {Notes.Bookmarks.Count()} bookmark, jump to {Ui.Fmt(t0)} -> loop {clock.LoopTime:F1}",
                  Notes.Lines.Count(l => l.kind == Notes.Kind.Text) == 2 && Notes.Bookmarks.Count() == 1 && System.Math.Abs(clock.LoopTime - t0) < 1.0);
            yield return Shot(dir, "side_panel_notes", 0.3f);
            SidePanel.Instance.EditNote(0, "edited, then clicked away");
            yield return new WaitForSecondsRealtime(0.5f);
            Check("the edit box keeps the keyboard", Ui.Typing);
            SidePanel.Instance.StopTyping();                   // what a click in the room calls
            Check("note edit is saved on leaving the box", Notes.Lines[0].text == "edited, then clicked away" && !Ui.Typing);
            SidePanel.Instance.EditNote(0, "   ");
            yield return new WaitForSecondsRealtime(0.3f);
            SidePanel.Instance.StopTyping();
            Check("an emptied note keeps its text", Notes.Lines[0].text == "edited, then clicked away");

            // ---- pause stops the clock; tips; help; restart ----
            SetPaused(true);
            double p0 = clock.LoopTime;
            yield return new WaitForSecondsRealtime(1.0f);
            bool Voice(AudioSource x) => x.transform.parent.name == "Speakers";
            Check($"pause freezes loop time ({p0:F2} -> {clock.LoopTime:F2}) and stops the voices", System.Math.Abs(clock.LoopTime - p0) < 0.01 && !clock.sources.Any(x => Voice(x) && x.isPlaying));
            Check($"the background plays on while paused, turned down (room {RoomDb:F1} dB)", clock.sources.Where(x => !Voice(x)).All(x => x.isPlaying) && Mathf.Abs(RoomDb - PauseBackgroundDb) < 0.5f);
            yield return Shot(dir, "pause_menu", 0.2f);
            SetPaused(false);
            yield return new WaitForSecondsRealtime(1.0f);
            Check($"everything plays after resume (room {RoomDb:F1} dB)", clock.sources.All(x => x.isPlaying) && Mathf.Abs(RoomDb) < 0.5f);
            Check($"resume continues (loop {clock.LoopTime:F2}, expect ~{p0 + 1:F2})", System.Math.Abs(clock.LoopTime - (p0 + 1)) < 0.4);
            // ---- dancers block the player; the archway stays open; headphone replay silences the background ----
            var pcc = player.GetComponent<CharacterController>();
            Place(-2.6f, 5.2f, -4f, 5.2f);
            yield return null;
            for (int i = 0; i < 40; i++) { pcc.Move(new Vector3(-0.05f, 0, 0)); yield return null; }
            float px = player.transform.position.x;
            Check($"a dancer blocks the player (stopped at x {px:F2}, dancer at -4.00)", px > -3.55f && px < -3.2f);
            Place(1.5f, 5.0f, -2f, 5.0f);
            yield return null;
            for (int i = 0; i < 80; i++) { pcc.Move(new Vector3(-0.05f, 0, 0)); yield return null; }
            Check($"the archway is still open (reached x {player.transform.position.x:F2})", player.transform.position.x < -1.5f);
            SetPaused(true);
            yield return null;
            ReplayHeadphoneCheck();
            yield return new WaitForSecondsRealtime(0.3f);
            Check($"headphone check silences the room (room {RoomDb:F0} dB)", !clock.sources.Any(x => x.isPlaying) && RoomDb < -70f);
            EnterLounge();
            yield return new WaitForSecondsRealtime(1.0f);
            Check("everything plays after the headphone check", clock.sources.All(x => x.isPlaying));
            Tips.ShowAll(true); Ui.Open = Ui.Overlay.Tips;
            yield return Shot(dir, "tips_all_steps");
            Tips.ShowAll(false); Ui.Open = Ui.Overlay.Help;
            yield return Shot(dir, "help");
            Ui.Open = Ui.Overlay.None;
            player.Teleport(player.StartPosition + new Vector3(1f, 0, -1f), 90f);
            RestartLounge();
            yield return new WaitForSecondsRealtime(0.3f);
            Check("restart: back at the start, notes and marks kept", Vector3.Distance(player.transform.position, player.StartPosition) < 0.01f && Notes.Lines.Count >= 3 && obj.WesIdentified);

            // ---- case board ----
            player.Teleport(new Vector3(caseBoard.position.x, player.transform.position.y, caseBoard.position.z + 1.3f), 180f);
            yield return new WaitForSecondsRealtime(0.5f);
            Check("near the board", Board.Near());
            Ui.Open = Ui.Overlay.Board;
            foreach (var q in Board.Questions) q.picked = System.Array.IndexOf(q.options, q.options.First(o => o != q.correct));
            yield return Shot(dir, "board_wrong");
            Board.Submit();
            Check($"all-wrong submit -> {Board.LastScore} of 3, still in the lounge", Board.LastScore == 0 && state == State.Lounge);
            LoungeTime = hint2At + 1; yield return null;
            Check("hints shown", Hint1Shown && Hint2Shown);
            foreach (var q in Board.Questions) q.picked = System.Array.IndexOf(q.options, q.correct);
            Board.Submit();
            Check($"correct submit -> {Board.LastScore} of 3, solved", Board.LastScore == 3 && state == State.Solved && obj.Solved);
            yield return Shot(dir, "solved");
            Debug.Log("[FlowTest] done");
            Application.Quit();
        }

        // ---------------- -uitest ----------------
        IEnumerator UiTest(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            var sizes = new[] { (1920, 1080, 1f), (1280, 720, 1f), (1440, 900, 1f), (2560, 1440, 1f), (3840, 2160, 1f), (1280, 720, 1.3f), (1920, 1080, 1.3f) };
            foreach (var (w, h, scale) in sizes)
            {
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                UiScaleOverride(scale);
                for (int i = 0; i < 6; i++) yield return null;
                string tag = $"{w}x{h}" + (scale != 1f ? $"_ui{Mathf.RoundToInt(scale * 100)}" : "");
                Debug.Log($"[UiTest] {tag}: screen {Screen.width}x{Screen.height}, canvas {Ui.W:F0}x{Ui.H:F0}");
                Go(State.HeadphoneCheck); yield return UiShot(dir, tag, "headphones");
                Go(State.Briefing); yield return UiShot(dir, tag, "briefing");
                EnterLounge();
                if (Notes.Lines.Count == 0)
                {
                    Notes.Add("Rough slow voice in the right booth"); Notes.Add("bookmark", Notes.Kind.Bookmark);
                    Notes.Add("A long note to check that wrapping works inside the narrow side panel without being cut off at the edge");
                }
                Place(13.4f, 4.0f, 14.8f, 4.0f);
                yield return UiShot(dir, tag, "lounge_hud_panel_prompt");
                Settings.TestPanelOpen = false; yield return UiShot(dir, tag, "lounge_panel_hidden"); Settings.TestPanelOpen = null;
                foreach (var o in new[] { Ui.Overlay.Notebook, Ui.Overlay.Tips, Ui.Overlay.Board, Ui.Overlay.Help })
                {
                    if (o == Ui.Overlay.Tips) Tips.ShowAll(true);
                    Ui.Open = o; yield return UiShot(dir, tag, o.ToString().ToLowerInvariant());
                    Ui.Open = Ui.Overlay.None;
                }
                Tips.FoldAll(true); Ui.Open = Ui.Overlay.Tips; yield return UiShot(dir, tag, "tips_folded");
                Ui.Open = Ui.Overlay.None; Tips.FoldAll(false);
                Tips.ShowAll(false);
                yield return null; yield return null;
                Marking.Instance.OpenMenu(); yield return UiShot(dir, tag, "mark_menu"); Marking.Instance.Close();
                SetPaused(true); yield return UiShot(dir, tag, "pause"); SetPaused(false);
                if (DistanceTuning.Instance != null) { DistanceTuning.Instance.PanelOpen = true; yield return UiShot(dir, tag, "f4_audio"); DistanceTuning.Instance.PanelOpen = false; }
                Ui.Toast("Bookmark at 1:23 (in your notes)", 5f); yield return UiShot(dir, tag, "toast");
                Go(State.Solved); yield return UiShot(dir, tag, "solved");
                Go(State.Lounge);
            }
            UiScaleOverride(1f);
            Debug.Log("[UiTest] done -> " + dir);
            Application.Quit();
        }

        static void UiScaleOverride(float s) { Settings.TestUiScale = s; }

        IEnumerator UiShot(string dir, string tag, string name)
        {
            yield return new WaitForSecondsRealtime(0.35f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"{tag}_{name}.png"));
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }
}
