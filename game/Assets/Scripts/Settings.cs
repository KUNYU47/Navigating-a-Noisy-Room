using System.Linq;
using UnityEngine;

namespace NoisyRoom
{
    /// All player settings in one place, remembered in PlayerPrefs. Test runs (-selftest, -flowtest,
    /// -facingtest, -irtest, -crowdtest, -musictest, -defaulttuning) always use the defaults and never
    /// write, so their measurements are reproducible and they don't overwrite the player's choices.
    /// (The F4 audio tuning has its own JSON file, see DistanceTuning; the CRT strength / distortion
    /// live in CrtEffect.)
    public static class Settings
    {
        static readonly string[] TestArgs = { "-selftest", "-flowtest", "-facingtest", "-irtest", "-crowdtest", "-musictest", "-defaulttuning", "-uitest", "-bleedtest", "-eventtest" };
        static bool? isTest;
        public static bool IsTest => isTest ??= System.Environment.GetCommandLineArgs().Any(a => TestArgs.Contains(a));
        public static bool HasArg(string a) => System.Environment.GetCommandLineArgs().Contains(a);

        static float F(string key, float def) => IsTest ? def : PlayerPrefs.GetFloat(key, def);
        static void Put(string key, float v) { if (!IsTest) PlayerPrefs.SetFloat(key, v); }

        public const float DefaultMusicDb = 10f, DefaultDuckDb = -6f, DefaultAudioGlitches = 0.5f;

        /// AudioListener volume 0..1.
        public static float MasterVolume { get => F("master_volume", 1f); set => Put("master_volume", Mathf.Clamp01(value)); }
        /// Voices on top of everything else, dB (DistanceTuning applies it).
        public static float VoicesDb { get => F("voices_db", 0f); set => Put("voices_db", Mathf.Clamp(value, -24f, 6f)); }
        /// Dance-floor music trim, dB (GameFlow applies it).
        public static float MusicDb { get => F("music_db_v2", DefaultMusicDb); set => Put("music_db_v2", Mathf.Clamp(value, -24f, 10f)); }
        /// How much the room is turned down while Wes's voice sample plays: 0, -6 or -12 dB.
        public static float DuckDb { get => F("duck_db", DefaultDuckDb); set => Put("duck_db", value); }
        /// Small "..." bubble over a character who is talking, only when the player stands within 2 m.
        public static bool SpeakerBubbles { get => F("speaker_bubbles", 1f) > 0.5f; set => Put("speaker_bubbles", value ? 1f : 0f); }
        /// Occasional tape-style glitches on the sound (0 = off).
        public static float AudioGlitches { get => F("audio_glitches", DefaultAudioGlitches); set => Put("audio_glitches", Mathf.Clamp01(value)); }
        /// Level of the positional crowd events (laughter, cheers, glasses), dB.
        public static float CrowdEventsDb { get => F("crowd_events_db", 0f); set => Put("crowd_events_db", Mathf.Clamp(value, -20f, 10f)); }
        /// Left side panel (objectives + notes) open / notes section open.
        public static bool? TestPanelOpen;   // -uitest only
        public static bool PanelOpen { get => TestPanelOpen ?? F("panel_open", 1f) > 0.5f; set => Put("panel_open", value ? 1f : 0f); }
        public static bool NotesOpen { get => F("notes_open", 1f) > 0.5f; set => Put("notes_open", value ? 1f : 0f); }

        /// UI scale: 0.9, 1.0, 1.15 or 1.3.
        public static float? TestUiScale;
        public static float UiScale { get => TestUiScale ?? F("ui_scale", 1f); set => Put("ui_scale", value); }

        /// Pause menu "Reset sound to defaults": forgets the player's sound choices (not the F4 tuning file).
        public static void ResetSound()
        {
            if (IsTest) return;
            foreach (var k in new[] { "master_volume", "voices_db", "music_db_v2", "duck_db", "audio_glitches", "crowd_events_db" }) PlayerPrefs.DeleteKey(k);
        }

        public static void Save() { if (!IsTest) PlayerPrefs.Save(); }
    }
}
