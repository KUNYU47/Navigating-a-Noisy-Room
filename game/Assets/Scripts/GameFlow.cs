using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Audio;

namespace NoisyRoom
{
    /// Screen flow from docs/01-architecture.md section 2 / 5:
    ///   HeadphoneCheck -> Briefing -> Lounge (notebook: Tab, case board: E at the board) -> Solved
    /// Esc pauses. Hints at 6:00 and 9:00 of lounge time. Nothing on screen ever shows who is talking.
    /// Started with -selftest / -irtest the flow skips straight to the lounge.
    public class GameFlow : MonoBehaviour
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
        public float boardReach = 1.6f;
        public float hint1At = 360f, hint2At = 540f;
        public float duckDb = -12f;

        public State state { get; private set; }
        public static GameFlow Instance { get; private set; }
        public bool OverlayOpen => notebookOpen || boardOpen || paused;

        // ---- puzzle content (docs/01 section 2, "The three chains") ----
        class Question { public string text; public string[] options; public string correct; public int picked = -1; }
        readonly List<Question> questions = new List<Question>
        {
            new Question { text = "Where is the case now?", correct = "Stockroom by the fire exit",
                           options = new[] { "Stockroom by the fire exit", "DJ booth", "Coat check", "Kitchen" } },
            new Question { text = "When was it moved?", correct = "1:30 AM",
                           options = new[] { "1:30 AM", "Midnight", "2:15 AM", "1:00 AM" } },
            new Question { text = "What colour is the case?", correct = "Blue",
                           options = new[] { "Blue", "Red", "Green", "Yellow" } },
        };
        // Attribution required by the asset licences (docs/ASSET_LICENSES.md)
        public const string Credits =
            "Credits: Voices generated with ElevenLabs (elevenlabs.io). " +
            "Music: \"EDM Detection Mode\" Kevin MacLeod (incompetech.com), licensed under Creative Commons: By Attribution 4.0 License, http://creativecommons.org/licenses/by/4.0/. " +
            "Characters: Kenney (kenney.nl, CC0). Textures: ambientCG (CC0). Crowd sounds: Freesound contributors (CC0). Spatial audio: Steam Audio (Valve).";
        const string Hint1 = "Wes's voice is a little rough, and he speaks slowly.";
        const string Hint2 = "Wes talks about staff. The staff know where the staff are.";

        // ---- runtime ----
        float loungeTime, solvedAt;
        int attempts, lastScore = -1;
        bool notebookOpen, boardOpen, paused, hint1Shown, hint2Shown;
        string toast; float toastUntil;
        // headphone check
        int hpTrial; bool hpLeft; string hpMessage = "";
        AudioClip toneL, toneR;
        float referencePlaysUntil;

        void Awake()
        {
            Instance = this;
            // shuffle option order once per session
            foreach (var q in questions) q.options = q.options.OrderBy(_ => Random.value).ToArray();
            toneL = Tone(true); toneR = Tone(false);
        }

        void Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool skip = args.Contains("-selftest") || args.Contains("-irtest") || args.Contains("-skipintro");
            SetRoomDb(-80f);
            if (skip) EnterLounge(); else Go(State.HeadphoneCheck);
            int ft = System.Array.IndexOf(args, "-flowtest");
            if (ft >= 0) StartCoroutine(FlowTest(ft + 1 < args.Length ? args[ft + 1] : "flowtest"));
        }

        /// -flowtest <dir>: drives the whole flow like a player would and saves a screenshot of each screen.
        IEnumerator FlowTest(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            int shot = 0;
            IEnumerator Shot(string name)
            {
                yield return new WaitForSeconds(0.8f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"{++shot:00}_{name}.png"));
                yield return new WaitForSeconds(0.4f);
            }
            yield return Shot("headphones");
            AnswerTone(!hpLeft);                       // wrong on purpose: must reset
            Debug.Log($"[FlowTest] wrong ear -> trial {hpTrial}, message shown {hpMessage.Length > 0}");
            yield return Shot("headphones_wrong");
            AnswerTone(hpLeft); AnswerTone(hpLeft);
            Debug.Log("[FlowTest] after two correct ears: " + state);
            yield return Shot("briefing");
            EnterLounge();
            Debug.Log("[FlowTest] lounge; loops started " + clock.Started);
            yield return new WaitForSeconds(1.5f);
            notebookOpen = true; PlayReference();
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"[FlowTest] notebook open, room at {currentDb:F1} dB (expect {duckDb})");
            yield return Shot("notebook");
            notebookOpen = false; referenceSource.Stop();
            // walk to the board
            var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
            player.transform.position = new Vector3(caseBoard.position.x, player.transform.position.y, caseBoard.position.z + 1.3f);
            cc.enabled = true;
            yield return new WaitForSeconds(0.5f);
            Debug.Log("[FlowTest] near board: " + NearBoard());
            boardOpen = true;
            foreach (var q in questions) q.picked = System.Array.IndexOf(q.options, q.options.First(o => o != q.correct));
            yield return Shot("board_wrong");
            Submit();
            Debug.Log($"[FlowTest] all-wrong submit -> {lastScore} of 3, state {state}");
            loungeTime = hint2At + 1; yield return null;
            Debug.Log($"[FlowTest] hints shown {hint1Shown}/{hint2Shown}");
            foreach (var q in questions) q.picked = System.Array.IndexOf(q.options, q.correct);
            Submit();
            Debug.Log($"[FlowTest] correct submit -> {lastScore} of 3, state {state}");
            yield return Shot("solved");
            Application.Quit();
        }

        void Go(State s)
        {
            state = s;
            player.enabled = s == State.Lounge;
            if (s == State.HeadphoneCheck) { hpTrial = 0; NextTone(); }
            if (s == State.Briefing) PlayReference();
            SessionLog.Event("state", s.ToString());
        }

        void EnterLounge()
        {
            referenceSource.Stop();
            Go(State.Lounge);
            SetRoomDb(0f);
            if (clock != null && !clock.Started) clock.StartAll();
        }

        void Update()
        {
            if (state == State.Lounge && Input.GetKeyDown(KeyCode.Escape)) { paused = !paused; notebookOpen = boardOpen = false; }
            if (state != State.Lounge) { UpdateDuck(); return; }

            if (!paused)
            {
                loungeTime += Time.deltaTime;
                if (!hint1Shown && loungeTime >= hint1At) { hint1Shown = true; Toast("Hint: " + Hint1, 14f); SessionLog.Event("hint", "1"); }
                if (!hint2Shown && loungeTime >= hint2At) { hint2Shown = true; Toast("Hint: " + Hint2, 14f); SessionLog.Event("hint", "2"); }
            }
            if (Input.GetKeyDown(KeyCode.Tab) && !paused && !boardOpen)
            {
                notebookOpen = !notebookOpen;
                if (notebookOpen) PlayReference(); else referenceSource.Stop();
            }
            if (Input.GetKeyDown(KeyCode.E) && !paused && !notebookOpen && NearBoard()) boardOpen = !boardOpen;
            player.enabled = !OverlayOpen;
            UpdateDuck();
        }

        bool NearBoard()
        {
            var a = player.transform.position; var b = caseBoard.position;
            a.y = b.y = 0;
            return Vector3.Distance(a, b) <= boardReach;
        }

        // ---------- audio helpers ----------
        Coroutine refRoutine;
        void PlayReference()
        {
            if (refRoutine != null) StopCoroutine(refRoutine);
            refRoutine = StartCoroutine(PlayRefs());
        }

        IEnumerator PlayRefs()
        {
            foreach (var c in referenceClips)
            {
                if (c == null) continue;
                referenceSource.clip = c;
                referenceSource.Play();
                referencePlaysUntil = Time.unscaledTime + c.length + 0.3f;
                yield return new WaitForSecondsRealtime(c.length + 0.6f);
            }
        }

        void UpdateDuck()
        {
            if (state != State.Lounge) return;
            bool refPlaying = referenceSource.isPlaying || Time.unscaledTime < referencePlaysUntil;
            float target = paused ? -80f : (refPlaying && notebookOpen ? duckDb : 0f);
            SetRoomDb(Mathf.MoveTowards(currentDb, target, 60f * Time.unscaledDeltaTime));
        }

        float currentDb;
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

        AudioClip Tone(bool left)
        {
            int sr = AudioSettings.outputSampleRate, n = sr;   // 1 s, 500 Hz, 20 ms fades
            var d = new float[n * 2];
            int fade = sr / 50;
            for (int i = 0; i < n; i++)
            {
                float env = Mathf.Min(1f, Mathf.Min(i, n - 1 - i) / (float)fade);
                float v = 0.3f * env * Mathf.Sin(2 * Mathf.PI * 500f * i / sr);
                d[2 * i + (left ? 0 : 1)] = v;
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
        bool lastToneLeft;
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

        void Toast(string text, float seconds) { toast = text; toastUntil = Time.time + seconds; }

        // ---------- UI (IMGUI, laid out on a 1280x800 virtual canvas) ----------
        GUIStyle title, body, button, small, box, choice;
        const float VW = 1280, VH = 800;

        void Styles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, wordWrap = true, alignment = TextAnchor.UpperCenter };
            body = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true, alignment = TextAnchor.UpperLeft };
            small = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, alignment = TextAnchor.UpperLeft };
            button = new GUIStyle(GUI.skin.button) { fontSize = 20, wordWrap = true };
            box = new GUIStyle(GUI.skin.box);
            // answer buttons: the picked option is clearly highlighted
            choice = new GUIStyle(button);
            var on = new Texture2D(1, 1); on.SetPixel(0, 0, new Color(0.85f, 0.65f, 0.15f)); on.Apply();
            choice.onNormal.background = choice.onHover.background = choice.onActive.background = on;
            choice.onNormal.textColor = choice.onHover.textColor = choice.onActive.textColor = Color.black;
            var bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.06f, 0.06f, 0.08f, 0.93f)); bg.Apply();
            box.normal.background = bg;
        }

        void OnGUI()
        {
            Styles();
            float s = Mathf.Min(Screen.width / VW, Screen.height / VH);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - VW * s) / 2, (Screen.height - VH * s) / 2, 0), Quaternion.identity, new Vector3(s, s, 1));
            switch (state)
            {
                case State.HeadphoneCheck: DrawHeadphones(); break;
                case State.Briefing: DrawBriefing(); break;
                case State.Lounge: DrawLounge(); break;
                case State.Solved: DrawSolved(); break;
            }
            GUI.matrix = Matrix4x4.identity;
        }

        void Panel(float w, float h, out Rect r)
        {
            r = new Rect((VW - w) / 2, (VH - h) / 2, w, h);
            GUI.Box(r, GUIContent.none, box);
            GUI.Box(r, GUIContent.none, box);
        }

        void DrawHeadphones()
        {
            Panel(760, 460, out var r);
            GUILayout.BeginArea(new Rect(r.x + 40, r.y + 30, r.width - 80, r.height - 60));
            GUILayout.Label("Headphone check", title);
            GUILayout.Space(16);
            GUILayout.Label("Put on headphones. This puzzle only works with both ears.\n\n" +
                            $"Tone {hpTrial + 1} of 2: which ear did you hear it in?", body);
            GUILayout.Space(16);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Left ear", button, GUILayout.Height(60))) AnswerTone(true);
            if (GUILayout.Button("Right ear", button, GUILayout.Height(60))) AnswerTone(false);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Play the tone again", button, GUILayout.Height(44))) PlayTone();
            if (hpMessage.Length > 0) { GUILayout.Space(10); GUILayout.Label(hpMessage, small); }
            GUILayout.EndArea();
        }

        void DrawBriefing()
        {
            Panel(900, 480, out var r);
            GUILayout.BeginArea(new Rect(r.x + 40, r.y + 30, r.width - 80, r.height - 60));
            GUILayout.Label("Briefing", title);
            GUILayout.Space(10);
            GUILayout.Label(
                "It's about 2 AM. You are undercover in the lounge of a nightclub.\n\n" +
                "A hard-shell case of evidence was moved tonight. One patron, Wes, saw it happen. " +
                "Find Wes among the conversations in the lounge and work out three things: " +
                "where the case is, when it was moved, and what colour it is.\n\n" +
                "Wes is guarded and won't say it outright. You may need what the staff say too.\n\n" +
                "This is Wes's voice. Remember it.", body);
            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Play Wes's voice again", button, GUILayout.Height(54))) PlayReference();
            if (GUILayout.Button("Enter the lounge", button, GUILayout.Height(54))) EnterLounge();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.Label("Controls: WASD or arrow keys to walk. Tab: notebook (replays Wes's voice). " +
                            "E at the case board by the entrance: answer. Esc: pause.", small);
            GUILayout.EndArea();
        }

        void DrawLounge()
        {
            // corner status (never anything about who is speaking)
            int m = (int)(loungeTime / 60), sec = (int)(loungeTime % 60);
            GUI.Label(new Rect(VW - 300, 12, 290, 30), $"Tab notebook   Esc pause   {m}:{sec:00}", small);
            if (!OverlayOpen && NearBoard())
                GUI.Box(new Rect(VW / 2 - 170, VH - 120, 340, 44), "Press E to open the case board", box);
            if (lastScore >= 0 && !OverlayOpen)
                GUI.Label(new Rect(20, VH - 40, 600, 30), $"Case board: {lastScore} of 3 correct last time.", small);
            if (!string.IsNullOrEmpty(toast) && Time.time < toastUntil)
                GUI.Box(new Rect(VW / 2 - 360, 20, 720, 60), toast, box);

            if (notebookOpen) DrawNotebook();
            if (boardOpen) DrawBoard();
            if (paused) DrawPause();
        }

        void DrawNotebook()
        {
            Panel(720, 470, out var r);
            GUILayout.BeginArea(new Rect(r.x + 36, r.y + 26, r.width - 72, r.height - 52));
            GUILayout.Label("Notebook", title);
            GUILayout.Label("Wes's voice is playing. The room is turned down while it plays.", body);
            if (GUILayout.Button("Play Wes's voice again", button, GUILayout.Height(48))) PlayReference();
            GUILayout.Space(10);
            GUILayout.Label("To find out:\n  1. Where is the case now?\n  2. When was it moved?\n  3. What colour is it?", body);
            if (hint1Shown) GUILayout.Label("Hint: " + Hint1, small);
            if (hint2Shown) GUILayout.Label("Hint: " + Hint2, small);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close (Tab)", button, GUILayout.Height(44))) { notebookOpen = false; referenceSource.Stop(); }
            GUILayout.EndArea();
        }

        void DrawBoard()
        {
            Panel(980, 470, out var r);
            GUILayout.BeginArea(new Rect(r.x + 36, r.y + 22, r.width - 72, r.height - 44));
            GUILayout.Label("Case board", title);
            foreach (var q in questions)
            {
                GUILayout.Space(6);
                GUILayout.Label(q.text, body);
                q.picked = GUILayout.SelectionGrid(q.picked, q.options, 4, choice, GUILayout.Height(54));
            }
            GUILayout.Space(14);
            if (lastScore >= 0) GUILayout.Label($"Last submission: {lastScore} of 3 correct.", body);
            GUILayout.BeginHorizontal();
            GUI.enabled = questions.All(q => q.picked >= 0);
            if (GUILayout.Button("Submit", button, GUILayout.Height(52))) Submit();
            GUI.enabled = true;
            if (GUILayout.Button("Back to the lounge (E)", button, GUILayout.Height(52))) boardOpen = false;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void Submit()
        {
            attempts++;
            lastScore = questions.Count(q => q.options[q.picked] == q.correct);
            SessionLog.Event("answer", $"attempt {attempts}; " + string.Join("; ", questions.Select(q => q.options[q.picked])) + $"; score {lastScore}");
            if (lastScore == 3) { solvedAt = loungeTime; boardOpen = false; Go(State.Solved); SetRoomDb(-6f); }
        }

        void DrawPause()
        {
            Panel(520, 320, out var r);
            GUILayout.BeginArea(new Rect(r.x + 36, r.y + 26, r.width - 72, r.height - 52));
            GUILayout.Label("Paused", title);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Resume (Esc)", button, GUILayout.Height(52))) paused = false;
            if (GUILayout.Button("Quit", button, GUILayout.Height(52))) Application.Quit();
            GUILayout.EndArea();
        }

        void DrawSolved()
        {
            Panel(900, 560, out var r);
            GUILayout.BeginArea(new Rect(r.x + 40, r.y + 30, r.width - 80, r.height - 60));
            GUILayout.Label("Case cracked", title);
            int m = (int)(solvedAt / 60), sec = (int)(solvedAt % 60);
            GUILayout.Label($"The case is in the stockroom by the fire exit. It was moved at 1:30 AM, and it is blue.\n\n" +
                            $"Time in the lounge: {m}:{sec:00}. Case board attempts: {attempts}.\n\n" +
                            "Next: The Getaway Route. Head for the fire exit and hand over to the next puzzle.", body);
            GUILayout.FlexibleSpace();
            GUILayout.Label(Credits, small);
            if (GUILayout.Button("Quit", button, GUILayout.Height(52))) Application.Quit();
            GUILayout.EndArea();
        }
    }
}
