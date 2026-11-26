using System.IO;
using UnityEditor;
using UnityEngine;

namespace NoisyRoom.EditorTools
{
    /// Project settings for the PoC. Batch:  Unity -batchmode -projectPath game -executeMethod NoisyRoom.EditorTools.PocProjectSetup.Run -quit
    public static class PocProjectSetup
    {
        public const int AcousticOnlyLayer = 8;   // ceilings: in the Steam Audio scene, culled by the camera

        [MenuItem("Noisy Room/1. Configure Project")]
        public static void Run()
        {
            PlayerSettings.productName = "Navigating a Noisy Room";
            PlayerSettings.companyName = "PSY475";
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 800;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, "edu.psy475.noisyroom");
            // macOS Universal (Intel 64-bit + Apple Silicon)
            EditorUserBuildSettings.SetPlatformSettings("Standalone", "OSXUniversal", "Architecture", "x64ARM64");

            var defines = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
            if (!defines.Contains("STEAMAUDIO_ENABLED"))
                PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, defines.Length > 0 ? defines + ";STEAMAUDIO_ENABLED" : "STEAMAUDIO_ENABLED");

            // Audio: Steam Audio spatializer + ambisonic decoder, 48 kHz, Good latency (512)
            AudioSettings.SetSpatializerPluginName("Steam Audio Spatializer");
            var audioMgr = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
            if (audioMgr.Length > 0)
            {
                var so = new SerializedObject(audioMgr[0]);
                SetInt(so, "m_SampleRate", 48000);
                SetInt(so, "m_DSPBufferSize", 512);
                SetInt(so, "m_DefaultSpeakerMode", (int)AudioSpeakerMode.Stereo);
                var sp = so.FindProperty("m_SpatializerPlugin"); if (sp != null) sp.stringValue = "Steam Audio Spatializer";
                var am = so.FindProperty("m_AmbisonicDecoderPlugin"); if (am != null) am.stringValue = "Steam Audio Ambisonics";
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Layer 8 = AcousticOnly
            var tags = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tags.Length > 0)
            {
                var so = new SerializedObject(tags[0]);
                var layers = so.FindProperty("layers");
                layers.GetArrayElementAtIndex(AcousticOnlyLayer).stringValue = "AcousticOnly";
                layers.GetArrayElementAtIndex(9).stringValue = "KeepOut";
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            ImportAudio();
            AssetDatabase.SaveAssets();
            Debug.Log("[PocProjectSetup] done. Spatializer=" + AudioSettings.GetSpatializerPluginName());
        }

        static void SetInt(SerializedObject so, string name, int v)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = v; else Debug.LogWarning("AudioManager property not found: " + name);
        }

        /// Copies stems/ambience from ../audio into Assets/Audio and applies the import settings from the doc.
        [MenuItem("Noisy Room/Re-import Audio From ../audio")]
        public static void ImportAudio()
        {
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            Copy(Path.Combine(repo, "audio", "stems"), "Assets/Audio/Stems", "*.wav");
            Copy(Path.Combine(repo, "audio", "ambience"), "Assets/Audio/Ambience", "*.wav");
            Copy(Path.Combine(repo, "audio", "dialogue"), "Assets/Audio/Reference", "ref_wit_*.wav");
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (AudioImporter)AssetImporter.GetAtPath(path);
                var s = imp.defaultSampleSettings;
                bool longLoop = !path.Contains("/Reference/");
                s.loadType = longLoop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.8f;
                s.preloadAudioData = true;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                imp.defaultSampleSettings = s;
                imp.forceToMono = true;
                imp.loadInBackground = false;
                imp.SaveAndReimport();
            }
        }

        static void Copy(string src, string dstAssets, string pattern)
        {
            if (!Directory.Exists(src)) { Debug.LogWarning("missing " + src); return; }
            string dst = Path.Combine(Application.dataPath, "..", dstAssets);
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src, pattern))
                File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
        }
    }
}
