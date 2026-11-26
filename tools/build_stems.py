"""Assemble recorded line clips into one looping 5:00 stem per character.

    pip install numpy soundfile pyloudnorm      # pyloudnorm optional but recommended
    python tools/build_stems.py                  # reads audio/dialogue/, writes audio/stems/

For every line in script/dialogue.psv it loads audio/dialogue/<clip_id>.wav
(or the highest-numbered take <clip_id>_t2.wav, _t3.wav ...), measures its real
length, re-runs the timing model with real lengths (anchored clue lines still
start at their anchor), and writes:

    audio/stems/<pair>_<speaker>.wav     48 kHz / 24-bit / mono, exactly 300.000 s
    audio/build/clip_durations.csv       real clip lengths
    audio/build/timing_report.txt        warnings (late anchors, overruns, missing clips)

Then run  python tools/render_script.py --actual audio/build/clip_durations.csv
to refresh the script docs and script/cues.csv with real timings.
Missing clips are replaced by silence of the estimated length so you can
build partial stems while recording is still in progress.
"""
from __future__ import annotations

import argparse
import csv
import re
import sys
from pathlib import Path

import numpy as np
import soundfile as sf

sys.path.insert(0, str(Path(__file__).resolve().parent))
from script_timing import CHARACTERS, LOOP_SECONDS, collisions, estimate, flow, fmt, load  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
SR = 48_000
FADE_S = 0.010
TARGET_LUFS = -20.0

try:
    import pyloudnorm as pyln
except ImportError:  # pragma: no cover
    pyln = None


def find_clip(folder: Path, clip_id: str) -> Path | None:
    exact = folder / f"{clip_id}.wav"
    takes = []
    for p in folder.glob(f"{clip_id}_t*.wav"):
        m = re.fullmatch(rf"{re.escape(clip_id)}_t(\d+)\.wav", p.name)
        if m:
            takes.append((int(m.group(1)), p))
    if exact.exists():
        return exact
    return max(takes)[1] if takes else None


def read_mono(path: Path) -> np.ndarray:
    data, sr = sf.read(path, dtype="float64", always_2d=True)
    if sr != SR:
        raise SystemExit(f"{path.name}: sample rate {sr} Hz, expected {SR} Hz (see docs/04-audio-asset-spec.md)")
    return data.mean(axis=1)


def normalise(x: np.ndarray) -> np.ndarray:
    if pyln is not None and len(x) > int(0.4 * SR):
        loud = pyln.Meter(SR).integrated_loudness(x)
        if np.isfinite(loud):
            x = x * 10 ** ((TARGET_LUFS - loud) / 20)
    else:  # RMS fallback, roughly -20 dBFS RMS
        rms = np.sqrt(np.mean(x ** 2)) or 1.0
        x = x * (10 ** (-20 / 20) / rms)
    peak = np.max(np.abs(x)) or 1.0
    return x / peak * 0.891 if peak > 0.891 else x   # keep peaks under -1 dBFS


def fade(x: np.ndarray) -> np.ndarray:
    n = min(int(FADE_S * SR), len(x) // 2)
    if n:
        ramp = np.linspace(0.0, 1.0, n)
        x[:n] *= ramp
        x[-n:] *= ramp[::-1]
    return x


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--clips", type=Path, default=ROOT / "audio" / "dialogue")
    ap.add_argument("--out", type=Path, default=ROOT / "audio" / "stems")
    ap.add_argument("--no-normalise", action="store_true")
    args = ap.parse_args()

    lines = load(ROOT / "script" / "dialogue.psv")
    audio, durations, missing = {}, {}, []
    for ln in lines:
        path = find_clip(args.clips, ln.clip_id)
        if path is None:
            missing.append(ln.clip_id)
            durations[ln.clip_id] = estimate(ln)
            continue
        x = read_mono(path)
        if not args.no_normalise:
            x = normalise(x)
        audio[ln.clip_id] = fade(x)
        durations[ln.clip_id] = len(x) / SR

    flow(lines, durations)
    total = int(LOOP_SECONDS * SR)
    stems = {spk: np.zeros(total) for spk in CHARACTERS}
    for ln in lines:
        x = audio.get(ln.clip_id)
        if x is None:
            continue
        a = int(round(ln.start * SR))
        if a >= total:  # pair overran 5:00; flow() already warns about it
            continue
        b = min(a + len(x), total)
        stems[ln.speaker][a:b] += x[: b - a]

    args.out.mkdir(parents=True, exist_ok=True)
    for spk, x in stems.items():
        pair = CHARACTERS[spk]["pair"].lower()
        sf.write(args.out / f"{pair}_{spk.lower()}.wav", x, SR, subtype="PCM_24")

    build = ROOT / "audio" / "build"
    build.mkdir(parents=True, exist_ok=True)
    with (build / "clip_durations.csv").open("w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["clip_id", "duration_s", "recorded"])
        for ln in lines:
            w.writerow([ln.clip_id, f"{durations[ln.clip_id]:.3f}", "yes" if ln.clip_id in audio else "no"])
    report = [f"{len(audio)}/{len(lines)} clips found, {len(missing)} missing"]
    report += [f"{l.clip_id} @ {fmt(l.start)}: {w}" for l in lines for w in l.warnings]
    report += [f"overlap: {a.clip_id} {fmt(a.start)} / {b.clip_id} {fmt(b.start)}" for a, b in collisions(lines)]
    full = report + (["missing: " + ", ".join(missing)] if missing else [])
    if missing:
        report += [f"missing: {', '.join(missing[:8])}{' ...' if len(missing) > 8 else ''}"
                   " (full list in audio/build/timing_report.txt)"]
    (build / "timing_report.txt").write_text("\n".join(full) + "\n", encoding="utf-8")
    print("\n".join(report[:30]))
    return 0


if __name__ == "__main__":
    sys.exit(main())
