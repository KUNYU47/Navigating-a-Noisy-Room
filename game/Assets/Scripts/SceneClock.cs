using UnityEngine;

namespace NoisyRoom
{
    /// Picks one random start offset (0-300 s), sets timeSamples on every looping
    /// source to that value and starts them all on the same DSP time, so every
    /// stem, walla and music loop stays sample-locked.
    public class SceneClock : MonoBehaviour
    {
        public const double LoopSeconds = 300.0;
        public AudioSource[] sources;
        [Tooltip("Extra loop offset in seconds per entry of sources (same order; missing = 0). Lets two emitters " +
                 "share one clip without being sample-aligned, which would comb-filter.")]
        public float[] extraOffsets;
        readonly System.Collections.Generic.Dictionary<AudioSource, double> extra = new System.Collections.Generic.Dictionary<AudioSource, double>();
        [Tooltip("< 0 picks a random offset each run")]
        public float fixedOffsetSeconds = -1f;
        [Tooltip("Start the loops on Start(). GameFlow turns this off and calls StartAll() when the player enters the lounge.")]
        public bool autoStart = true;
        public bool Started { get; private set; }

        public static SceneClock Instance { get; private set; }
        public double StartDsp { get; private set; }
        public double OffsetSeconds { get; private set; }

        /// True while the game is paused: the voices are stopped and the loop time stands still. The crowd and
        /// the music may keep playing (see Pause).
        public bool Paused { get; private set; }
        double pausedAt;

        public double LoopTime
        {
            get
            {
                if (Paused) return pausedAt;
                double t = System.Math.Max(0, AudioSettings.dspTime - StartDsp) + OffsetSeconds;   // hold until a scheduled start
                t %= LoopSeconds;
                return t < 0 ? t + LoopSeconds : t;
            }
        }

        void Awake()
        {
            Instance = this;
            if (sources != null && extraOffsets != null)
                for (int i = 0; i < sources.Length && i < extraOffsets.Length; i++)
                    if (sources[i] != null && extraOffsets[i] != 0f) extra[sources[i]] = extraOffsets[i];
        }

        /// Gives one source its own offset into the loop (added to the shared offset), e.g. a second
        /// emitter that reuses a walla clip. Call before StartAll; Seek keeps it.
        public void SetExtraOffset(AudioSource s, double seconds) { if (s != null) extra[s] = seconds; }

        int SampleAt(AudioSource s, double t)
        {
            extra.TryGetValue(s, out double e);
            double v = ((t + e) * s.clip.frequency) % s.clip.samples;
            return (int)(v < 0 ? v + s.clip.samples : v);
        }

        void Start()
        {
            if (autoStart) StartAll();
        }

        public void StartAll()
        {
            if (Started) return;
            Started = true;
            if (sources == null || sources.Length == 0)
                sources = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);

            OffsetSeconds = fixedOffsetSeconds >= 0 ? fixedOffsetSeconds : Random.Range(0f, (float)LoopSeconds);
            StartDsp = AudioSettings.dspTime + 0.2;
            foreach (var s in sources)
            {
                if (s == null || s.clip == null) continue;
                s.loop = true;
                s.playOnAwake = false;
                s.Stop();
                s.timeSamples = SampleAt(s, OffsetSeconds);
                s.PlayScheduled(StartDsp);
            }
            Debug.Log($"[SceneClock] {sources.Length} loops scheduled at dsp {StartDsp:F3}, offset {OffsetSeconds:F2} s");
        }

        /// Moves every loop to the same point in the 5:00 cycle (the timeline slider). The player
        /// stays where they are; only the conversations jump. All sources restart together on one
        /// DSP time a moment ahead, so they stay sample-locked after the jump.
        public void Seek(double loopTime) => Seek(loopTime, true);

        void Seek(double loopTime, bool log)
        {
            if (!Started) return;
            if (Paused) { pausedAt = ((loopTime % LoopSeconds) + LoopSeconds) % LoopSeconds; if (log) SessionLog.Event("seek", $"{pausedAt:F1}"); return; }
            double t = loopTime % LoopSeconds;
            if (t < 0) t += LoopSeconds;
            double dsp = AudioSettings.dspTime + 0.08;
            foreach (var s in sources)
            {
                if (s == null || s.clip == null) continue;
                s.Stop();
                s.timeSamples = SampleAt(s, t);
                s.PlayScheduled(dsp);
            }
            StartDsp = dsp;
            OffsetSeconds = t;   // LoopTime == t at dsp
            if (log) SessionLog.Event("seek", $"{t:F1}");
        }

        static bool IsVoice(AudioSource s) => s.transform.parent != null && s.transform.parent.name == "Speakers";
        bool backgroundStopped;

        /// Real pause: stops the voices and freezes the loop time; Resume() restarts them, sample-locked, from
        /// the same point. With keepBackground the crowd and the music play on (GameFlow turns the room down),
        /// otherwise they stop too. Can be called again while paused to stop the background as well.
        public void Pause(bool keepBackground = false)
        {
            if (!Started) return;
            if (!Paused) { pausedAt = LoopTime; Paused = true; backgroundStopped = false; }
            if (!keepBackground) backgroundStopped = true;
            foreach (var s in sources) if (s != null && (backgroundStopped || IsVoice(s))) s.Stop();
        }

        public void Resume()
        {
            if (!Paused) return;
            Paused = false;
            if (backgroundStopped) { Seek(pausedAt, false); return; }
            // only the voices restart: the crowd and the music went on without a break
            double dsp = AudioSettings.dspTime + 0.08;
            foreach (var s in sources)
            {
                if (s == null || s.clip == null || !IsVoice(s)) continue;
                s.Stop();
                s.timeSamples = SampleAt(s, pausedAt);
                s.PlayScheduled(dsp);
            }
            StartDsp = dsp;
            OffsetSeconds = pausedAt;
        }

        /// Jumps forward (+) or back (-) by a number of seconds, wrapping around the loop.
        public void Skip(double seconds) => Seek(LoopTime + seconds);
    }
}
