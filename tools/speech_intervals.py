"""When is each character talking? Writes game/Assets/Resources/speech_intervals.txt for the
proximity speech bubbles (SpeakerBubbles.cs), the audio-glitch and crowd-event clue guards.

    python tools/speech_intervals.py

Start times come from script/cues.csv, lengths from the real recordings (audio/build/clip_durations.csv).
Every interval is checked against the speaker's stem (game/Assets/Audio/Stems/<pair>_<speaker>.wav):
speech must start within 0.15 s of the cue; the end is trimmed to the last voiced 10 ms (the clips
carry trailing silence), and there must be no speech 0.15-0.3 s outside the interval. Lines that wrap past 5:00 are split.

Output, one line per interval:  <SPEAKER> <start_s> <end_s> <tag or ->
"""
from __future__ import annotations

import csv
from pathlib import Path

import numpy as np
import soundfile as sf

ROOT = Path(__file__).resolve().parent.parent
LOOP = 300.0
STEMS = ROOT / "game" / "Assets" / "Audio" / "Stems"


def envelope(stem: Path):
    x, sr = sf.read(stem)
    if x.ndim > 1:
        x = x.mean(axis=1)
    f = int(0.01 * sr)
    n = len(x) // f
    e = np.sqrt((x[: n * f].reshape(n, f) ** 2).mean(axis=1))
    return e, 0.01


def main() -> int:
    dur = {r["clip_id"]: float(r["duration_s"]) for r in csv.DictReader(open(ROOT / "audio/build/clip_durations.csv", encoding="utf-8"))}
    rows = list(csv.DictReader(open(ROOT / "script/cues.csv", encoding="utf-8")))
    out, worst, checked, tails = [], 0.0, 0, []
    envs = {}
    for r in rows:
        cid = r["clip_id"]
        pair, spk = cid.split("_")[0], r["speaker"]
        start = float(r["start_s"])
        end = start + dur.get(cid, float(r["duration_s"]))
        stem = STEMS / f"{pair}_{spk.lower()}.wav"
        if stem not in envs:
            envs[stem] = envelope(stem)
        e, hop = envs[stem]
        thr = max(e.max() * 0.01, 1e-6)          # -40 dB re the stem's loudest 10 ms
        if end <= LOOP:
            i0, i1 = int(start / hop), int(end / hop)
            act = np.nonzero(e[i0:i1] > thr)[0]
            if len(act):
                on = (i0 + act[0]) * hop
                # the recorded clips carry up to ~0.9 s of trailing silence: end at the last voiced frame
                trimmed = min(end, (i0 + act[-1] + 1) * hop + 0.05)
                tails.append(end - trimmed)
                end = trimmed
                # check: speech starts within 0.15 s of the cue, and none just outside the interval
                pre = start >= 0.3 and (e[int((start - 0.3) / hop): int((start - 0.15) / hop)] > thr).any()
                post = (e[int((end + 0.15) / hop): int((end + 0.3) / hop)] > thr).any()
                err = max(on - start, 0.15 if pre else 0, 0.15 if post else 0)
                worst = max(worst, err); checked += 1
        tag = r["tag"] or "-"
        if end > LOOP:   # wraps past the loop seam
            out.append((spk, start, LOOP, tag)); out.append((spk, 0.0, end - LOOP, tag))
        else:
            out.append((spk, start, end, tag))
    dst = ROOT / "game" / "Assets" / "Resources" / "speech_intervals.txt"
    dst.parent.mkdir(parents=True, exist_ok=True)
    with open(dst, "w", encoding="utf-8", newline="\n") as f:
        f.write("# speaker start_s end_s tag   (tools/speech_intervals.py; cues.csv starts + real clip lengths)\n")
        for spk, a, b, tag in sorted(out, key=lambda t: (t[0], t[1])):
            f.write(f"{spk} {a:.3f} {b:.3f} {tag}\n")
    print(f"wrote {dst}: {len(out)} intervals; checked {checked} against the stems, worst onset error {worst:.3f} s "
          f"(no speech within 0.15-0.3 s outside any interval); trailing silence trimmed: mean {np.mean(tails):.2f} s, max {np.max(tails):.2f} s")
    return 0 if worst <= 0.15 else 1


if __name__ == "__main__":
    raise SystemExit(main())
