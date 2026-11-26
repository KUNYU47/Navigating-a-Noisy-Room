using System.IO;
using UnityEngine;

namespace NoisyRoom
{
    /// Optional research log (docs/01 section 5). OFF by default; enable by starting the game with
    /// -sessionlog. Local only: writes <persistentDataPath>/sessions/<timestamp>.csv with the player
    /// position every 0.5 s and every state change, headphone answer, hint and case-board attempt.
    /// Tell players when it is on.
    public class SessionLog : MonoBehaviour
    {
        public Transform player;
        static StreamWriter writer;
        static float t0;
        float next;

        public static bool Enabled => writer != null;

        void Awake()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-sessionlog") < 0) return;
            var dir = Path.Combine(Application.persistentDataPath, "sessions");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
            writer = new StreamWriter(path) { AutoFlush = true };
            writer.WriteLine("t_s,kind,x,y,detail");
            t0 = Time.realtimeSinceStartup;
            Debug.Log("[SessionLog] writing " + path);
        }

        void Update()
        {
            if (writer == null || player == null || Time.time < next) return;
            next = Time.time + 0.5f;
            Write("pos", player.position.x, -player.position.z, "");
        }

        public static void Event(string kind, string detail)
        {
            if (writer == null) return;
            var p = Instance != null && Instance.player != null ? Instance.player.position : Vector3.zero;
            Write(kind, p.x, -p.z, detail);
        }

        static SessionLog Instance => FindFirstObjectByType<SessionLog>();

        static void Write(string kind, float x, float y, string detail)
        {
            writer.WriteLine($"{Time.realtimeSinceStartup - t0:F2},{kind},{x:F2},{y:F2},\"{detail.Replace("\"", "'")}\"");
        }

        void OnDestroy() { writer?.Dispose(); writer = null; }
    }
}
