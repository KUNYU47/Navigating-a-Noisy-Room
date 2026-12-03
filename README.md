# Navigating a Noisy Room

A PSY475 escape-room puzzle about selective attention. You are undercover in a nightclub lounge with a voice sample of a witness, Wes. Pick his voice out of four overlapping conversations, then work out where the evidence case is, when it was moved and what colour it is.

**Platforms:** Windows and macOS 10.15 (Catalina) or later. Made with Unity 2022.3 LTS and Steam Audio 4.6.1.

## Download and play

Get the zip for your computer from the [Releases page](../../releases). **Headphones are required.**

- **Windows:** unzip everything, then run `Navigating a Noisy Room.exe`. If SmartScreen stops it, choose More info > Run anyway.
- **macOS 10.15 or later:** unzip, then right-click (or Control-click) the app > Open > Open. You only need to do this the first time, because the app is unsigned. If macOS still blocks it, use System Settings > Privacy & Security > Open Anyway. If it says the app is damaged (this happened with the first v3.1 download), type `xattr -cr ` in Terminal, drag the app into the window and press Enter, then right-click > Open:

```
xattr -cr "/path/to/Navigating a Noisy Room.app"
```

The version 3.1 source code is on the [noisy-room-v3 branch](../../tree/noisy-room-v3). The code on main is the older v3.

## How to play

Pass the headphone check, listen to Wes's voice, then enter the lounge. Walk up to people, face them and listen. Mark Wes, follow his clues, and answer on the case board by the entrance. At the end, a recap shows where each clue was said.

The dance floor is louder and wilder than the lounge, and you cannot walk through its dancers.

## Controls

| Key | Action |
| --- | --- |
| WASD / arrows | Walk; you face, and hear, the way you walk |
| Shift + arrows | Turn on the spot |
| Ctrl + arrows | Walk slowly |
| M | Mark the person you face (only "This is Wes" is checked) |
| N | Type a note: Enter adds it and leaves the box; Esc leaves without adding. Click a note to edit it: Enter or clicking away saves, Esc cancels |
| B | Bookmark this moment |
| R | Play / stop Wes's voice sample |
| `,` / `.` | Rewind / skip 5 s (or drag the timeline) |
| Tab | Notebook |
| H | Tips, one step at a time; each section can be folded |
| O | Show / hide objectives and notes |
| E | Case board (stand by it) |
| Esc | Pause and settings |
| F3 | CRT screen effect on / off |
| ? | List of controls |

## Settings

- **Pause menu (Esc):** volumes, how far the room drops while Wes's sample plays, audio glitches, CRT look, text size, speaker bubbles and clue alerts. Settings are remembered, and "Reset sound to defaults" undoes your sound changes. Conversations stop while paused; the background plays on, 15 dB quieter.
- **Audio tuning (F4):** "Save as my settings" writes `audio_tuning.json` to the game's persistent data folder. That file overrides the defaults, which are now roomier with a gentler distance fade: voice reverb 0.50, crowd reverb 0.72, crowd level -7.5 dB, fade steepness 0.55.

## Developer keys and test flags

Keys: F1 overlay, F2 direction test, F4 audio tuning, F9 impulse response.

| Flag | Use |
| --- | --- |
| `-flowtest <dir>`, `-uitest <dir>` | Automatic play-through / screenshots of every screen |
| `-selftest <png>`, `-irtest <dir>` | Screenshot check / impulse responses |
| `-facingtest`, `-musictest`, `-bleedtest`, `-eventtest`, `-crowdtest` | Audio measurements |
| `-skipintro` | Start in the lounge |
| `-defaulttuning` | Use default settings; save nothing |
| `-sessionlog` | Save a play log to the persistent data folder |

## Editing the script

Edit `script/dialogue.psv`, then run:

```
pip install -r tools/requirements.txt
python tools/render_script.py
```

This rewrites `script/cues.csv` and both script documents, and warns about timing problems.

## Building

```
powershell -ExecutionPolicy Bypass -Command "& ./tools/unity_pipeline.ps1 -Steps win,mac,zip"
```

Steps: `import`, `setup`, `scene`, `bake`, `light`, `win`, `mac`, `zip`; with no `-Steps`, all of them run. `patch` (small scene fixes without a re-bake) runs only when named. Unity must be closed for this project.

The Mac build is signed again after its last edit, and `tools/check_macos_signature.py` checks the signature before it is zipped.

## Art style

The room is realistic: ambientCG materials with baked warm lighting. A CRT monitor effect and an amber terminal interface give it a retro look. Gray see-through figures are background crowd, not people to listen to.

`python tools/prepare_pbr.py` prepares the textures from `art_source/`; the `light` step re-bakes the lighting.

## Documents

| Document | Contents |
| --- | --- |
| [docs/01-architecture.md](docs/01-architecture.md) | Design, reverb, code structure, build and release |
| [docs/02-script-by-time.md](docs/02-script-by-time.md) | Script by conversation, with timeline (generated) |
| [docs/03-script-by-person.md](docs/03-script-by-person.md) | Script by character (generated) |
| [docs/04-audio-asset-spec.md](docs/04-audio-asset-spec.md) | Audio formats, file names and recording guide |

## Credits and licences

The code is under the [MIT License](LICENSE). Third-party assets are listed in [docs/ASSET_LICENSES.md](docs/ASSET_LICENSES.md); the voices are for non-commercial use only.
