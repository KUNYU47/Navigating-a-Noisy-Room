using System.Collections;
using System.Linq;
using UnityEngine;

namespace NoisyRoom
{
    /// Dev smoke test, only active when the player is started with  -selftest <screenshot.png>
    /// Walks the player toward the centre, logs how many loops are playing and the listener
    /// output level, saves a screenshot and quits.
    public class SelfTest : MonoBehaviour
    {
        public Transform player;

        IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-selftest");
            if (i < 0) yield break;
            string png = i + 1 < args.Length ? args[i + 1] : "selftest.png";

            var overlay = FindFirstObjectByType<DebugOverlay>();
            if (overlay != null) overlay.visible = false;
            yield return new WaitForSeconds(3f);
            // a clean view of the lounge first (no F1 overlay): textures, figures, filler crowd
            string clean = System.IO.Path.ChangeExtension(png, null) + "_lounge.png";
            ScreenCapture.CaptureScreenshot(clean);
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"[SelfTest] screenshot {clean} (CRT effect {(CrtEffect.Enabled ? CrtEffect.Strength : 0f):F2})");
            // the same view without the CRT effect
            bool crtWas = CrtEffect.Enabled;
            CrtEffect.Enabled = false;
            yield return null;
            string flat = System.IO.Path.ChangeExtension(png, null) + "_lounge_nocrt.png";
            ScreenCapture.CaptureScreenshot(flat);
            yield return new WaitForSeconds(0.5f);
            Debug.Log("[SelfTest] screenshot " + flat + " (CRT effect off)");
            CrtEffect.Enabled = crtWas;
            // one frame with a tracking glitch (normally every 20-40 s for 0.2 s)
            CrtEffect.ForceGlitch(0.6f);
            yield return null;
            string glitch = System.IO.Path.ChangeExtension(png, null) + "_glitch.png";
            ScreenCapture.CaptureScreenshot(glitch);
            yield return new WaitForSeconds(0.7f);
            Debug.Log($"[SelfTest] screenshot {glitch} (forced tracking glitch, distortion {CrtEffect.Distortion:F2})");
            if (overlay != null) overlay.visible = true;
            for (int k = 0; k < 12; k++)
            {
                var cc = player.GetComponent<CharacterController>();
                cc.enabled = false;
                player.position += new Vector3(0.5f, 0, 0.5f);  // toward the centre
                cc.enabled = true;
                yield return new WaitForSeconds(0.75f);
                var srcs = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
                float[] l = new float[2048], r = new float[2048];
                AudioListener.GetOutputData(l, 0);
                AudioListener.GetOutputData(r, 1);
                float rmsL = Mathf.Sqrt(l.Select(x => x * x).Average()), rmsR = Mathf.Sqrt(r.Select(x => x * x).Average());
                Debug.Log($"[SelfTest] t={Time.time:F1}s playing {srcs.Count(s => s.isPlaying)}/{srcs.Length}, " +
                          $"out RMS L {20 * Mathf.Log10(rmsL + 1e-9f):F1} dBFS R {20 * Mathf.Log10(rmsR + 1e-9f):F1} dBFS, " +
                          $"player x {player.position.x:F1} y {-player.position.z:F1}, {1f / Mathf.Max(Time.smoothDeltaTime, 1e-4f):F0} fps, " +
                          $"{Screen.width}x{Screen.height}, spatializer '{AudioSettings.GetSpatializerPluginName()}'");
            }
            // a speech bubble: stand 1.4 m from Theo / June, facing them, while Theo is talking
            {
                var pm = player.GetComponent<PlayerMover>();
                double t = 10;
                while (t < 120 && !SpeechTimeline.Speaking("DEC", t + 0.6)) t += 0.25;
                pm.Teleport(new Vector3(8.45f, player.position.y, -6.6f), 0f);
                Ui.JumpTo(t, "selftest");
                yield return new WaitForSeconds(0.7f);
                string bub = System.IO.Path.ChangeExtension(png, null) + "_bubble.png";
                ScreenCapture.CaptureScreenshot(bub);
                yield return new WaitForSeconds(0.5f);
                Debug.Log($"[SelfTest] screenshot {bub} (speech bubble near Theo/June at loop {t:F1})");
            }
            ScreenCapture.CaptureScreenshot(png);
            yield return new WaitForSeconds(1f);
            Debug.Log("[SelfTest] screenshot " + png);
            Application.Quit();
        }
    }
}
