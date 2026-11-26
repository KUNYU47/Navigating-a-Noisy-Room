using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace NoisyRoom.EditorTools
{
    /// Creates Assets/Audio/NoisyRoom.mixer with the groups from docs/01-architecture.md section 5:
    ///   Master
    ///   ├─ Room      (ducked by the reference player)
    ///   │   ├─ Dialogue
    ///   │   ├─ Walla
    ///   │   └─ Music
    ///   └─ UI
    /// Unity has no public API for building mixers, so this uses the editor's internal
    /// AudioMixerController by reflection (stable across 2019-2022). If that fails it logs a
    /// warning and the game simply runs without groups.
    public static class PocMixer
    {
        public const string Path = "Assets/Audio/NoisyRoom.mixer";

        public static Dictionary<string, AudioMixerGroup> CreateOrLoad()
        {
            var result = new Dictionary<string, AudioMixerGroup>();
            try
            {
                var asm = typeof(EditorWindow).Assembly;
                var ctrlType = asm.GetType("UnityEditor.Audio.AudioMixerController");
                var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(Path);
                if (mixer == null)
                {
                    var create = ctrlType.GetMethod("CreateMixerControllerAtPath", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    mixer = (AudioMixer)create.Invoke(null, new object[] { Path });
                    var master = ctrlType.GetProperty("masterGroup").GetValue(mixer);
                    var newGroup = ctrlType.GetMethod("CreateNewGroup", new[] { typeof(string), typeof(bool) });
                    var addChild = ctrlType.GetMethods().First(m => m.Name == "AddChildToParent" && m.GetParameters().Length == 2);
                    object Make(string name, object parent)
                    {
                        var g = newGroup.Invoke(mixer, new object[] { name, false });
                        addChild.Invoke(mixer, new[] { g, parent });
                        return g;
                    }
                    var room = Make("Room", master);
                    Make("Dialogue", room); Make("Walla", room); Make("Music", room);
                    Make("UI", master);
                    // expose Room volume so ReferencePlayer can duck it
                    var vol = asm.GetType("UnityEditor.Audio.AudioMixerGroupController").GetMethod("GetGUIDForVolume").Invoke(room, null);
                    var exposedType = asm.GetType("UnityEditor.Audio.ExposedAudioParameter");
                    var p = Activator.CreateInstance(exposedType);
                    exposedType.GetField("guid").SetValue(p, vol);
                    exposedType.GetField("name").SetValue(p, "RoomVolume");
                    var arr = Array.CreateInstance(exposedType, 1); arr.SetValue(p, 0);
                    ctrlType.GetProperty("exposedParameters").SetValue(mixer, arr);
                    EditorUtility.SetDirty(mixer);
                    AssetDatabase.SaveAssets();
                }
                foreach (var g in mixer.FindMatchingGroups(string.Empty)) result[g.name] = g;
                Debug.Log("[PocMixer] groups: " + string.Join(", ", result.Keys));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PocMixer] could not create mixer groups, continuing without: " + e);
            }
            return result;
        }
    }
}
