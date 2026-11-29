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

## Controls

WASD or arrows: walk (you face where you walk, shown by the small arrow, and hear the room from that direction). Shift + arrows: turn on the spot. Ctrl + arrows: walk slowly. M: mark the person you face (only "This is Wes" is checked). N: type a note in the left panel (Enter adds it with the current loop time; click a time to jump there). B: bookmark (a note line + a tick on the timeline). O: show / hide the objectives and notes panel. Tab: notebook (Play / Stop Wes's voice sample, questions, notes read-only). H: tips (later steps have "Jump" buttons). `,` and `.` or the bottom timeline: rewind or skip the conversations. E at the case board: answer. ?: list of controls. Esc: real pause with settings (master / voices / music volume, room level while the sample plays, CRT strength and distortion, audio glitches, text size, speaker bubbles, clue alerts), restart the lounge, replay the headphone check; settings are remembered. Dev: F1 overlay, F2 direction test, F3 CRT effect, F4 audio tuning (reverb, distance fade, crowd and event levels; presets and "Save as my settings", stored in `audio_tuning.json` in the game's persistent data folder, which overrides the defaults), F9 impulse response. Test modes: `-flowtest <dir>`, `-uitest <dir>`, `-selftest <png>`, `-facingtest`, `-irtest <dir>`, `-musictest`, `-bleedtest`, `-eventtest`, `-crowdtest` (the last five with `-skipintro`).

## Art style

The room itself is realistic: real-world ambientCG 2K PBR materials (colour, normal, roughness, AO) on Unity's Standard shader, lit by warm 2700 K pendant lamps, wall sconces and a teal strip over the back bar, with baked lightmaps and ambient occlusion. The cassette-futurism feel comes from a CRT monitor post-process on the camera (`game/Assets/Scripts/CrtEffect.cs`, shader in `game/Assets/Resources/CrtEffect.shader`: curvature and bezel, scanlines, aperture grille, colour fringing, glow, vignette; F3 toggles it, the pause menu has a strength slider, default 60 %) and the amber terminal UI (`RetroStyle.cs`). Characters keep their original Kenney colours; the gray see-through figures are "empty" crowd, not people to listen to.

Textures and sprites are prepared from `art_source/` (the 2K ambientCG sets; the old 512 px sources are in `art_source/Textures_512/`) by:

```
python tools/prepare_pbr.py --preview art_preview.png
```

Lights, lit materials and the lightmap bake are the pipeline step `light` (`game/Assets/Editor/PocLighting.cs`); it needs graphics, so it runs without `-nographics`:

```
powershell -ExecutionPolicy Bypass -Command "& ./tools/unity_pipeline.ps1 -Steps light,win"
```
