using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
#if STEAMAUDIO_ENABLED
using SteamAudio;
#endif
using Vector3 = UnityEngine.Vector3;

namespace NoisyRoom
{
    /// How voices and crowd walla fade with distance, and how much room sound they carry.
    ///
    /// Steam Audio's own distance model is physics-based 1/r (-6 dB per doubling from 1 m). That makes
    /// the pair next to you dominate and far pairs drop away fast. Here Steam Audio's distance
    /// attenuation is switched off for dialogue and walla and the gain of the direct path
    /// (SteamAudioSource.directMixLevel) is driven instead, every frame, from
    ///     gain = clamp((fadeStart / max(r, fadeStart))^k, floor, 1)
    /// smoothed with a time constant, so walking toward or away from a voice changes its level
    /// gradually. The baked reflections keep their own (physical) level, scaled by the reverb mix.
    /// Driving directMixLevel (not AudioSource.volume) leaves volume free for the tests and the
    /// ducking code that mute sources.
    ///
    /// F4 opens a dev panel with live sliders, presets, "Save as my settings" (written to
    /// <persistentDataPath>/audio_tuning.json and loaded at startup) and "Log values". It never shows
    /// who is talking. Test runs (-selftest, -flowtest, -facingtest, -irtest, -crowdtest,
    /// -defaulttuning) ignore the saved file so results are reproducible.
    public class DistanceTuning : MonoBehaviour
    {
        [System.Serializable]
        public class Tuning
        {
            public float voiceReverb = NaturalVoiceReverb;   // dialogue reflectionsMixLevel
            public float wallaReverb = NaturalWallaReverb;   // walla reflectionsMixLevel
            public float wallaDb = NaturalWallaDb;           // walla level relative to the scene
            // 2026-12-02: the player-tuned F4 values are the defaults (was 1.5 m / k 1.2 / -32 dB / 120 ms):
            // a gentler fade, so the far conversations stay audible as a "noisy room" instead of dropping away.
            public float fadeStart = 1.5f;                   // m, full level inside this
            public float k = 0.55f;                          // exponent: 1 = -6 dB per doubling, 0.55 = -3.3 dB
            public float floorDb = -15f;                     // never quieter than this
            public float smoothMs = 180f;                    // gain smoothing time constant
            // The baked reverb of a voice barely falls with distance in this room, so far pairs stayed
            // almost as loud as the near one (measured with -bleedtest). Beyond 2 m a voice's reverb is
            // turned down too: (2 m / r)^reverbFade, never below -24 dB. 0 = physical (off).
            public float reverbFade = 1.5f;
            public bool occlusion = true;                    // dialogue occlusion by furniture/walls
            public bool transmission = true;                 // dialogue transmission through geometry
            public float occlusionRadius = 0.7f;             // m, volumetric occlusion source radius
            public bool bilinearHrtf = true;                 // HRTF interpolation Bilinear (else Nearest)

            public Tuning Copy() => (Tuning)MemberwiseClone();
            public float ReverbGain(float r) => reverbFade <= 0f ? 1f : Mathf.Clamp(Mathf.Pow(2f / Mathf.Max(r, 2f), reverbFade), 0.063f, 1f);
            public float Gain(float r)
            {
                float g = Mathf.Pow(fadeStart / Mathf.Max(r, fadeStart), k);
                return Mathf.Clamp(g, Mathf.Pow(10f, floorDb / 20f), 1f);
            }
            public string Summary() =>
                $"voiceReverb {voiceReverb:F2}, wallaReverb {wallaReverb:F2}, wallaDb {wallaDb:+0.0;-0.0}, fadeStart {fadeStart:F2} m, " +
                $"k {k:F2}, floor {floorDb:F0} dB, reverbFade {reverbFade:F2}, smooth {smoothMs:F0} ms, occlusion {(occlusion ? "on" : "off")}, " +
                $"transmission {(transmission ? "on" : "off")}, occlusionRadius {occlusionRadius:F2} m, hrtf {(bilinearHrtf ? "bilinear" : "nearest")}" +
                (GameFlow.Instance != null ? $", music {GameFlow.Instance.MusicDb:+0;-0;0} dB" : "");
        }

        // "Natural": dialogue DRR about 0 dB at ~1.5 m (the room's critical distance). Measured with -irtest +
        // tools/rt60.py after the 2026-11-29 re-bake: DRR -5.0 dB at 1.46 m with mix 0.45, so 0.45 * 10^(-5/20) = 0.25.
        // 2026-12-02: raised to the player-tuned values (0.50 voice / 0.72 crowd; were 0.25 / 0.45), a roomier pub.
        public const float NaturalVoiceReverb = 0.50f;
        public const float NaturalWallaReverb = 0.72f;
        // Crowd trim: -7.5 dB put the 12 reverberant emitters about +3 dB over the old 5 dry walla; for the
        // denser, more chaotic loops (2026-11-29) the crowd is about 6 dB louder again, checked with -musictest so
        // speech stays >= 6 dB above music + crowd at every pair's listening spot.
        // 2026-12-02: the player-tuned crowd trim is -7.5 dB (was -1.0), so the voices sit clearly above the crowd.
        public const float NaturalWallaDb = -7.5f;

        /// The dance-floor crowd is this much louder than the lounge crowd (+5 dB; checked with -musictest).
        public const float DanceCrowdGain = 1.8f;

        public static Tuning Natural() => new Tuning();
        public static Tuning Dry() => new Tuning
        {
            voiceReverb = NaturalVoiceReverb * 0.5f, wallaReverb = NaturalWallaReverb * 0.5f, fadeStart = 1.2f, k = 1.5f,
            floorDb = -38f, smoothMs = 60f, occlusionRadius = 0.3f, reverbFade = 2.0f,
        };
        public static Tuning Roomy() => new Tuning
        {
            voiceReverb = NaturalVoiceReverb * 2f, wallaReverb = Mathf.Min(1f, NaturalWallaReverb * 1.6f),
            fadeStart = 1.8f, k = 0.45f, floorDb = -12f, smoothMs = 180f, occlusionRadius = 0.7f, reverbFade = 0.8f,
        };

        [System.NonSerialized] public Tuning settings = new Tuning();   // not saved in the scene: code defaults or the user's JSON
        public static DistanceTuning Instance { get; private set; }

        /// Voices volume (pause menu), dB on top of everything else (NoisyRoom.Settings.VoicesDb).
        public static float VoiceDb { get => NoisyRoom.Settings.VoicesDb; set => NoisyRoom.Settings.VoicesDb = value; }
        /// Off = Steam Audio's physics-based distance and the scene's reverb mix (used by -crowdtest for the "before" level).
        public bool Active { get; private set; } = true;

        class Entry
        {
            public AudioSource src; public bool walla, dance; public float gain = -1f;
#if STEAMAUDIO_ENABLED
            public SteamAudioSource sas; public float sceneReflMix; public bool sceneDist; public DistanceAttenuationInput sceneDistInput;
#endif
        }
        readonly List<Entry> entries = new List<Entry>();
        AudioListener listener;
        bool panel;
        /// The F4 panel (also opened by -uitest).
        public bool PanelOpen { get => panel; set => panel = value; }
        string note = "";
        Vector2 scroll;

        static string SavePath => Path.Combine(Application.persistentDataPath, "audio_tuning.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindFirstObjectByType<DistanceTuning>() != null) return;
            new GameObject("DistanceTuning").AddComponent<DistanceTuning>();
        }

        void Awake()
        {
            Instance = this;
            if (!NoisyRoom.Settings.IsTest && File.Exists(SavePath))
            {
                try { settings = JsonUtility.FromJson<Tuning>(File.ReadAllText(SavePath)) ?? new Tuning(); Debug.Log("[DistanceTuning] loaded " + SavePath); }
                catch (System.Exception e) { Debug.LogWarning("[DistanceTuning] could not read " + SavePath + ": " + e.Message); }
            }
        }

        void Start()
        {
            listener = FindFirstObjectByType<AudioListener>();
            foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (a.name == "DirectionTestSource" || a.spatialBlend < 0.5f) continue;
                string g = a.outputAudioMixerGroup != null ? a.outputAudioMixerGroup.name : "";
                bool walla = g == "Walla" || a.name.StartsWith("Walla_");
                bool dialogue = g == "Dialogue" || (a.transform.parent != null && a.transform.parent.name == "Speakers");
                if (!walla && !dialogue) continue;
                var e = new Entry { src = a, walla = walla, dance = a.name.StartsWith("Walla_Dance_") };
#if STEAMAUDIO_ENABLED
                e.sas = a.GetComponent<SteamAudioSource>();
                if (e.sas == null) continue;
                e.sceneReflMix = e.sas.reflectionsMixLevel;
                e.sceneDist = e.sas.distanceAttenuation;
                e.sceneDistInput = e.sas.distanceAttenuationInput;
#endif
                entries.Add(e);
            }
            Debug.Log($"[DistanceTuning] {entries.Count(e => !e.walla)} voices, {entries.Count(e => e.walla)} walla; {settings.Summary()}");
            Apply(true);
        }

        public void SetActive(bool on)
        {
            Active = on;
            foreach (var e in entries) e.gain = -1f;
            Apply(true);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F4)) panel = !panel;
            Apply(false);
        }

        void Apply(bool snap)
        {
            if (listener == null) return;
            var lp = listener.transform.position;
            float a = settings.smoothMs <= 0f ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 1000f / settings.smoothMs);
            float wallaGain = Mathf.Pow(10f, settings.wallaDb / 20f);
            float voiceGain = Mathf.Pow(10f, VoiceDb / 20f);
            foreach (var e in entries)
            {
                if (e.src == null) continue;
#if STEAMAUDIO_ENABLED
                var s = e.sas;
                if (!Active)
                {
                    s.distanceAttenuation = e.sceneDist;
                    s.distanceAttenuationInput = e.sceneDistInput;
                    s.directMixLevel = 1f;
                    s.reflectionsMixLevel = e.sceneReflMix;
                    continue;
                }
                float target = settings.Gain(Vector3.Distance(lp, e.src.transform.position));
                e.gain = snap || e.gain < 0f ? target : e.gain + (target - e.gain) * a;
                s.distanceAttenuation = false;
                s.directMixLevel = e.gain * (e.walla ? wallaGain * (e.dance ? DanceCrowdGain : 1f) : voiceGain);
                float dist = Vector3.Distance(lp, e.src.transform.position);
                s.reflectionsMixLevel = e.walla ? settings.wallaReverb * wallaGain : settings.voiceReverb * voiceGain * settings.ReverbGain(dist);
                if (!e.walla)
                {
                    s.occlusion = settings.occlusion;
                    s.transmission = settings.transmission;
                    s.occlusionRadius = settings.occlusionRadius;
                    s.interpolation = settings.bilinearHrtf ? HRTFInterpolation.Bilinear : HRTFInterpolation.Nearest;
                }
#endif
            }
        }

        // ---------------- F4 panel ----------------
        void OnGUI()
        {
            if (!panel) return;
            Ui.Canvas();
            GUI.depth = 0;
            float w = 460, h = Mathf.Min(Ui.H - 32, 760);
            var r = new Rect(Ui.W - w - 16, 16, w, h);
            GUI.Box(r, "", RetroStyle.Box);
            RetroStyle.Stripe(r);
            GUILayout.BeginArea(new Rect(r.x + 16, r.y + 24, r.width - 32, r.height - 36));
            GUILayout.Label("Audio tuning (F4)", RetroStyle.Heading2);
            scroll = GUILayout.BeginScrollView(scroll);
            var s = settings;
            float sw = r.width - 32 - 24;
            s.voiceReverb = RetroStyle.Slider("Voice reverb", s.voiceReverb, 0f, 1f, s.voiceReverb.ToString("F2"), sw);
            s.wallaReverb = RetroStyle.Slider("Crowd reverb", s.wallaReverb, 0f, 1f, s.wallaReverb.ToString("F2"), sw);
            s.wallaDb = RetroStyle.Slider("Crowd level", s.wallaDb, -12f, 6f, s.wallaDb.ToString("+0.0;-0.0") + " dB", sw);
            float ev = NoisyRoom.Settings.CrowdEventsDb;
            float nev = Mathf.Round(RetroStyle.Slider("Crowd events (laughs, glasses)", ev, -20f, 10f, ev.ToString("+0;-0;0") + " dB", sw));
            if (nev != ev) NoisyRoom.Settings.CrowdEventsDb = nev;
            if (GameFlow.Instance != null)
            {
                float m = Mathf.Round(RetroStyle.Slider("Dance-floor music", GameFlow.Instance.MusicDb, -24f, 10f, GameFlow.Instance.MusicDb.ToString("+0;-0;0") + " dB", sw));
                if (m != GameFlow.Instance.MusicDb) GameFlow.Instance.MusicDb = m;
            }
            float gl = NoisyRoom.Settings.AudioGlitches;
            float ngl = Mathf.Round(RetroStyle.Slider("Audio glitches", gl, 0f, 1f, gl <= 0 ? "off" : Mathf.RoundToInt(gl * 100) + " %", sw) * 20f) / 20f;
            if (ngl != gl) NoisyRoom.Settings.AudioGlitches = ngl;
            s.fadeStart = RetroStyle.Slider("Fade starts at", s.fadeStart, 1f, 3f, s.fadeStart.ToString("F2") + " m", sw);
            s.k = RetroStyle.Slider("Fade steepness k (1 = physical)", s.k, 0.3f, 2f, s.k.ToString("F2"), sw);
            s.floorDb = RetroStyle.Slider("Quietest level", s.floorDb, -40f, -6f, s.floorDb.ToString("F0") + " dB", sw);
            s.reverbFade = RetroStyle.Slider("Room sound fades with distance", s.reverbFade, 0f, 3f, s.reverbFade <= 0 ? "off" : s.reverbFade.ToString("F2"), sw);
            s.smoothMs = RetroStyle.Slider("Level smoothing", s.smoothMs, 0f, 500f, s.smoothMs.ToString("F0") + " ms", sw);
            s.occlusionRadius = RetroStyle.Slider("Occlusion softness", s.occlusionRadius, 0.1f, 1f, s.occlusionRadius.ToString("F2") + " m", sw);
            s.occlusion = GUILayout.Toggle(s.occlusion, "  Occlusion", RetroStyle.Toggle);
            s.transmission = GUILayout.Toggle(s.transmission, "  Transmission", RetroStyle.Toggle);
            s.bilinearHrtf = GUILayout.Toggle(s.bilinearHrtf, "  Smooth HRTF", RetroStyle.Toggle);
            GUILayout.Label("Voice level at 2 / 4 / 8 m: " + Db(s.Gain(2)).ToString("F1") + " / " + Db(s.Gain(4)).ToString("F1") + " / " + Db(s.Gain(8)).ToString("F1") + " dB", RetroStyle.Small);
            GUILayout.EndScrollView();
            GUILayout.Space(RetroStyle.S2);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Dry", RetroStyle.ButtonSmall, GUILayout.Height(RetroStyle.ButtonH))) { settings = Dry(); note = "Preset: Dry"; }
            if (GUILayout.Button("Natural", RetroStyle.ButtonSmall, GUILayout.Height(RetroStyle.ButtonH))) { settings = Natural(); note = "Preset: Natural"; }
            if (GUILayout.Button("Roomy", RetroStyle.ButtonSmall, GUILayout.Height(RetroStyle.ButtonH))) { settings = Roomy(); note = "Preset: Roomy"; }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save as my settings", RetroStyle.ButtonSmall, GUILayout.Height(RetroStyle.ButtonH))) Save();
            if (GUILayout.Button("Reset to defaults", RetroStyle.ButtonSmall, GUILayout.Height(RetroStyle.ButtonH))) { settings = Natural(); note = "Defaults restored (not saved yet)"; }
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Log values", RetroStyle.ButtonSmall, GUILayout.Height(RetroStyle.ButtonH)))
            {
                Debug.Log("[DistanceTuning] " + settings.Summary());
                note = "Written to the log: " + settings.Summary();
            }
            GUILayout.Label(note.Length > 0 ? note : " ", RetroStyle.Small);
            GUILayout.EndArea();
        }

        static float Db(float g) => 20f * Mathf.Log10(Mathf.Max(g, 1e-6f));

        void Save()
        {
            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(settings, true));
                note = "Saved to " + SavePath;
                Debug.Log("[DistanceTuning] saved " + SavePath + ": " + settings.Summary());
            }
            catch (System.Exception e) { note = "Could not save: " + e.Message; }
        }
    }
}
