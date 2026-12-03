using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Audio;

namespace NoisyRoom
{
    /// The screen state machine (docs/01-architecture.md section 2 / 5):
    ///   HeadphoneCheck -> Briefing -> Lounge -> Solved
    /// plus the things every screen shares: Wes's voice sample (play / stop, ducks the room while it
    /// plays), room level and dance-floor music balance, hints, pause / restart, and the key routing for
    /// the lounge overlays. The lounge UI itself lives in focused components on the same object:
    /// Hud (status, toasts, timeline, controls), SidePanel (objectives + notes), NotebookUI, TipsUI,
    /// CaseBoard, PauseMenu, Marking, Objectives, SpeakerBubbles (bubbles + clue alerts).
    /// Started with -selftest / -irtest / -facingtest / -skipintro the flow skips straight to the lounge.
    /// -flowtest <dir> and -uitest <dir> drive the screens and save screenshots (FlowTests.cs).
    public partial class GameFlow : MonoBehaviour
    {
        public enum State { HeadphoneCheck, Briefing, Lounge, Solved }

        [Header("Scene refs")]
        public PlayerMover player;
        public Transform caseBoard;
        public SceneClock clock;
        public AudioSource uiSource;          // 2D, UI mixer group
        public AudioSource referenceSource;   // 2D, UI mixer group (dry, centred)
        public AudioClip[] referenceClips;    // ref_wit_001, ref_wit_002
        public AudioMixer mixer;              // exposes "RoomVolume"

        [Header("Tuning")]
        [Tooltip("Ignored at run time: the dance-floor trim comes from Settings.MusicDb (default +10 dB).")]
        public float musicDb = Settings.DefaultMusicDb;
        public float hint1At = 360f, hint2At = 540f;

        public State state { get; private set; }
        public static GameFlow Instance { get; private set; }
        public float LoungeTime { get; private set; }
        public bool Hint1Shown { get; private set; }
        public bool Hint2Shown { get; private set; }
        public CaseBoard Board { get; private set; }
        public TipsUI Tips { get; private set; }
        public bool OverlayOpen => Ui.Open != Ui.Overlay.None;

        // Attribution required by the asset licences (docs/ASSET_LICENSES.md)
        public const string Credits =
            "Credits: Voices generated with ElevenLabs (elevenlabs.io). " +
            "Music: \"EDM Detection Mode\" Kevin MacLeod (incompetech.com), licensed under Creative Commons: By Attribution 4.0 License, http://creativecommons.org/licenses/by/4.0/. " +
            "Characters: Kenney (kenney.nl, CC0). Textures: ambientCG (CC0). Crowd sounds: Freesound contributors (CC0). " +
            "Fonts: IBM Plex Mono and Plex Sans (SIL Open Font License 1.1). Spatial audio: Steam Audio (Valve).";
        public const string Hint1 = "Wes's voice is a little rough, and he speaks slowly.";
        public const string Hint2 = "Wes talks about staff. The staff know where the staff are.";

        float solvedAt;
        // headphone check
        int hpTrial; bool hpLeft, lastToneLeft; string hpMessage = "";
        AudioClip toneL, toneR;

        /// Steam Audio 4.6.1 sometimes crashed in its Unity plugin when the game quit while sources were
        /// still being spatialised (seen in about one test run in five). Stopping every source and pausing
        /// the listener before the quit starts avoids the race.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void QuitHook() => Application.wantsToQuit += () =>
        {
            foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) if (a != null) { a.Stop(); a.enabled = false; }
            AudioListener.pause = true;
            return true;
        };

        void Awake()
        {
            Instance = this;
            Ui.Open = Ui.Overlay.None; Ui.Typing = false;
            T Need<T>() where T : Component => GetComponent<T>() ?? gameObject.AddComponent<T>();
            Board = Need<CaseBoard>(); Tips = Need<TipsUI>();
            Need<Objectives>(); Need<Marking>(); Need<SidePanel>(); Need<Hud>(); Need<ToastUI>(); Need<NotebookUI>(); Need<PauseMenu>(); Need<SpeakerBubbles>();
            toneL = Tone(true); toneR = Tone(false);
            musicDb = Settings.MusicDb;
            AudioListener.volume = Settings.MasterVolume;
            CollectMusic();
            ApplyMusicDb();
        }

        void Start()
        {
            bool skip = new[] { "-selftest", "-irtest", "-facingtest", "-skipintro", "-crowdtest", "-musictest", "-bleedtest", "-eventtest" }.Any(Settings.HasArg);
            SetRoomDb(-80f);
            if (skip) EnterLounge(); else Go(State.HeadphoneCheck);
            StartTests();
        }

        // ---------------- states ----------------
        void Go(State s)
        {
            state = s;
            player.enabled = s == State.Lounge;
            if (s == State.HeadphoneCheck) { hpTrial = 0; NextTone(); }
            SessionLog.Event("state", s.ToString());
        }

        public void EnterLounge()
        {
            StopReference();
            Go(State.Lounge);
            SetRoomDb(0f);
            if (clock != null && !clock.Started) clock.StartAll();
            else if (clock != null && clock.Paused) clock.Resume();
        }

        public void CaseSolved()
        {
            solvedAt = LoungeTime;
            StopReference();   // R may still be playing the sample
            Ui.Open = Ui.Overlay.None;
            Go(State.Solved);
            SetRoomDb(-6f);
        }

        /// Room level while paused: the crowd and the music go on quietly.
        public const float PauseBackgroundDb = -15f;

        /// Real pause: the conversations stop and resume, sample-locked, from the same loop time. The background
        /// (crowd, music, crowd events) keeps playing, turned down to PauseBackgroundDb.
        public void SetPaused(bool p)
        {
            if (p) { StopReference(); SidePanel.Instance?.StopTyping(); }
            Ui.Open = p ? Ui.Overlay.Pause : Ui.Overlay.None;
            if (clock != null) { if (p) clock.Pause(true); else clock.Resume(); }
            SessionLog.Event("pause", p ? "on" : "off");
        }

        /// Closes whatever overlay is open (the notebook also stops the voice sample).
        public void CloseOverlay()
        {
            if (Ui.Open == Ui.Overlay.Pause) { SetPaused(false); return; }
            if (Ui.Open == Ui.Overlay.MarkMenu) Marking.Instance?.Close();
            StopReference();
            Ui.Open = Ui.Overlay.None;
        }

        /// Pause menu: start the lounge over (position, conversation time, answers). Notes, marks and
        /// objectives stay: they are the player's own record.
        public void RestartLounge()
        {
            player.Teleport(player.StartPosition, player.startYaw);
            Board.Reset();
            LoungeTime = 0f; Hint1Shown = Hint2Shown = false;
            SetPaused(false);
            if (clock != null) clock.Seek(Random.Range(0f, (float)SceneClock.LoopSeconds));
            SessionLog.Event("restart", "lounge");
            Ui.Toast("The lounge has been restarted. Your notes and marks are kept.", 3f);
        }

        public void ReplayHeadphoneCheck()
        {
            Ui.Open = Ui.Overlay.None;
            if (clock != null) clock.Pause();
            SetRoomDb(-80f);
            SessionLog.Event("headphone", "replay");
            Go(State.HeadphoneCheck);
        }

        // ---------------- lounge keys ----------------
        void Update()
        {
            if (state == State.Lounge) LoungeKeys();
            UpdateDuck();
        }

        void LoungeKeys()
        {
            if (!Ui.Paused)
            {
                LoungeTime += Time.deltaTime;
                if (!Hint1Shown && LoungeTime >= hint1At) { Hint1Shown = true; Ui.Toast("Hint: " + Hint1, 14f); SessionLog.Event("hint", "1"); }
                if (!Hint2Shown && LoungeTime >= hint2At) { Hint2Shown = true; Ui.Toast("Hint: " + Hint2, 14f); SessionLog.Event("hint", "2"); }
            }
            // typing notes: no hotkeys, no walking (the room and the clock keep going). SidePanel handles Esc and Enter.
            if (Ui.HotkeysBlocked) { player.enabled = !Ui.Typing && Ui.Open == Ui.Overlay.None; return; }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (Ui.Open == Ui.Overlay.None) SetPaused(true);
                else CloseOverlay();
            }
            var open = Ui.Open;
            bool free = open == Ui.Overlay.None;
            if (!Ui.Paused)
            {
                if (Input.GetKeyDown(KeyCode.Tab)) Toggle(Ui.Overlay.Notebook);
                // R: hear Wes's sample again right where you stand, to compare it with the voice in front of you
                if (Input.GetKeyDown(KeyCode.R) && (free || open == Ui.Overlay.Notebook))
                {
                    if (ReferencePlaying) StopReference();
                    else { PlayReference(); Ui.Toast("Wes's voice sample (R stops it)", 2.5f); }
                }
                if (Input.GetKeyDown(KeyCode.H)) Toggle(Ui.Overlay.Tips);
                if (Input.GetKeyDown(KeyCode.Slash) || Input.GetKeyDown(KeyCode.Question)) Toggle(Ui.Overlay.Help);
                if (Input.GetKeyDown(KeyCode.E) && (open == Ui.Overlay.Board || (free && Board.Near()))) Toggle(Ui.Overlay.Board);
                if (Input.GetKeyDown(KeyCode.M)) { if (open == Ui.Overlay.MarkMenu) CloseOverlay(); else if (free) Marking.Instance.OpenMenu(); }
                if (Input.GetKeyDown(KeyCode.O)) Settings.PanelOpen = !Settings.PanelOpen;
                if (Input.GetKeyDown(KeyCode.N) && (free || open == Ui.Overlay.Notebook))
                {
                    if (open == Ui.Overlay.Notebook) CloseOverlay();
                    bool alert = SpeakerBubbles.Instance != null && SpeakerBubbles.Instance.AlertShowing;
                    SidePanel.Instance.StartTyping(alert ? "worth noting: " : null);
                }
                if (Input.GetKeyDown(KeyCode.B) && clock != null && clock.Started && Notes.Add("bookmark", Notes.Kind.Bookmark))
                    Ui.Toast($"Bookmark at {Ui.Fmt(clock.LoopTime)} (in your notes)", 2f);
                if (clock != null && clock.Started && (free || open == Ui.Overlay.Notebook))
                {
                    if (Input.GetKeyDown(KeyCode.Comma)) clock.Skip(-Hud.SkipSeconds);
                    if (Input.GetKeyDown(KeyCode.Period)) clock.Skip(Hud.SkipSeconds);
                }
            }
            player.enabled = Ui.Open == Ui.Overlay.None;
        }

        void Toggle(Ui.Overlay o)
        {
            if (Ui.Open == o) { CloseOverlay(); return; }
            if (Ui.Open != Ui.Overlay.None) CloseOverlay();
            Ui.Open = o;
            if (o == Ui.Overlay.Help) SessionLog.Event("help", "open");
        }

        // ---------------- Wes's voice sample ----------------
        Coroutine refRoutine;
        float referencePlaysUntil;
        public bool ReferencePlaying => referenceSource != null && (referenceSource.isPlaying || Time.unscaledTime < referencePlaysUntil);

        /// Plays both reference clips (only when the player asks: never automatically).
        public void PlayReference()
        {
            if (refRoutine != null) StopCoroutine(refRoutine);
            refRoutine = StartCoroutine(PlayRefs());
            SessionLog.Event("reference", "play");
        }

        /// Stops the sample and the coroutine that queues its second clip.
        public void StopReference()
        {
            if (refRoutine != null) { StopCoroutine(refRoutine); refRoutine = null; SessionLog.Event("reference", "stop"); }
            if (referenceSource != null) referenceSource.Stop();
            referencePlaysUntil = 0f;
        }

        IEnumerator PlayRefs()
        {
            for (int i = 0; i < referenceClips.Length; i++)
            {
                var c = referenceClips[i];
                if (c == null) continue;
                referenceSource.clip = c;
                referenceSource.Play();
                referencePlaysUntil = Time.unscaledTime + c.length + 0.3f;
                yield return new WaitForSecondsRealtime(c.length + 0.05f);
                Objectives.Instance?.ReferenceClipFinished(i);   // played to its end
                yield return new WaitForSecondsRealtime(0.55f);
            }
            refRoutine = null;
        }

        // ---------------- room level ----------------
        void UpdateDuck()
        {
            if (state != State.Lounge && state != State.Briefing) return;
            if (state == State.Briefing) return;   // the room is silent before the lounge
            float target = Ui.Paused ? PauseBackgroundDb : (ReferencePlaying ? Settings.DuckDb : 0f);
            SetRoomDb(Mathf.MoveTowards(currentDb, target, 60f * Time.unscaledDeltaTime));
        }

        float currentDb;
        public float RoomDb => currentDb;
        float[] fallbackVolumes;
        void SetRoomDb(float db)
        {
            currentDb = db;
            if (mixer != null && mixer.SetFloat("RoomVolume", db)) return;
            // fallback without an exposed mixer parameter: scale the loops directly
            if (clock == null || clock.sources == null) return;
            if (fallbackVolumes == null) fallbackVolumes = clock.sources.Select(s => s ? s.volume : 0f).ToArray();
            float g = Mathf.Pow(10f, db / 20f);
            for (int i = 0; i < clock.sources.Length; i++) if (clock.sources[i]) clock.sources[i].volume = fallbackVolumes[i] * g;
        }

        // ---------------- dance-floor music balance ----------------
        AudioSource[] musicSources = new AudioSource[0];
        float[] musicBase;

        /// Dance-floor music level in dB (pause menu and F4); remembered (Settings.MusicDb).
        public float MusicDb
        {
            get => musicDb;
            set { musicDb = Mathf.Clamp(value, -24f, 10f); Settings.MusicDb = musicDb; ApplyMusicDb(); SessionLog.Event("music_db", $"{musicDb:F0}"); }
        }

        void CollectMusic()
        {
            musicSources = FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
                .Where(a => (a.outputAudioMixerGroup != null && a.outputAudioMixerGroup.name == "Music") || a.name.StartsWith("PA_"))
                .ToArray();
            musicBase = musicSources.Select(a => a.volume).ToArray();
        }

        void ApplyMusicDb()
        {
            float g = Mathf.Pow(10f, musicDb / 20f);
            for (int i = 0; i < musicSources.Length; i++)
            {
                var a = musicSources[i];
                if (a == null) continue;
                if (fallbackVolumes != null && clock != null && clock.sources != null)
                {
                    int k = System.Array.IndexOf(clock.sources, a);
                    if (k >= 0) { fallbackVolumes[k] = musicBase[i] * g; continue; }
                }
                a.volume = musicBase[i] * g;
            }
        }

        // ---------------- headphone check ----------------
        AudioClip Tone(bool left)
        {
            int sr = AudioSettings.outputSampleRate, n = sr;   // 1 s, 500 Hz, 20 ms fades
            var d = new float[n * 2];
            int fade = sr / 50;
            for (int i = 0; i < n; i++)
            {
                float env = Mathf.Min(1f, Mathf.Min(i, n - 1 - i) / (float)fade);
                d[2 * i + (left ? 0 : 1)] = 0.3f * env * Mathf.Sin(2 * Mathf.PI * 500f * i / sr);
            }
            var c = AudioClip.Create(left ? "tone_left" : "tone_right", n, 2, sr, false);
            c.SetData(d, 0);
            return c;
        }

        void NextTone()
        {
            hpLeft = Random.value < 0.5f;
            if (hpTrial == 1) hpLeft = !lastToneLeft;   // the two trials cover both ears
            lastToneLeft = hpLeft;
            PlayTone();
        }
        void PlayTone() { uiSource.PlayOneShot(hpLeft ? toneL : toneR); }

        void AnswerTone(bool saidLeft)
        {
            SessionLog.Event("headphone", $"trial {hpTrial} tone {(hpLeft ? "L" : "R")} answer {(saidLeft ? "L" : "R")}");
            if (saidLeft != hpLeft)
            {
                hpMessage = "That tone was in the other ear. Check your headphones are on, both sides work, and L is on your left ear. Try again.";
                hpTrial = 0;
                NextTone();
                return;
            }
            hpMessage = "";
            hpTrial++;
            if (hpTrial >= 2) Go(State.Briefing); else NextTone();
        }

        // ---------------- full-screen states ----------------
        void OnGUI()
        {
            if (state == State.Lounge) return;
            Ui.Canvas();
            GUI.depth = 2;
            switch (state)
            {
                case State.HeadphoneCheck: DrawHeadphones(); break;
                case State.Briefing: DrawBriefing(); break;
                case State.Solved: DrawSolved(); break;
            }
        }

        void DrawHeadphones()
        {
            Ui.Panel(760, 500, out var r);
            GUILayout.BeginArea(new Rect(r.x + RetroStyle.Pad, r.y + RetroStyle.Pad, r.width - 2 * RetroStyle.Pad, r.height - 2 * RetroStyle.Pad));
            GUILayout.Label("Headphone check", RetroStyle.Title);
            GUILayout.Space(RetroStyle.S3);
            GUILayout.Label("Put on headphones. This puzzle only works with both ears.", RetroStyle.Paragraph);
            GUILayout.Label($"Tone {hpTrial + 1} of 2: which ear did you hear it in?", RetroStyle.Heading2);
            GUILayout.Space(RetroStyle.S3);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Left ear", RetroStyle.Button, GUILayout.Height(60))) AnswerTone(true);
            GUILayout.Space(RetroStyle.Gap);
            if (GUILayout.Button("Right ear", RetroStyle.Button, GUILayout.Height(60))) AnswerTone(false);
            GUILayout.EndHorizontal();
            GUILayout.Space(RetroStyle.Gap);
            if (GUILayout.Button("Play the tone again", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH))) PlayTone();
            GUILayout.Space(RetroStyle.S2);
            GUILayout.Label(hpMessage.Length > 0 ? hpMessage : " ", RetroStyle.Paragraph);
            GUILayout.EndArea();
        }

        static readonly (string key, string what)[] BriefingKeys =
        {
            ("Shift", "turn on the spot"), ("Ctrl", "walk slowly"),
            ("M", "mark the person you face"), ("N", "type a note"),
            ("B", "bookmark"), ("R", "replay Wes's voice"),
            ("Tab", "notebook"), ("H", "tips"),
            (", and .", "rewind or skip the conversations (or use the timeline)"), ("E", "answer (at the case board)"),
            ("Esc", "pause and settings"), ("?", "all controls"),
        };
        Vector2 briefingScroll;

        void DrawBriefing()
        {
            Ui.Panel(980, 700, out var r);
            GUILayout.BeginArea(new Rect(r.x + RetroStyle.Pad, r.y + RetroStyle.Pad, r.width - 2 * RetroStyle.Pad, r.height - 2 * RetroStyle.Pad));
            GUILayout.Label("Briefing", RetroStyle.Title);
            GUILayout.Space(RetroStyle.S2);
            GUILayout.Label(
                "It's about 2 AM. You are undercover in the lounge of a nightclub.\n\n" +
                "A hard-shell case of evidence was moved tonight. One patron, Wes, saw it happen. " +
                "Find Wes among the conversations in the lounge by his voice, mark him, and work out three things: " +
                "where the case is, when it was moved, and what colour it is.\n\n" +
                "Wes is guarded and won't say it outright. You may need what the staff say too. " +
                "Your objectives and notes are on the left.", RetroStyle.Paragraph);
            GUILayout.Space(RetroStyle.S2);
            GUILayout.BeginHorizontal();
            bool playing = ReferencePlaying;
            if (GUILayout.Button(playing ? "Playing..." : "Play Wes's voice", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH)) && !playing) PlayReference();
            GUILayout.Space(RetroStyle.Gap);
            if (RetroStyle.Btn("Stop", RetroStyle.Button, playing, GUILayout.Width(120), GUILayout.Height(RetroStyle.ButtonH))) StopReference();
            GUILayout.Space(RetroStyle.Gap);
            if (GUILayout.Button("Enter the lounge", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH))) EnterLounge();
            GUILayout.EndHorizontal();
            GUILayout.Space(RetroStyle.S3);
            GUILayout.Label("Controls", RetroStyle.Heading2);
            briefingScroll = GUILayout.BeginScrollView(briefingScroll, GUILayout.ExpandHeight(true));
            RetroStyle.KeyRow("WASD or arrows", "walk (you face where you walk and hear the room that way)");
            float col = (r.width - 2 * RetroStyle.Pad - 40) / 2;
            GUILayout.BeginHorizontal();
            for (int c = 0; c < 2; c++)
            {
                if (c > 0) GUILayout.Space(RetroStyle.S3);
                GUILayout.BeginVertical(GUILayout.Width(col));
                for (int i = c * BriefingKeys.Length / 2; i < (c + 1) * BriefingKeys.Length / 2; i++)
                    RetroStyle.KeyRow(BriefingKeys[i].key, BriefingKeys[i].what, c == 0 ? 82 : 128);
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // Where each answer came from (paraphrased from script/cues.csv; times come from SpeechTimeline).
        static readonly (string part, string answer, string wes, (string id, string who)[] staff, string explained)[] Recap =
        {
            ("where", "Stockroom by the fire exit", "it went back to where Marco works", new[] { ("BAR", "the bartender") }, "Marco is covering the stockroom by the fire exit"),
            ("when", "1:30 AM", "it was moved right at last call", new[] { ("BAR", "the bartender"), ("COA", "the coat check") }, "last call was at one thirty"),
            ("colour", "Blue", "it is the colour of tonight's VIP wristbands", new[] { ("BNC", "the bouncer") }, "the VIP bands are blue tonight"),
        };
        string[] recapTimes;
        Vector2 solvedScroll;

        void DrawRecap()
        {
            if (recapTimes == null)
                recapTimes = Recap.SelectMany(q => new[]
                {
                    $"Wes ({SpeechTimeline.Times(SpeechTimeline.Wes, "clue:" + q.part)}): {q.wes}.",
                    string.Join(", ", q.staff.Select(s => $"{s.who} ({SpeechTimeline.Times(s.id, "decode:" + q.part)})")) + $": {q.explained}.",
                }).Select(s => char.ToUpperInvariant(s[0]) + s.Substring(1)).ToArray();
            var obj = Objectives.Instance;
            GUILayout.Label("Where the clues were", RetroStyle.Heading2);
            for (int i = 0; i < Recap.Length; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Recap[i].part.ToUpperInvariant(), RetroStyle.Tag, GUILayout.Width(76), GUILayout.Height(RetroStyle.KeyH));
                GUILayout.Space(RetroStyle.S2);
                GUILayout.BeginVertical();
                GUILayout.Label(Recap[i].answer, RetroStyle.Body);
                RecapLine(recapTimes[2 * i], obj != null && obj.ClueHeard.Contains(Recap[i].part));
                RecapLine(recapTimes[2 * i + 1], obj != null && obj.DecodeHeard.Contains(Recap[i].part));
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
                GUILayout.Space(RetroStyle.S1);
            }
            GUILayout.Label("[x] = ticked in your objectives. Times are on the 5:00 conversation timeline.", RetroStyle.Small);
        }

        static void RecapLine(string text, bool heard)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(heard ? "[x]" : "[ ]", RetroStyle.Check, GUILayout.Width(34));
            GUILayout.Label(text, RetroStyle.Line);
            GUILayout.EndHorizontal();
        }

        void DrawSolved()
        {
            Ui.Panel(940, 768, out var r);
            GUILayout.BeginArea(new Rect(r.x + RetroStyle.Pad, r.y + RetroStyle.Pad, r.width - 2 * RetroStyle.Pad, r.height - 2 * RetroStyle.Pad));
            GUILayout.Label("Case cracked", RetroStyle.Title);
            int m = (int)(solvedAt / 60), sec = (int)(solvedAt % 60);
            var mk = Marking.Instance;
            solvedScroll = GUILayout.BeginScrollView(solvedScroll, GUILayout.ExpandHeight(true));
            GUILayout.Label("The case is in the stockroom by the fire exit. It was moved at 1:30 AM, and it is blue.", RetroStyle.Paragraph);
            GUILayout.Space(RetroStyle.S2);
            GUILayout.Label($"Time in the lounge: {m}:{sec:00}\nCase board attempts: {Board.Attempts}\nTip steps used: {Tips.Used}\n" +
                            $"Wrong \"This is Wes\" marks: {(Objectives.Instance != null ? Objectives.Instance.WrongMarks : 0)}", RetroStyle.Body);
            GUILayout.Space(RetroStyle.S2);
            DrawRecap();
            GUILayout.Space(RetroStyle.S2);
            GUILayout.Label("Next: The Getaway Route. Head for the fire exit and hand over to the next puzzle.", RetroStyle.Paragraph);
            GUILayout.Space(RetroStyle.S2);
            GUILayout.Label(Credits, RetroStyle.Small);
            GUILayout.EndScrollView();
            GUILayout.Space(RetroStyle.S2);
            if (GUILayout.Button("Quit", RetroStyle.Button, GUILayout.Height(RetroStyle.ButtonH))) { Settings.Save(); Application.Quit(); }
            GUILayout.EndArea();
        }

        void OnApplicationQuit()
        {
            Settings.Save();
            SessionLog.Event("notes_final", string.Join(" | ", Notes.Lines.Select(l => $"[{Ui.Fmt(l.t)}] {l.text}")));
        }
    }
}
