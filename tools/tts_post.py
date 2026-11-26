"""Post-process TTS placeholders and synthesise placeholder ambience.

    python tools/tts_post.py            # pitch-shift audio/dialogue/_tts_raw -> audio/dialogue
    python tools/tts_post.py --ambience # also writes music + walla + room tone into audio/ambience

Pitch shift is a plain resample (changes tempo too), which is fine for placeholders.
Wes gets a light rasp (band-passed noise following the speech envelope) so he is
distinguishable from Theo by texture, not pitch, as docs/04 asks.
"""
from __future__ import annotations

import argparse
from pathlib import Path

import numpy as np
import soundfile as sf

ROOT = Path(__file__).resolve().parent.parent
SR = 48_000
LOOP = 300 * SR

# resample factor: >1 raises pitch (and speeds up)
PITCH = {"wit": 0.93, "dec": 0.95, "reg": 0.86, "bnc": 0.82,
         "mia": 1.06, "jun": 0.93, "bar": 0.90, "coa": 1.12}


def resample(x: np.ndarray, factor: float) -> np.ndarray:
    n = int(round(len(x) / factor))
    return np.interp(np.arange(n) * factor, np.arange(len(x)), x)


def rasp(x: np.ndarray, rng: np.random.Generator, amount: float = 0.12) -> np.ndarray:
    env = np.convolve(np.abs(x), np.ones(480) / 480, mode="same")
    noise = rng.standard_normal(len(x))
    # crude band-pass 1-4 kHz: difference of two moving averages
    noise = np.convolve(noise, np.ones(12) / 12, "same") - np.convolve(noise, np.ones(48) / 48, "same")
    return x + amount * env / (env.max() + 1e-9) * noise * np.abs(x).max() * 4


def dialogue() -> None:
    raw = ROOT / "audio/dialogue/_tts_raw"
    out = ROOT / "audio/dialogue"
    rng = np.random.default_rng(7)
    n = 0
    for p in sorted(raw.glob("*.wav")):
        x, sr = sf.read(p, dtype="float64")
        assert sr == SR, p
        spk = "wit" if p.stem.startswith("ref_wit") else p.stem.split("_")[1]
        y = resample(x, PITCH[spk])
        if spk == "wit":
            y = rasp(y, rng)
        pad = np.zeros(int(0.05 * SR))
        y = np.concatenate([pad, y, pad])
        y = y / (np.abs(y).max() + 1e-9) * 0.5
        sf.write(out / p.name, y, SR, subtype="PCM_24")
        n += 1
    print(f"wrote {n} clips to {out}")


def pink(n: int, rng: np.random.Generator) -> np.ndarray:
    f = np.fft.rfftfreq(n, 1 / SR)
    spec = (rng.standard_normal(len(f)) + 1j * rng.standard_normal(len(f))) / np.sqrt(np.maximum(f, 20))
    x = np.fft.irfft(spec, n)  # circular -> seamless loop
    return x / np.abs(x).max()


def music() -> tuple[np.ndarray, np.ndarray]:
    """120 bpm synth kick + bass, exactly 300 s (600 beats) so it loops seamlessly."""
    beat = SR // 2
    t = np.arange(beat) / SR
    kick = np.sin(2 * np.pi * (45 * t + 120 * (1 - np.exp(-t * 30)) / 30)) * np.exp(-t * 9)
    notes = [41.2, 41.2, 49.0, 36.7]  # E1 E1 G1 D1, one per bar
    bar_len = 4 * beat
    out = np.zeros(LOOP)
    tb = np.arange(beat // 2) / SR
    for b in range(LOOP // beat):
        s = b * beat
        out[s:s + beat] += 0.9 * kick
        f = notes[(b // 4) % 4]
        # off-beat bass (saw-ish, 3 harmonics)
        bass = sum(np.sin(2 * np.pi * f * k * tb) / k for k in (1, 2, 3)) * np.exp(-tb * 6)
        o = s + beat // 2
        out[o:o + len(tb)] += 0.5 * bass
    rng = np.random.default_rng(3)
    hat = np.convolve(rng.standard_normal(LOOP), [1, -1], "same") * 0.03
    gate = np.zeros(LOOP)
    for b in range(LOOP // (beat // 2)):
        s = b * beat // 2
        gate[s:s + 2400] = np.exp(-np.arange(2400) / 400)
    out += hat * gate
    out /= np.abs(out).max()
    return out * 0.8, np.roll(out, 7) * 0.8  # R slightly offset


def ambience() -> None:
    d = ROOT / "audio/ambience"
    d.mkdir(parents=True, exist_ok=True)
    l, r = music()
    sf.write(d / "mus_dancefloor_l.wav", l, SR, subtype="PCM_24")
    sf.write(d / "mus_dancefloor_r.wav", r, SR, subtype="PCM_24")
    for i in range(1, 6):
        rng = np.random.default_rng(100 + i)
        x = pink(LOOP, rng)
        # slow amplitude wobble (circular so the loop stays seamless)
        k = np.arange(LOOP) / LOOP
        wob = 1 + 0.25 * np.sin(2 * np.pi * (37 + i) * k) + 0.15 * np.sin(2 * np.pi * (173 + 3 * i) * k)
        sf.write(d / f"amb_walla_{i:02d}.wav", x * wob * 0.25, SR, subtype="PCM_24")
    sf.write(d / "amb_roomtone.wav", pink(LOOP, np.random.default_rng(9)) * 0.05, SR, subtype="PCM_24")
    print(f"wrote music, 5 walla and room tone to {d}")


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--ambience", action="store_true")
    ap.add_argument("--no-dialogue", action="store_true")
    a = ap.parse_args()
    if not a.no_dialogue:
        dialogue()
    if a.ambience:
        ambience()
