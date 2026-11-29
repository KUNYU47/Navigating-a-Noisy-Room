"""Build the 5:00 seamless ambience loops from downloaded free-licensed sources.

    python tools/build_ambience.py [--music "<EDM Detection Mode.mp3>"] --walla-dir <dir with freesound mp3s>

Writes to audio/ambience (48 kHz / 24-bit / mono, exactly 300.000 s, seamless):
  mus_dancefloor_l.wav / _r.wav   left / right channel of the music, looped to 5:00 with a crossfaded seam
  amb_walla_01..08.wav            packed-club crowd: 11 layers from at least 3 of 9 bar/party recordings,
                                  forward layers granular-shuffled and alternate layers time-reversed, +-4 %
                                  pitch, so no words stay intelligible (stray words compete with the clues,
                                  docs/04 section 8); slow +-3 dB swells; bursts of laughter, a cheer or two,
                                  glass clinks and now and then a dropped glass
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


def scramble(x: np.ndarray, rng, grain=(0.18, 0.45), spread_s=1.5) -> np.ndarray:
    """Granular shuffle: chop into 180-450 ms grains with short crossfades and reorder them within
    +-1.5 s. Crowd texture, laughter and level survive; any clear word sequence does not."""
    out = np.zeros_like(x)
    pos, fade = 0, int(0.02 * SR)
    while pos < len(x):
        g = int(rng.uniform(*grain) * SR)
        src = int(np.clip(pos + rng.uniform(-spread_s, spread_s) * SR, 0, max(0, len(x) - g)))
        seg = x[src: src + g].copy()
        if len(seg) < 2 * fade:
            break
        w = np.ones(len(seg)); w[:fade] = np.linspace(0, 1, fade); w[-fade:] = np.linspace(1, 0, fade)
        end = min(len(x), pos + len(seg))
        out[pos:end] += (seg * w)[: end - pos]
        pos += len(seg) - fade
    return out


def swell(rng, db=3.0) -> np.ndarray:
    """Slow random level movement (+-db), made of sines whose periods divide 300 s, so it is seamless."""
    t = np.arange(LOOP) / SR
    env = np.zeros(LOOP)
    for _ in range(3):
        k = int(rng.integers(3, 14))                    # 21-100 s periods
        env += rng.uniform(0.5, 1.0) * np.sin(2 * np.pi * k * t / 300.0 + rng.uniform(0, 2 * np.pi))
    env = env / np.max(np.abs(env)) * db
    return 10 ** (env / 20)


def place(mix: np.ndarray, seg: np.ndarray, pos: int):
    idx = (pos + np.arange(len(seg))) % LOOP          # wrap around the seam
    mix[idx] += seg


def walla(srcs: list[Path], events: dict[str, list[Path]], n: int = 8, layers: int = 11):
    """Dense, chaotic crowd beds for a packed club: every loop mixes 11 layers drawn from at least 3
    different recordings (forward layers granular-shuffled, alternate layers reversed, +-4 % pitch),
    slow +-3 dB swells per layer and for the whole bed, and sparse events: bursts of laughter, a
    cheer, glass clinks and (in some loops) one dropped glass, some near and some far (low-passed)."""
    hp = butter(4, 120, "highpass", fs=SR, output="sos")
    far = butter(2, 2500, "lowpass", fs=SR, output="sos")
    crowd = [sosfiltfilt(hp, load(p)) for p in srcs]
    ev = {k: [sosfiltfilt(hp, load(p)) for p in v] for k, v in events.items()}
    for i in range(1, n + 1):
        rng = np.random.default_rng(2000 + i)
        mix = np.zeros(LOOP)
        order = list(rng.permutation(len(crowd)))   # the first layers use distinct recordings
        used = set()
        for layer in range(layers):
            k = order[layer] if layer < len(order) else int(rng.integers(len(crowd)))
            used.add(k)
            src = crowd[k]
            factor = rng.uniform(0.96, 1.04)
            y = resample_poly(src, 1000, int(round(1000 * factor)))
            y = y[::-1] if layer % 2 == 1 else scramble(y, rng)
            y = np.roll(y, -int(rng.integers(0, len(y))))
            y = circular_loop(y, 0, xfade_s=2.0)
            if rng.random() < 0.35:                    # some layers sound further away
                y = sosfiltfilt(far, y)
            mix += norm_rms(y, -30) * rng.uniform(0.5, 1.0) * swell(rng, 3.0)
        counts = {}
        bed_rms = np.sqrt(np.mean(mix ** 2))          # the layered bed before the events
        ev_levels = {}
        def events_of(kind, lo, hi, gain, far_p=0.5, max_s=None):
            m = int(rng.integers(lo, hi + 1))
            counts[kind] = m
            for _ in range(m):
                c = ev[kind][int(rng.integers(len(ev[kind])))]
                dur = len(c) if max_s is None else min(len(c), int(rng.uniform(max_s[0], max_s[1]) * SR))
                a0 = int(rng.integers(0, max(1, len(c) - dur)))
                seg = c[a0: a0 + dur].copy()
                fade = min(len(seg) // 4, int(0.08 * SR))
                if fade > 0:
                    seg[:fade] *= np.linspace(0, 1, fade); seg[-fade:] *= np.linspace(1, 0, fade)
                if rng.random() < far_p:
                    seg = sosfiltfilt(far, seg) * 0.5
                seg = norm_rms(seg, -30) * rng.uniform(*gain)
                ev_levels.setdefault(kind, []).append(20 * np.log10(np.sqrt(np.mean(seg ** 2)) / bed_rms))
                place(mix, seg, int(rng.integers(0, LOOP)))
        events_of("laugh", 10, 18, (0.6, 1.4), max_s=(1.0, 3.5))
        events_of("cheer", 1, 3, (0.5, 1.0), far_p=0.7, max_s=(2.0, 4.0))
        events_of("clink", 30, 50, (0.4, 1.0), far_p=0.4, max_s=(0.3, 0.8))
        events_of("smash", 0 if i % 2 else 1, 0 if i % 2 else 1, (0.8, 1.0), far_p=0.6)
        mix *= swell(rng, 2.0)                         # the whole room breathes a little too
        mix = norm_rms(mix, -24)
        peak = np.max(np.abs(mix))
        if peak > 0.89:
            mix *= 0.89 / peak
        sf.write(OUT / f"amb_walla_{i:02d}.wav", mix, SR, subtype="PCM_24")
        print(f"amb_walla_{i:02d}.wav  rms {20 * np.log10(np.sqrt(np.mean(mix ** 2))):.1f} dBFS, "
              f"{len(used)} recordings in {layers} layers, events {counts}; event level vs bed (RMS while playing): "
              + ", ".join(f"{k} {np.median(v):+.1f} dB" for k, v in ev_levels.items()))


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
    ap.add_argument("--music", type=Path, help="EDM Detection Mode.mp3 (omit to keep the current music loops)")
    ap.add_argument("--walla-dir", type=Path, required=True)
    a = ap.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    if a.music:
        music(a.music)
    # crowd beds: the original five bar/restaurant recordings plus four louder party/club ones
    crowd_ids = ["661686", "543913", "478140", "478139", "445791", "647343", "629892", "394290", "338101"]
    events = {"laugh": ["346688", "875592"], "cheer": ["397434"], "clink": ["325195", "349691"], "smash": ["378321"]}
    walla([a.walla_dir / f"{c}.mp3" for c in crowd_ids], {k: [a.walla_dir / f"{c}.mp3" for c in v] for k, v in events.items()})
    roomtone()
    print("wrote", OUT)
