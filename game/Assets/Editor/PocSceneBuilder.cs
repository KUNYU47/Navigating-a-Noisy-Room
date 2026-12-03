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
        // Scene default for the baked reverb mix; DistanceTuning sets the live value (F4 panel, "Natural" preset).
        const float ReflectionsMix = DistanceTuning.NaturalVoiceReverb;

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
        // Extra crowd emitters at the filler spots (tables, booths, archway). They reuse the five walla
        // clips, each with its own loop offset so no two copies of a clip are sample-aligned (comb filtering).
        static readonly Vector2[] WallaExtra = { new Vector2(11.3f, 3.4f), new Vector2(11.6f, 6.6f), new Vector2(4.2f, 6.6f), new Vector2(2.2f, 8.8f), new Vector2(15.1f, 1.8f), new Vector2(15.1f, 7.6f), new Vector2(1.35f, 5.0f) };
        static readonly float[] WallaExtraOffset = { 37f, 83f, 131f, 173f, 211f, 251f, 289f };
        const float WallaVolume = 0.35f, WallaExtraVolume = 0.28f;
        // Dance-floor crowd: louder and denser than the lounge's. Direct sound only (no baked reflections, so the
        // existing bake stays valid); the party wall muffles it and the archway lets it through.
        static readonly Vector2[] DanceCrowd = { new Vector2(-1.6f, 1.0f), new Vector2(-2.0f, 5.0f), new Vector2(-1.6f, 9.0f), new Vector2(-5.0f, 2.6f), new Vector2(-5.0f, 7.4f), new Vector2(-8.4f, 0.6f), new Vector2(-8.4f, 5.0f), new Vector2(-8.4f, 9.4f) };
        static readonly float[] DanceOffset = { 19f, 61f, 103f, 149f, 191f, 233f, 271f, 11f };
        const float DanceVolume = 1.0f;
        internal const int WallaClips = 8;   // distinct crowd loops (tools/build_ambience.py)

        static readonly Vector2[] HighTops = { new Vector2(6.2f, 3.3f), new Vector2(13.2f, 2.4f) };
        static readonly Vector2[] Tables = { new Vector2(4.0f, 3.2f), new Vector2(4.2f, 6.6f), new Vector2(11.3f, 3.4f), new Vector2(11.6f, 6.6f), new Vector2(2.2f, 8.8f) };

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
            Box(lounge, "Ceiling", 0, 0, LW, LD, LH, LH + 0.1f, "ceiling", "PaintedCeiling", PocProjectSetup.AcousticOnlyLayer);
            // top wall with a 0.5 m deep door recess for the fire exit / stockroom door (x 14.6-15.8)
            Box(lounge, "WallTop_Bar", -T, -T, 14.4f, 0, 0, LH, "brick", "Plaster");
            Box(lounge, "WallTop_Corner", 16.0f, -T, LW + T, 0, 0, LH, "brick", "Plaster");
            Recess(lounge, "FireExit", 14.4f, 16.0f, 0f, -1f);
            // bottom wall with the entrance door recess (x 8.6-10.9)
            Box(lounge, "WallBottom_Entrance", -T, LD, 8.4f, LD + T, 0, LH, "wall", "Plaster");
            Box(lounge, "WallBottom_EntranceR", 11.1f, LD, LW + T, LD + T, 0, LH, "wall", "Plaster");
            Recess(lounge, "Entrance", 8.4f, 11.1f, LD, 1f);
            Box(lounge, "WallRight_Brick", LW, -T, LW + T, LD + T, 0, LH, "brick", "Brick");
            // Left wall (x = 0) is shared with the dance room, which spans y -2..12 and is 6 m tall. Archway y 3.5-6.5, 2.6 m high.
            float dy0 = -2f, dy1 = 12f;
            // the party wall to the dance room lets the bass through (PartyWall material)
            Box(lounge, "WallLeft_A", -T, dy0, 0, ArchY0, 0, DH, "wall", "PartyWall");
            Box(lounge, "WallLeft_B", -T, ArchY1, 0, dy1, 0, DH, "wall", "PartyWall");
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
            // back bar: lower cabinet, then three tiers of bottles (glass) on wooden shelves, mirror behind
            Box(furniture, "BackBar_Cabinet", 3.0f, 0f, 12.0f, 0.45f, 0f, 0.9f, "bar", "Wood");
            float[] tiers = { 0.9f, 1.36f, 1.86f, 2.36f };
            for (int i = 0; i < 3; i++)
            {
                Box(furniture, $"BackBar_Bottles{i + 1}", 3.0f, 0f, 12.0f, 0.28f, tiers[i], tiers[i + 1] - 0.04f, "glass", "Glass");
                Box(furniture, $"BackBar_Shelf{i + 1}", 3.0f, 0f, 12.0f, 0.32f, tiers[i + 1] - 0.04f, tiers[i + 1], "bar", "Wood");
            }
            // counter body, bar top with an overhang on the guest side, brass footrail
            Box(furniture, "BarCounter", 3.0f, 1.1f, 12.0f, 1.35f, 0f, 1.05f, "bar", "Wood");
            Box(furniture, "BarTop", 3.0f, 0.95f, 12.0f, 1.5f, 1.05f, 1.12f, "table", "Wood");
            Box(furniture, "BarFootrail", 3.0f, 1.42f, 12.0f, 1.48f, 0.15f, 0.21f, "post", "Metal");
            // bar stools along the counter, leaving Frank's stool and the space around Rosa / Frank clear
            foreach (var x in new[] { 4.0f, 4.65f, 5.3f, 6.0f, 9.4f, 10.15f, 10.9f, 11.6f }) Stool(furniture, x, 1.78f);
            Box(furniture, "BarEnd_L", 2.7f, 0.3f, 3.0f, 1.35f, 0f, 1.1f, "bar", "Wood");
            Box(furniture, "BarEnd_R", 12.0f, 0.3f, 12.3f, 1.35f, 0f, 1.1f, "bar", "Wood");
            Box(furniture, "BarStool_Frank", 7.4f, 1.55f, 7.8f, 1.95f, 0f, 0.75f, "seat", "Upholstery");

            // ceiling: hard, with exposed beams, a ventilation duct and a lowered soffit over the bar
            // (acoustic-only layer: in the Steam Audio scene, hidden from the top-down camera)
            int ac = PocProjectSetup.AcousticOnlyLayer;
            foreach (var x in new[] { 4.0f, 8.0f, 12.0f }) Box(furniture, "CeilingBeam", x - 0.15f, 0f, x + 0.15f, LD, LH - 0.4f, LH, "bar", "Wood", ac);
            Box(furniture, "CeilingDuct", 0f, 7.35f, LW, 7.65f, LH - 0.45f, LH - 0.05f, "metal", "Metal", ac);
            Box(furniture, "BarSoffit", 2.7f, 0f, 12.3f, 1.5f, 2.7f, LH, "ceiling", "PaintedCeiling", ac);

            // wainscot panelling (wood, 1 m high, 3 cm proud) on the plaster walls, pictures / mirrors in glass
            Box(furniture, "Wainscot_LeftA", 0f, 0f, 0.03f, ArchY0, 0f, 1.0f, "bar", "Wood");
            Box(furniture, "Wainscot_LeftB", 0f, ArchY1, 0.03f, LD, 0f, 1.0f, "bar", "Wood");
            Box(furniture, "Wainscot_BottomA", 0f, LD - 0.03f, 8.4f, LD, 0f, 1.0f, "bar", "Wood");
            Box(furniture, "Wainscot_BottomB", 11.1f, LD - 0.03f, LW, LD, 0f, 1.0f, "bar", "Wood");
            Box(furniture, "Picture_Left1", 0.03f, 1.2f, 0.06f, 2.0f, 1.3f, 1.9f, "glass", "Glass");
            Box(furniture, "Picture_Left2", 0.03f, 7.6f, 0.06f, 8.4f, 1.3f, 1.9f, "glass", "Glass");
            Box(furniture, "Picture_Bottom1", 4.0f, LD - 0.06f, 4.8f, LD - 0.03f, 1.3f, 1.9f, "glass", "Glass");
            Box(furniture, "Mirror_Bottom2", 13.4f, LD - 0.06f, 14.4f, LD - 0.03f, 1.1f, 2.0f, "glass", "Glass");

            // Corner booth on the right wall (Wes y 4.0, Mia y 5.2, both seated at x 14.8)
            Booth(furniture, "Booth_P1", 14.2f, 16.0f, 3.4f, 5.8f, tableX0: 14.3f, tableX1: 15.9f);
            // more booths along the right and bottom walls (empty, acoustic dressing)
            Booth(furniture, "Booth_R2", 14.2f, 16.0f, 0.8f, 2.8f, 14.3f, 15.9f);
            Booth(furniture, "Booth_R3", 14.2f, 16.0f, 6.6f, 8.6f, 14.3f, 15.9f);

            // High table, centre (Theo, June stand)
            Box(furniture, "HighTable_P2", 8.15f, 4.9f, 8.75f, 5.5f, 0f, 1.05f, "table", "Wood");
            // lounge tables with low seats
            foreach (var t in Tables)
            {
                Box(furniture, "TableTop", t.x - 0.4f, t.y - 0.4f, t.x + 0.4f, t.y + 0.4f, 0.71f, 0.75f, "table", "Wood");
                Box(furniture, "TableLeg", t.x - 0.06f, t.y - 0.06f, t.x + 0.06f, t.y + 0.06f, 0f, 0.71f, "metal", "Metal");
                foreach (var side in new[] { -1f, 1f })
                {
                    float yc = t.y + side * 0.8f, yb = t.y + side * 0.99f;
                    Box(furniture, "Chair_Seat", t.x - 0.25f, yc - 0.21f, t.x + 0.25f, yc + 0.21f, 0.40f, 0.47f, "seat", "Upholstery");
                    Box(furniture, "Chair_Back", t.x - 0.25f, Mathf.Min(yb, yb + side * 0.06f), t.x + 0.25f, Mathf.Max(yb, yb + side * 0.06f), 0.40f, 0.95f, "bar", "Wood");
                }
            }
            // high-top tables with stools in the open floor, away from the pairs
            foreach (var h in HighTops)
            {
                Box(furniture, "HighTop", h.x - 0.3f, h.y - 0.3f, h.x + 0.3f, h.y + 0.3f, 1.0f, 1.05f, "table", "Wood");
                Box(furniture, "HighTopLeg", h.x - 0.05f, h.y - 0.05f, h.x + 0.05f, h.y + 0.05f, 0f, 1.0f, "metal", "Metal");
                Stool(furniture, h.x, h.y - 0.55f); Stool(furniture, h.x, h.y + 0.55f);
            }
            // cushioned bench along the bottom wall, left of the case board
            Box(furniture, "Bench_Seat", 3.0f, 9.5f, 5.6f, 9.97f, 0f, 0.45f, "seat", "Upholstery");
            Box(furniture, "Bench_Back", 3.0f, 9.85f, 5.6f, 9.97f, 0.45f, 0.95f, "seat", "Upholstery");
            // Coat check counter (Priya behind it, against the bottom wall) and the entrance rope
            Box(furniture, "CoatCheck_Counter", 10.8f, 8.55f, 12.6f, 8.85f, 0f, 1.1f, "bar", "Wood");
            Box(furniture, "CoatCheck_Side", 12.6f, 8.55f, 12.9f, 10f, 0f, 1.1f, "bar", "Wood");
            Box(furniture, "CoatRail", 11.0f, 9.82f, 12.6f, 9.88f, 1.8f, 1.86f, "metal", "Metal");
            for (float cx = 11.12f; cx < 12.5f; cx += 0.26f)
                Box(furniture, "Coat", cx - 0.1f, 9.7f, cx + 0.1f, 9.98f, 0.85f, 1.8f, "seat", "Upholstery");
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
            Label("CASE BOARD", 7.4f, 9.6f, new Color(1f, 0.70f, 0.28f), 0.02f);
            Label("ENTRANCE", 9.75f, 9.9f, new Color(1f, 1f, 1f, 0.55f), 0.018f);
            Label("DANCE FLOOR", -6f, 5f, new Color(0.56f, 0.79f, 0.69f, 0.9f), 0.06f);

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

            // ---------------- Walla (crowd bed), baked reflections like the voices ----------------
            // Dry walla made the whole background bed sound like it was outside the room.
            var walla = new GameObject("Walla");
            var offsets = new List<float>();
            foreach (var _ in allSources) offsets.Add(0f);
            for (int i = 0; i < Walla.Length + WallaExtra.Length; i++)
            {
                bool extra = i >= Walla.Length;
                var pos = extra ? WallaExtra[i - Walla.Length] : Walla[i];
                var go = new GameObject($"Walla_{i + 1:00}");
                go.transform.SetParent(walla.transform);
                go.transform.position = P(pos.x, pos.y, 1.4f);
                var src = AddSource(go, $"Assets/Audio/Ambience/amb_walla_{i % WallaClips + 1:00}.wav", extra ? WallaExtraVolume : WallaVolume, "Walla");
                var sas = go.AddComponent<SteamAudioSource>();
                sas.distanceAttenuation = true;
                sas.distanceAttenuationInput = DistanceAttenuationInput.PhysicsBased;
                sas.airAbsorption = true;
                sas.occlusion = true;
                var baked = go.AddComponent<SteamAudioBakedSource>();
                baked.influenceRadius = 30f;
                baked.useAllProbeBatches = false;
                baked.probeBatches = new[] { loungeBatch, pathBatch };
                sas.reflections = true;
                sas.reflectionsType = ReflectionsType.BakedStaticSource;
                sas.currentBakedSource = baked;
                sas.applyHRTFToReflections = true;
                sas.reflectionsMixLevel = DistanceTuning.NaturalWallaReverb;
                allSources.Add(src);
                offsets.Add(extra ? WallaExtraOffset[i - Walla.Length] : 0f);
            }

            foreach (var (src, offset) in AddDanceCrowd(n => AudioMixerGroupOrNull(n))) { allSources.Add(src); offsets.Add(offset); }

            // ---------------- Filler figures ----------------
            // Gray, featureless, half-transparent silhouettes at the empty seats so the pub looks full
            // while showing they are not people to listen to. No colliders, no audio, no animation.
            var crowd = new GameObject("Crowd");
            int fillers = 0;
            // Each also has an invisible acoustic body (cylinder, r 0.25 m, "Person" material) on the
            // acoustic-only layer, so the fuller room absorbs and scatters like a real one. No collider.
            void Filler(float x, float y, float fx, float fy, float height)
            {
                if (Speakers.Any(sp => new Vector2(sp.x - x, sp.y - y).magnitude < 1.5f)) return;
                var f = Sprite(crowd.transform, "filler", x, y, fx, fy, 0.9f);
                f.name = $"Filler_{++fillers:00}";
                var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                body.name = "AcousticBody";
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.layer = PocProjectSetup.AcousticOnlyLayer;
                body.name = f.name + "_AcousticBody";
                body.transform.SetParent(crowd.transform);
                body.transform.position = P(x, y, height / 2);
                body.transform.localScale = new Vector3(0.5f, height / 2, 0.5f);   // unit cylinder is 2 m tall, 1 m across
                body.isStatic = true;
                body.AddComponent<SteamAudioGeometry>().material = Acoustic("Person");
                AddBlocker(crowd.transform, f.name, x, y);
            }
            const float Seated = 1.2f, Perched = 1.5f, Standing = 1.7f;
            foreach (var t in Tables) { Filler(t.x, t.y - 0.8f, 0, 1, Seated); Filler(t.x, t.y + 0.8f, 0, -1, Seated); }
            foreach (var (y0, y1) in new[] { (0.8f, 2.8f), (6.6f, 8.6f) }) { Filler(15.1f, y0 + 0.4f, 0, 1, Seated); Filler(15.1f, y1 - 0.4f, 0, -1, Seated); }
            foreach (var x in new[] { 4.0f, 5.3f, 10.9f }) Filler(x, 1.78f, 0, -1, Perched);   // on bar stools, facing the bar
            foreach (var h in HighTops) { Filler(h.x - 0.45f, h.y, 1, 0, Standing); Filler(h.x + 0.45f, h.y, -1, 0, Standing); }
            Filler(1.2f, 4.2f, 0.3f, 1.6f, Standing); Filler(1.5f, 5.8f, -0.3f, -1.6f, Standing);   // by the archway

            CheckReach();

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
            cam.backgroundColor = new Color(0.106f, 0.071f, 0.047f);   // cassette-futurism ink (RetroStyle.Ink)
            cam.cullingMask = ~((1 << PocProjectSetup.AcousticOnlyLayer) | (1 << 9));
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 40f;

            // ---------------- Systems ----------------
            var sys = new GameObject("Systems");
            var clock = sys.AddComponent<SceneClock>();
            clock.sources = allSources.ToArray();
            clock.extraOffsets = offsets.ToArray();
            clock.autoStart = false;   // GameFlow starts the loops when the player enters the lounge
            var dbg = sys.AddComponent<DebugOverlay>();
            dbg.player = player.transform;
            sys.AddComponent<SelfTest>().player = player.transform;
            sys.AddComponent<StartupCheck>();
            sys.AddComponent<DistanceTuning>();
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
            Debug.Log($"[PocSceneBuilder] wrote {ScenePath} with {Speakers.Length} voices, 2 PA, {Walla.Length + WallaExtra.Length} walla, {fillers} filler figures");
#endif
        }

#if STEAMAUDIO_ENABLED
        /// Builds the "DanceCrowd" emitters (also used by PocPatch on the existing scene).
        internal static List<(AudioSource src, float offset)> AddDanceCrowd(System.Func<string, UnityEngine.Audio.AudioMixerGroup> group)
        {
            AudioMixerGroupOrNull = group;
            var list = new List<(AudioSource, float)>();
            var root = new GameObject("DanceCrowd");
            for (int i = 0; i < DanceCrowd.Length; i++)
            {
                var go = new GameObject($"Walla_Dance_{i + 1:00}");
                go.transform.SetParent(root.transform);
                go.transform.position = P(DanceCrowd[i].x, DanceCrowd[i].y, 1.5f);
                var src = AddSource(go, $"Assets/Audio/Ambience/amb_walla_{(i + 3) % WallaClips + 1:00}.wav", DanceVolume, "Walla");
                var sas = go.AddComponent<SteamAudioSource>();
                sas.distanceAttenuation = true;
                sas.distanceAttenuationInput = DistanceAttenuationInput.PhysicsBased;
                sas.airAbsorption = true;
                sas.occlusion = true;
                sas.occlusionType = OcclusionType.Volumetric;
                sas.occlusionRadius = 0.7f;
                sas.occlusionSamples = 16;
                sas.transmission = true;
                sas.transmissionType = TransmissionType.FrequencyDependent;
                sas.maxTransmissionSurfaces = 1;
                sas.reflections = false;
                list.Add((src, DanceOffset[i]));
            }
            return list;
        }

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
        // Checked with IrCapture (-irtest) + tools/rt60.py: lounge mid-band T20 target ~0.9 s (a lively pub), dance room ~1.5 s.
        static readonly Dictionary<string, float[]> Custom = new Dictionary<string, float[]>
        {
            // booth seats/backs, stools: high absorption above 500 Hz
            ["Upholstery"]   = new[] { 0.25f, 0.70f, 0.85f, 0.70f, 0.10f, 0.05f, 0.03f },
            // lounge ceiling: painted plaster on a hard deck, like a real pub (was absorbent acoustic tile)
            ["PaintedCeiling"] = new[] { 0.08f, 0.05f, 0.04f, 0.10f, 0.02f, 0.01f, 0.01f },
            // packed dance floor: ceramic tiles covered by people, who absorb most of the mids/highs
            // lounge floor: hard varnished wood boards (was tuned absorbent, as if covered by patrons)
            ["LoungeFloor"]  = new[] { 0.09f, 0.06f, 0.05f, 0.10f, 0.02f, 0.01f, 0.01f },
            // club walls/ceiling: painted concrete with some acoustic treatment
            ["DanceWall"]    = new[] { 0.10f, 0.22f, 0.28f, 0.20f, 0.03f, 0.01f, 0.01f },
            ["CrowdFloor"]   = new[] { 0.25f, 0.55f, 0.65f, 0.70f, 0.02f, 0.01f, 0.01f },
            // the plaster party wall between the lounge and the dance room: same absorption/scattering as
            // Steam Audio's Plaster preset (so the baked reflections stay valid) but a light stud wall that
            // passes the bass: low transmission 0.15 per face (was 0.056), mids/highs about as before.
            ["PartyWall"]    = new[] { 0.12f, 0.06f, 0.04f, 0.05f, 0.15f, 0.05f, 0.004f },
            // a seated or standing person (clothed body), for the filler figures' acoustic bodies
            ["Person"]       = new[] { 0.25f, 0.45f, 0.55f, 0.70f, 0.00f, 0.00f, 0.00f },
        };

        internal static SteamAudioMaterial Acoustic(string name)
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
            go.GetComponent<MeshFilter>().sharedMesh = PocLighting.LightmapCube();   // cube with lightmap UVs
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

        /// Invisible capsule so the player cannot walk through a filler figure. Keep-out layer 9: the
        /// camera does not draw it and Steam Audio ignores it (SteamAudioSettings.layerMask).
        internal static void AddBlocker(Transform parent, string name, float x, float y)
        {
            var b = new GameObject(name + "_Blocker");
            b.layer = 9;
            b.transform.SetParent(parent);
            b.transform.position = P(x, y, 1.0f);
            var c = b.AddComponent<CapsuleCollider>();
            c.radius = 0.28f; c.height = 2f;
        }

        /// Bar / high-top stool: upholstered seat on a thin post.
        static void Stool(GameObject parent, float x, float y)
        {
            Box(parent, "Stool_Seat", x - 0.18f, y - 0.18f, x + 0.18f, y + 0.18f, 0.70f, 0.77f, "seat", "Upholstery");
            Box(parent, "Stool_Post", x - 0.03f, y - 0.03f, x + 0.03f, y + 0.03f, 0f, 0.70f, "metal", "Metal");
        }

        /// A 0.5 m deep door recess in a wall: cheeks at both ends, back wall with a door, closed above.
        /// dir -1 = recess goes toward -y (top wall), +1 = toward +y (bottom wall).
        static void Recess(GameObject parent, string name, float x0, float x1, float wallY, float dir)
        {
            float yIn = wallY, yBack = wallY + dir * 0.5f, yOut = wallY + dir * 0.7f;
            Box(parent, name + "_CheekA", x0, Mathf.Min(yIn, yBack), x0 + 0.2f, Mathf.Max(yIn, yBack), 0, LH, "wall", "Plaster");
            Box(parent, name + "_CheekB", x1 - 0.2f, Mathf.Min(yIn, yBack), x1, Mathf.Max(yIn, yBack), 0, LH, "wall", "Plaster");
            Box(parent, name + "_Back", x0, Mathf.Min(yBack, yOut), x1, Mathf.Max(yBack, yOut), 0, LH, "wall", "Plaster");
            Box(parent, name + "_Door", x0 + 0.2f, Mathf.Min(yBack, yBack - dir * 0.04f), x1 - 0.2f, Mathf.Max(yBack, yBack - dir * 0.04f), 0, 2.1f, "door", "Wood");
            Box(parent, name + "_Cap", x0, Mathf.Min(yIn, yOut), x1, Mathf.Max(yIn, yOut), LH, LH + 0.1f, "ceiling", "PaintedCeiling", PocProjectSetup.AcousticOnlyLayer);
        }

        /// Checks that the furniture leaves the puzzle playable: flood-fills where the player capsule
        /// fits (0.1 m grid, from the player start, keep-out cylinders included) and logs how close the
        /// player can get to the case board (must be within GameFlow's 1.6 m reach) and to each pair.
        internal static void CheckReach()
        {
            // the player's own controller (present when this runs on an existing scene) is not an obstacle
            var ccs = Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None);
            foreach (var c in ccs) c.enabled = false;
            try { CheckReachInner(); } finally { foreach (var c in ccs) c.enabled = true; }
        }

        static void CheckReachInner()
        {
            Physics.SyncTransforms();
            const float step = 0.1f;
            int nx = (int)(LW / step) + 1, ny = (int)(LD / step) + 1;
            var seen = new bool[nx, ny];
            var q = new Queue<(int, int)>();
            bool Free(int i, int j)
            {
                var p = P(i * step, j * step, 0f);
                return !Physics.CheckCapsule(p + Vector3.up * 0.3f, p + Vector3.up * 1.6f, PlayerRadius, ~0, QueryTriggerInteraction.Ignore);
            }
            int si = Mathf.RoundToInt(6f / step), sj = Mathf.RoundToInt(9f / step);
            if (!Free(si, sj)) Debug.LogError("[Reach] the player start (6, 9) is blocked");
            seen[si, sj] = true; q.Enqueue((si, sj));
            float board = float.MaxValue;
            var near = Speakers.ToDictionary(sp => sp.name, _ => float.MaxValue);
            var boardC = new Vector2(7.4f, 9.925f);
            while (q.Count > 0)
            {
                var (i, j) = q.Dequeue();
                var pt = new Vector2(i * step, j * step);
                board = Mathf.Min(board, (pt - boardC).magnitude);
                foreach (var sp in Speakers) near[sp.name] = Mathf.Min(near[sp.name], (pt - new Vector2(sp.x, sp.y)).magnitude);
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int a = i + di, b = j + dj;
                    if (a < 0 || b < 0 || a >= nx || b >= ny || seen[a, b]) continue;
                    seen[a, b] = true;
                    if (Free(a, b)) q.Enqueue((a, b));
                }
            }
            // free cells the player cannot get to (pockets cut off by furniture or figures); behind the bar
            // (y < 1.0) is staff-only and expected to be closed off
            int pockets = 0;
            for (int i = 0; i < nx; i++)
                for (int j = (int)(1.0f / step); j < ny; j++)
                    if (!seen[i, j] && Free(i, j)) pockets++;
            Debug.Log($"[Reach] free but unreachable floor outside the bar: {pockets} cells ({pockets * step * step:F2} m2)");
            string pairs = string.Join(", ", Speakers.Select(sp => $"{sp.name} {near[sp.name]:F2}"));
            Debug.Log($"[Reach] closest reachable distance: case board {board:F2} m (need <= 1.6); {pairs}");
            if (board > 1.6f) Debug.LogError("[Reach] the case board cannot be reached");
            foreach (var pr in new[] { ("Wes", "Mia"), ("Theo", "June"), ("Rosa", "Frank"), ("Dre", "Priya") })
                if (Mathf.Min(near[pr.Item1], near[pr.Item2]) > 2.0f) Debug.LogError($"[Reach] cannot get within 2 m of {pr.Item1}/{pr.Item2}");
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
                if (imp.maxTextureSize != 2048) { imp.maxTextureSize = 2048; dirty = true; }
                if (!alpha)
                {
                    // surfaces: full 2K detail, trilinear + anisotropic so the floor stays sharp at an angle
                    if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; dirty = true; }
                    if (imp.filterMode != FilterMode.Trilinear) { imp.filterMode = FilterMode.Trilinear; dirty = true; }
                    if (imp.anisoLevel != 8) { imp.anisoLevel = 8; dirty = true; }
                    if (imp.textureCompression != TextureImporterCompression.CompressedHQ) { imp.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
                }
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

        /// World material for a look, shared per look and tiling. Shader, PBR maps and colours come from
        /// PocLighting.Surface (Standard shader, ambientCG 2K maps); the "light" pipeline step re-applies them.
        static Material Vis(string look, float sx = 1f, float sz = 1f)
        {
            bool textured = PocLighting.Textured.ContainsKey(look);
            var tiling = PocLighting.Tiling(look, sx, sz);
            string key = textured ? $"{look}_{tiling.x:0.#}x{tiling.y:0.#}".Replace(',', '.') : look;
            if (visMats.TryGetValue(key, out var m)) return m;
            string path = $"Assets/Materials/{key}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
            PocLighting.Surface(m, look, tiling);
            EditorUtility.SetDirty(m);
            visMats[key] = m;
            return m;
        }
    }
}
