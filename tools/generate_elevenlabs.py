"""Generate the dialogue clips with ElevenLabs text-to-speech.

    python tools/generate_elevenlabs.py --pilot        # one line per character (checks voices/format)
    python tools/generate_elevenlabs.py                # everything still missing (resumable)
    python tools/generate_elevenlabs.py --redo p1_wit_004 ref_wit_001   # regenerate specific clips

* Key: elevenlab.env (git-ignored), never printed. Voices/settings: tools/elevenlabs_voices.json.
* Each line is sent with previous_text / next_text from the surrounding lines of its pair so the
  prosody follows the conversation. Delivery notes are NOT spoken (they only nudge style).
* Output: audio/dialogue/<clip_id>.wav, 48 kHz / 24-bit / mono, silence trimmed to ~50 ms.
  The first real run moves the TTS placeholders to audio/dialogue_tts_backup/.
* Already-generated clips (listed in audio/build/elevenlabs_done.json) are skipped.
* Stops on quota errors (ElevenLabs reports the remaining credits in that message).
"""
from __future__ import annotations

import argparse
import io
import json
import re
import shutil
import sys
from pathlib import Path

import numpy as np
import soundfile as sf
from scipy.signal import resample_poly

sys.path.insert(0, str(Path(__file__).resolve().parent))
import elevenlabs_common as el  # noqa: E402
from script_timing import load  # noqa: E402

ROOT = el.ROOT
OUT = ROOT / "audio" / "dialogue"
BACKUP = ROOT / "audio" / "dialogue_tts_backup"
DONE = ROOT / "audio" / "build" / "elevenlabs_done.json"
SR = 48_000
REF = [("ref_wit_001", "Honestly, I come here for the quiet corner, not the music. Ginger ale for me, thanks."),
       ("ref_wit_002", "I'm not much of a dancer. I'd rather sit somewhere I can hear myself think.")]
FORMATS = ["pcm_48000", "pcm_44100", "mp3_44100_192", "mp3_44100_128"]


def decode(raw: bytes, fmt: str) -> np.ndarray:
    if fmt.startswith("pcm_"):
        sr = int(fmt.split("_")[1])
        x = np.frombuffer(raw, dtype="<i2").astype(np.float64) / 32768.0
    else:
        x, sr = sf.read(io.BytesIO(raw), dtype="float64", always_2d=True)
        x = x.mean(axis=1)
    if sr != SR:
        g = np.gcd(sr, SR)
        x = resample_poly(x, SR // g, sr // g)
    return x


def trim(x: np.ndarray, pad_s: float = 0.05, thresh_db: float = -45.0) -> np.ndarray:
    env = np.convolve(np.abs(x), np.ones(240) / 240, mode="same")
    above = np.nonzero(env > (10 ** (thresh_db / 20)) * max(np.max(np.abs(x)), 1e-9))[0]
    if len(above) == 0:
        return x
    pad = int(pad_s * SR)
    return x[max(0, above[0] - pad): min(len(x), above[-1] + pad)]


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--pilot", action="store_true")
    ap.add_argument("--redo", nargs="*", default=[])
    ap.add_argument("--format", choices=FORMATS)
    args = ap.parse_args()

    cfg = json.loads((ROOT / "tools" / "elevenlabs_voices.json").read_text(encoding="utf-8"))
    chars = cfg["characters"]
    lines = load(ROOT / "script" / "dialogue.psv")

    # job list: (clip_id, speaker, text, previous_text, next_text)
    jobs = []
    by_pair: dict[str, list] = {}
    for ln in lines:
        by_pair.setdefault(ln.pair, []).append(ln)
    for pair_lines in by_pair.values():
        for i, ln in enumerate(pair_lines):
            prev = " ".join(l.text for l in pair_lines[max(0, i - 2): i])
            nxt = pair_lines[i + 1].text if i + 1 < len(pair_lines) else ""
            jobs.append((ln.clip_id, ln.speaker, ln.text, prev, nxt))
    for cid, text in REF:
        jobs.append((cid, "WIT", text, "", ""))

    done = json.loads(DONE.read_text()) if DONE.exists() else {}
    if args.pilot:
        seen, pilot = set(), []
        for j in jobs:
            if j[1] not in seen:
                seen.add(j[1]); pilot.append(j)
        jobs = pilot
    todo = [j for j in jobs if j[0] in args.redo or j[0] not in done]
    total = sum(len(j[2]) for j in todo)
    print(f"{len(todo)} clips to generate, {total} characters, model {cfg['model_id']}")
    if not todo:
        return 0

    DONE.parent.mkdir(parents=True, exist_ok=True)
    if not BACKUP.exists():
        BACKUP.mkdir(parents=True)
        for f in OUT.glob("*.wav"):
            shutil.copy2(f, BACKUP / f.name)
        print(f"backed up TTS placeholders to {BACKUP.relative_to(ROOT)}")

    fmt_order = [args.format] if args.format else FORMATS
    # reuse the format that already worked on this account (stored with every finished clip)
    worked = [v.get("format") for v in done.values() if v.get("format") in FORMATS]
    fmt = args.format or (worked[-1] if worked else fmt_order[0])
    if fmt not in fmt_order:
        fmt_order = [fmt] + fmt_order
    print(f"output format: {fmt}")
    spent = 0
    for n, (cid, spk, text, prev, nxt) in enumerate(todo, 1):
        c = chars[spk]
        body = {"text": text, "model_id": cfg["model_id"], "voice_settings": c["settings"], "seed": c["seed"]}
        if prev: body["previous_text"] = prev
        if nxt: body["next_text"] = nxt
        while True:
            try:
                raw, headers = el.request("POST", f"/v1/text-to-speech/{c['voice_id']}?output_format={fmt}", body,
                                          accept="audio/*")
                break
            except SystemExit as e:
                msg = str(e)
                if "quota" in msg.lower() or "credits" in msg.lower():
                    print(f"STOP: out of credits at {cid}. {msg}")
                    DONE.write_text(json.dumps(done, indent=1))
                    return 2
                low = msg.lower()
                if "http 402" in low or "paid_plan_required" in low or "library voice" in low:
                    print(f"STOP: voice {c['voice']} ({c['voice_id']}) for {spk} is not available on this plan "
                          f"(free API keys can only use ElevenLabs default voices). Change it in "
                          f"tools/elevenlabs_voices.json and run again. Details: {msg}")
                    DONE.write_text(json.dumps(done, indent=1))
                    return 3
                if "output_format" in low and fmt in fmt_order and fmt != fmt_order[-1]:
                    nf = fmt_order[fmt_order.index(fmt) + 1]
                    print(f"  format {fmt} not allowed on this plan, trying {nf}")
                    fmt = nf
                    continue
                print(f"FAILED {cid} ({spk}, voice {c['voice']}): {msg}")
                DONE.write_text(json.dumps(done, indent=1))
                return 1
        x = trim(decode(raw, fmt))
        peak = np.max(np.abs(x)) or 1.0
        if peak > 0.98:
            x = x / peak * 0.98
        sf.write(OUT / f"{cid}.wav", x, SR, subtype="PCM_24")
        if args.pilot and n == 1:
            print("  response headers:", sorted(k for k in headers if "char" in k.lower() or "cost" in k.lower()))
        cost = headers.get("character-cost") or headers.get("x-character-count") or len(text)
        spent += int(cost) if str(cost).isdigit() else len(text)
        done[cid] = {"voice": c["voice"], "chars": len(text), "format": fmt, "seconds": round(len(x) / SR, 3)}
        if n % 10 == 0 or n == len(todo):
            DONE.write_text(json.dumps(done, indent=1))
            print(f"  {n}/{len(todo)} done, ~{spent} credits charged so far (last: {cid})")
    DONE.parent.mkdir(parents=True, exist_ok=True)
    DONE.write_text(json.dumps(done, indent=1))
    print(f"finished: {len(todo)} clips, format {fmt}, ~{spent} credits charged")
    return 0


if __name__ == "__main__":
    sys.exit(main())
