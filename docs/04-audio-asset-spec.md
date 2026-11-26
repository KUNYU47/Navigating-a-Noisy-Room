# Audio Asset Spec and Recording Guide

Companion to `01-architecture.md`. Covers every sound file the game needs, how to name it, and how to record and chop dialogue one character at a time.

## 1. The golden rule: record dry

Steam Audio adds the room. Anything already in the recording (your bedroom's echo, a reverb plugin, a noisy fan) gets the lounge's reverb added on top and sounds wrong. Every voice clip must sound like it was recorded in a padded box.

## 2. File formats

| Asset | Format | Length | Notes |
| --- | --- | --- | --- |
| Dialogue line clips | WAV, **48 kHz, 24-bit, mono** | One spoken line each | Dry. 50 ms of silence before and after (added automatically by `name_labels.py`). |
| Reference sample | Same as dialogue | 2 clips | Recorded in Wes's session. No clue words. |
| Character stems (built) | WAV, 48 kHz, 24-bit, mono | **Exactly 300.000 s** (14,400,000 samples) | Made by `tools/build_stems.py`. Never edit by hand. |
| Crowd walla loops | WAV, 48 kHz, 24-bit, mono | Exactly 300.000 s, seamless loop | Unintelligible murmur, laughter, glass clinks. 5 different files. |
| Dance-floor music | WAV, 48 kHz, 24-bit, **two mono files** (L and R) | Exactly 300.000 s, seamless loop | Each feeds one PA source in the dance room. Use a track with a licence that allows this use (CC0 or CC-BY with credit). |
| Room tone | WAV, 48 kHz, 24-bit, mono | 300 s loop | Quiet air-conditioning and fridge hum, very low in the mix. |
| UI sounds | WAV, 48 kHz, 16- or 24-bit, mono or stereo | Short | Played without spatialisation. |
| Headphone check tones | WAV, 48 kHz, 24-bit, **stereo** | 1 s each | Left-only and right-only 500 Hz tone with 20 ms fades. |

Do not use MP3 or AAC for source files. Unity compresses to Vorbis at build time.

## 3. File names

All names are lowercase with underscores and no spaces.

| Pattern | Example | What |
| --- | --- | --- |
| `p<pair>_<speaker>_<nnn>.wav` | `p1_wit_004.wav` | Line 4 spoken by Wes in pair 1. The ID comes from `docs/03-script-by-person.md`. |
| `p<pair>_<speaker>_<nnn>_t<k>.wav` | `p1_wit_004_t2.wav` | An extra take. The stem builder uses the plain name if it exists, otherwise the highest take number. |
| `ref_wit_<nnn>.wav` | `ref_wit_001.wav` | Reference sample |
| `p<pair>_<speaker>.wav` | `p3_bar.wav` | Built stem |
| `amb_walla_<nn>.wav` | `amb_walla_03.wav` | Crowd loops |
| `mus_dancefloor_l.wav`, `mus_dancefloor_r.wav` | | Music feeds |
| `amb_roomtone.wav` | | Room tone |
| `ui_<name>.wav` | `ui_hp_left.wav`, `ui_correct.wav` | UI and headphone check |

Speaker codes: `wit` Wes, `mia` Mia, `dec` Theo, `jun` June, `bar` Rosa, `reg` Frank, `bnc` Dre, `coa` Priya.

Folders: line clips go in `audio/dialogue/`, ambience and music in `audio/ambience/`, and built stems in `audio/stems/` (then copy them into `game/Assets/Audio/Stems/`).

## 4. Recording setup

**Space.** A walk-in closet full of clothes is ideal. Otherwise, sit facing into a corner with a duvet hung behind you and another over your head and the mic. Turn off fans and the fridge if you can hear them. Clap once: if you hear a ring after the clap, add more soft material.

**Mic.** Any decent cardioid USB or XLR mic. A modern phone in a voice-memo app set to uncompressed or lossless also works if the space is dead. Use a pop filter, or a sock over the mic.

**Placement.** 15 to 20 cm from the mouth, slightly off to the side so plosives miss the capsule. Keep the same distance for the whole session.

**Levels.** Peaks between −12 and −6 dBFS. Never clip. The noise floor between lines should be below −60 dBFS.

**Processing.** None. No reverb, compression, EQ or noise reduction. The only exception is an optional 80 Hz high-pass filter. Loudness is matched later by `build_stems.py` (−20 LUFS per clip).

**Performance.** These people are talking across a small table in a loud bar, so they speak slightly louder and more clearly than in a quiet room (the Lombard effect). A trick: play some bar noise **quietly** in closed-back headphones while recording, so the actor naturally lifts their voice. Make sure none of it leaks into the mic.

**Casting.** The puzzle depends on two voices:

* **Wes** and **Theo** must be close in pitch (both medium-low male), so that pitch alone does not separate them. Wes is raspy and slower; Theo is smooth and quicker. If one person voices both, change the texture and pace, not the pitch.
* **Frank's** gravel must be clearly different from Wes's rasp: older, slower and more slurred.

The other six voices should be easy to tell apart from Wes.

## 5. Session workflow (one character at a time)

Use Audacity (free) for recording and chopping. Its Label Sounds and Export Multiple features turn a whole session into named clips in a few minutes.

1. Open `docs/03-script-by-person.md` at the character's section. Read the Cue column aloud in your head before each line, so the reply sounds like a reply.
2. Record every line **in table order**, leaving about 1.5 s of silence between lines. If you flub a line, pause and say it again, then delete the bad take right away so only one take of each line is left.
3. Record bold lines (clue, key and lure lines) slowly and evenly. They are the ones players must catch.
4. For Wes only, record the two reference-sample lines at the very end.
5. Select the whole track and choose **Analyze > Label Sounds**. Start with threshold −35 dB and minimum silence 1.0 s.
6. **File > Export > Export Labels** to, for example, `wit_labels.txt`.
7. Run `python tools/name_labels.py WIT wit_labels.txt --with-ref` (drop `--with-ref` for everyone except Wes). If the number of sounds does not match the script, it lists what it found so you can fix the labels by hand.
8. Remove the old label track, then **File > Import > Labels** with `wit_labels_named.txt`. Check a few labels line up with the right words.
9. **File > Export > Export Multiple**: split files based on labels, name files using the label text, format WAV signed 24-bit PCM, project rate 48000 Hz, output folder `audio/dialogue/`.
10. To re-record a single line later, save it as `<clip_id>_t2.wav` in the same folder.

Recording a session in two sittings is fine: use `--first` with the number of the first line in the second file.

## 6. Build and check

```
pip install -r tools/requirements.txt
python tools/build_stems.py
python tools/render_script.py --actual audio/build/clip_durations.csv
```

Read `audio/build/timing_report.txt`. It must say that all clips were found and list no warnings. If a clue line "runs late", trim or re-record a filler line just before it. Missing clips become silence of the estimated length, so you can build and test with a partial cast.

**First-clip check.** After each session, build stems and listen to that character in the game before recording the next one. If it sounds roomy or boxy, fix the recording space now, not after eight sessions.

## 7. Using text-to-speech instead of actors

The same spec applies. Pick eight voices that match the voice briefs in `03-script-by-person.md`, keep Wes and Theo close in pitch, export 48 kHz WAV with no added effects, and name the files with the clip IDs. Check that the TTS service's licence allows use in a distributed app, and do not clone a real person's voice without their written consent.

## 8. Ambience sources

* **Walla:** record your cast or friends murmuring in a group, with no clear words, or use a CC0 restaurant or bar walla recording. If it contains intelligible words, use a different section, because stray words compete with the clues. Make 5 different 5:00 loops and check the loop point for clicks.
* **Music:** any licensed dance track with a strong kick and bass. Bass is what survives the trip through the archway. Credit the artist in the game's credits if the licence asks for it.
* **One-shots:** glasses, cutlery and laughter can be layered into the walla loops rather than played separately.
