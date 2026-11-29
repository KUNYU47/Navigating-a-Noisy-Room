"""Cut the CC0 one-shots into short variations for the positional crowd events (CrowdEvents.cs).

    python tools/crowd_events.py --walla-dir <dir with the Freesound mp3s>

Writes game/Assets/Resources/CrowdEvents/<kind>_<n>.wav (48 kHz mono, 16-bit), kinds:
  laugh  bursts of laughter (Freesound 346688, 875592)
  cheer  a short cheer (397434)
  clink  glass clinks (325195, 349691)
  smash  a dropped / broken glass (378321)
Each cut is the loudest stretch of the right length (one per region, so the variations differ),
with short fades, high-passed at 120 Hz and normalised to the same active level (-14 dBFS RMS, peaks held under 0.95);
CrowdEvents.cs sets the playback level relative to the crowd bed. Sources/licences: docs/ASSET_LICENSES.md.
"""
from __future__ import annotations

import argparse
from pathlib import Path

import numpy as np
import soundfile as sf
from scipy.signal import butter, resample_poly, sosfiltfilt

ROOT = Path(__file__).resolve().parent.parent
SR = 48_000
OUT = ROOT / "game" / "Assets" / "Resources" / "CrowdEvents"

# kind -> (source ids, number of cuts, cut length range s)
KINDS = {
    "laugh": (["346688", "875592"], 8, (1.2, 2.8)),
    "cheer": (["397434"], 3, (2.5, 4.0)),
    "clink": (["325195", "349691"], 8, (0.35, 0.8)),
    "smash": (["378321"], 2, (1.0, 1.8)),
}


def load(p: Path) -> np.ndarray:
    x, sr = sf.read(p, always_2d=True, dtype="float64")
    x = x.mean(axis=1)
    if sr != SR:
        g = np.gcd(sr, SR)
        x = resample_poly(x, SR // g, sr // g)
    return sosfiltfilt(butter(4, 120, "highpass", fs=SR, output="sos"), x)


def cuts(x: np.ndarray, n: int, lengths, rng) -> list[np.ndarray]:
    """n cuts at the loudest places, each from a different part of the file."""
    out = []
    f = int(0.02 * SR)
    e = np.convolve(x ** 2, np.ones(f) / f, mode="same")
    taken = np.zeros(len(x), bool)
    for _ in range(n):
        L = int(rng.uniform(*lengths) * SR)
        if L >= len(x):
            if out:
                break                                   # a short file gives one cut, not copies
            seg = x.copy()
        else:
            c = np.concatenate([[0.0], np.cumsum(e)])
            score = c[L:] - c[:-L]                      # energy of every window of length L
            score[taken[: len(score)]] = -1
            i = int(np.argmax(score))
            if score[i] <= 0:
                break
            pre = int(0.03 * SR)
            a = max(0, i - pre)
            seg = x[a: a + L].copy()
            taken[max(0, i - L): i + L] = True
        fi, fo = int(0.008 * SR), min(len(seg) // 3, int(0.08 * SR))
        seg[:fi] *= np.linspace(0, 1, fi)
        seg[-fo:] *= np.linspace(1, 0, fo)
        act = seg[np.abs(seg) > 0.05 * np.max(np.abs(seg))]
        seg *= 10 ** (-14 / 20) / (np.sqrt(np.mean(act ** 2)) + 1e-9)
        if np.max(np.abs(seg)) > 0.95:
            seg *= 0.95 / np.max(np.abs(seg))
        out.append(seg)
    return out


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--walla-dir", type=Path, required=True)
    a = ap.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(42)
    for kind, (ids, n, lengths) in KINDS.items():
        srcs = [load(a.walla_dir / f"{i}.mp3") for i in ids]
        segs = []
        per = int(np.ceil(n / len(srcs)))
        for x in srcs:
            segs += cuts(x, per, lengths, rng)
        for k, seg in enumerate(segs[:n], 1):
            sf.write(OUT / f"{kind}_{k:02d}.wav", seg, SR, subtype="PCM_16")
        print(kind, len(segs[:n]), "cuts", [round(len(s) / SR, 2) for s in segs[:n]])
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
