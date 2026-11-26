using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
#if STEAMAUDIO_ENABLED
using SteamAudio;
#endif
using Vector3 = UnityEngine.Vector3;
using Material = UnityEngine.Material;

namespace NoisyRoom.EditorTools
{
    /// Generates Assets/Scenes/Lounge.unity from docs/01-architecture.md.
    /// Doc coordinates (x right, y down from the top-left corner of the lounge) map to
    /// Unity X = x, Z = -y, Y = height.
    ///   Unity -batchmode -projectPath game -executeMethod NoisyRoom.EditorTools.PocSceneBuilder.Build -quit
    public static class PocSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Lounge.unity";
        const string AcousticDir = "Assets/Acoustics";
        const float LW = 16f, LD = 10f, LH = 3.2f;        // lounge
        const float DW = 12f, DD = 14f, DH = 6f;          // dance room (behind the left wall)
        const float ArchY0 = 3.5f, ArchY1 = 6.5f, ArchH = 2.6f;
        const float T = 0.2f;                             // wall thickness
        const float KeepOut = 1.2f;                       // min listener-speaker distance
        const float PlayerRadius = 0.25f;
        const float ReflectionsMix = 0.2f;                // see IrCapture / tools/rt60.py

        struct Speaker { public string id, name, clip; public float x, y, h; public Speaker(string i, string n, string c, float x, float y, float h) { id = i; name = n; clip = c; this.x = x; this.y = y; this.h = h; } }

        static readonly Speaker[] Speakers =
        {
            new Speaker("WIT", "Wes",   "p1_wit", 14.8f, 4.0f, 1.2f),
            new Speaker("MIA", "Mia",   "p1_mia", 14.8f, 5.2f, 1.2f),
            new Speaker("DEC", "Theo",  "p2_dec",  8.0f, 5.0f, 1.6f),
            new Speaker("JUN", "June",  "p2_jun",  8.9f, 5.4f, 1.6f),
            new Speaker("BAR", "Rosa",  "p3_bar",  7.0f, 0.7f, 1.6f),
            new Speaker("REG", "Frank", "p3_reg",  7.6f, 1.7f, 1.2f),
            new Speaker("BNC", "Dre",   "p4_bnc", 10.0f, 9.3f, 1.6f),
            new Speaker("COA", "Priya", "p4_coa", 11.4f, 9.4f, 1.6f),
        };

        static readonly Vector2[] Walla = { new Vector2(13.0f, 6.8f), new Vector2(5.5f, 4.2f), new Vector2(4.2f, 1.8f), new Vector2(12.6f, 7.9f), new Vector2(3.0f, 8.2f) };

        static Vector3 P(float x, float y, float h) => new Vector3(x, h, -y);

        static readonly Dictionary<string, Material> visMats = new Dictionary<string, Material>();
#if STEAMAUDIO_ENABLED
        static readonly Dictionary<string, SteamAudioMaterial> acMats = new Dictionary<string, SteamAudioMaterial>();
#endif

        [MenuItem("Noisy Room/2. Build Lounge Scene")]
        public static void Build()
        {
#if !STEAMAUDIO_ENABLED
            throw new System.Exception("STEAMAUDIO_ENABLED is not defined: import SteamAudio.unitypackage and run PocProjectSetup.Run first.");
#else
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory(AcousticDir);
            Directory.CreateDirectory("Assets/Materials");
            AssetDatabase.Refresh();
            visMats.Clear(); acMats.Clear();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            ConfigureSteamAudioSettings();

            var root = new GameObject("Room");
            var lounge = new GameObject("Lounge"); lounge.transform.SetParent(root.transform);
            var dance = new GameObject("DanceRoom"); dance.transform.SetParent(root.transform);
            var furniture = new GameObject("Furniture"); furniture.transform.SetParent(root.transform);

            // ---------------- Lounge shell ----------------
            Box(lounge, "Floor", 0, 0, LW, LD, -0.1f, 0f, "floor", "LoungeFloor");
            Box(lounge, "Ceiling", 0, 0, LW, LD, LH, LH + 0.1f, "ceiling", "AcousticTile", PocProjectSetup.AcousticOnlyLayer);
            Box(lounge, "WallTop_Bar", -T, -T, LW + T, 0, 0, LH, "brick", "Plaster");
            Box(lounge, "WallBottom_Entrance", -T, LD, LW + T, LD + T, 0, LH, "wall", "Plaster");
            Box(lounge, "WallRight_Brick", LW, -T, LW + T, LD + T, 0, LH, "brick", "Brick");
            // Left wall (x = 0) is shared with the dance room, which spans y -2..12 and is 6 m tall. Archway y 3.5-6.5, 2.6 m high.
            float dy0 = -2f, dy1 = 12f;
            Box(lounge, "WallLeft_A", -T, dy0, 0, ArchY0, 0, DH, "wall", "Plaster");
            Box(lounge, "WallLeft_B", -T, ArchY1, 0, dy1, 0, DH, "wall", "Plaster");
            Box(lounge, "Archway_Lintel", -T, ArchY0, 0, ArchY1, ArchH, DH, "wall", "Plaster", PocProjectSetup.AcousticOnlyLayer);  // hidden from the top-down camera so the opening reads
            // Above the lounge ceiling the other lounge walls end; close the gap over the lounge so the dance room stays sealed
            // (the x=0 wall already rises to 6 m).

            // ---------------- Dance room ----------------
            Box(dance, "DanceFloor", -DW, dy0, -T, dy1, -0.1f, 0f, "dancefloor", "CrowdFloor");
            Box(dance, "DanceCeiling", -DW, dy0, -T, dy1, DH, DH + 0.2f, "ceiling", "DanceWall", PocProjectSetup.AcousticOnlyLayer);
            Box(dance, "DanceWallLeft", -DW - T, dy0 - T, -DW, dy1 + T, 0, DH, "dancewall", "DanceWall");
            Box(dance, "DanceWallTop", -DW - T, dy0 - T, -T, dy0, 0, DH, "dancewall", "DanceWall");
            Box(dance, "DanceWallBottom", -DW - T, dy1, -T, dy1 + T, 0, DH, "dancewall", "DanceWall");

            // ---------------- Furniture ----------------
            // Bar along the top wall: back shelves + mirror (glass), counter between Rosa (y 0.7) and Frank (y 1.7)
            Box(furniture, "BarShelves_Mirror", 3.0f, 0f, 12.0f, 0.3f, 0f, 2.4f, "glass", "Glass");
            Box(furniture, "BarCounter", 3.0f, 1.05f, 12.0f, 1.35f, 0f, 1.1f, "bar", "Wood");
            Box(furniture, "BarEnd_L", 2.7f, 0.3f, 3.0f, 1.35f, 0f, 1.1f, "bar", "Wood");
            Box(furniture, "BarEnd_R", 12.0f, 0.3f, 12.3f, 1.35f, 0f, 1.1f, "bar", "Wood");
            Box(furniture, "BarStool_Frank", 7.4f, 1.55f, 7.8f, 1.95f, 0f, 0.75f, "seat", "Upholstery");

            // Corner booth on the right wall (Wes y 4.0, Mia y 5.2, both seated at x 14.8)
            Booth(furniture, "Booth_P1", 14.2f, 16.0f, 3.4f, 5.8f, tableX0: 14.3f, tableX1: 15.9f);
            // more booths along the right and bottom walls (empty, acoustic dressing)
            Booth(furniture, "Booth_R2", 14.2f, 16.0f, 0.8f, 2.8f, 14.3f, 15.9f);
            Booth(furniture, "Booth_R3", 14.2f, 16.0f, 6.6f, 8.6f, 14.3f, 15.9f);

            // High table, centre (Theo, June stand)
            Box(furniture, "HighTable_P2", 8.15f, 4.9f, 8.75f, 5.5f, 0f, 1.05f, "table", "Wood");
            // lounge tables with low seats
            foreach (var t in new[] { new Vector2(4.0f, 3.2f), new Vector2(4.2f, 6.6f), new Vector2(11.3f, 3.4f), new Vector2(11.6f, 6.6f), new Vector2(2.2f, 8.8f) })
            {
                Box(furniture, "Table", t.x - 0.4f, t.y - 0.4f, t.x + 0.4f, t.y + 0.4f, 0f, 0.75f, "table", "Wood");
                Box(furniture, "Seat", t.x - 0.4f, t.y - 1.0f, t.x + 0.4f, t.y - 0.6f, 0f, 0.45f, "seat", "Upholstery");
                Box(furniture, "Seat", t.x - 0.4f, t.y + 0.6f, t.x + 0.4f, t.y + 1.0f, 0f, 0.45f, "seat", "Upholstery");
            }
            // Coat check counter (Priya behind it, against the bottom wall) and the entrance rope
            Box(furniture, "CoatCheck_Counter", 10.8f, 8.55f, 12.6f, 8.85f, 0f, 1.1f, "bar", "Wood");
            Box(furniture, "CoatCheck_Side", 12.6f, 8.55f, 12.9f, 10f, 0f, 1.1f, "bar", "Wood");
            Box(furniture, "CoatRack", 11.0f, 9.75f, 12.6f, 10f, 0.2f, 1.9f, "seat", "Upholstery");
            Box(furniture, "RopePost_A", 8.9f, 8.6f, 9.05f, 8.75f, 0f, 1.0f, "post", "Wood");
            Box(furniture, "RopePost_B", 10.45f, 8.6f, 10.6f, 8.75f, 0f, 1.0f, "post", "Wood");
            Box(furniture, "CaseBoard", 6.6f, 9.85f, 8.2f, 10f, 0.8f, 2.0f, "board", "Wood");

            // ---------------- Visual-only dressing (no acoustic effect) ----------------
            Patch("EntranceRug", 8.6f, 8.8f, 10.9f, 10f, 0.01f, "rug");
            Patch("FireExitDoor", 14.6f, -0.2f, 15.8f, 0.05f, LH + 0.01f, "door");
            Patch("FireExitSign", 14.75f, -0.15f, 15.65f, 0.0f, LH + 0.02f, "exit");
            Label("FIRE EXIT", 15.2f, 0.3f, new Color(0.5f, 1f, 0.6f), 0.022f);
            Label("BAR", 7.5f, 0.15f, new Color(1f, 0.85f, 0.6f, 0.7f), 0.03f);
            Label("COAT CHECK", 11.7f, 9.88f, new Color(1f, 0.85f, 0.6f, 0.75f), 0.02f);
            Label("CASE BOARD", 7.4f, 9.6f, new Color(0.7f, 1f, 0.7f), 0.02f);
            Label("ENTRANCE", 9.75f, 9.9f, new Color(1f, 1f, 1f, 0.55f), 0.018f);
            Label("DANCE FLOOR", -6f, 5f, new Color(1f, 0.5f, 1f, 0.9f), 0.06f);

            // ---------------- Probe batches ----------------
            var probes = new GameObject("Probes");
            var lb = new GameObject("ProbeBatch_Lounge");
            lb.transform.SetParent(probes.transform);
            lb.transform.position = P(LW / 2, LD / 2, LH / 2);
            lb.transform.localScale = new Vector3(LW - 0.2f, LH, LD - 0.2f);
            var loungeBatch = lb.AddComponent<SteamAudioProbeBatch>();
            loungeBatch.placementStrategy = ProbeGenerationType.UniformFloor;
            loungeBatch.horizontalSpacing = 1.0f;
            loungeBatch.heightAboveFloor = 1.6f;
            loungeBatch.asset = DataAsset("ProbeBatch_Lounge");

            var pb = new GameObject("ProbeBatch_Pathing");
            pb.transform.SetParent(probes.transform);
            // covers dance room + lounge (x -12..16, y -2..12) so paths can be found through the archway
            pb.transform.position = P((-DW + LW) / 2, (dy0 + dy1) / 2, DH / 2);
            pb.transform.localScale = new Vector3(DW + LW - 0.2f, DH, dy1 - dy0 - 0.2f);
            var pathBatch = pb.AddComponent<SteamAudioProbeBatch>();
            pathBatch.placementStrategy = ProbeGenerationType.UniformFloor;
            pathBatch.horizontalSpacing = 1.5f;
            pathBatch.heightAboveFloor = 1.6f;
            pathBatch.asset = DataAsset("ProbeBatch_Pathing");

            // Static mesh holder (normally created by Steam Audio > Export Active Scene with a save dialog)
            var sm = new GameObject("Steam Audio Static Mesh");
            var smc = sm.AddComponent<SteamAudioStaticMesh>();
            smc.asset = DataAsset("Lounge_StaticMesh");
            smc.sceneNameWhenExported = "Lounge";

            // ---------------- Speakers ----------------
            var spk = new GameObject("Speakers");
            var groups = PocMixer.CreateOrLoad();
            AudioMixerGroupOrNull = n => groups.TryGetValue(n, out var g) ? g : null;
            var allSources = new List<AudioSource>();
            foreach (var s in Speakers)
            {
                var go = new GameObject($"{s.id}_{s.name}");
                go.transform.SetParent(spk.transform);
                go.transform.position = P(s.x, s.y, s.h);
                var src = AddSource(go, $"Assets/Audio/Stems/{s.clip}.wav", 1f, "Dialogue");
                var sas = go.AddComponent<SteamAudioSource>();
                VoiceSettings(sas);
                var baked = go.AddComponent<SteamAudioBakedSource>();
                baked.influenceRadius = 30f;
                baked.useAllProbeBatches = false;
                // Every probe batch the simulator loads must carry this source's reflections layer:
                // a batch without it (the pathing batch) crashed iplSimulatorRunReflections once the
                // listener came near its probes (Steam Audio 4.8.1).
                baked.probeBatches = new[] { loungeBatch, pathBatch };
                sas.reflections = true;
                sas.reflectionsType = ReflectionsType.BakedStaticSource;
                sas.currentBakedSource = baked;
                // Decode the baked reflections binaurally (HRTF). Without this Steam Audio pans the
                // ambisonic reverb, which sounds in-the-head and badly placed against the HRTF direct sound.
                sas.applyHRTFToReflections = true;
                // Steam Audio's baked reverb came out ~12 dB hotter than the room's physics predicts
                // (DRR -12 dB at 1.5 m vs ~0 dB expected for RT60 0.7 s); trim it to match.
                sas.reflectionsMixLevel = ReflectionsMix;
                allSources.Add(src);

                // Character token: identical neutral discs, no speaking indicator.
                var partner = Speakers[System.Array.FindIndex(Speakers, o => o.id == Partner[s.id])];
                Sprite(go.transform, s.name.ToLowerInvariant(), s.x, s.y, partner.x - s.x, partner.y - s.y, 0.9f);
                // keep-out cylinder: listener stays >= 1.2 m away
                var ko = new GameObject("KeepOut");
                ko.layer = 9;
                ko.transform.SetParent(go.transform);
                ko.transform.position = P(s.x, s.y, 1.0f);
                var cap = ko.AddComponent<CapsuleCollider>();
                cap.radius = KeepOut - PlayerRadius;
                cap.height = 4f;
            }

            // ---------------- Dance-floor PA (pathing + transmission) ----------------
            var pa = new GameObject("DanceFloorPA");
            var paPos = new[] { new Vector2(-10.5f, 0.5f), new Vector2(-10.5f, 9.5f) };
            var paClip = new[] { "Assets/Audio/Ambience/mus_dancefloor_l.wav", "Assets/Audio/Ambience/mus_dancefloor_r.wav" };
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject(i == 0 ? "PA_L" : "PA_R");
                go.transform.SetParent(pa.transform);
                go.transform.position = P(paPos[i].x, paPos[i].y, 3.0f);
                var src = AddSource(go, paClip[i], 1f, "Music");
                var sas = go.AddComponent<SteamAudioSource>();
                sas.directBinaural = true;
                sas.distanceAttenuation = true;
                sas.distanceAttenuationInput = DistanceAttenuationInput.PhysicsBased;
                sas.airAbsorption = true;
                sas.occlusion = true;
                sas.occlusionType = OcclusionType.Raycast;
                sas.transmission = true;
                sas.transmissionType = TransmissionType.FrequencyDependent;
                sas.maxTransmissionSurfaces = 2;
                sas.reflections = false;
                sas.pathing = true;
                sas.pathingProbeBatch = pathBatch;
                sas.pathValidation = true;
                sas.findAlternatePaths = true;
                sas.pathingMixLevel = 1f;
                sas.applyHRTFToPathing = true;
                allSources.Add(src);
                Token(go.transform, paPos[i].x, paPos[i].y, 0.6f, "pa");
            }

            // ---------------- Walla (direct path only, parametric-cheap) ----------------
            var walla = new GameObject("Walla");
            for (int i = 0; i < Walla.Length; i++)
            {
                var go = new GameObject($"Walla_{i + 1:00}");
                go.transform.SetParent(walla.transform);
                go.transform.position = P(Walla[i].x, Walla[i].y, 1.4f);
                var src = AddSource(go, $"Assets/Audio/Ambience/amb_walla_{i + 1:00}.wav", 0.35f, "Walla");
                var sas = go.AddComponent<SteamAudioSource>();
                sas.distanceAttenuation = true;
                sas.distanceAttenuationInput = DistanceAttenuationInput.PhysicsBased;
                sas.airAbsorption = true;
                sas.occlusion = true;
                allSources.Add(src);
            }

            // ---------------- Player + listener ----------------
            var player = new GameObject("Player");
            player.transform.position = P(6f, 9f, 0f);
            var cc = player.AddComponent<CharacterController>();
            cc.radius = PlayerRadius;
            cc.height = 1.8f;
            cc.center = new Vector3(0, 0.95f, 0);
            cc.skinWidth = 0.02f;
            cc.stepOffset = 0.05f;
            player.AddComponent<PlayerMover>();
            player.GetComponent<PlayerMover>().sprite = Sprite(player.transform, "player", 6f, 9f, 0f, -1f, 0.9f);
            var rig = new GameObject("ListenerRig");
            rig.transform.SetParent(player.transform);
            rig.transform.localPosition = new Vector3(0, 1.6f, 0);
            rig.AddComponent<AudioListener>();
            var sal = rig.AddComponent<SteamAudioListener>();
            sal.applyReverb = false;
            rig.AddComponent<ListenerRig>();

            // ---------------- Camera ----------------
            var camGo = new GameObject("TopDownCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.9f;
            cam.transform.position = new Vector3(7.4f, 20f, -LD / 2);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f);
            cam.cullingMask = ~((1 << PocProjectSetup.AcousticOnlyLayer) | (1 << 9));
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 40f;

            // ---------------- Systems ----------------
            var sys = new GameObject("Systems");
            var clock = sys.AddComponent<SceneClock>();
            clock.sources = allSources.ToArray();
            clock.autoStart = false;   // GameFlow starts the loops when the player enters the lounge
            var dbg = sys.AddComponent<DebugOverlay>();
            dbg.player = player.transform;
            sys.AddComponent<SelfTest>().player = player.transform;
            sys.AddComponent<StartupCheck>();
            var ir = sys.AddComponent<IrCapture>();
            ir.player = player.transform;
            ir.measuringSource = GameObject.Find("Speakers/WIT_Wes").GetComponent<AudioSource>();
            var testGo = new GameObject("DirectionTestSource");
            var testSrc = AddSource(testGo, null, 0f, "Room");
            var testSas = testGo.AddComponent<SteamAudioSource>();
            VoiceSettings(testSas);   // direct path only (no baked data for a moving source)
            var dt = sys.AddComponent<DirectionTest>();
            dt.listener = rig.transform;
            dt.testSource = testSrc;

            // ---------------- Game flow (headphone check, briefing, notebook, case board, hints) ----------------
            var flow = sys.AddComponent<GameFlow>();
            flow.player = player.GetComponent<PlayerMover>();
            flow.caseBoard = GameObject.Find("Room/Furniture/CaseBoard").transform;
            flow.clock = clock;
            flow.uiSource = TwoD(sys, "UISound", "UI");
            flow.referenceSource = TwoD(sys, "ReferencePlayer", "UI");
            flow.referenceClips = new[] { "ref_wit_001", "ref_wit_002" }
                .Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Reference/{n}.wav")).ToArray();
            if (flow.referenceClips.Any(c => c == null)) Debug.LogError("missing reference clips in Assets/Audio/Reference");
            var anyGroup = AudioMixerGroupOrNull("Room");
            flow.mixer = anyGroup != null ? anyGroup.audioMixer : null;
            sys.AddComponent<SessionLog>().player = player.transform;
            // Steam Audio Manager is created automatically at run time (RuntimeInitializeOnLoadMethod).

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[PocSceneBuilder] wrote {ScenePath} with {Speakers.Length} voices, 2 PA, {Walla.Length} walla");
#endif
        }

#if STEAMAUDIO_ENABLED
        static void VoiceSettings(SteamAudioSource sas)
        {
            sas.directBinaural = true;
            sas.interpolation = HRTFInterpolation.Bilinear;
            sas.distanceAttenuation = true;
            sas.distanceAttenuationInput = DistanceAttenuationInput.PhysicsBased;
            sas.airAbsorption = true;
            sas.occlusion = true;
            sas.occlusionType = OcclusionType.Volumetric;
            sas.occlusionRadius = 0.3f;
            sas.occlusionSamples = 16;
            sas.transmission = true;
            sas.transmissionType = TransmissionType.FrequencyDependent;
            sas.maxTransmissionSurfaces = 1;
        }

        static System.Func<string, UnityEngine.Audio.AudioMixerGroup> AudioMixerGroupOrNull = _ => null;

        /// Non-spatial source for UI sounds and the dry, centred reference sample.
        static AudioSource TwoD(GameObject parent, string name, string group)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialize = false;
            a.spatialBlend = 0f;
            a.outputAudioMixerGroup = AudioMixerGroupOrNull(group);
            return a;
        }

        static AudioSource AddSource(GameObject go, string clipPath, float volume, string group = null)
        {
            var src = go.AddComponent<AudioSource>();
            if (group != null) src.outputAudioMixerGroup = AudioMixerGroupOrNull(group);
            if (clipPath != null)
            {
                src.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
                if (src.clip == null) Debug.LogError("missing clip " + clipPath);
            }
            src.loop = true;
            src.playOnAwake = false;
            src.spatialize = true;
            src.spatializePostEffects = true;
            src.spatialBlend = 1f;
            src.volume = volume;
            src.dopplerLevel = 0f;
            // Steam Audio does physically based attenuation; keep Unity's curve flat.
            src.rolloffMode = AudioRolloffMode.Custom;
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0, 1, 1));
            src.minDistance = 1f;
            src.maxDistance = 100f;
            return src;
        }

        static void ConfigureSteamAudioSettings()
        {
            var s = SteamAudioSettings.Singleton;   // creates Assets/Plugins/SteamAudio/Resources/SteamAudioSettings.asset if missing
            s.audioEngine = AudioEngineType.Unity;
            s.sceneType = SceneType.Default;
            s.bakeConvolution = true;
            s.bakeParametric = false;
            s.bakingRays = 16384;
            s.bakingBounces = 32;
            s.bakingDuration = 1.5f;
            s.bakingAmbisonicOrder = 1;
            s.bakingCPUCoresPercentage = 75;
            s.bakedPathingCPUCoresPercentage = 75;
            s.realTimeDuration = 1.5f;
            s.realTimeAmbisonicOrder = 1;
            s.reflectionEffectType = ReflectionEffectType.Convolution;
            s.layerMask = ~(1 << 9);   // ignore keep-out colliders
            s.defaultMaterial = Preset("Default");
            EditorUtility.SetDirty(s);
        }

        static SerializedData DataAsset(string name)
        {
            string path = $"{AcousticDir}/{name}.asset";
            var a = AssetDatabase.LoadAssetAtPath<SerializedData>(path);
            if (a == null)
            {
                a = ScriptableObject.CreateInstance<SerializedData>();
                AssetDatabase.CreateAsset(a, path);
            }
            return a;
        }

        static SteamAudioMaterial Preset(string n) =>
            AssetDatabase.LoadAssetAtPath<SteamAudioMaterial>($"Assets/Plugins/SteamAudio/Resources/Materials/{n}.asset");

        // Custom acoustic materials: absorption low/mid/high, scattering, transmission low/mid/high.
        // Tuned with IrCapture (-irtest) + tools/rt60.py toward RT60 ~0.7 s (lounge) / ~1.5 s (dance room).
        static readonly Dictionary<string, float[]> Custom = new Dictionary<string, float[]>
        {
            // booth seats/backs, stools: high absorption above 500 Hz
            ["Upholstery"]   = new[] { 0.25f, 0.70f, 0.85f, 0.70f, 0.10f, 0.05f, 0.03f },
            // lounge ceiling acoustic tile: high mid and high absorption
            ["AcousticTile"] = new[] { 0.35f, 0.80f, 0.85f, 0.30f, 0.05f, 0.03f, 0.02f },
            // packed dance floor: ceramic tiles covered by people, who absorb most of the mids/highs
            // lounge wood floor with seated/standing patrons on it
            ["LoungeFloor"]  = new[] { 0.18f, 0.40f, 0.45f, 0.50f, 0.03f, 0.02f, 0.01f },
            // club walls/ceiling: painted concrete with some acoustic treatment
            ["DanceWall"]    = new[] { 0.10f, 0.22f, 0.28f, 0.20f, 0.03f, 0.01f, 0.01f },
            ["CrowdFloor"]   = new[] { 0.25f, 0.55f, 0.65f, 0.70f, 0.02f, 0.01f, 0.01f },
        };

        static SteamAudioMaterial Acoustic(string name)
        {
            if (acMats.TryGetValue(name, out var m)) return m;
            if (Custom.TryGetValue(name, out var v))
            {
                string path = $"{AcousticDir}/{name}.asset";
                m = AssetDatabase.LoadAssetAtPath<SteamAudioMaterial>(path);
                if (m == null) { m = ScriptableObject.CreateInstance<SteamAudioMaterial>(); AssetDatabase.CreateAsset(m, path); }
                m.lowFreqAbsorption = v[0]; m.midFreqAbsorption = v[1]; m.highFreqAbsorption = v[2];
                m.scattering = v[3];
                m.lowFreqTransmission = v[4]; m.midFreqTransmission = v[5]; m.highFreqTransmission = v[6];
                EditorUtility.SetDirty(m);
            }
            else
            {
                m = Preset(name);
                if (m == null) Debug.LogError("missing Steam Audio preset material " + name);
            }
            acMats[name] = m;
            return m;
        }

        /// Axis-aligned box from doc coordinates (x0..x1, y0..y1) and heights h0..h1.
        static GameObject Box(GameObject parent, string name, float x0, float y0, float x1, float y1, float h0, float h1, string look, string acoustic, int layer = 0)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent.transform);
            go.transform.position = P((x0 + x1) / 2, (y0 + y1) / 2, (h0 + h1) / 2);
            go.transform.localScale = new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(h1 - h0), Mathf.Abs(y1 - y0));
            go.GetComponent<MeshRenderer>().sharedMaterial = Vis(look, Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            go.isStatic = true;
            var g = go.AddComponent<SteamAudioGeometry>();
            g.material = Acoustic(acoustic);
            return go;
        }

        static void Booth(GameObject parent, string name, float x0, float x1, float y0, float y1, float tableX0, float tableX1)
        {
            float ym = (y0 + y1) / 2;
            // backs (upholstered, 1.2 m) at both ends, seats inside, table in the middle
            Box(parent, name + "_BackA", x0, y0, x1, y0 + 0.15f, 0f, 1.2f, "seat", "Upholstery");
            Box(parent, name + "_BackB", x0, y1 - 0.15f, x1, y1, 0f, 1.2f, "seat", "Upholstery");
            Box(parent, name + "_SeatA", x0, y0 + 0.15f, x1, y0 + 0.6f, 0f, 0.45f, "seat", "Upholstery");
            Box(parent, name + "_SeatB", x0, y1 - 0.6f, x1, y1 - 0.15f, 0f, 0.45f, "seat", "Upholstery");
            Box(parent, name + "_Table", tableX0, ym - 0.35f, tableX1, ym + 0.35f, 0f, 0.75f, "table", "Wood");
        }

        static readonly Dictionary<string, string> Partner = new Dictionary<string, string>
        { ["WIT"] = "MIA", ["MIA"] = "WIT", ["DEC"] = "JUN", ["JUN"] = "DEC", ["BAR"] = "REG", ["REG"] = "BAR", ["BNC"] = "COA", ["COA"] = "BNC" };

        /// Top-down character sprite (Kenney, CC0). Sprites face +X in the texture; (fx, fy) is the
        /// facing direction in doc coordinates. Idle only: no animation, nothing that shows speech.
        static Transform Sprite(Transform parent, string name, float x, float y, float fx, float fy, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Sprite_" + name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent);
            go.transform.position = P(x, y, 3.5f);
            float yaw = Mathf.Atan2(fy, fx) * Mathf.Rad2Deg;   // doc y is -Z, so this equals atan2(-dz, dx)
            go.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            go.transform.localScale = new Vector3(size, size, 1f);
            string path = $"Assets/Materials/char_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Unlit/Transparent")); AssetDatabase.CreateAsset(m, path); }
            m.mainTexture = ArtTexture($"Assets/Art/Characters/{name}.png", true);
            EditorUtility.SetDirty(m);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go.transform;
        }

        static Texture2D ArtTexture(string path, bool alpha)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                bool dirty = false;
                if (imp.alphaIsTransparency != alpha) { imp.alphaIsTransparency = alpha; dirty = true; }
                var wrap = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (imp.wrapMode != wrap) { imp.wrapMode = wrap; dirty = true; }
                if (imp.maxTextureSize != 512) { imp.maxTextureSize = 512; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null) Debug.LogError("missing art " + path);
            return t;
        }

        /// Visual-only label seen from above (no acoustic geometry).
        static void Label(string text, float x, float y, Color c, float size = 0.12f)
        {
            var go = new GameObject("Label_" + text);
            go.transform.position = P(x, y, 3.6f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.fontSize = 64; tm.characterSize = size; tm.color = c;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        }

        /// Visual-only flat patch (rug, door) laid flat; no Steam Audio geometry.
        static void Patch(string name, float x0, float y0, float x1, float y1, float h, string look)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = P((x0 + x1) / 2, (y0 + y1) / 2, h);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(x1 - x0, y1 - y0, 1f);
            go.GetComponent<MeshRenderer>().sharedMaterial = Vis(look, x1 - x0, y1 - y0);
        }

        static void Token(Transform parent, float x, float y, float r, string look)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Token";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent);
            go.transform.position = P(x, y, 3.5f);   // above everything, below the camera
            go.transform.localScale = new Vector3(2 * r, 0.02f, 2 * r);
            go.GetComponent<MeshRenderer>().sharedMaterial = Vis(look, 1, 1);
        }
#endif

        // look -> (texture in Assets/Art/Textures, metres per texture repeat); others stay flat colours
        static readonly Dictionary<string, (string tex, float tile)> Textured = new Dictionary<string, (string, float)>
        {
            ["floor"] = ("floor_wood", 2.5f), ["wall"] = ("plaster", 2f), ["brick"] = ("brick", 1.6f),
            ["dancefloor"] = ("dance_tiles", 2f), ["dancewall"] = ("concrete", 3f), ["bar"] = ("bar_wood", 1.5f),
            ["seat"] = ("upholstery", 0.8f), ["table"] = ("table_wood", 1f), ["rug"] = ("carpet", 1.5f),
            ["door"] = ("leather", 1f), ["board"] = ("leather", 1f),
        };

        static Material Vis(string look, float sx = 1f, float sz = 1f)
        {
            string key = look;
            Vector2 tiling = Vector2.one;
            bool textured = Textured.TryGetValue(look, out var tx);
            if (textured)
            {
                tiling = new Vector2(Mathf.Max(1f, Mathf.Round(sx / tx.tile * 2) / 2), Mathf.Max(1f, Mathf.Round(sz / tx.tile * 2) / 2));
                key = $"{look}_{tiling.x:0.#}x{tiling.y:0.#}".Replace(',', '.');
            }
            if (visMats.TryGetValue(key, out var m)) return m;
            string path = $"Assets/Materials/{key}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(textured ? "Unlit/Texture" : "Unlit/Color");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            if (textured)
            {
                m.mainTexture = ArtTexture($"Assets/Art/Textures/{tx.tex}.jpg", false);
                m.mainTextureScale = tiling;
            }
            else
            {
                Color c;
                switch (look)
                {
                    case "ceiling": c = Color.gray; break;
                    case "glass": c = new Color(0.25f, 0.40f, 0.48f); break;   // mirror/shelves behind the bar
                    case "post": c = new Color(0.75f, 0.62f, 0.20f); break;    // brass rope posts
                    case "exit": c = new Color(0.10f, 0.55f, 0.25f); break;
                    case "pa": c = new Color(0.08f, 0.08f, 0.08f); break;
                    default: c = Color.magenta; break;
                }
                m.color = c;
            }
            EditorUtility.SetDirty(m);
            visMats[key] = m;
            return m;
        }
    }
}
