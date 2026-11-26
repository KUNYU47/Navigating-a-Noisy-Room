"""Analyse impulse responses recorded in game (IrCapture: F9 or -irtest <dir>).

    python tools/rt60.py <dir-or-wav> [...]

For each IR prints, from the summed L+R signal:
  * distance to the source (from the file name)
  * DRR: direct-to-reverberant ratio in dB (direct = arrival -1 ms .. +2.5 ms)
  * reverb level: energy after +5 ms, relative to the loudest file (should stay roughly
    constant across the room, while the direct level falls ~6 dB per doubling of distance)
  * RT60 (T20 and T30 from Schroeder backward integration) broadband and in the
    500 Hz / 1 kHz / 2 kHz octave bands. Design target: ~0.7 s mid-band in the lounge.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

import numpy as np
import soundfile as sf

BANDS = [(None, "broad"), (500, "500"), (1000, "1k"), (2000, "2k")]


def octave(x: np.ndarray, sr: int, fc: float | None) -> np.ndarray:
    if fc is None:
        return x
    n = 1 << int(np.ceil(np.log2(len(x) * 2)))
    X = np.fft.rfft(x, n)
    f = np.fft.rfftfreq(n, 1 / sr)
    lo, hi = fc / np.sqrt(2), fc * np.sqrt(2)
    # smooth band edges (raised cosine over 1/6 octave) to limit ringing
    w = np.clip((np.log2(np.maximum(f, 1e-9) / lo) * 6 + 0.5), 0, 1) * np.clip((np.log2(hi / np.maximum(f, 1e-9)) * 6 + 0.5), 0, 1)
    return np.fft.irfft(X * np.sin(w * np.pi / 2) ** 2, n)[: len(x)]


def rt(x: np.ndarray, sr: int, start: int, lo_db: float, hi_db: float) -> float | None:
    e = x[start:] ** 2
    if e.sum() <= 0:
        return None
    edc = np.cumsum(e[::-1])[::-1]
    edc_db = 10 * np.log10(edc / edc[0] + 1e-30)
    i0 = np.argmax(edc_db <= lo_db)
    i1 = np.argmax(edc_db <= hi_db)
    if i1 <= i0 or edc_db[i1] > hi_db + 1:
        return None
    t = np.arange(i0, i1) / sr
    slope, _ = np.polyfit(t, edc_db[i0:i1], 1)
    return -60.0 / slope if slope < 0 else None


def analyse(path: Path):
    data, sr = sf.read(path, always_2d=True)
    x = data.mean(axis=1)
    peak = np.max(np.abs(x))
    if peak <= 0:
        return None
    onset = int(np.argmax(np.abs(x) > 0.1 * peak))
    a, b, c = max(0, onset - sr // 1000), onset + int(0.0025 * sr), onset + int(0.005 * sr)
    direct = float(np.sum(x[a:b] ** 2))
    late = float(np.sum(x[c:] ** 2))
    m = re.search(r"_d(\d+(?:\.\d+)?)", path.stem)
    res = {
        "file": path.name, "dist": float(m.group(1)) if m else float("nan"),
        "direct_db": 10 * np.log10(direct + 1e-30), "late_db": 10 * np.log10(late + 1e-30),
        "drr": 10 * np.log10((direct + 1e-30) / (late + 1e-30)),
    }
    for fc, name in BANDS:
        y = octave(x, sr, fc)
        res[f"t20_{name}"] = rt(y, sr, onset, -5, -25)
        res[f"t30_{name}"] = rt(y, sr, onset, -5, -35)
    return res


def fmt(v):
    return "  -  " if v is None else f"{v:5.2f}"


def energy(path: Path) -> float:
    data, _ = sf.read(path, always_2d=True)
    return float(np.sum(data.mean(axis=1) ** 2))


def main(args: list[str]) -> int:
    files = []
    for a in args or ["."]:
        p = Path(a)
        files += sorted(p.glob("*.wav")) if p.is_dir() else [p]
    full = [f for f in files if not f.stem.endswith("_direct")]
    rows = []
    for f in full:
        r = analyse(f)
        if not r:
            continue
        # IrCapture -irtest also records each point with reflections off ("_direct"):
        # that gives the exact direct-path energy, so DRR = direct / (full - direct).
        d = f.with_name(f.name.replace("_full.wav", "_direct.wav"))
        if d != f and d.exists():
            e_dir, e_full = energy(d), energy(f)
            r["direct_db"] = 10 * np.log10(e_dir + 1e-30)
            r["late_db"] = 10 * np.log10(max(e_full - e_dir, 1e-30))
            r["drr"] = r["direct_db"] - r["late_db"]
            r["exact"] = True
        rows.append(r)
    if not rows:
        print("no IRs found")
        return 1
    rows.sort(key=lambda r: r["dist"])
    ref_late = max(r["late_db"] for r in rows)
    ref_direct = max(r["direct_db"] for r in rows)
    exact = all(r.get("exact") for r in rows)
    print(("direct/reverb split from reflections-off recordings (exact)" if exact
           else "direct/reverb split by time window (approximate)"))
    print(f"{'dist m':>6} {'direct dB':>9} {'reverb dB':>9} {'DRR dB':>7} | T20 s: {'broad':>5} {'500':>5} {'1k':>5} {'2k':>5} | T30 1k")
    for r in rows:
        print(f"{r['dist']:6.2f} {r['direct_db'] - ref_direct:9.1f} {r['late_db'] - ref_late:9.1f} {r['drr']:7.1f} |       "
              f"{fmt(r['t20_broad'])} {fmt(r['t20_500'])} {fmt(r['t20_1k'])} {fmt(r['t20_2k'])} | {fmt(r['t30_1k'])}")
    mids = [v for r in rows for v in (r["t20_500"], r["t20_1k"]) if v]
    if mids:
        print(f"\nmid-band (500 Hz-1 kHz) T20 mean: {np.mean(mids):.2f} s   (lounge target ~0.7 s)")
    if len(rows) >= 2:
        d = np.array([r["dist"] for r in rows]); dd = np.array([r["direct_db"] for r in rows])
        ok = d > 0
        slope = np.polyfit(np.log2(d[ok]), dd[ok], 1)[0] if ok.sum() >= 2 else float("nan")
        print(f"direct level vs distance: {slope:+.1f} dB per doubling (free field: -6.0; occluded points fall faster)")
        lt = np.array([r["late_db"] for r in rows])
        print(f"reverb level spread across positions: {lt.max() - lt.min():.1f} dB")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
