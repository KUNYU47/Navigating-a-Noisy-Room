using System.Collections.Concurrent;
using UnityEngine;

namespace NoisyRoom
{
    /// Occasional tape / VHS-style glitches on the final mix, to match the CRT picture. Sits on the
    /// AudioListener (OnAudioFilterRead sees the whole output). Every 25-60 s one short event of
    /// 80-350 ms: a wow/flutter pitch wobble, a muffled dropout (low-pass dip, about -8 dB, never
    /// silence) or a light bit-/sample-rate crush. Each has 15 ms fades, so there are no clicks.
    /// Never during a tagged clue line anywhere in the room (cues.csv tags via SpeechTimeline) and never
    /// while Wes's voice sample plays. Strength: Settings.AudioGlitches (0 = off, default 0.5); off in
    /// test runs. Events are logged.
    public class AudioGlitch : MonoBehaviour
    {
        enum Kind { None, Wow, Muffle, Crush }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var l = FindFirstObjectByType<AudioListener>();
            if (l != null && l.GetComponent<AudioGlitch>() == null) l.gameObject.AddComponent<AudioGlitch>();
        }

        // shared with the audio thread
        volatile int kind; volatile float amount;
        int remaining, total, sr;
        float phase, lpL, lpR, holdL, holdR; int holdN;
        readonly float[] delay = new float[4096 * 2]; int wpos;
        readonly ConcurrentQueue<string> log = new ConcurrentQueue<string>();

        float nextAt;
        System.Random rng = new System.Random();

        void Start() { sr = AudioSettings.outputSampleRate; Schedule(); }

        void Schedule() => nextAt = Time.unscaledTime + 25f + (float)rng.NextDouble() * 35f;

        /// Fires one glitch now (for tests); returns false if blocked by the clue / reference guard.
        public bool Fire(int forceKind = 0)
        {
            var clock = SceneClock.Instance;
            var flow = GameFlow.Instance;
            if (flow != null && flow.ReferencePlaying) return false;
            if (clock != null && clock.Started && SpeechTimeline.AnyTagged(clock.LoopTime - 0.1, clock.LoopTime + 0.45)) return false;
            int k = forceKind > 0 ? forceKind : 1 + rng.Next(3);
            float ms = 80f + (float)rng.NextDouble() * 270f;
            total = remaining = (int)(ms / 1000f * sr);
            phase = 0; holdN = 0;
            amount = Mathf.Max(0.2f, Settings.AudioGlitches);
            kind = k;
            log.Enqueue($"{(Kind)k} {ms:F0} ms at loop {(clock != null && clock.Started ? clock.LoopTime : 0):F1}");
            return true;
        }

        void Update()
        {
            while (log.TryDequeue(out var s)) { SessionLog.Event("audio_glitch", s); Debug.Log("[AudioGlitch] " + s); }
            float a = Settings.IsTest ? 0f : Settings.AudioGlitches;
            var flow = GameFlow.Instance;
            if (a <= 0f || flow == null || flow.state != GameFlow.State.Lounge || Ui.Paused) { if (Time.unscaledTime > nextAt) Schedule(); return; }
            if (Time.unscaledTime < nextAt || kind != 0) return;
            if (!Fire()) { nextAt = Time.unscaledTime + 1.5f; return; }   // blocked: try again shortly
            Schedule();
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            int n = data.Length / channels;
            for (int i = 0; i < n; i++)
            {
                int iL = i * channels, iR = channels > 1 ? iL + 1 : iL;
                float L = data[iL], R = data[iR];
                // keep a short history for the pitch wobble (always written so it is warm)
                delay[wpos * 2] = L; delay[wpos * 2 + 1] = R;
                int k = kind;
                if (k != 0 && remaining > 0)
                {
                    int done = total - remaining;
                    float fade = Mathf.Min(1f, Mathf.Min(done, remaining) / (0.015f * sr));
                    float amt = amount * fade;
                    float oL = L, oR = R;
                    if (k == (int)Kind.Wow)
                    {
                        // read 2-10 ms behind with a 7 Hz wobble: a tape speed flutter
                        phase += 2f * Mathf.PI * 7f / sr;
                        float dly = (0.006f + 0.004f * Mathf.Sin(phase)) * sr * (0.5f + 0.5f * amt);
                        float rp = wpos - dly; while (rp < 0) rp += 4096;
                        int r0 = (int)rp; float f = rp - r0; int r1 = (r0 + 1) % 4096;
                        oL = Mathf.Lerp(delay[r0 * 2], delay[r1 * 2], f);
                        oR = Mathf.Lerp(delay[r0 * 2 + 1], delay[r1 * 2 + 1], f);
                    }
                    else if (k == (int)Kind.Muffle)
                    {
                        float c = 0.06f;                                   // ~500 Hz one-pole low-pass
                        lpL += c * (L - lpL); lpR += c * (R - lpR);
                        oL = lpL * 0.4f; oR = lpR * 0.4f;                  // about -8 dB, never silent
                    }
                    else if (k == (int)Kind.Crush)
                    {
                        if (holdN-- <= 0) { holdN = 3; holdL = L; holdR = R; }  // ~12 kHz sample-and-hold
                        const float q = 1f / 48f;                         // ~6-bit steps
                        oL = Mathf.Round(holdL / q) * q; oR = Mathf.Round(holdR / q) * q;
                    }
                    L = Mathf.Lerp(L, oL, amt); R = Mathf.Lerp(R, oR, amt);
                    if (--remaining <= 0) kind = 0;
                }
                else { lpL = L; lpR = R; }
                data[iL] = L; if (channels > 1) data[iR] = R;
                wpos = (wpos + 1) % 4096;
            }
        }
    }
}
