using System.Linq;
using UnityEngine;

namespace NoisyRoom
{
    /// Dev check (F2): silences the room and plays short pink-noise bursts from a test source
    /// 2 m from the listener. Keys 1-4 (or the arrows while F2 mode is on) put it
    /// front (screen-up) / back / left / right; 5 cycles all four automatically.
    /// The label shows where the source really is, so you can compare with what you hear.
    /// The test source uses Steam Audio direct sound (HRTF, distance, air absorption, occlusion).
    public class DirectionTest : MonoBehaviour
    {
        public Transform listener;
        public AudioSource testSource;   // spatialized, Steam Audio Source attached (direct only)
        bool active, cycling;
        string label = "";
        float[] vols;
        AudioSource[] others;
        int cycleIndex;
        float nextCycle;
        GUIStyle style;

        static readonly (string name, Vector3 dir)[] Dirs =
        {
            ("FRONT (screen up)", Vector3.forward), ("BACK (screen down)", Vector3.back),
            ("LEFT", Vector3.left), ("RIGHT", Vector3.right),
        };

        void Start()
        {
            int sr = AudioSettings.outputSampleRate;
            var clip = AudioClip.Create("bursts", sr, 1, sr, false);   // 1 s: 250 ms pink-ish burst + silence
            var d = new float[sr];
            var rng = new System.Random(1);
            float b0 = 0, b1 = 0, b2 = 0;
            for (int i = 0; i < sr / 4; i++)
            {
                float w = (float)(rng.NextDouble() * 2 - 1);
                b0 = 0.99765f * b0 + w * 0.0990460f; b1 = 0.96300f * b1 + w * 0.2965164f; b2 = 0.57000f * b2 + w * 1.0526913f;
                float env = Mathf.Min(1f, Mathf.Min(i, sr / 4 - i) / (0.01f * sr));
                d[i] = 0.25f * (b0 + b1 + b2 + w * 0.1848f) * env;
            }
            clip.SetData(d, 0);
            testSource.clip = clip;
            testSource.loop = true;
            testSource.volume = 0f;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F2)) Toggle();
            if (!active) return;
            if (Input.GetKeyDown(KeyCode.Alpha1)) Place(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Place(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) Place(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) Place(3);
            if (Input.GetKeyDown(KeyCode.Alpha5)) { cycling = !cycling; nextCycle = 0; }
            if (cycling && Time.time >= nextCycle) { Place(cycleIndex++ % 4); nextCycle = Time.time + 2f; }
            // keep the source fixed relative to the listener while you walk
            testSource.transform.position = listener.position + current * 2f;
        }

        Vector3 current = Vector3.forward;

        void Place(int i)
        {
            current = Dirs[i].dir;
            label = "Test source: " + Dirs[i].name + ", 2 m";
        }

        void Toggle()
        {
            active = !active;
            if (active)
            {
                others = FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a != testSource).ToArray();
                vols = others.Select(a => a.volume).ToArray();
                foreach (var a in others) a.volume = 0f;
                testSource.volume = 1f;
                if (!testSource.isPlaying) testSource.Play();
                Place(0);
            }
            else
            {
                for (int i = 0; i < others.Length; i++) others[i].volume = vols[i];
                testSource.volume = 0f;
                cycling = false;
                label = "";
            }
        }

        void OnGUI()
        {
            if (!active) return;
            if (style == null) style = new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(Screen.width / 2 - 260, Screen.height - 90, 520, 70),
                    label + "\n1 front  2 back  3 left  4 right  5 cycle   F2 exit", style);
        }
    }
}
