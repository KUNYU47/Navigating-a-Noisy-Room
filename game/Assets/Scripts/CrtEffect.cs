using UnityEngine;

namespace NoisyRoom
{
    /// CRT monitor post-process on the top-down camera (the game's only stylisation; textures and
    /// lights are realistic). Curvature with rounded bezel corners, scanlines, aperture grille,
    /// edge colour fringing, phosphor glow, vignette, faint noise and a gentle amber/teal cast, all
    /// scaled by one Strength (0-1). The IMGUI UI is drawn after the camera image, so it stays crisp.
    /// F3 toggles it (CrtOverlay); the pause menu has a strength slider; the value is remembered.
    /// Distortion (separate slider): horizontal sync wobble, a slow soft rolling bar, chroma smear to the
    /// right, interlace line jitter and a rare small tracking glitch (a thin band shifted for 0.2 s every 20-40 s).
    /// Photosensitivity: no flashes; whole-screen brightness never changes by more than a few percent
    /// (rolling bar <= 6 %, drift 0.6 %), and the glitch only moves a thin band sideways.
    [RequireComponent(typeof(Camera))]
    public class CrtEffect : MonoBehaviour
    {
        public const float DefaultStrength = 1.0f, DefaultDistortion = 0.6f;
        // "_v2" keys: a strength saved by earlier versions (default 60 %) is ignored; only a value the
        // player sets in this version is remembered.
        const string StrengthKey = "crt_strength_v2", DistortionKey = "crt_distortion_v2";
        static float strength = -1f, distortion = -1f;
        public static bool Enabled = true;

        public static float Strength
        {
            get { if (strength < 0f) strength = PlayerPrefs.GetFloat(StrengthKey, DefaultStrength); return strength; }
            set { strength = Mathf.Clamp01(value); PlayerPrefs.SetFloat(StrengthKey, strength); }
        }

        /// Classic analogue distortion (sync wobble, rolling bar, chroma smear, line jitter, rare tracking glitch).
        public static float Distortion
        {
            get { if (distortion < 0f) distortion = PlayerPrefs.GetFloat(DistortionKey, DefaultDistortion); return distortion; }
            set { distortion = Mathf.Clamp01(value); PlayerPrefs.SetFloat(DistortionKey, distortion); }
        }

        static float forceGlitchUntil = -1f;
        /// Shows a tracking glitch now (for the self-test screenshot).
        public static void ForceGlitch(float seconds) => forceGlitchUntil = Time.unscaledTime + seconds;

        Material mat;

        void OnEnable()
        {
            var sh = Resources.Load<Shader>("CrtEffect");
            if (sh == null || !sh.isSupported) { Debug.LogWarning("[CrtEffect] shader missing or unsupported; effect off"); enabled = false; return; }
            mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        }

        void OnDisable() { if (mat != null) DestroyImmediate(mat); }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            float s = Enabled ? Strength : 0f;
            if (mat == null || s <= 0.001f) { Graphics.Blit(src, dst); return; }
            // phosphor glow: bright parts at quarter size, blurred twice
            int w = Mathf.Max(1, src.width / 4), h = Mathf.Max(1, src.height / 4);
            var a = RenderTexture.GetTemporary(w, h, 0, src.format);
            var b = RenderTexture.GetTemporary(w, h, 0, src.format);
            Graphics.Blit(src, a, mat, 2);
            mat.SetVector("_BlurDir", new Vector4(1, 0, 0, 0)); Graphics.Blit(a, b, mat, 1);
            mat.SetVector("_BlurDir", new Vector4(0, 1, 0, 0)); Graphics.Blit(b, a, mat, 1);
            mat.SetTexture("_Bloom", a);
            mat.SetFloat("_Strength", s);
            mat.SetFloat("_Distortion", Enabled ? Distortion : 0f);
            mat.SetFloat("_ForceGlitch", Time.unscaledTime < forceGlitchUntil ? 1f : 0f);
            Graphics.Blit(src, dst, mat, 0);
            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(b);
        }
    }
}
