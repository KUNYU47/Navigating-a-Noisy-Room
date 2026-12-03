using System.Collections.Generic;
using UnityEngine;

namespace NoisyRoom
{
    /// Dancing figures near the dance-floor crowd emitters, so the player can see where that noise comes from.
    /// Made when the game starts from one of the gray "filler" figures (same see-through look: not people to
    /// listen to). Each has a still collider (the same size as the filler figures') on the keep-out layer, which
    /// Steam Audio ignores: the player cannot walk through them, and the acoustic bake does not change. They bob, sway and turn gently on the music's beat, driven by the playing music, so they go on
    /// while the game is paused. No brightness changes, so nothing flashes.
    public class Dancers : MonoBehaviour
    {
        // tempo of the dance-floor loop, measured from mus_dancefloor_l.wav
        const float Bpm = 128f;

        static readonly Vector2[] Spots =   // doc coordinates
        {
            new Vector2(-0.65f, 1.1f), new Vector2(-0.65f, 2.6f), new Vector2(-0.65f, 7.5f), new Vector2(-0.65f, 9.0f),
            new Vector2(-2.2f, 1.8f), new Vector2(-0.7f, 4.1f), new Vector2(-0.7f, 5.9f), new Vector2(-2.3f, 8.2f),
            new Vector2(-3.8f, 3.0f), new Vector2(-4.0f, 5.2f), new Vector2(-3.9f, 7.2f),
            new Vector2(-5.6f, 2.0f), new Vector2(-5.7f, 6.4f), new Vector2(-5.5f, 8.6f),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindFirstObjectByType<Dancers>() == null && GameObject.Find("Crowd") != null) new GameObject("Dancers").AddComponent<Dancers>();
        }

        class Dancer { public Transform t; public Vector3 pos, scale; public float yaw, phase, turn; }
        readonly List<Dancer> dancers = new List<Dancer>();

        AudioSource music;
        double time;

        void Start()
        {
            var pa = GameObject.Find("PA_L");
            if (pa != null) music = pa.GetComponent<AudioSource>();
            MeshRenderer model = null;
            foreach (Transform t in GameObject.Find("Crowd").transform)
                if (t.name.StartsWith("Filler_") && t.name.Split('_').Length == 2) { model = t.GetComponent<MeshRenderer>(); break; }
            if (model == null) { Debug.LogWarning("[Dancers] no filler figure to copy"); return; }
            var rng = new System.Random(7);
            float R() => (float)rng.NextDouble();
            foreach (var s in Spots)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                DestroyImmediate(go.GetComponent<Collider>());
                go.name = "Dancer";
                go.transform.SetParent(transform);
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = model.sharedMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var block = new GameObject("DancerBlocker") { layer = 9 };
                block.transform.SetParent(transform);
                block.transform.position = new Vector3(s.x, 1f, -s.y);
                var cap = block.AddComponent<CapsuleCollider>();
                cap.radius = 0.28f; cap.height = 2f;
                float size = 0.85f + 0.1f * R();
                dancers.Add(new Dancer
                {
                    t = go.transform, pos = new Vector3(s.x, 3.5f, -s.y), scale = new Vector3(size, size, 1f),
                    yaw = 360f * R(), phase = 0.15f * R(), turn = (R() < 0.5f ? -1f : 1f) * (6f + 8f * R()),
                });
            }
            Debug.Log($"[Dancers] {dancers.Count} dancers at {Bpm} bpm");
        }

        void Update()
        {
            // the music's own position, smoothed (timeSamples moves in audio-buffer steps)
            if (music == null || music.clip == null || !music.isPlaying) return;
            double now = (double)music.timeSamples / music.clip.frequency;
            time += Time.unscaledDeltaTime;
            double off = now - time;
            time = System.Math.Abs(off) > 0.12 ? now : time + off * 0.1;
            foreach (var d in dancers)
            {
                double beats = (time - 0.169) * Bpm / 60.0 + d.phase;   // the first beat is 0.169 s into the loop
                float a = (float)(beats % 8.0) * 2f * Mathf.PI;          // 8 beats: every motion below repeats inside it
                float bob = 0.5f + 0.5f * Mathf.Cos(a);                  // one pulse per beat
                float sway = Mathf.Sin(a * 0.5f);                        // side to side over two beats
                var right = Quaternion.Euler(0f, d.yaw, 0f) * Vector3.right;
                d.t.position = d.pos + right * (0.11f * sway) + Vector3.forward * (0.04f * Mathf.Sin(a * 0.25f));
                d.t.localScale = d.scale * (1f + 0.07f * bob);
                d.t.rotation = Quaternion.Euler(90f, d.yaw + 14f * sway + d.turn * (float)System.Math.Sin(time * 2 * System.Math.PI / 20.0) * 4f, 0f);
            }
        }
    }
}
