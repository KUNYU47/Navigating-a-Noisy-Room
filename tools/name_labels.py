"""Rename an Audacity label track so every recorded line gets its clip ID.

Workflow (one character per session, see docs/04-audio-asset-spec.md):
  1. Record the character's lines in script order, about 1.5 s of silence between lines.
     Delete flubbed takes so exactly one take of each line is left.
  2. Audacity: Analyze > Label Sounds  (threshold about -35 dB, min silence 1.0 s).
  3. File > Export > Export Labels  ->  wit_labels.txt
  4. python tools/name_labels.py WIT wit_labels.txt            (add --with-ref for Wes)
  5. Audacity: File > Import > Labels  ->  wit_labels_named.txt  (remove the old label track)
  6. File > Export > Export Multiple, split by labels, name by label, WAV 24-bit, 48 kHz
     into audio/dialogue/.
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from script_timing import CHARACTERS, load  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
REF_CLIPS = {"WIT": ["ref_wit_001", "ref_wit_002"]}
PAD_S = 0.05   # keep 50 ms of room tone either side of each line


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("speaker", choices=sorted(CHARACTERS))
    ap.add_argument("labels", type=Path, help="label file exported from Audacity")
    ap.add_argument("--with-ref", action="store_true", help="the session ends with the reference-sample lines")
    ap.add_argument("--first", type=int, default=1, help="number of the first line in this file (for split sessions)")
    args = ap.parse_args()

    ids = [l.clip_id for l in load(ROOT / "script" / "dialogue.psv") if l.speaker == args.speaker]
    ids = ids[args.first - 1:]
    if args.with_ref:
        ids += REF_CLIPS.get(args.speaker, [])

    rows = []
    for raw in args.labels.read_text(encoding="utf-8").splitlines():
        parts = raw.split("\t")
        if len(parts) >= 2 and parts[0].strip():
            try:
                rows.append((float(parts[0]), float(parts[1])))
            except ValueError:
                continue   # skip Audacity's spectral-label lines
    if len(rows) != len(ids) and not (args.first > 1 and len(rows) < len(ids)):
        print(f"Found {len(rows)} sounds but the script has {len(ids)} lines for {args.speaker}.\n"
              "Adjust Label Sounds (threshold / minimum silence), merge or split labels by hand, "
              "or delete extra takes, then try again.", file=sys.stderr)
        for n, ((a, b), cid) in enumerate(zip(rows, ids), 1):
            print(f"  {n:3d}  {a:8.2f}-{b:8.2f}  -> {cid}", file=sys.stderr)
        return 1

    out = args.labels.with_name(args.labels.stem + "_named.txt")
    with out.open("w", encoding="utf-8") as f:
        for (a, b), cid in zip(rows, ids):
            f.write(f"{max(a - PAD_S, 0):.6f}\t{b + PAD_S:.6f}\t{cid}\n")
    print(f"Wrote {len(rows)} labels to {out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
