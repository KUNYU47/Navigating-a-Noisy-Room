using UnityEngine;

namespace NoisyRoom
{
    /// Dev only (F1): loop time, player position (doc coordinates) and frame time.
    /// Deliberately shows nothing about who is speaking.
    public class DebugOverlay : MonoBehaviour
    {
        public Transform player;
        public bool visible;
        GUIStyle style;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) visible = !visible;
        }

        void OnGUI()
        {
            if (!visible) return;
            if (style == null) style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.UpperLeft };
            var clock = SceneClock.Instance;
            double t = clock != null ? clock.LoopTime : 0;
            int m = (int)(t / 60); double s = t - 60 * m;
            string pos = player != null ? $"x {player.position.x:F2}  y {-player.position.z:F2}" : "-";
            string txt = $"loop {m}:{s:00.0}  (offset {(clock != null ? clock.OffsetSeconds : 0):F1} s)\n" +
                         $"player {pos}\n" +
                         $"dsp {AudioSettings.outputSampleRate} Hz   {1f / Mathf.Max(Time.smoothDeltaTime, 1e-4f):F0} fps\n" +
                         $"spatializer: {AudioSettings.GetSpatializerPluginName()}";
            GUI.Box(new Rect(10, 10, 380, 96), txt, style);
        }
    }
}
