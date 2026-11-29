using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Material = UnityEngine.Material;
using Vector3 = UnityEngine.Vector3;

namespace NoisyRoom.EditorTools
{
    /// Lit, realistic look for Assets/Scenes/Lounge.unity (pipeline step "light", after "scene"/"bake").
    /// Works on the existing scene, so it never touches the Steam Audio data:
    ///   * world materials -> Standard shader with the ambientCG 2K PBR maps (albedo + smoothness in
    ///     alpha, NormalGL normal map, AO map); flat-colour props get realistic colours
    ///   * warm 2700 K pendant pools over every table, booth, high-top and the bar (one lamp per seating
    ///     area, all the same, so no pair is lit more than another), a brighter lamp on the case board,
    ///     a teal strip over the back bar, slowly sweeping coloured spots in the dance room
    ///   * soft blob shadows on the surface under every figure (the sprites are unlit and float at 3.5 m)
    ///   * baked lighting: Progressive CPU lightmapper, baked indirect, AO 1 m, directional lightmaps
    ///     (so the normal maps read), one baked reflection probe, linear colour space
    ///   Unity -batchmode -projectPath game -executeMethod NoisyRoom.EditorTools.PocLighting.Run -quit
    /// (needs graphics: run without -nographics, the lightmapper renders albedo with the GPU)
    public static class PocLighting
    {
        // look -> (texture in Assets/Art/Textures, metres per texture repeat). Repeat sizes are set from
        // the real scale of each ambientCG set: floor planks ~13 cm, bricks ~22 cm, dance tiles ~30 cm.
        public static readonly Dictionary<string, (string tex, float tile)> Textured = new Dictionary<string, (string, float)>
        {
            ["floor"] = ("floor_wood", 1.2f), ["wall"] = ("plaster", 2f), ["brick"] = ("brick", 1.2f),
            ["dancefloor"] = ("dance_tiles", 2.4f), ["dancewall"] = ("concrete", 3f), ["bar"] = ("bar_wood", 1.5f),
            ["seat"] = ("upholstery", 0.8f), ["table"] = ("table_wood", 1f), ["rug"] = ("carpet", 1.5f),
            ["door"] = ("leather", 1f), ["board"] = ("leather", 1f),
        };

        static readonly Color Lamp2700K = new Color(1.0f, 0.63f, 0.34f);

        public static Vector2 Tiling(string look, float sx, float sz)
        {
            if (!Textured.TryGetValue(look, out var tx)) return Vector2.one;
            return new Vector2(Mathf.Max(1f, Mathf.Round(sx / tx.tile * 2) / 2), Mathf.Max(1f, Mathf.Round(sz / tx.tile * 2) / 2));
        }

        /// Sets up a world material for a look ("floor", "bar", "glass", ...).
        public static void Surface(Material m, string look, Vector2 tiling)
        {
            if (Textured.TryGetValue(look, out var tx))
            {
                m.shader = Shader.Find("Standard");
                m.color = Color.white;
                m.mainTexture = Tex($"Assets/Art/Textures/{tx.tex}.png", Kind.Albedo);
                m.mainTextureScale = tiling;
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_GlossMapScale", 1f);
                m.SetFloat("_SmoothnessTextureChannel", 1f);   // albedo alpha
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                var n = Tex($"Assets/Art/Textures/{tx.tex}_n.jpg", Kind.Normal);
                m.SetTexture("_BumpMap", n);
                m.SetFloat("_BumpScale", 1.3f);
                if (n != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
                var ao = Tex($"Assets/Art/Textures/{tx.tex}_ao.jpg", Kind.Linear, quiet: true);
                m.SetTexture("_OcclusionMap", ao);
                m.SetFloat("_OcclusionStrength", 1f);
                return;
            }
            // flat props
            switch (look)
            {
                case "exit":   // illuminated green exit sign
                case "pa":     // black PA cabinets seen from above (above the lights, so unlit)
                case "ceiling":
                    m.shader = Shader.Find("Unlit/Color");
                    m.color = look == "exit" ? new Color(0.15f, 0.75f, 0.4f) : look == "pa" ? new Color(0.035f, 0.035f, 0.035f) : Color.gray;
                    return;
            }
            m.shader = Shader.Find("Standard");
            m.mainTexture = null;
            m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP");
            m.SetTexture("_OcclusionMap", null);
            m.SetFloat("_SmoothnessTextureChannel", 0f); m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            Color c; float metal = 0f, smooth = 0.3f;
            switch (look)
            {
                case "glass": c = new Color(0.06f, 0.075f, 0.07f); smooth = 0.85f; break;   // dark bottles / smoked mirror
                case "post":  c = new Color(0.72f, 0.53f, 0.25f); metal = 0.8f; smooth = 0.6f; break;   // brass
                case "metal": c = new Color(0.20f, 0.20f, 0.21f); metal = 0.6f; smooth = 0.45f; break;  // dark steel
                default: c = Color.magenta; break;
            }
            m.color = c;
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Glossiness", smooth);
        }

        enum Kind { Albedo, Normal, Linear }

        static Texture2D Tex(string path, Kind kind, bool quiet = false)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null)
            {
                if (!quiet) Debug.LogError("missing texture " + path);
                return null;
            }
            bool d = false;
            void Set<T>(T cur, T want, System.Action<T> set) { if (!EqualityComparer<T>.Default.Equals(cur, want)) { set(want); d = true; } }
            Set(imp.textureType, kind == Kind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default, v => imp.textureType = v);
            Set(imp.sRGBTexture, kind == Kind.Albedo, v => imp.sRGBTexture = v);
            if (kind == Kind.Albedo) Set(imp.alphaSource, TextureImporterAlphaSource.FromInput, v => imp.alphaSource = v);
            Set(imp.alphaIsTransparency, false, v => imp.alphaIsTransparency = v);
            Set(imp.wrapMode, TextureWrapMode.Repeat, v => imp.wrapMode = v);
            Set(imp.maxTextureSize, 2048, v => imp.maxTextureSize = v);
            Set(imp.mipmapEnabled, true, v => imp.mipmapEnabled = v);
            Set(imp.filterMode, FilterMode.Trilinear, v => imp.filterMode = v);
            Set(imp.anisoLevel, 8, v => imp.anisoLevel = v);
            Set(imp.textureCompression, TextureImporterCompression.CompressedHQ, v => imp.textureCompression = v);
            if (d) imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Vector3 P(float x, float y, float h) => new Vector3(x, h, -y);

        [MenuItem("Noisy Room/4. Light the Lounge")]
        public static void Run()
        {
            var t0 = System.DateTime.Now;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            var scene = EditorSceneManager.OpenScene(PocSceneBuilder.ScenePath, OpenSceneMode.Single);

            // ---- materials and static flags ----
            var done = new HashSet<Material>();
            int acLayer = PocProjectSetup.AcousticOnlyLayer;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var go = r.gameObject;
                var m = r.sharedMaterial;
                string path = m != null ? AssetDatabase.GetAssetPath(m) : "";
                bool world = path.StartsWith("Assets/Materials/") && !Path.GetFileName(path).StartsWith("char_") && !Path.GetFileName(path).StartsWith("blob");
                if (go.GetComponent<TextMesh>() != null || go.name.StartsWith("Sprite_") || go.name == "Token") continue;
                if (go.layer == acLayer)
                {
                    // ceilings, soffit, recess caps, lintel and people bodies: acoustic only. They must not
                    // block the light; the beams and duct do cast shadows.
                    bool beam = go.name.StartsWith("CeilingBeam") || go.name.StartsWith("CeilingDuct");
                    r.shadowCastingMode = beam ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    var f = GameObjectUtility.GetStaticEditorFlags(go);
                    f = beam ? f | StaticEditorFlags.ContributeGI : f & ~StaticEditorFlags.ContributeGI;
                    GameObjectUtility.SetStaticEditorFlags(go, f);
                    continue;
                }
                if (go.name == "FireExitDoor") { r.enabled = false; continue; }   // the recess now has a real door
                if (!world) continue;
                GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) | StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                r.receiveGI = ReceiveGI.Lightmaps;
                r.shadowCastingMode = ShadowCastingMode.On;
                // Unity's built-in cube has no lightmap UVs (all six faces share one UV square, so the
                // dark underside bled into the lit top): use a copy with a proper secondary UV set.
                var mf = go.GetComponent<MeshFilter>();
                if (mf.sharedMesh != null && mf.sharedMesh.name == "Cube") mf.sharedMesh = LightmapCube();
                // big floors get more lightmap texels so the lamp pools stay soft and clean
                var so = new SerializedObject(r);
                so.FindProperty("m_ScaleInLightmap").floatValue = go.name.Contains("Floor") ? 3f : 1f;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (done.Add(m))
                {
                    string look = m.name.Split('_')[0];
                    var s = go.transform.lossyScale;
                    bool quad = go.GetComponent<MeshFilter>().sharedMesh.name == "Quad";
                    Surface(m, look, Tiling(look, s.x, quad ? s.y : s.z));
                    EditorUtility.SetDirty(m);
                }
            }

            // ---- lights ----
            var old = GameObject.Find("Lighting");
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("Lighting");
            int lamps = 0;
            void Spot(string name, float x, float y, float h, float intensity, float range, float angle, Color c)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform);
                go.transform.position = P(x, y, h);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.lightmapBakeType = LightmapBakeType.Baked;
                l.color = c; l.intensity = intensity; l.range = range; l.spotAngle = angle;
                l.innerSpotAngle = angle * 0.25f;   // soft falloff toward the edge of each pool
                l.shadows = LightShadows.Soft;
                l.shadowRadius = 0.12f;
                l.bounceIntensity = 1f;
                lamps++;
            }
            // one identical pendant per seating area (all four pairs sit under one of these, like everyone else)
            var pools = new List<Vector2>
            {
                new Vector2(4.0f, 3.2f), new Vector2(4.2f, 6.6f), new Vector2(11.3f, 3.4f), new Vector2(11.6f, 6.6f), new Vector2(2.2f, 8.8f),   // tables
                new Vector2(15.1f, 1.8f), new Vector2(15.1f, 4.6f), new Vector2(15.1f, 7.6f),                                                    // booths
                new Vector2(6.2f, 3.3f), new Vector2(13.2f, 2.4f), new Vector2(8.45f, 5.2f),                                                     // high tables
                new Vector2(11.7f, 9.0f), new Vector2(1.4f, 5.0f),                                                                                // coat check, archway
            };
            foreach (var p in pools) Spot("Pendant", p.x, p.y, 2.7f, 2.6f, 4.3f, 92f, Lamp2700K);
            foreach (var x in new[] { 4.2f, 6.6f, 9.0f, 11.2f }) Spot("BarLamp", x, 1.25f, 2.6f, 2.3f, 4.0f, 92f, Lamp2700K);
            Spot("CaseBoardLamp", 7.4f, 9.4f, 2.7f, 4.5f, 3.6f, 60f, new Color(1.0f, 0.74f, 0.48f));   // brighter, so the board is easy to find   // brighter, so the board is easy to find
            // warm wall sconces for a soft fill between the pools (left and bottom walls, away from the pairs)
            foreach (var w in new[] { new Vector2(0.25f, 2.0f), new Vector2(0.25f, 8.3f), new Vector2(5.0f, 9.75f), new Vector2(14.2f, 9.75f), new Vector2(1.5f, 0.25f) })
            {
                var go = new GameObject("Sconce");
                go.transform.SetParent(root.transform);
                go.transform.position = P(w.x, w.y, 2.1f);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point; l.lightmapBakeType = LightmapBakeType.Baked;
                l.color = Lamp2700K; l.intensity = 1.1f; l.range = 4.5f;
                l.shadows = LightShadows.Soft; l.shadowRadius = 0.08f;
                lamps++;
            }
            // teal accent strip over the back bar (baked area light pointing down at the bottles)
            {
                var go = new GameObject("BackBarStrip");
                go.transform.SetParent(root.transform);
                go.transform.position = P(7.5f, 0.35f, 2.5f);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var l = go.AddComponent<Light>();
                l.type = LightType.Rectangle;
                l.lightmapBakeType = LightmapBakeType.Baked;
                l.areaSize = new Vector2(9f, 0.08f);
                l.color = new Color(0.25f, 0.85f, 0.8f); l.intensity = 2.0f; l.range = 4f;
            }
            // dance room: three saturated spots that sweep slowly (realtime, no shadows; they never pulse)
            var dance = new[] { (2f, new Color(1f, 0.45f, 0.1f)), (5f, new Color(0.1f, 0.8f, 0.75f)), (8f, new Color(0.9f, 0.12f, 0.7f)) };
            for (int i = 0; i < dance.Length; i++)
            {
                var go = new GameObject("DanceSpot");
                go.transform.SetParent(root.transform);
                go.transform.position = P(-6f, dance[i].Item1, 5.6f);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot; l.lightmapBakeType = LightmapBakeType.Realtime; l.shadows = LightShadows.None;
                l.color = dance[i].Item2; l.intensity = 4f; l.range = 10f; l.spotAngle = 45f;
                var sw = go.AddComponent<SweepLight>(); sw.phase = i * 2.1f; sw.period = 17f + 4f * i;
            }
            // a dim warm fill for the dance room so its walls read
            Spot("DanceFill", -6f, 5f, 5.8f, 1.2f, 9f, 150f, new Color(0.9f, 0.55f, 0.35f));
            // reflection probe for the varnish, brass and glass
            {
                var go = new GameObject("ReflectionProbe");
                go.transform.SetParent(root.transform);
                go.transform.position = P(8f, 5f, 1.6f);
                var rp = go.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Baked; rp.boxProjection = true;
                rp.size = new Vector3(16f, 3.2f, 10f); rp.center = new Vector3(0, 0f, 0);
                rp.resolution = 128; rp.intensity = 0.8f;
            }

            // ---- blob shadows under the figures ----
            Physics.SyncTransforms();
            var blobMat = BlobMaterial();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Blob_")).ToArray())
                Object.DestroyImmediate(t.gameObject);
            int blobs = 0;
            int mask = ~((1 << acLayer) | (1 << 9));
            foreach (var spr in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Sprite_") || (t.name.StartsWith("Filler_") && !t.name.Contains("Acoustic"))).ToArray())
            {
                var pos = spr.position;
                var b = GameObject.CreatePrimitive(PrimitiveType.Quad);
                b.name = "Blob_" + spr.name;
                Object.DestroyImmediate(b.GetComponent<Collider>());
                b.GetComponent<MeshRenderer>().sharedMaterial = blobMat;
                b.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                b.GetComponent<MeshRenderer>().receiveShadows = false;
                bool player = spr.parent != null && spr.parent.GetComponent<PlayerMover>() != null;
                float y = 0.012f;
                if (!player && Physics.Raycast(new Vector3(pos.x, 3.0f, pos.z), Vector3.down, out var hit, 3.1f, mask, QueryTriggerInteraction.Ignore))
                    y = hit.point.y + 0.012f;
                if (player) { b.transform.SetParent(spr.parent, false); b.transform.localPosition = new Vector3(0, 0.012f, 0); }
                else { b.transform.SetParent(spr.parent, true); b.transform.position = new Vector3(pos.x, y, pos.z); }
                b.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                b.transform.localScale = Vector3.one;
                var ls = b.transform.lossyScale;
                b.transform.localScale = new Vector3(0.85f / ls.x, 0.85f / ls.y, 1f / ls.z);
                blobs++;
            }

            // ---- environment and lightmapping ----
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.095f, 0.07f, 0.052f);   // dim warm umber
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            string lsPath = "Assets/Scenes/LoungeLighting.lighting";
            var ls2 = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath);
            if (ls2 == null) { ls2 = new LightingSettings(); AssetDatabase.CreateAsset(ls2, lsPath); }
            ls2.bakedGI = true; ls2.realtimeGI = false;
            ls2.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
            ls2.mixedBakeMode = MixedLightingMode.IndirectOnly;
            ls2.lightmapResolution = 20f; ls2.lightmapPadding = 3; ls2.lightmapMaxSize = 2048;
            ls2.directionalityMode = LightmapsMode.CombinedDirectional;
            ls2.ao = true; ls2.aoMaxDistance = 1.0f; ls2.aoExponentIndirect = 1.0f; ls2.aoExponentDirect = 0.3f;
            ls2.directSampleCount = 32; ls2.indirectSampleCount = 256; ls2.environmentSampleCount = 128; ls2.maxBounces = 3;
            ls2.filteringMode = LightingSettings.FilterMode.Auto;
            ls2.lightmapCompression = LightmapCompression.HighQuality;
            EditorUtility.SetDirty(ls2);
            Lightmapping.lightingSettings = ls2;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var tb = System.DateTime.Now;
            bool ok = Lightmapping.Bake();
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[PocLighting] {done.Count} materials, {lamps} baked lamps + back-bar strip + 3 dance spots, {blobs} blob shadows; " +
                      $"lightmap bake {(ok ? "OK" : "FAILED")} in {(System.DateTime.Now - tb).TotalSeconds:F0} s, {LightmapSettings.lightmaps.Length} lightmaps; total {(System.DateTime.Now - t0).TotalSeconds:F0} s");
        }

        public static Mesh LightmapCube()
        {
            const string path = "Assets/Materials/LightmapCube.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) return m;
            m = Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
            m.name = "LightmapCube";
            Unwrapping.GenerateSecondaryUVSet(m);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material BlobMaterial()
        {
            string tp = "Assets/Art/blob.png";
            if (!File.Exists(tp))
            {
                const int n = 64;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = 0.62f * (1f - Mathf.SmoothStep(0.25f, 1f, r));
                        t.SetPixel(x, y, new Color(0.02f, 0.015f, 0.01f, a));
                    }
                File.WriteAllBytes(tp, t.EncodeToPNG());
                AssetDatabase.ImportAsset(tp);
                var imp = (TextureImporter)AssetImporter.GetAtPath(tp);
                imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            string mp = "Assets/Materials/blob_shadow.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(Shader.Find("Unlit/Transparent")); AssetDatabase.CreateAsset(m, mp); }
            m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
