"""Build the 5:00 seamless ambience loops from downloaded free-licensed sources.

    python tools/build_ambience.py --music "<EDM Detection Mode.mp3>" --walla-dir <dir with freesound mp3s>

Writes to audio/ambience (48 kHz / 24-bit / mono, exactly 300.000 s, seamless):
  mus_dancefloor_l.wav / _r.wav   left / right channel of the music, looped to 5:00 with a crossfaded seam
  amb_walla_01..05.wav            crowd murmur: several bar/restaurant recordings layered at random offsets,
                                  alternate layers time-reversed and pitch-shifted a few percent so no words
                                  stay intelligible (stray words compete with the clues, docs/04 section 8),
                                  plus sparse glass clinks
  amb_roomtone.wav                quiet air-con + fridge hum (synthesised)
Sources and licences: docs/ASSET_LICENSES.md.
"""
from __future__ import annotations

import argparse
from pathlib import Path

import numpy as np
import soundfile as sf
from scipy.signal import butter, resample_poly, sosfiltfilt

ROOT = Path(__file__).resolve().parent.parent
SR = 48_000
LOOP = 300 * SR
OUT = ROOT / "audio" / "ambience"


def load(path: Path, mono=True) -> np.ndarray:
    x, sr = sf.read(path, always_2d=True, dtype="float64")
    if sr != SR:
        g = np.gcd(sr, SR)
        x = resample_poly(x, SR // g, sr // g, axis=0)
    return x.mean(axis=1) if mono else x


def circular_loop(x: np.ndarray, start: int, xfade_s: float = 3.0) -> np.ndarray:
    """Exactly LOOP samples from x[start:], with the last xfade seconds blended into the first,
    so sample LOOP-1 flows into sample 0 without a click or a jump."""
    xf = int(xfade_s * SR)
    seg = x[start: start + LOOP + xf]
    if len(seg) < LOOP + xf:
        reps = int(np.ceil((LOOP + xf) / len(x))) + 1
        seg = np.concatenate([x] * reps, axis=0)[start: start + LOOP + xf]
    out = seg[:LOOP].copy()
    tail = seg[LOOP: LOOP + xf]
    ramp = np.sin(np.linspace(0, np.pi / 2, xf)) ** 2
    if out.ndim == 2:
        ramp = ramp[:, None]
    out[:xf] = out[:xf] * ramp + tail * (1 - ramp)
    return out


def norm_rms(x: np.ndarray, db: float) -> np.ndarray:
    rms = np.sqrt(np.mean(x ** 2)) or 1.0
    return x * (10 ** (db / 20) / rms)


def music(src: Path):
    st = load(src, mono=False)
    # skip the intro, loop from the 20 s mark
    loop = circular_loop(st, int(20 * SR), xfade_s=4.0)
    loop = loop / np.max(np.abs(loop)) * 0.89
    sf.write(OUT / "mus_dancefloor_l.wav", loop[:, 0], SR, subtype="PCM_24")
    sf.write(OUT / "mus_dancefloor_r.wav", loop[:, 1], SR, subtype="PCM_24")


def walla(srcs: list[Path], clinks: list[Path], n: int = 5):
    hp = butter(4, 120, "highpass", fs=SR, output="sos")
    crowd = [sosfiltfilt(hp, load(p)) for p in srcs]
    clink = [load(p) for p in clinks]
    for i in range(1, n + 1):
        rng = np.random.default_rng(1000 + i)
        mix = np.zeros(LOOP)
        for layer in range(6):
            src = crowd[rng.integers(len(crowd))]
            # random slice, reversed on alternate layers, +-4 % pitch/tempo shift
            factor = rng.uniform(0.96, 1.04)
            up, down = int(round(1000 * factor)), 1000
            y = resample_poly(src, down, up)
            if layer % 2 == 1:
                y = y[::-1]
            off = int(rng.integers(0, len(y)))
            y = np.roll(y, -off)
            y = circular_loop(y, 0, xfade_s=2.0)
            mix += norm_rms(y, -30) * rng.uniform(0.6, 1.0)
        # sparse glass clinks (wrap around the loop end so the seam stays seamless)
        for _ in range(int(rng.integers(25, 45))):
            c = clink[rng.integers(len(clink))]
            a = int(rng.integers(0, len(c) - SR // 2)); seg = c[a: a + int(rng.uniform(0.3, 0.8) * SR)]
            seg = seg * np.hanning(len(seg)) * rng.uniform(0.15, 0.4)
            pos = int(rng.integers(0, LOOP))
            idx = (pos + np.arange(len(seg))) % LOOP
            mix[idx] += seg
        mix = norm_rms(mix, -24)
        peak = np.max(np.abs(mix))
        if peak > 0.89:
            mix *= 0.89 / peak
        sf.write(OUT / f"amb_walla_{i:02d}.wav", mix, SR, subtype="PCM_24")
        print(f"amb_walla_{i:02d}.wav  rms {20 * np.log10(np.sqrt(np.mean(mix ** 2))):.1f} dBFS")


def roomtone():
    rng = np.random.default_rng(9)
    n = LOOP
    f = np.fft.rfftfreq(n, 1 / SR)
    spec = (rng.standard_normal(len(f)) + 1j * rng.standard_normal(len(f))) / np.maximum(f, 20)  # brown-ish air
    air = np.fft.irfft(spec, n)
    air = norm_rms(air, -48)
    t = np.arange(n) / SR   # 300 s * 60 Hz and harmonics complete whole cycles -> seamless
    hum = 0.002 * np.sin(2 * np.pi * 60 * t) + 0.001 * np.sin(2 * np.pi * 120 * t) + 0.0006 * np.sin(2 * np.pi * 180 * t)
    sf.write(OUT / "amb_roomtone.wav", air + hum, SR, subtype="PCM_24")


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--music", type=Path, required=True)
    ap.add_argument("--walla-dir", type=Path, required=True)
    a = ap.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    music(a.music)
    crowd_ids = ["661686", "543913", "478140", "478139", "445791"]
    clink_ids = ["325195", "349691"]
    walla([a.walla_dir / f"{c}.mp3" for c in crowd_ids], [a.walla_dir / f"{c}.mp3" for c in clink_ids])
    roomtone()
    print("wrote", OUT)
