using System.Collections;
using System.Linq;
using UnityEngine;

namespace NoisyRoom
{
    /// Dev check (F2): silences the room and plays short pink-noise bursts from a test source
    /// 2 m from the listener. Keys 1-4 put it front / back / left / right of the listener's
    /// head, i.e. relative to the way the player faces (ListenerRig); 5 cycles all four.
    /// Shift + arrows turns the player on the spot, so you can check that the source turns with you.
    /// The label shows where the source really is, so you can compare with what you hear.
    /// The test source uses Steam Audio direct sound (HRTF, distance, air absorption, occlusion).
    public class DirectionTest : MonoBehaviour
    {
        public Transform listener;
        public AudioSource testSource;   // spatialized, Steam Audio Source attached (direct only)
        bool active, cycling;
        string label = "";
        float[] vols;
        AudioSource[] others;
        int cycleIndex;
        float nextCycle;
        GUIStyle style;

        static readonly (string name, Vector3 dir)[] Dirs =
        {
            ("FRONT (where you face)", Vector3.forward), ("BACK", Vector3.back),
            ("LEFT", Vector3.left), ("RIGHT", Vector3.right),
        };

        void Start()
        {
            int sr = AudioSettings.outputSampleRate;
            var clip = AudioClip.Create("bursts", sr, 1, sr, false);   // 1 s: 250 ms pink-ish burst + silence
            var d = new float[sr];
            var rng = new System.Random(1);
            float b0 = 0, b1 = 0, b2 = 0;
            for (int i = 0; i < sr / 4; i++)
            {
                float w = (float)(rng.NextDouble() * 2 - 1);
                b0 = 0.99765f * b0 + w * 0.0990460f; b1 = 0.96300f * b1 + w * 0.2965164f; b2 = 0.57000f * b2 + w * 1.0526913f;
                float env = Mathf.Min(1f, Mathf.Min(i, sr / 4 - i) / (0.01f * sr));
                d[i] = 0.25f * (b0 + b1 + b2 + w * 0.1848f) * env;
            }
            clip.SetData(d, 0);
            testSource.clip = clip;
            testSource.loop = true;
            testSource.volume = 0f;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-facingtest") >= 0) StartCoroutine(FacingTest());
        }

        IEnumerator FacingTest()
        {
            // -facingtest: checks that the ears turn with the player. Uses steady white noise and two
            // binaural cues measured on the final stereo output:
            //   ITD - which ear the sound reaches first (cross-correlation, +ms = right ear first).
            //         This is the dominant low-frequency cue and the most robust sign of direction.
            //   ILD - level difference above ~2 kHz (first difference of the signal), where the head
            //         shadow is strong. Broadband level is a poor test: most noise energy is low
            //         frequency, where both ears get almost the same level.
            // Part A: source fixed relative to the head (front / right / left) at four headings.
            // Part B: source fixed in the WORLD 2 m to the east (screen-right) of the player while the
            //         player turns: facing north it must be on the right, facing east in front,
            //         facing south on the left, facing west behind (balanced).
            var mover = listener.GetComponentInParent<PlayerMover>();
            testSource.clip = WhiteNoise();
            testSource.loop = true;
            yield return new WaitForSeconds(3f);
            Toggle();
            int fails = 0;

            IEnumerator Check(string label, int expectSide, System.Action<bool> done)
            {
                yield return new WaitForSeconds(1.0f);   // let the simulation and HRTF interpolation settle
                double itdSum = 0, lSum = 0, rSum = 0; int n = 0;
                for (int k = 0; k < 8; k++)
                {
                    Measure(out double itd, out double hl, out double hr);
                    itdSum += itd; lSum += hl; rSum += hr; n++;
                    yield return new WaitForSeconds(0.1f);
                }
                double itdMs = itdSum / n, ild = 10 * System.Math.Log10((rSum + 1e-12) / (lSum + 1e-12));
                bool ok = expectSide == 0 ? System.Math.Abs(itdMs) < 0.15 && System.Math.Abs(ild) < 4
                                          : expectSide * itdMs > 0.25 && expectSide * ild > 3;
                Debug.Log($"[FacingTest] {label}: ITD {itdMs:+0.00;-0.00} ms, HF R-L {ild:+0.0;-0.0} dB, expected " +
                          $"{(expectSide == 0 ? "centred" : expectSide > 0 ? "right" : "left")} -> {(ok ? "PASS" : "FAIL")}");
                done(ok);
            }

            // Part A: relative to the head
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
            {
                if (mover != null) mover.SetFacing(yaw);
                foreach (var (dir, side) in new[] { (0, 0), (3, 1), (2, -1) })   // front, right, left
                {
                    Place(dir);
                    yield return Check($"A facing {yaw:F0} deg, source {Dirs[dir].name}", side, ok => { if (!ok) fails++; });
                }
            }
            // Part B: source fixed in the world, east of the player
            worldFixed = true;
            foreach (var (yaw, side, what) in new[] { (0f, 1, "east source, facing north"), (90f, 0, "east source, facing east"),
                                                     (180f, -1, "east source, facing south"), (270f, 0, "east source, facing west (behind)") })
            {
                if (mover != null) mover.SetFacing(yaw);
                yield return Check("B " + what, side, ok => { if (!ok) fails++; });
            }
            worldFixed = false;
            Debug.Log(fails == 0 ? "[FacingTest] all PASS" : $"[FacingTest] {fails} FAIL");
            Application.Quit(fails == 0 ? 0 : 1);
        }

        bool worldFixed;   // facing test part B: keep the source east of the player instead of head-relative

        static AudioClip WhiteNoise()
        {
            int sr = AudioSettings.outputSampleRate;
            var d = new float[sr * 2];
            var rng = new System.Random(7);
            for (int i = 0; i < d.Length; i++) d[i] = 0.2f * (float)(rng.NextDouble() * 2 - 1);
            var c = AudioClip.Create("white", d.Length, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        /// ITD in ms (+ = right ear leads) from the cross-correlation peak within +-1 ms, and the
        /// energy of the first difference (a gentle high-pass) in each ear.
        static void Measure(out double itdMs, out double hfL, out double hfR)
        {
            const int N = 4096;
            var l = new float[N]; var r = new float[N];
            AudioListener.GetOutputData(l, 0);
            AudioListener.GetOutputData(r, 1);
            int sr = AudioSettings.outputSampleRate, maxLag = sr / 1000;
            double best = double.MinValue; int bestLag = 0;
            for (int lag = -maxLag; lag <= maxLag; lag++)
            {
                double c = 0;
                for (int i = maxLag; i < N - maxLag; i++) c += l[i] * r[i + lag];
                if (c > best) { best = c; bestLag = lag; }
            }
            // r[i + lag] matches l[i]: a positive lag means the right channel is LATE, i.e. the left ear leads
            itdMs = -1000.0 * bestLag / sr;
            hfL = hfR = 0;
            for (int i = 1; i < N; i++)
            {
                double dl = l[i] - l[i - 1], dr = r[i] - r[i - 1];
                hfL += dl * dl; hfR += dr * dr;
            }
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F2)) Toggle();
            if (!active) return;
            if (Input.GetKeyDown(KeyCode.Alpha1)) Place(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Place(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) Place(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) Place(3);
            if (Input.GetKeyDown(KeyCode.Alpha5)) { cycling = !cycling; nextCycle = 0; }
            if (cycling && Time.time >= nextCycle) { Place(cycleIndex++ % 4); nextCycle = Time.time + 2f; }
            // keep the source fixed relative to the listener's head while you walk and turn
            var yaw = worldFixed ? Quaternion.identity : Quaternion.Euler(0f, listener.eulerAngles.y, 0f);
            testSource.transform.position = listener.position + yaw * (worldFixed ? Vector3.right : current) * 2f;
        }

        Vector3 current = Vector3.forward;

        void Place(int i)
        {
            current = Dirs[i].dir;
            label = "Test source: " + Dirs[i].name + ", 2 m";
        }

        void Toggle()
        {
            active = !active;
            if (active)
            {
                others = FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a != testSource).ToArray();
                vols = others.Select(a => a.volume).ToArray();
                foreach (var a in others) a.volume = 0f;
                testSource.volume = 1f;
                if (!testSource.isPlaying) testSource.Play();
                Place(0);
            }
            else
            {
                for (int i = 0; i < others.Length; i++) others[i].volume = vols[i];
                testSource.volume = 0f;
                testSource.Stop();   // no need to keep simulating a silent source
                cycling = false;
                label = "";
            }
        }

        void OnGUI()
        {
            if (!active) return;
            if (style == null) style = new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(Screen.width / 2 - 260, Screen.height - 90, 520, 70),
                    label + "\n1 front  2 back  3 left  4 right  5 cycle   F2 exit", style);
        }
    }
}
