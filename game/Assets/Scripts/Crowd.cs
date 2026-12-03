using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NoisyRoom
{
    /// Crowd check, only with  -crowdtest -skipintro : silences everything except the walla
    /// (crowd) emitters, puts the listener in the middle of the lounge and logs the crowd level for
    ///   A  the old setup: the first five walla only, dry (no reflections), Steam Audio 1/r distance
    ///   B  the first five walla with the current DistanceTuning settings and reverb
    ///   C  all walla emitters with the current settings (what the game plays now)
    /// then quits. The walla emitters and filler figures themselves are built into the scene by
    /// PocSceneBuilder (Walla_06..12 reuse the five clips with their own SceneClock offsets).
    public class Crowd : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var a = System.Environment.GetCommandLineArgs();
            if (a.Contains("-crowdtest")) new GameObject("CrowdTest").AddComponent<Crowd>();
            if (a.Contains("-musictest")) new GameObject("MusicTest").AddComponent<Crowd>().mode = 1;
            if (a.Contains("-bleedtest")) new GameObject("BleedTest").AddComponent<Crowd>().mode = 2;
            if (a.Contains("-eventtest")) new GameObject("EventTest").AddComponent<Crowd>().mode = 3;
        }

        int mode;

        IEnumerator Start() => mode == 1 ? MusicTest() : mode == 2 ? BleedTest() : mode == 3 ? EventTest() : CrowdTest();

        static void Put(PlayerMover player, Vector2 doc, float yaw)
        {
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false; player.transform.position = new Vector3(doc.x, player.transform.position.y, -doc.y); cc.enabled = true;
            player.SetFacing(yaw);
        }

        // -bleedtest -skipintro: at each pair's listening spot (~1.6 m, facing the pair) the target pair's
        // speech vs the strongest OTHER pair (each pair alone, active level, from loop 0:20), for the old
        // distance curve (fade 1.2 m, k 0.7, floor -18 dB) and the new default. Plus: can Wes still be
        // found from ~5 m? Wes alone vs everything else (other voices, crowd, music) at (9.8, 4.0).
        IEnumerator BleedTest()
        {
            var clock = SceneClock.Instance;
            while (clock == null || !clock.Started) { yield return null; clock = SceneClock.Instance; }
            var player = FindFirstObjectByType<PlayerMover>();
            player.enabled = false;
            var tuning = DistanceTuning.Instance;
            var all = FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a.clip != null && a.spatialBlend > 0.5f && a.name != "DirectionTestSource" && !a.name.StartsWith("CrowdEvent")).ToArray();
            var vol = all.ToDictionary(a => a, a => a.volume);
            AudioSource[] Of(params string[] names) => all.Where(x => names.Any(n => x.name.EndsWith("_" + n))).ToArray();
            var pairs = new (string name, AudioSource[] src, Vector2 spot, float yaw)[]
            {
                ("Wes/Mia", Of("Wes", "Mia"), new Vector2(13.2f, 4.6f), 90f),
                ("Theo/June", Of("Theo", "June"), new Vector2(8.45f, 6.8f), 0f),
                ("Rosa/Frank", Of("Rosa", "Frank"), new Vector2(7.3f, 2.9f), 0f),
                ("Dre/Priya", Of("Dre", "Priya"), new Vector2(10.7f, 7.7f), 180f),
            };
            void Only(IEnumerable<AudioSource> on) { foreach (var a in all) a.volume = on.Contains(a) ? vol[a] : 0f; }
            var old = DistanceTuning.Natural(); old.fadeStart = 1.2f; old.k = 0.7f; old.floorDb = -18f;
            foreach (var (label, cfg) in new[] { ("old (1.2 m, k 0.7, -18 dB)", old), ("new default", DistanceTuning.Natural()) })
            {
                tuning.settings = cfg; tuning.SetActive(true);
                Debug.Log($"[BleedTest] {label}: {cfg.Summary()}");
                foreach (var target in pairs)
                {
                    Put(player, target.spot, target.yaw);
                    double own = 0, worst = -200; string worstName = "";
                    foreach (var other in pairs)
                    {
                        Only(other.src); clock.Seek(20);
                        double v = 0;
                        yield return Level(x => v = x, true, null, 60);
                        if (other.name == target.name) own = v;
                        else if (v > worst) { worst = v; worstName = other.name; }
                    }
                    Debug.Log($"[BleedTest] {label} | at {target.name}: own {own:F1} dBFS, loudest other {worstName} {worst:F1} -> {own - worst:+0.0;-0.0} dB");
                }
                // Wes from ~5 m
                Put(player, new Vector2(9.8f, 4.0f), 90f);
                var wes = Of("Wes");
                double w = 0, rest = 0;
                Only(wes); clock.Seek(20); yield return Level(x => w = x, true, null, 60);
                Only(all.Except(wes)); clock.Seek(20); yield return Level(x => rest = x, false, null, 60);
                Debug.Log($"[BleedTest] {label} | Wes from 5.0 m: Wes {w:F1} dBFS vs everything else {rest:F1} -> {w - rest:+0.0;-0.0} dB");
            }
            foreach (var a in all) a.volume = vol[a];
            Application.Quit();
        }

        // -eventtest -skipintro: are the positional crowd events audible? At the lounge centre with only the
        // crowd bed playing: the bed's mean level, then each kind of event three times from a seat 3-5 m
        // away; logs the loudest 85 ms frame during the event relative to the bed.
        IEnumerator EventTest()
        {
            var clock = SceneClock.Instance;
            while (clock == null || !clock.Started) { yield return null; clock = SceneClock.Instance; }
            var player = FindFirstObjectByType<PlayerMover>();
            player.enabled = false;
            Put(player, new Vector2(8.0f, 6.6f), 0f);
            var ev = CrowdEvents.Instance;
            ev.Running = false;
            foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (!a.name.StartsWith("Walla_") && !a.name.StartsWith("CrowdEvent") && a.spatialBlend > 0.5f) a.volume = 0f;
            double bed = 0;
            yield return Level(x => bed = x, false, null, 50);
            var lp = player.transform.position;
            var seats = GameObject.Find("Crowd").transform.Cast<Transform>().Where(t => t.name.StartsWith("Filler_") && t.name.Split('_').Length == 2)
                .Select(t => new Vector3(t.position.x, 1.2f, t.position.z))
                .Where(p => { var d = p - lp; d.y = 0; return d.magnitude >= 3f && d.magnitude <= 5f; }).ToList();
            Debug.Log($"[EventTest] bed (crowd only) at the lounge centre: {bed:F1} dBFS; {seats.Count} seats 3-5 m away; events trim {NoisyRoom.Settings.CrowdEventsDb:+0;-0;0} dB");
            foreach (var kind in new[] { "laugh", "clink", "cheer", "smash" })
            {
                var peaks = new List<double>();
                for (int k = 0; k < 3; k++)
                {
                    double peak = -200;
                    var seat = seats[(k * 3 + kind.Length) % seats.Count];
                    bool ok = ev.Trigger(kind, 11f, seat);      // mid-range of the in-game levels
                    yield return null;
                    var src = ev.GetComponentsInChildren<AudioSource>().FirstOrDefault(x => x.isPlaying);
                    if (k == 0) Debug.Log($"[EventTest] {kind}: triggered {ok}, playing {(src != null ? src.name + " vol " + src.volume.ToString("F2") + " clip " + src.clip.name : "none")}");
                    yield return PeakFrame(x => peak = x, 2.5f);
                    peaks.Add(peak - bed);
                    yield return new WaitForSeconds(1.0f);
                }
                peaks.Sort();
                Debug.Log($"[EventTest] {kind}: loudest frame over the bed {string.Join(", ", peaks.Select(p => p.ToString("+0.0;-0.0")))} dB (median {peaks[1]:+0.0;-0.0})");
            }
            // dance-floor cheers: from the lounge (must stay under the voices, about -19 dBFS) and on the dance floor
            foreach (var (where, at, spot) in new[] { ("Theo/June spot", new Vector2(8.45f, 6.8f), new Vector3(-2.5f, 1.6f, -5f)), ("Rosa/Frank spot", new Vector2(7.3f, 2.9f), new Vector3(-3f, 1.6f, -1.5f)), ("archway", new Vector2(0.6f, 5f), new Vector3(-4f, 1.6f, -3.2f)), ("dance floor", new Vector2(-5f, 5f), new Vector3(-7f, 1.6f, -5f)) })
            {
                Put(player, at, 270f);
                double here = 0, peak = -200;
                yield return new WaitForSeconds(0.5f);
                yield return Level(v => here = v, false, null, 30);
                ev.TriggerDance("cheer", 15.5f, spot);
                yield return PeakFrame(v => peak = v, 3f);
                Debug.Log($"[EventTest] dance cheer heard at {where}: loudest frame {peak:F1} dBFS, crowd bed there {here:F1}");
            }
            Put(player, new Vector2(8.0f, 6.6f), 0f);
            // the events alone (crowd bed muted), to see their own level at the listener
            foreach (var w in FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) if (w.name.StartsWith("Walla_")) w.volume = 0f;
            foreach (var kind in new[] { "laugh", "cheer" })
            {
                double peak = -200;
                ev.Trigger(kind, 11f, seats[0]);
                yield return PeakFrame(x => peak = x, 2.5f);
                Debug.Log($"[EventTest] {kind} alone (no bed): loudest frame {peak:F1} dBFS (bed was {bed:F1})");
            }
            Application.Quit();
        }

        static IEnumerator PeakFrame(System.Action<double> done, float seconds)
        {
            var l = new float[4096]; var r = new float[4096];
            double best = 0;
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                AudioListener.GetOutputData(l, 0); AudioListener.GetOutputData(r, 1);
                double sum = 0; for (int i = 0; i < l.Length; i++) sum += 0.5 * (l[i] * l[i] + r[i] * r[i]);
                best = System.Math.Max(best, sum / l.Length);
                yield return new WaitForSeconds(0.04f);
            }
            done(10 * System.Math.Log10(best + 1e-20));
        }

        // -musictest -skipintro: speech vs music + crowd at a listening spot ~1.6 m from each pair (facing
        // it), plus music and crowd at the lounge centre. Speech is the active level of the pair alone (mean
        // of the louder half of 100 ms frames); music / crowd are their mean level alone and together.
        // Every measurement starts from the same loop time (speech 0:20, music/crowd 1:00) so runs compare.
        // Also logs the music's low band (< 200 Hz) to show how much bass comes through the party wall.
        IEnumerator MusicTest()
        {
            var clock = SceneClock.Instance;
            while (clock == null || !clock.Started) { yield return null; clock = SceneClock.Instance; }
            var player = FindFirstObjectByType<PlayerMover>();
            player.enabled = false;
            var all = FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a.clip != null && a.spatialBlend > 0.5f && a.name != "DirectionTestSource").ToArray();
            var vol = all.ToDictionary(a => a, a => a.volume);
            var pa = all.Where(a => a.name.StartsWith("PA_")).ToArray();
            var walla = all.Where(a => a.name.StartsWith("Walla_")).ToArray();
            AudioSource[] Pair(string a, string b) => all.Where(x => x.name.EndsWith("_" + a) || x.name.EndsWith("_" + b)).ToArray();
            var spots = new (string name, Vector2 pos, float yaw, AudioSource[] pair)[]
            {
                ("Wes/Mia (booth)", new Vector2(13.2f, 4.6f), 90f, Pair("Wes", "Mia")),
                ("Theo/June (centre)", new Vector2(8.45f, 6.8f), 0f, Pair("Theo", "June")),
                ("Rosa/Frank (bar)", new Vector2(7.3f, 2.9f), 0f, Pair("Rosa", "Frank")),
                ("Dre/Priya (entrance)", new Vector2(10.7f, 7.7f), 180f, Pair("Dre", "Priya")),
                ("lounge centre", new Vector2(8.0f, 5.0f), 0f, new AudioSource[0]),
                ("archway", new Vector2(0.6f, 5.0f), 270f, new AudioSource[0]),
                ("dance floor", new Vector2(-5.0f, 5.0f), 270f, new AudioSource[0]),
            };
            var loungeWalla = walla.Where(a => !a.name.StartsWith("Walla_Dance_")).ToArray();
            var gf = GameFlow.Instance;
            Debug.Log($"[MusicTest] music trim {(gf != null ? gf.MusicDb : 0):+0;-0;0} dB, {pa.Length} PA, {walla.Length} walla");
            foreach (var sp in spots)
            {
                var cc = player.GetComponent<CharacterController>();
                cc.enabled = false; player.transform.position = new Vector3(sp.pos.x, player.transform.position.y, -sp.pos.y); cc.enabled = true;
                player.SetFacing(sp.yaw);
                void Only(IEnumerable<AudioSource> on) { foreach (var a in all) a.volume = on.Contains(a) ? vol[a] : 0f; }
                double speech = -200, mus = 0, crowd = 0, both = 0, musLow = 0;
                if (sp.pair.Length > 0) { Only(sp.pair); clock.Seek(20); yield return Level(v => speech = v, true); }
                Only(pa); clock.Seek(60); yield return Level(v => mus = v, false, v => musLow = v);
                Only(walla); clock.Seek(60); yield return Level(v => crowd = v, false);
                double before = 0;
                Only(loungeWalla); clock.Seek(60); yield return Level(v => before = v, false);
                Only(pa.Concat(walla)); clock.Seek(60); yield return Level(v => both = v, false);
                string snr = sp.pair.Length > 0 ? $", speech {speech:F1} dBFS -> speech vs music+crowd {speech - both:+0.0;-0.0} dB" : "";
                Debug.Log($"[MusicTest] {sp.name} @({sp.pos.x:F1},{sp.pos.y:F1}): music {mus:F1} dBFS (below 200 Hz {musLow:F1}), crowd {crowd:F1} (lounge crowd only {before:F1}), music+crowd {both:F1}{snr}");
            }
            foreach (var a in all) a.volume = vol[a];
            Application.Quit();
        }

        IEnumerator CrowdTest()
        {
            var clock = SceneClock.Instance;
            while (clock == null || !clock.Started) { yield return null; clock = SceneClock.Instance; }
            var player = FindFirstObjectByType<PlayerMover>();
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.position = new Vector3(8.0f, player.transform.position.y, -5.0f);   // lounge centre (doc 8.0, 5.0)
            player.SetFacing(0f);
            player.enabled = false;

            var all = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            var walla = all.Where(a => a.name.StartsWith("Walla_")).OrderBy(a => a.name).ToArray();
            var first5 = walla.Take(5).ToArray();
            var vol = walla.ToDictionary(a => a, a => a.volume);
            foreach (var a in all) if (!walla.Contains(a)) a.volume = 0f;
            var tuning = DistanceTuning.Instance;
            Debug.Log($"[CrowdTest] {walla.Length} walla emitters; tuning: {(tuning != null ? tuning.settings.Summary() : "none")}");

            double a0 = 0, b0 = 0, c0 = 0;
            // A: old setup
            if (tuning != null) tuning.SetActive(false);
            SetReflections(walla, false);
            foreach (var w in walla) w.volume = first5.Contains(w) ? vol[w] : 0f;
            yield return Level(v => a0 = v);
            // B: five walla, current settings
            if (tuning != null) tuning.SetActive(true);
            SetReflections(walla, true);
            yield return Level(v => b0 = v);
            // C: all walla
            foreach (var w in walla) w.volume = vol[w];
            yield return Level(v => c0 = v);
            Debug.Log($"[CrowdTest] crowd level at the lounge centre: A old (5 walla, dry, 1/r) {a0:F1} dBFS, " +
                      $"B 5 walla tuned+reverb {b0:F1} dBFS ({b0 - a0:+0.0;-0.0} dB), C all {walla.Length} walla {c0:F1} dBFS ({c0 - a0:+0.0;-0.0} dB vs A)");
            Application.Quit();
        }

        static void SetReflections(AudioSource[] srcs, bool on)
        {
#if STEAMAUDIO_ENABLED
            foreach (var s in srcs)
            {
                var sas = s.GetComponent<SteamAudio.SteamAudioSource>();
                if (sas != null && sas.currentBakedSource != null) sas.reflections = on;   // the dance-floor crowd has no bake
            }
#endif
        }

        /// Level over 10 s: mean power, or (active) the mean of the louder half of 100 ms frames;
        /// optionally also the band below 200 Hz from the spectrum.
        static IEnumerator Level(System.Action<double> done, bool active, System.Action<double> low = null, int nFrames = 100)
        {
            yield return new WaitForSeconds(1.0f);
            var l = new float[4096]; var r = new float[4096]; var spec = new float[4096];
            var frames = new List<double>(); double lowSum = 0; int lowN = 0;
            int sr = AudioSettings.outputSampleRate;
            for (int k = 0; k < nFrames; k++)
            {
                AudioListener.GetOutputData(l, 0);
                AudioListener.GetOutputData(r, 1);
                double sum = 0;
                for (int i = 0; i < l.Length; i++) sum += 0.5 * (l[i] * l[i] + r[i] * r[i]);
                frames.Add(sum / l.Length);   // ~85 ms frame
                if (low != null)
                {
                    AudioListener.GetSpectrumData(spec, 0, FFTWindow.BlackmanHarris);
                    int top = Mathf.CeilToInt(200f / (sr / 2f / spec.Length));
                    double b = 0; for (int i = 1; i <= top; i++) b += spec[i] * spec[i];
                    lowSum += b; lowN++;
                }
                yield return new WaitForSeconds(0.1f);
            }
            double p = active ? frames.OrderByDescending(x => x).Take(frames.Count / 2).Average() : frames.Average();
            done(10 * System.Math.Log10(p + 1e-20));
            low?.Invoke(10 * System.Math.Log10(lowSum / System.Math.Max(1, lowN) + 1e-20));
        }

        /// Mean power of the stereo output over 6 s, after 1.5 s to settle.
        static IEnumerator Level(System.Action<double> done)
        {
            yield return new WaitForSeconds(1.5f);
            var l = new float[4096]; var r = new float[4096];
            double sum = 0; int n = 0;
            for (int k = 0; k < 60; k++)
            {
                AudioListener.GetOutputData(l, 0);
                AudioListener.GetOutputData(r, 1);
                for (int i = 0; i < l.Length; i++) sum += 0.5 * (l[i] * l[i] + r[i] * r[i]);
                n += l.Length;
                yield return new WaitForSeconds(0.1f);
            }
            done(10 * System.Math.Log10(sum / n + 1e-20));
        }
    }
}
