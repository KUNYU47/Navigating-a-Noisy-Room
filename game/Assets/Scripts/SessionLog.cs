using System.IO;
using UnityEngine;

namespace NoisyRoom
{
    /// Optional research log (docs/01 section 5). OFF by default; enable by starting the game with
    /// -sessionlog. Local only: writes <persistentDataPath>/sessions/<timestamp>.csv with the player
    /// position and facing every 0.5 s and every state change, headphone answer, hint and case-board attempt.
    /// facing_deg: 0 = screen-up, 90 = screen-right.
    /// Tell players when it is on.
    public class SessionLog : MonoBehaviour
    {
        public Transform player;
        static StreamWriter writer;
        static float t0;
        static SessionLog instance;
        PlayerMover mover;
        float next;

        public static bool Enabled => writer != null;

        void Awake()
        {
            instance = this;
            if (player != null) mover = player.GetComponent<PlayerMover>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-sessionlog") < 0) return;
            var dir = Path.Combine(Application.persistentDataPath, "sessions");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
            writer = new StreamWriter(path) { AutoFlush = true };
            writer.WriteLine("t_s,kind,x,y,facing_deg,detail");
            t0 = Time.realtimeSinceStartup;
            Debug.Log("[SessionLog] writing " + path);
        }

        void Update()
        {
            if (writer == null || player == null || Time.time < next) return;
            next = Time.time + 0.5f;
            Write("pos", player.position.x, -player.position.z, Facing(), "");
        }

        public static void Event(string kind, string detail)
        {
            if (writer == null) return;
            var p = instance != null && instance.player != null ? instance.player.position : Vector3.zero;
            Write(kind, p.x, -p.z, instance != null ? instance.Facing() : float.NaN, detail);
        }

        float Facing() => mover != null ? mover.FacingYaw : float.NaN;

        static void Write(string kind, float x, float y, float facing, string detail)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;   // "1.5", never "1,5", in the CSV
            writer.WriteLine(string.Format(inv, "{0:F2},{1},{2:F2},{3:F2},{4:F0},\"{5}\"",
                Time.realtimeSinceStartup - t0, kind, x, y, facing, detail.Replace("\"", "'")));
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            writer?.Dispose(); writer = null;
        }
    }
}
