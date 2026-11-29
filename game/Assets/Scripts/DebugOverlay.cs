using UnityEngine;

namespace NoisyRoom
{
    /// Dev only (F1): loop time, player position (doc coordinates), facing and frame time.
    /// Deliberately shows nothing about who is speaking.
    public class DebugOverlay : MonoBehaviour
    {
        public Transform player;
        public bool visible;
        PlayerMover mover;
        GUIStyle style;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) visible = !visible;
        }

        void OnGUI()
        {
            if (!visible) return;
            Ui.Canvas();
            if (style == null) style = new GUIStyle(RetroStyle.Box) { fontSize = RetroStyle.Caption + 1, alignment = TextAnchor.UpperLeft, wordWrap = false };
            var clock = SceneClock.Instance;
            double t = clock != null ? clock.LoopTime : 0;
            int m = (int)(t / 60); double s = t - 60 * m;
            if (mover == null && player != null) mover = player.GetComponent<PlayerMover>();
            string pos = player != null ? $"x {player.position.x:F2}  y {-player.position.z:F2}" : "-";
            if (mover != null) pos += $"  facing {CompassDeg(mover.FacingYaw):F0} deg";
            string txt = $"loop {m}:{s:00.0}  (offset {(clock != null ? clock.OffsetSeconds : 0):F1} s)\n" +
                         $"player {pos}\n" +
                         $"dsp {AudioSettings.outputSampleRate} Hz   {1f / Mathf.Max(Time.smoothDeltaTime, 1e-4f):F0} fps\n" +
                         $"spatializer: {AudioSettings.GetSpatializerPluginName()}";
            GUI.Box(new Rect(Ui.PanelWidth + 12, Ui.TopBar + 4, 440, 104), txt, style);
        }

        /// 0 = screen-up, 90 = screen-right (same as Unity yaw, kept in 0..360).
        static float CompassDeg(float yaw) => Mathf.Repeat(yaw, 360f);
    }
}
