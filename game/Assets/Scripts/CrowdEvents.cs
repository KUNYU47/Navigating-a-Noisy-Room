using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if STEAMAUDIO_ENABLED
using SteamAudio;
#endif
using Vector3 = UnityEngine.Vector3;

namespace NoisyRoom
{
    /// Positional crowd events: bursts of laughter (every 4-12 s), glass clinks (2-6 s), a cheer
    /// (40-90 s) and a dropped glass (2-4 min), each from a random filler seat, through a pool of six
    /// 3D sources (Unity panning with a gentle distance fade, Walla mixer group; not Steam Audio, see
    /// Awake). The one-shots baked into the crowd loops sit 7-13 dB under the bed and were inaudible;
    /// these stand out over the bed (level checked with -eventtest), with +-5 % pitch. Never closer than 2.5 m to the player, and never within 2 m of
    /// a pair while that pair has a tagged (clue / decoder / lure) line. Clips: Resources/CrowdEvents
    /// (tools/crowd_events.py, CC0). Level: Settings.CrowdEventsDb (F4 "Crowd events"). Off in the
    /// measurement tests.
    public class CrowdEvents : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindFirstObjectByType<CrowdEvents>() != null || GameObject.Find("Walla") == null) return;
            new GameObject("CrowdEvents").AddComponent<CrowdEvents>();
        }

        public static CrowdEvents Instance { get; private set; }
        /// Event level relative to one walla emitter's volume: +4..+10 dB over the local bed (measured, see -crowdtest).
        public const float BaseVolume = 0.35f;
        static readonly (string kind, float min, float max, float lo, float hi)[] Schedule =
        {
            // dB over one walla emitter; the bed is 12 emitters, so these land about +4..+10 dB over the
            // local bed a few metres away (checked with -eventtest)
            ("laugh", 4f, 12f, 8f, 14f), ("clink", 2f, 6f, 8f, 12f), ("cheer", 40f, 90f, 9f, 13f), ("smash", 120f, 240f, 10f, 14f),
        };

        readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        readonly Dictionary<string, float> next = new Dictionary<string, float>();
        List<Vector3> seats;
        Transform player;
        public bool Running = true;
        public int Played { get; private set; }

        void Awake()
        {
            Instance = this;
            foreach (var c in Resources.LoadAll<AudioClip>("CrowdEvents"))
            {
                string k = c.name.Split('_')[0];
                clips[k] = (clips.TryGetValue(k, out var a) ? a : new AudioClip[0]).Append(c).ToArray();
            }
            var walla = GameObject.Find("Walla").GetComponentsInChildren<AudioSource>().FirstOrDefault();
            for (int i = 0; i < 6; i++)
            {
                var go = new GameObject($"CrowdEvent_{i + 1}");
                go.transform.SetParent(transform);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false; a.loop = false;
                // Unity's own 3D panning, not the Steam Audio spatializer: Steam Audio sources added at run
                // time crashed the phonon plugin on quit. Short crowd one-shots do not need HRTF; the
                // distance fade is a gentle custom curve, gain = (1.5 m / r)^0.6 (about -3.6 dB per doubling).
                a.spatialize = false; a.spatialBlend = 1f; a.spread = 60f;
                a.dopplerLevel = 0f;
                a.rolloffMode = AudioRolloffMode.Custom;
                a.minDistance = 1f; a.maxDistance = 25f;
                a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Fade());
                if (walla != null) a.outputAudioMixerGroup = walla.outputAudioMixerGroup;
                pool.Add(a);
            }
            if (new[] { "-facingtest", "-irtest", "-musictest", "-bleedtest", "-crowdtest" }.Any(Settings.HasArg)) Running = false;
        }

        void Start()
        {
            seats = GameObject.Find("Crowd") != null
                ? GameObject.Find("Crowd").transform.Cast<Transform>().Where(t => t.name.StartsWith("Filler_") && t.name.Split('_').Length == 2)
                    .Select(t => new Vector3(t.position.x, 1.2f, t.position.z)).ToList()
                : new List<Vector3>();
            var pm = FindFirstObjectByType<PlayerMover>();
            player = pm != null ? pm.transform : null;
            foreach (var s in Schedule) next[s.kind] = Time.time + Random.Range(s.min, s.max) * 0.5f;
            Debug.Log($"[CrowdEvents] {pool.Count} sources, {seats.Count} seats, clips: " + string.Join(", ", clips.Select(kv => $"{kv.Key} {kv.Value.Length}")));
        }

        void Update()
        {
            var clock = SceneClock.Instance;
            var flow = GameFlow.Instance;
            bool live = Running && clock != null && clock.Started && !clock.Paused && flow != null && flow.state == GameFlow.State.Lounge;
            if (!live) { if (clock != null && clock.Paused) foreach (var a in pool) if (a.isPlaying) a.Stop(); return; }
            foreach (var s in Schedule)
            {
                if (Time.time < next[s.kind]) continue;
                next[s.kind] = Time.time + Random.Range(s.min, s.max);
                Trigger(s.kind, Random.Range(s.lo, s.hi));
            }
        }

        /// Plays one event of a kind at a random allowed seat (or at `at`), `db` over one walla emitter.
        public bool Trigger(string kind, float db, Vector3? at = null)
        {
            if (!clips.TryGetValue(kind, out var set) || set.Length == 0) return false;
            var clip = set[Random.Range(0, set.Length)];
            var clock = SceneClock.Instance;
            double t = clock != null && clock.Started ? clock.LoopTime : 0;
            Vector3 pos;
            if (at != null) pos = at.Value;
            else
            {
                var ok = seats.Where(p => player == null || Flat(p - player.position) >= 2.5f)
                              .Where(p => !SpeechTimeline.TaggedNear(p, 2f, t, t + clip.length)).ToList();
                if (ok.Count == 0) return false;
                pos = ok[Random.Range(0, ok.Count)];
            }
            var src = pool.FirstOrDefault(a => !a.isPlaying) ?? pool[0];
            src.transform.position = pos;
            src.clip = clip;
            src.pitch = Random.Range(0.95f, 1.05f);
            // the clips are cut 10 dB hotter than the walla loops (-14 vs -24 dBFS RMS); a single event also has
            // to stand out against twelve emitters (checked with -eventtest)
            src.volume = Mathf.Min(1f, BaseVolume * Mathf.Pow(10f, (db - 10f + Settings.CrowdEventsDb) / 20f));
            src.Play();
            Played++;
            return true;
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        static AnimationCurve Fade()
        {
            var c = new AnimationCurve();
            for (int i = 0; i <= 50; i++)
            {
                float r = 25f * i / 50f;
                c.AddKey(r / 25f, Mathf.Clamp01(Mathf.Pow(1.5f / Mathf.Max(r, 1.5f), 0.6f)));
            }
            return c;
        }
    }
}
