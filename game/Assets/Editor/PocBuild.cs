using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NoisyRoom.EditorTools
{
    /// Unity -batchmode -projectPath game -executeMethod NoisyRoom.EditorTools.PocBuild.Windows -quit
    /// Unity -batchmode -projectPath game -executeMethod NoisyRoom.EditorTools.PocBuild.MacOS -quit
    public static class PocBuild
    {
        const string Exe = "Navigating a Noisy Room";

        [MenuItem("Noisy Room/4a. Build Windows x64")]
        public static void Windows() => Run(BuildTarget.StandaloneWindows64, $"Builds/Windows/{Exe}.exe");

        [MenuItem("Noisy Room/4b. Build macOS Universal")]
        public static void MacOS()
        {
            EditorUserBuildSettings.SetPlatformSettings("Standalone", "OSXUniversal", "Architecture", "x64ARM64");
            Run(BuildTarget.StandaloneOSX, $"Builds/macOS/{Exe}.app");
        }

        static void Run(BuildTarget target, string path)
        {
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { PocSceneBuilder.ScenePath },
                locationPathName = path,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                // release build; add -dev to the Unity command line for a development build (full Player.log detail)
                options = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-dev") >= 0 ? BuildOptions.Development : BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Debug.Log($"[PocBuild] {target}: {s.result}, {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors -> {path}");
            if (s.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        /// Unity ad-hoc signs the app before PostProcessBuild runs, so editing a file inside it breaks the signature
        /// and macOS says the downloaded app is damaged. Sign it again with Unity's own tool, after the last edit.
        /// (By reflection: the class is only there when Mac Build Support is installed.)
        static void SignAgain(string app)
        {
            System.Reflection.MethodInfo sign = null;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                sign ??= asm.GetType("UnityEditor.OSXStandalone.MacOSCodeSigning")?.GetMethod("CodeSignAppBundle", new[] { typeof(string) });
            if (sign == null) throw new BuildFailedException("[PocBuild] MacOSCodeSigning.CodeSignAppBundle not found: the app would be called damaged on a Mac");
            sign.Invoke(null, new object[] { app });
            Debug.Log("[PocBuild] signed again: " + app);
        }

        /// macOS: tell Mono exactly where Steam Audio's libraries are, instead of relying on
        /// Unity's plugin-name lookup (which failed on a Catalina MacBook with DllNotFoundException: phonon).
        [UnityEditor.Callbacks.PostProcessBuild(100)]
        public static void AddMacDllMap(BuildTarget target, string path)
        {
            if (target != BuildTarget.StandaloneOSX) return;
            string cfg = Path.Combine(path, "Contents", "MonoBleedingEdge", "etc", "mono", "config");
            if (!File.Exists(cfg)) { Debug.LogWarning("[PocBuild] mono config not found: " + cfg); return; }
            string text = File.ReadAllText(cfg);
            if (text.Contains("dll=\"phonon\"")) return;
            string map =
                "  <dllmap dll=\"phonon\" target=\"@executable_path/../PlugIns/phonon.bundle/Contents/MacOS/phonon\" os=\"osx\"/>\n" +
                "  <dllmap dll=\"audioplugin_phonon\" target=\"@executable_path/../PlugIns/audioplugin_phonon.bundle/Contents/MacOS/audioplugin_phonon\" os=\"osx\"/>\n";
            text = text.Replace("</configuration>", map + "</configuration>");
            File.WriteAllText(cfg, text);
            Debug.Log("[PocBuild] added Steam Audio dllmap to " + cfg);
            SignAgain(path);
        }
    }
}
