using UnityEngine;

namespace NoisyRoom
{
    /// Checks at startup that Steam Audio's native library loaded. If macOS Gatekeeper blocked
    /// phonon.bundle (unsigned app from a download), Steam Audio never starts and every
    /// Steam Audio component throws NullReferenceException. This shows what to do instead.
    public class StartupCheck : MonoBehaviour
    {
        string problem;
        GUIStyle style;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("libSystem.dylib")] static extern System.IntPtr dlopen(string path, int mode);
        [System.Runtime.InteropServices.DllImport("libSystem.dylib")] static extern System.IntPtr dlerror();
#endif

        void Start()
        {
            Debug.Log($"[StartupCheck] {SystemInfo.operatingSystem}, {SystemInfo.processorType}, dataPath {Application.dataPath}, " +
                      $"spatializer '{AudioSettings.GetSpatializerPluginName()}', {AudioSettings.outputSampleRate} Hz");
            if (Application.dataPath.Contains("AppTranslocation"))
                Debug.LogWarning("[StartupCheck] App is running from a Gatekeeper App Translocation path (quarantined download).");
#if STEAMAUDIO_ENABLED
            bool ok;
            try { ok = SteamAudio.SteamAudioManager.Singleton != null && SteamAudio.SteamAudioManager.Context != null && SteamAudio.SteamAudioManager.Context.Get() != System.IntPtr.Zero; }
            catch (System.Exception e) { ok = false; Debug.LogError("[StartupCheck] Steam Audio check threw: " + e); }
            if (!ok)
            {
                problem = "Steam Audio did not start (its native library could not be loaded).\n\n" +
                          (Application.platform == RuntimePlatform.OSXPlayer
                            ? "On a Mac, quit the game and run in Terminal:\n" +
                              "  xattr -dr com.apple.quarantine \"Navigating a Noisy Room.app\"\n" +
                              "  codesign --force --deep --sign - \"Navigating a Noisy Room.app\"\n" +
                              "then open the app again."
                            : "Check that the Plugins folder next to the game was unzipped completely.");
                Debug.LogError("[StartupCheck] " + problem);
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
                // Ask dyld directly why the library will not load (missing symbol, blocked, wrong arch...).
                // On macOS Application.dataPath is <app>/Contents.
                foreach (var lib in new[] { "phonon.bundle/Contents/MacOS/phonon", "audioplugin_phonon.bundle/Contents/MacOS/audioplugin_phonon" })
                {
                    string path = Application.dataPath + "/PlugIns/" + lib;
                    bool exists = System.IO.File.Exists(path);
                    var h = dlopen(path, 2 /* RTLD_NOW */);
                    string why;
                    if (h != System.IntPtr.Zero) why = "loads fine with dlopen";
                    else { var e = dlerror(); why = e == System.IntPtr.Zero ? "dlopen failed (no dlerror text)" : System.Runtime.InteropServices.Marshal.PtrToStringAnsi(e); }
                    Debug.LogError($"[StartupCheck] {lib}: exists={exists}; {why}");
                    problem += $"\n\n{lib} (exists={exists}): {why}";
                }
#endif
            }
            else Debug.Log("[StartupCheck] Steam Audio OK");
#endif
        }

        void OnGUI()
        {
            if (problem == null) return;
            Ui.Canvas();
            GUI.depth = -50;
            if (style == null) style = new GUIStyle(RetroStyle.Box) { fontSize = RetroStyle.Emph, wordWrap = true, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(24, 24, 24, 24) };
            GUI.Box(new Rect(40, 40, Ui.W - 80, Ui.H - 80), problem, style);
        }
    }
}
