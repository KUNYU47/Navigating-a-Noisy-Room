using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace NoisyRoom
{
    /// Dev tool for checking the room acoustics (docs/01-architecture.md section 4, "Measure it").
    ///   F9 in game: fires a click from the measuring voice (Wes by default) at the current
    ///                player position and records 2.5 s of listener output to
    ///                <persistentDataPath>/ir/ir_<x>_<y>.wav
    ///   -irtest <dir> on the command line: walks a fixed set of listener positions, records one
    ///                IR at each, writes them to <dir>, then quits.
    /// Analyse with:  python tools/rt60.py <dir>
    /// All other loops are silenced while measuring. The click replaces the source's clip, so the
    /// recording contains that source's real Steam Audio direct path + baked reflections.
    public class IrCapture : MonoBehaviour
    {
        public Transform player;
        public AudioSource measuringSource;   // a voice with baked reflections (Wes)
        public const float RecordSeconds = 2.5f;

        // listener positions in doc coordinates (x right, y down)
        public static readonly Vector2[] TestPoints =
        {
            new Vector2(13.4f, 4.0f), new Vector2(12.6f, 4.6f), new Vector2(11.6f, 4.0f),
            new Vector2(10.0f, 4.6f), new Vector2(7.0f, 6.5f), new Vector2(4.0f, 5.0f), new Vector2(6.0f, 9.0f),
        };

        Recorder recorder;
        bool busy;

        void Start()
        {
            var listener = FindFirstObjectByType<AudioListener>();
            recorder = listener.gameObject.AddComponent<Recorder>();
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-irtest");
            if (i >= 0) StartCoroutine(AutoTest(i + 1 < args.Length ? args[i + 1] : "ir"));
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F9) && !busy)
            {
                var dir = Path.Combine(Application.persistentDataPath, "ir");
                StartCoroutine(Measure(dir, false, "full"));
            }
        }

        IEnumerator AutoTest(string dir)
        {
            yield return new WaitForSeconds(8f);   // first baked-reflection lookup needs a moment (longer with 20 baked sources)
            foreach (var p in TestPoints)
            {
                Teleport(p);
                yield return new WaitForSeconds(1.0f);   // let simulation + baked lookup catch up
                yield return Measure(dir, true, "full");
                yield return Measure(dir, true, "direct");   // reflections off: exact direct-path level
            }
            Debug.Log("[IrCapture] done -> " + dir);
            Application.Quit();
        }

        void Teleport(Vector2 doc)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.position = new Vector3(doc.x, player.position.y, -doc.y);
            if (cc) cc.enabled = true;
        }

        IEnumerator Measure(string dir, bool keepMuted, string kind)
        {
#if STEAMAUDIO_ENABLED
            var sas = measuringSource.GetComponent<SteamAudio.SteamAudioSource>();
            bool hadReflections = sas != null && sas.reflections;
            if (sas != null) sas.reflections = kind != "direct" && hadReflections;
#endif
            busy = true;
            Directory.CreateDirectory(dir);
            var all = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            var vols = all.ToDictionary(a => a, a => a.volume);
            foreach (var a in all) a.volume = 0f;
            var originalClip = measuringSource.clip;
            int sr = AudioSettings.outputSampleRate;
            var click = AudioClip.Create("click", (int)(sr * (RecordSeconds + 0.5f)), 1, sr, false);
            var data = new float[click.samples];
            for (int k = 0; k < sr / 1000; k++) data[k] = 1f;   // 1 ms rectangular click
            click.SetData(data, 0);

            yield return new WaitForSeconds(0.6f);          // let tails die and the reflections switch take effect
            measuringSource.Stop();
            measuringSource.clip = click;
            measuringSource.loop = false;
            measuringSource.volume = 1f;
            recorder.Begin((int)(sr * RecordSeconds));
            measuringSource.Play();
            while (!recorder.Done) yield return null;
            measuringSource.Stop();

            var pos = new Vector2(player.position.x, -player.position.z);
            float dist = Vector3.Distance(FindFirstObjectByType<AudioListener>().transform.position, measuringSource.transform.position);
            string file = Path.Combine(dir, $"ir_x{pos.x:F1}_y{pos.y:F1}_d{dist:F2}_{kind}.wav".Replace(',', '.'));
            WriteWav(file, recorder.Samples, recorder.Channels, sr);
            Debug.Log($"[IrCapture] {file}  (listener {pos.x:F1},{pos.y:F1}, {dist:F2} m from {measuringSource.name})");

#if STEAMAUDIO_ENABLED
            if (sas != null) sas.reflections = hadReflections;
#endif
            measuringSource.clip = originalClip;
            measuringSource.loop = true;
            if (!keepMuted)
            {
                foreach (var kv in vols) kv.Key.volume = kv.Value;
                var clock = SceneClock.Instance;
                if (clock != null) { measuringSource.timeSamples = (int)(clock.LoopTime * originalClip.frequency) % originalClip.samples; measuringSource.Play(); }
            }
            busy = false;
        }

        static void WriteWav(string path, float[] samples, int ch, int sr)
        {
            using var w = new BinaryWriter(File.Create(path));
            int bytes = samples.Length * 4;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)3); w.Write((short)ch); w.Write(sr); w.Write(sr * ch * 4); w.Write((short)(ch * 4)); w.Write((short)32);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var s in samples) w.Write(s);
        }

        /// Sits on the AudioListener: OnAudioFilterRead there sees the final mixed output.
        public class Recorder : MonoBehaviour
        {
            readonly List<float> buf = new List<float>();
            volatile int target;
            volatile bool recording;
            public int Channels { get; private set; } = 2;
            public bool Done => !recording;
            public float[] Samples { get { lock (buf) return buf.ToArray(); } }

            public void Begin(int frames) { lock (buf) buf.Clear(); target = frames; recording = true; }

            void OnAudioFilterRead(float[] data, int channels)
            {
                if (!recording) return;
                Channels = channels;
                lock (buf)
                {
                    buf.AddRange(data);
                    if (buf.Count / channels >= target) recording = false;
                }
            }
        }
    }
}
