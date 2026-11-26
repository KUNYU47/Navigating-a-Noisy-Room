using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
#if STEAMAUDIO_ENABLED
using SteamAudio;
#endif

namespace NoisyRoom.EditorTools
{
    /// Exports the Steam Audio scene, generates probes, bakes static-source reflections
    /// for every Steam Audio Baked Source and bakes pathing, all without UI.
    ///   Unity -batchmode -projectPath game -executeMethod NoisyRoom.EditorTools.PocBake.BakeAll -quit
    /// In the editor: Noisy Room > 3. Bake Steam Audio (same steps as the Steam Audio menu/inspector buttons).
    public static class PocBake
    {
        [MenuItem("Noisy Room/3. Bake Steam Audio")]
        public static void BakeAll()
        {
#if !STEAMAUDIO_ENABLED
            throw new Exception("STEAMAUDIO_ENABLED not defined");
#else
            var scene = EditorSceneManager.OpenScene(PocSceneBuilder.ScenePath, OpenSceneMode.Single);
            var t0 = DateTime.Now;

            SteamAudioManager.ExportScene(scene, false);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[PocBake] scene exported");

            var batches = UnityEngine.Object.FindObjectsByType<SteamAudioProbeBatch>(FindObjectsSortMode.None);
            foreach (var b in batches)
            {
                b.GenerateProbes();
                EditorUtility.SetDirty(b);
                Debug.Log($"[PocBake] {b.name}: {b.GetNumProbes()} probes");
            }
            EditorSceneManager.SaveScene(scene);

            // One object at a time: the per-object BeginBake() exists in every Steam Audio 4.x
            // (the batch overloads only arrived in 4.7).
            var sources = UnityEngine.Object.FindObjectsByType<SteamAudioBakedSource>(FindObjectsSortMode.None);
            foreach (var s in sources)
            {
                s.BeginBake();
                Wait("reflections for " + s.name);
                s.UpdateBakedDataStatistics();
                EditorUtility.SetDirty(s);
            }

            foreach (var b in batches.Where(b => b.name.Contains("Pathing")))
            {
                b.BeginBake();
                Wait("pathing for " + b.name);
            }
            foreach (var b in batches) EditorUtility.SetDirty(b);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            foreach (var s in sources)
                Debug.Log($"[PocBake] {s.name}: {s.GetTotalDataSize() / 1024} KB baked");
            foreach (var b in batches)
                Debug.Log($"[PocBake] {b.name}: {b.GetNumLayers()} layers, probe data {b.probeDataSize / 1024} KB");
            Debug.Log($"[PocBake] done in {(DateTime.Now - t0).TotalSeconds:F0} s");
#endif
        }

#if STEAMAUDIO_ENABLED
        /// Baker runs on a worker thread and is normally finished by EditorApplication.update,
        /// which does not tick while a batch-mode method is running, so pump it here.
        static void Wait(string what)
        {
            var update = typeof(Baker).GetMethod("InEditorUpdate", BindingFlags.NonPublic | BindingFlags.Static);
            var last = DateTime.Now;
            while (Baker.IsBakeActive())
            {
                Thread.Sleep(250);
                update?.Invoke(null, null);
                if ((DateTime.Now - last).TotalSeconds > 30)
                {
                    last = DateTime.Now;
                    Debug.Log($"[PocBake] baking {what}...");
                }
            }
            Debug.Log($"[PocBake] finished {what}");
        }
#endif
    }
}
