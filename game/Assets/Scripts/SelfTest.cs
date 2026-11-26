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
            if (overlay != null) overlay.visible = true;
            yield return new WaitForSeconds(3f);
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
                          $"player x {player.position.x:F1} y {-player.position.z:F1}, spatializer '{AudioSettings.GetSpatializerPluginName()}'");
            }
            ScreenCapture.CaptureScreenshot(png);
            yield return new WaitForSeconds(1f);
            Debug.Log("[SelfTest] screenshot " + png);
            Application.Quit();
        }
    }
}
