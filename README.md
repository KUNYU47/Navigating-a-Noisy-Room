# Navigating a Noisy Room

A PSY475 escape-room puzzle about selective attention. The player is a detective in a nightclub lounge, gets a reference sample of a witness's voice, and has to pick that voice out of four overlapping conversations to recover three clues: where the evidence case is, when it was moved, and its colour.

Built with Unity 2022.3 LTS and Steam Audio for Windows and macOS 10.15 Catalina or later.

| Document | What it is |
| --- | --- |
| [docs/01-architecture.md](docs/01-architecture.md) | Puzzle design, engine choice, reverb approach, run-time architecture, build and release |
| [docs/02-script-by-time.md](docs/02-script-by-time.md) | The script in conversation order, with a master timeline (generated) |
| [docs/03-script-by-person.md](docs/03-script-by-person.md) | The script by character, for recording sessions (generated) |
| [docs/04-audio-asset-spec.md](docs/04-audio-asset-spec.md) | Audio formats, file names, how to record and chop clips |

## Editing the script

Edit `script/dialogue.psv`, then run:

```
pip install -r tools/requirements.txt
python tools/render_script.py
```

That rewrites both script views and `script/cues.csv` and warns about timing problems.
