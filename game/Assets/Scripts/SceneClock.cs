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
        [Tooltip("< 0 picks a random offset each run")]
        public float fixedOffsetSeconds = -1f;
        [Tooltip("Start the loops on Start(). GameFlow turns this off and calls StartAll() when the player enters the lounge.")]
        public bool autoStart = true;
        public bool Started { get; private set; }

        public static SceneClock Instance { get; private set; }
        public double StartDsp { get; private set; }
        public double OffsetSeconds { get; private set; }

        public double LoopTime
        {
            get
            {
                double t = AudioSettings.dspTime - StartDsp + OffsetSeconds;
                t %= LoopSeconds;
                return t < 0 ? t + LoopSeconds : t;
            }
        }

        void Awake() { Instance = this; }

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
                int len = s.clip.samples;
                s.timeSamples = (int)((OffsetSeconds * s.clip.frequency) % len);
                s.PlayScheduled(StartDsp);
            }
            Debug.Log($"[SceneClock] {sources.Length} loops scheduled at dsp {StartDsp:F3}, offset {OffsetSeconds:F2} s");
        }
    }
}
