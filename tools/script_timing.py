"""Shared parsing and timing model for the dialogue script.

Used by render_script.py (planning, estimated durations) and build_stems.py
(final timing, real clip durations). Pure standard library.
"""
from __future__ import annotations

import re
from dataclasses import dataclass, field
from pathlib import Path

LOOP_SECONDS = 300.0          # every conversation loops every 5:00
WORDS_PER_SECOND = 2.5        # ~150 wpm conversational pace, for estimates only
LINE_PADDING = 0.25           # breath/attack added to each estimate
TURN_GAP = 0.50               # silence when the other person takes over
SAME_SPEAKER_GAP = 0.35       # silence between two lines from one speaker
MAX_NATURAL_PAUSE = 4.0       # longer waits before an anchor get flagged
LOOP_TAIL_MIN = 1.0           # silence kept before the loop point

CHARACTERS = {
    "WIT": dict(name="Wes", pair="P1", role="Witness (TARGET)",
                voice="Male, medium-low pitch, slightly raspy, measured and guarded. Speaks a little slower than everyone else."),
    "MIA": dict(name="Mia", pair="P1", role="Witness's friend",
                voice="Female, medium pitch, bright and clear, playful."),
    "DEC": dict(name="Theo", pair="P2", role="Decoy (voice similar to Wes)",
                voice="Male, medium-low pitch like Wes but smooth (no rasp), faster, over-confident."),
    "JUN": dict(name="June", pair="P2", role="Decoy's friend",
                voice="Female, medium-low pitch, dry and skeptical, laughs easily."),
    "BAR": dict(name="Rosa", pair="P3", role="Bartender",
                voice="Female, low-medium pitch, calm, patient, firm."),
    "REG": dict(name="Frank", pair="P3", role="Regular at the bar",
                voice="Male, older, gravelly (different from Wes's rasp), slow, a little tipsy."),
    "BNC": dict(name="Dre", pair="P4", role="Bouncer",
                voice="Male, deep, slow, unflappable."),
    "COA": dict(name="Priya", pair="P4", role="Coat-check attendant",
                voice="Female, medium-high pitch, quick, flustered."),
}

PAIRS = {
    "P1": dict(place="Corner booth, right wall", speakers=("WIT", "MIA")),
    "P2": dict(place="High table, centre of the lounge", speakers=("DEC", "JUN")),
    "P3": dict(place="Bar, top wall", speakers=("BAR", "REG")),
    "P4": dict(place="Entrance rope and coat check, bottom wall", speakers=("BNC", "COA")),
}


@dataclass
class Line:
    pair: str
    speaker: str
    anchor: float | None
    tag: str
    note: str
    text: str
    index: int = 0                 # 1-based within the speaker
    clip_id: str = ""
    duration: float = 0.0
    start: float = 0.0
    warnings: list[str] = field(default_factory=list)

    @property
    def end(self) -> float:
        return self.start + self.duration

    @property
    def words(self) -> int:
        return len(re.findall(r"[A-Za-z0-9']+", self.text))


def parse_time(s: str) -> float | None:
    s = s.strip()
    if not s:
        return None
    m = re.fullmatch(r"@(\d+):(\d\d(?:\.\d+)?)", s)
    if not m:
        raise ValueError(f"bad anchor {s!r}, expected @m:ss")
    return int(m.group(1)) * 60 + float(m.group(2))


def fmt(t: float) -> str:
    m, s = divmod(max(t, 0.0), 60)
    return f"{int(m)}:{s:04.1f}"


def load(path: Path) -> list[Line]:
    lines: list[Line] = []
    counters: dict[str, int] = {}
    for n, raw in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        if not raw.strip() or raw.lstrip().startswith("#"):
            continue
        parts = [p.strip() for p in raw.split("|", 5)]
        if len(parts) != 6:
            raise ValueError(f"{path}:{n}: expected 6 fields, got {len(parts)}")
        pair, spk, anchor, tag, note, text = parts
        # Optional explicit clip ID: "DEC=p2_dec_101". Lines added after recording use this, so
        # they do NOT advance the per-speaker counter and every existing clip keeps its ID.
        spk, _, explicit = spk.partition("=")
        spk, explicit = spk.strip(), explicit.strip()
        if spk not in CHARACTERS or CHARACTERS[spk]["pair"] != pair:
            raise ValueError(f"{path}:{n}: unknown speaker {spk} for {pair}")
        ln = Line(pair, spk, parse_time(anchor), tag, note, text)
        if explicit:
            if not re.fullmatch(rf"{pair.lower()}_{spk.lower()}_\d{{3}}[a-z]?", explicit):
                raise ValueError(f"{path}:{n}: explicit id {explicit!r} must look like {pair.lower()}_{spk.lower()}_101")
            ln.clip_id = explicit
            ln.index = int(explicit.split("_")[2][:3])
        else:
            counters[spk] = counters.get(spk, 0) + 1
            ln.index = counters[spk]
            ln.clip_id = f"{pair.lower()}_{spk.lower()}_{ln.index:03d}"
        if any(l.clip_id == ln.clip_id for l in lines):
            raise ValueError(f"{path}:{n}: duplicate clip id {ln.clip_id}")
        lines.append(ln)
    return lines


def estimate(line: Line) -> float:
    return line.words / WORDS_PER_SECOND + LINE_PADDING


def flow(lines: list[Line], durations: dict[str, float] | None = None) -> None:
    """Assign start times per pair. durations maps clip_id -> real seconds."""
    by_pair: dict[str, list[Line]] = {}
    for ln in lines:
        by_pair.setdefault(ln.pair, []).append(ln)
    for pair_lines in by_pair.values():
        cursor, prev = 0.0, None
        for ln in pair_lines:
            ln.warnings.clear()
            ln.duration = (durations or {}).get(ln.clip_id, estimate(ln))
            natural = 0.0 if prev is None else cursor + (
                SAME_SPEAKER_GAP if prev.speaker == ln.speaker else TURN_GAP)
            if ln.anchor is not None:
                if natural > ln.anchor + 0.05:
                    ln.warnings.append(
                        f"runs late: earliest start {fmt(natural)} is after anchor {fmt(ln.anchor)}; cut text before it")
                    ln.start = natural
                else:
                    ln.start = ln.anchor
                    wait = ln.anchor - cursor
                    if prev is not None and wait > MAX_NATURAL_PAUSE:
                        ln.warnings.append(
                            f"long pause: {wait:.1f}s of silence before this line; add a line before it")
            else:
                ln.start = natural
            cursor, prev = ln.end, ln
        last = pair_lines[-1]
        if last.end > LOOP_SECONDS - LOOP_TAIL_MIN:
            last.warnings.append(
                f"pair overruns the loop: ends {fmt(last.end)}, must end by {fmt(LOOP_SECONDS - LOOP_TAIL_MIN)}")
        elif last.end < LOOP_SECONDS - 8:
            last.warnings.append(
                f"pair ends early at {fmt(last.end)}: {LOOP_SECONDS - last.end:.0f}s of dead air before the loop")


def collisions(lines: list[Line], margin: float = 1.0) -> list[tuple[Line, Line]]:
    """Tagged lines from different pairs whose time spans overlap (plus margin)."""
    tagged = [l for l in lines if l.tag and l.tag != "loop-seam"]
    out = []
    for i, a in enumerate(tagged):
        for b in tagged[i + 1:]:
            if a.pair != b.pair and a.start < b.end + margin and b.start < a.end + margin:
                out.append((a, b))
    return out
