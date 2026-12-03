using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
#if STEAMAUDIO_ENABLED
using SteamAudio;
#endif

namespace NoisyRoom.EditorTools
{
    /// Small in-place changes to the existing Lounge scene, so the acoustic and lighting bakes stay
    /// valid (PocSceneBuilder makes the same objects when the scene is rebuilt from scratch):
    ///   * the lounge / dance-room party wall gets the PartyWall material (passes more bass) and the
    ///     Steam Audio scene is re-exported (transmission is simulated at run time from that export;
    ///     absorption and scattering are unchanged, so the baked reflections need no re-bake)
    ///   * every gray filler figure gets an invisible blocker capsule (keep-out layer 9)
    ///   * the reachability check runs again
    ///   Unity -batchmode -projectPath game -executeMethod NoisyRoom.EditorTools.PocPatch.Run -quit
    public static class PocPatch
    {
        /// Adds (or replaces) only the dance-floor crowd emitters; no bake or export needed.
        ///   -executeMethod NoisyRoom.EditorTools.PocPatch.DanceCrowd
        public static void DanceCrowd()
        {
#if STEAMAUDIO_ENABLED
            var scene = EditorSceneManager.OpenScene(PocSceneBuilder.ScenePath, OpenSceneMode.Single);
            SetDanceCrowd();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
#endif
        }

#if STEAMAUDIO_ENABLED
        static void SetDanceCrowd()
        {
            var clock = Object.FindFirstObjectByType<SceneClock>();
            var keepS = new System.Collections.Generic.List<AudioSource>();
            var keepO = new System.Collections.Generic.List<float>();
            for (int i = 0; i < clock.sources.Length; i++)
            {
                if (clock.sources[i] == null || clock.sources[i].name.StartsWith("Walla_Dance_")) continue;
                keepS.Add(clock.sources[i]);
                keepO.Add(clock.extraOffsets != null && i < clock.extraOffsets.Length ? clock.extraOffsets[i] : 0f);
            }
            var old = GameObject.Find("DanceCrowd");
            if (old != null) Object.DestroyImmediate(old);
            var groups = PocMixer.CreateOrLoad();
            foreach (var (src, offset) in PocSceneBuilder.AddDanceCrowd(n => groups.TryGetValue(n, out var g) ? g : null))
            {
                keepS.Add(src); keepO.Add(offset);
                if (src.outputAudioMixerGroup == null) Debug.LogError("[PocPatch] no Walla mixer group");
            }
            clock.sources = keepS.ToArray(); clock.extraOffsets = keepO.ToArray();
            EditorUtility.SetDirty(clock);
            Debug.Log($"[PocPatch] dance-floor crowd set; the clock drives {keepS.Count} loops");
        }
#endif

        public static void Run()
        {
#if STEAMAUDIO_ENABLED
            var scene = EditorSceneManager.OpenScene(PocSceneBuilder.ScenePath, OpenSceneMode.Single);
            // -wall <material> (e.g. Plaster) puts another material on the party wall, for before/after tests
            var args = System.Environment.GetCommandLineArgs();
            int wi = System.Array.IndexOf(args, "-wall");
            string wallName = wi >= 0 && wi + 1 < args.Length ? args[wi + 1] : "PartyWall";
            var wall = PocSceneBuilder.Acoustic(wallName);
            Debug.Log("[PocPatch] party wall material: " + wallName);
            foreach (var n in new[] { "Room/Lounge/WallLeft_A", "Room/Lounge/WallLeft_B" })
            {
                var g = GameObject.Find(n).GetComponent<SteamAudioGeometry>();
                g.material = wall;
                EditorUtility.SetDirty(g);
            }
            int added = 0;
            var crowd = GameObject.Find("Crowd").transform;
            var figures = new System.Collections.Generic.List<Transform>();
            foreach (Transform t in crowd) if (t.name.StartsWith("Filler_") && t.name.Split('_').Length == 2) figures.Add(t);
            foreach (var t in figures)
            {
                if (crowd.Find(t.name + "_Blocker") != null) continue;
                PocSceneBuilder.AddBlocker(crowd, t.name, t.position.x, -t.position.z);
                added++;
            }
            Debug.Log($"[PocPatch] party wall material set, {added} filler blockers added");
            // crowd: 12 emitters over 8 distinct walla loops (SceneClock offsets keep the repeats apart)
            int clips = 0;
            foreach (var src in GameObject.Find("Walla").GetComponentsInChildren<AudioSource>())
            {
                int i = int.Parse(src.name.Substring("Walla_".Length));
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Ambience/amb_walla_{(i - 1) % PocSceneBuilder.WallaClips + 1:00}.wav");
                if (clip == null) { Debug.LogError("missing walla clip for " + src.name); continue; }
                if (src.clip != clip) { src.clip = clip; EditorUtility.SetDirty(src); clips++; }
            }
            Debug.Log($"[PocPatch] {clips} walla emitters got a new clip ({PocSceneBuilder.WallaClips} distinct loops)");
            SetDanceCrowd();
            PocSceneBuilder.CheckReach();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            SteamAudioManager.ExportScene(scene, false);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[PocPatch] Steam Audio scene re-exported");
#endif
        }
    }
}
