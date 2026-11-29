# Navigating a Noisy Room: Design and Architecture

PSY475 escape-room puzzle · v2 design, 26 Nov 2026 · replaces `archive/witness-recording-plan.md`

## 1. Decisions at a glance

| Question | Decision | Why |
| --- | --- | --- |
| Engine | **Unity 2022.3 LTS** (latest 2022.3.x in Unity Hub), Personal licence | Its standalone player runs on Windows 7 SP1+ and **macOS 10.14+**, so Catalina works. Unity 6 players need macOS 11 Big Sur, so Unity 6 is out. |
| Spatial audio and reverb | **Steam Audio 4.8.x** Unity plugin (free, Apache 2.0) | Ray-traced reflections from the real room geometry, baked offline per source, plus HRTF, occlusion, transmission through walls and pathing through the archway. No VST3 and no Studio One renders. |
| View and movement | 3D scene shown through an orthographic top-down camera, 2D sprites | Looks and plays like 2D. The acoustics need real 3D walls, ceiling and furniture. |
| Dialogue playback | One dry 5:00 looping mono stem per character, all started on the same audio clock | Simple, sample-accurate, cheap at run time. Stems are built by a script from per-line clips. |
| Script | Single source file `script/dialogue.psv` that generates both script views and the cue sheet | Change a line once and the time view, person view and timings all stay in sync. |
| Answers | Three multiple-choice questions on a case board, each with planted lures | A wrong pick tells you which channel the player attended to. That is data for the presentation. |
| Distribution | Windows x64 folder (zip) and a macOS Universal `.app` (zip) | Both built from one Unity project. Tested on a real Catalina machine before the event. |

## 2. Puzzle design

### Premise

The player is an undercover detective in the lounge of a nightclub at about 2 AM. A hard-shell case of evidence was moved tonight. One patron, Wes, saw it happen. The player hears a short reference sample of Wes's voice in the briefing, then has to find him in a lounge where four conversations run at once, while the dance floor thumps through an archway.

Wes is guarded. He never says the answer outright. Each of his three clues points to something only the staff know, so the player must find a second conversation that decodes it. These are the dependency chains.

### The three chains

| Question | Wes says (coded) | Decoded by | Correct answer | Lures (said by) | Never said |
| --- | --- | --- | --- | --- | --- |
| Where is the case? | "He took it back to where Marco works." | Rosa the bartender (P3): "Marco is covering the stockroom by the fire exit tonight." | **Stockroom by the fire exit** | DJ booth (Theo, decoy) · Coat check (Frank confuses Marco with Marcus) | Kitchen |
| When was it moved? | "Right after last call." | Rosa (P3): "last call at half past one". Priya at coat check (P4) confirms. | **1:30 AM** | Midnight (Theo) · 2:15 (Priya, about taxis) | 1:00 AM |
| What colour is it? | "Same colour as the VIP wristbands tonight." | Dre the bouncer (P4): "Tonight VIP is blue." | **Blue** | Red (Theo; Dre about last weekend) · Green (Dre, general admission) | Yellow |

Wes says each clue twice, about 2.5 minutes apart. Each key fact is said at least twice too. No decoding line mentions the case, so a decoder alone never solves a question. The witness alone never solves one either.

### What each wrong answer means

| Wrong pick | What the player did | Attention concept |
| --- | --- | --- |
| DJ booth, midnight, red (from Theo) | Followed the wrong voice. Theo is pitched like Wes but smooth, faster, and sits in the centre of the room. | Early selection by physical features (Broadbent). Similar physical features make the filter fail. |
| Coat check | Heard "Marcus" on a channel and took it as "Marco". | Unattended speech is processed only partly. The near-identical name gets through. |
| 2:15, green, red from Dre | Found the right speaker but grabbed the wrong detail. | Selection worked. The failure is in using meaning to pick the right detail. |
| Kitchen, 1:00, yellow | Guessed. | No information reached the player. |

### The breakthrough line

At 3:02, June (decoy pair) says, "Don't look now, but I think there's a detective walking around this room." Most players notice this even when they are not listening to June. That is your hook for discussing where a strict all-or-nothing filter fails: Moray (1959) and Treisman's attenuation model.

### Room and cast

The lounge is 16 m wide, 10 m deep and 3.2 m high. Coordinates are in metres, with x to the right and y downwards from the top-left corner. In Unity, x maps to X, y maps to −Z, and height is Y.

```
 x=0                                                              x=16
 +-------------------------------- BAR -------------------------+ [stockroom door,
 |                   Rosa (7.0,0.7)   Frank (7.6,1.7)            |  fire exit] y=0
 |                                                              |
 ARCH                                                    Wes    |
 (to dance          Theo (8.0,5.0)                (14.8,4.0)    |
 floor,              June (8.9,5.4)                Mia          |
 y 3.5-6.5)                                       (14.8,5.2)    |
 |                                                              |
 |   start (6,9)          Dre (10.0,9.3)   Priya (11.4,9.4)     |
 +-------------------------- ENTRANCE ---- COAT CHECK ----------+ y=10
```

| Pair | Place | Speakers (ID, name, voice) | Puzzle job |
| --- | --- | --- | --- |
| P1 | Corner booth, right wall | `WIT` Wes: male, medium-low, slightly raspy, slow, guarded. `MIA` Mia: female, medium, bright. | The target. Mia's questions prompt the three coded clues. |
| P2 | High table, centre | `DEC` Theo: male, medium-low like Wes but smooth and faster. `JUN` June: female, medium-low, dry. | Decoy rumour that plants a full set of wrong answers. Breakthrough line. |
| P3 | Bar, top wall | `BAR` Rosa: female, low-medium, calm. `REG` Frank: older male, gravelly, tipsy. | Decodes "where" and "when". Marco vs Marcus lure. |
| P4 | Entrance rope and coat check | `BNC` Dre: male, deep, slow. `COA` Priya: female, medium-high, quick. | Decodes "colour". Confirms "when". Red, green and 2:15 lures. |

Wes and Theo are about 7 m apart, so the player cannot settle it by standing between them. Each pair is also next to one or two crowd-walla emitters, so walking up to a pair helps, but it never silences the rest of the room.

The dance floor is a separate 12 m × 14 m × 6 m concrete room behind the archway in the left wall. Its music plays from two PA sources inside that room. The player cannot enter it.

### Player flow

| Step | What happens | Typical time |
| --- | --- | --- |
| 1. Headphone check | "Which ear?" for two tones. It must be passed to continue, and it catches swapped or missing earphones. | 0:20 |
| 2. Briefing | Case text, then Wes's reference sample (`ref_wit_001`, `ref_wit_002`), which can be replayed. The sample holds no clue words. | 0:40 |
| 3. Lounge | Walk with WASD or the arrow keys; you turn to face where you walk (Shift turns on the spot). The four conversations loop, starting at a random shared offset so every run differs. The notebook (Tab) replays the reference sample with the room ducked by 12 dB. A timeline along the bottom (drag, the 5 s buttons, or `,` and `.`) moves all conversations back or forward together while the player stays put. It has no markers, so it never shows where lines are. | 4 to 8 min |
| 4. Case board | Opened at any time with E at the board by the entrance. Three questions with four options each. On submit it shows how many are right, not which ones. | 0:30 |
| 5. Hints and tips | At 6:00: "Wes's voice is a little rough, and he speaks slowly." At 9:00: "Wes talks about staff. The staff know where the staff are." Any time: the Tips panel (H) has three scaffolded tracks (finding Wes, making sense of his clues, checking answers). Each reveals one step per request, from a general strategy to a narrower nudge, and none states an answer. Steps used are logged (`tip`) and shown on the solved screen. | |
| 6. Solved | It shows the hand-off to The Getaway Route (outside this project). | |

**Do not show who is talking.** No speech bubbles, mouth animation or highlights. If the screen shows who is speaking, the player can track it with their eyes and the selective-listening task disappears. Characters get only idle animations.

*Exceptions, all proximity-gated (2026-11-29), so none of them helps find Wes from across the room:*
- **Speaker bubbles when close** (pause menu, default on): a small "..." bubble (no name, no text) over a character only while they talk **and** the player stands within 2 m of them. Never on the gray filler figures.
- **Clue alerts** (pause menu: Off / **Near** (default) / Full). *Near*: a slow-pulsing "Something worth noting" (< 1 Hz, no flashing) and a tiny "!" over the speaker while any **tagged** line plays within 3 m of the player. The tags in `script/cues.csv` cover Wes's true clues, the staff's explanations **and every decoy** (Theo's DJ booth / midnight / red, Frank's "Marcus", Dre's last-weekend red and general-admission green, Priya's 2:15 taxis, June's "detective" line), so the alert is truth-neutral: it never tells Wes apart. *Full*: in addition, only **after Wes has been correctly marked**, a screen-edge pointer to Wes while he says a clue line. **Clue alerts change the difficulty**: research sessions must record the setting (it is logged at the start of every session, `setting` row, and every alert show is logged by tag category).
- **Marking (M)** needs the player within 2.5 m and facing the person; only "This is Wes" is checked and proximity alone never completes anything. Every mark is logged (speaker id, correct / incorrect, loop time). Wrong "This is Wes" marks on Theo, the sound-alike in the middle of the room, are research data: they show the player followed voice similarity without the finer cues (Broadbent-style filtering).
- **Objectives** 3 ("Hear Wes's three clues") and 4 ("Find who can explain them") only exist after Wes has been marked correctly, so their ticks cannot leak who Wes is.

### Listener rules

* The listener sits at head height (1.6 m) on the player sprite. Seated speakers are at 1.2 m and standing ones at 1.6 m.
* The head turns with the player. The player faces the way they walk, turning smoothly at 360° per second, and Shift turns on the spot without walking. The sprite shows the facing, and the listener uses the same yaw, so a voice the player faces is heard in front (both ears) and left and right are relative to the facing. `ListenerRig.orientation = FixedScreenUp` (or `-fixedears` on the command line) brings back the old fixed screen-up ears for A/B tests. Check it with `-facingtest`, which turns the player to four headings and checks the ear balance of a test source in front and to the right.
* Colliders around booths, tables and the bar keep the listener at least 1.2 m from any speaker.

## 3. Platform choice and the Catalina check

| Option | Runs on macOS 10.15? | Realistic room acoustics | Verdict |
| --- | --- | --- | --- |
| **Unity 2022.3 LTS + Steam Audio** | Yes. The player needs macOS 10.14+ (Unity 2022.3 manual). Steam Audio's Unity plugin lists macOS 10.7+ and Unity 2017.3+. | Baked, ray-traced reflections from the actual geometry, plus pathing, transmission and HRTF | **Chosen** |
| Unity 6.x + Steam Audio | No. The Unity 6 player needs Big Sur 11 or newer. | Same as above | Rejected on Catalina |
| Electron 33 or newer | No. Electron 33 dropped Catalina because Chromium did. | Only what you build yourself in Web Audio | Rejected |
| Electron 32.x (last version for Catalina) + Web Audio | Yes, but it is an end-of-life Chromium. | You would have to bake impulse responses yourself and write the convolution and interpolation. | Fallback only (section 9) |
| Tauri 2 (system WebKit) | It starts, but a Catalina Mac without updates ships Safari 13.1-era WebKit, which has no AudioWorklet. | Same Web Audio limits | Rejected |
| Godot 4 + godot-steam-audio | Godot's Compatibility renderer supports 10.13, but the Steam Audio extension is alpha, has no macOS support and was archived in Oct 2026. | | Rejected |
| Resonance Audio (Web or Unity) | Yes | Shoebox room model only, so no archway, booths or bar. Development has stalled. | Rejected |
| three-steam-audio (Steam Audio compiled to WASM, June 2026) | Same Electron 32 limits | Too new: features and maturity not documented | Watch, do not depend on |

Unity 2022.3 is past its standard LTS window, but it can still be installed from the Unity Hub archive and is fine for an offline app. Pin the exact version in `game/ProjectSettings/ProjectVersion.txt` and do not upgrade mid-project.

## 4. Reverb: how we get it as realistic as possible

### What is available

| Approach | Realism | Effort | Fit |
| --- | --- | --- | --- |
| Algorithmic reverb (Unity Audio Reverb Zone, Freeverb) | Generic. It does not change with position. | Low | Not good enough |
| One measured impulse response (for example from the OpenAIR library) | Very realistic for **that** room from **one** spot | Low | Cannot follow the player or the geometry. Useful as a listening reference. |
| Shoebox image-source model (Resonance Audio) | Plausible for a box | Low | Our room is not a box |
| **Geometric acoustics, baked (Steam Audio)** | Reflections traced through the real 3D room, with per-band materials, different at every listener position | Medium | **Best for fixed speakers and a moving listener** |
| Geometric acoustics, real time (Steam Audio) | The same, but fewer rays per frame | Medium, CPU-heavy | Not needed because our sources do not move |
| Wave-based simulation (for example Project Acoustics, Treble) | Highest, including diffraction | High, cloud baking, Windows-centric tools | Overkill and poor macOS support |

### The chosen setup

Steam Audio's **Baked Static Source** mode suits this puzzle exactly. Every speaker stays put, so for each one Steam Audio traces many rays offline to a grid of listener probes across the lounge floor and stores the result. At run time it looks up the response for the player's position and blends between probes as they walk. You get quality that real-time tracing could not afford, at low CPU cost.

1. **Geometry.** Build the lounge with simple boxes (ProBuilder or primitives): floor, ceiling, walls, bar counter, booth backs, tables, the archway and the dance-floor room. Add a `Steam Audio Geometry` component to each and give it a material. This geometry is invisible to the top-down camera because the ceiling sits on a layer the camera culls.
2. **Materials.** Use Steam Audio's preset materials where they fit and make custom ones for soft furnishings. Target a mid-frequency RT60 of about 0.7 s in the lounge (a furnished bar) and about 1.5 s in the dance room (concrete).

   | Surface | Steam Audio material |
   | --- | --- |
   | Lounge floor | Wood |
   | Lounge walls | Plaster (brick for the back wall) |
   | Lounge ceiling | Custom "acoustic tile": high mid and high absorption |
   | Booth seats and backs | Custom "upholstery": high absorption above 500 Hz |
   | Bar front and top | Wood; mirror and shelves behind the bar: Glass |
   | Dance room | Concrete; floor: Ceramic |

3. **Probes.** One `Steam Audio Probe Batch` over the lounge floor, uniform, 1.0 m spacing, at 1.6 m height (about 160 probes). Reduce the spacing to 0.5 m only if the reverb audibly jumps while walking.
4. **Sources.** Each of the 8 voices has an `AudioSource` (Spatialize on, the stem looping) plus a `Steam Audio Source` with Distance Attenuation, Air Absorption, Occlusion, Transmission and Reflections all on, Reflections Type = Baked Static Source, and a `Steam Audio Baked Source` component that is baked once.
5. **Dance floor through the archway.** The two PA sources in the dance room use **Pathing** (baked) so the music reaches the lounge around the archway edge, and **Transmission** (frequency-dependent) so bass also comes through the walls. Together they give the muffled-through-a-doorway sound without hand-made EQ.
6. **Crowd walla.** Five walla emitters spread around the room use the parametric (or hybrid) reflection effect to save CPU. They are unintelligible, so they do not need full convolution.
7. **HRTF.** Use Steam Audio's default HRTF. A SOFA file can be swapped in later through Steam Audio Settings, but default is fine for laptop headphones.

Starting values for Steam Audio Settings, to be tuned with the Unity Profiler on the slowest target laptop:

| Setting | Start value |
| --- | --- |
| Scene type | Default (Phonon); Embree on Windows if baking is slow |
| Baking rays / bounces | 16384 rays, 32 bounces |
| IR duration | 1.5 s (lounge RT60 is about 0.7 s, so this has headroom) |
| Ambisonic order | 1 for voices (raise to 2 if localisation sounds vague) |
| Reflection effect type | Convolution for voices, Parametric for walla |

### How to check it sounds right

* **Measure it.** A dev-only key (F9) plays a 1 ms click from a chosen source and records the listener output to a WAV. A short Python script (planned, `tools/rt60.py`) estimates RT60 from it. Aim for 0.6 to 0.8 s in the lounge.
* **Compare it.** Listen side by side with a measured bar or lounge impulse response from the OpenAIR library, convolved offline with one of your dry clips.
* **Walk it.** At three points (entrance, centre, by Wes's booth), check that the nearby pair is clearly understandable, a mid-distance pair is understandable with effort, and the far pair is only murmur. Adjust walla levels before touching any reverb setting.

## 5. Run-time architecture (Unity)

```
Boot scene ──► Title ──► HeadphoneCheck ──► Briefing ──► Lounge ──► Solved
                                                  ▲          │
                                                  └─ pause ──┘
```

| Component (C#) | Responsibility |
| --- | --- |
| `GameFlow` | State machine for the screens above. Owns the timer and hint schedule. |
| `PlayerMover` | Top-down movement with a `CharacterController` on the X-Z plane. Collision with furniture. |
| `ListenerRig` | Child of the player at 1.6 m. Holds the `AudioListener` and the `Steam Audio Listener`. Turns with the player's facing (`PlayerMover.Facing`). |
| `SceneClock` | Picks one random start offset (0 to 300 s), sets `timeSamples` on every looping source to that value and starts them all with `AudioSource.PlayScheduled(AudioSettings.dspTime + 0.2)`, so all stems stay sample-locked. |
| `SpeakerSource` | Prefab: sprite, `AudioSource`, `Steam Audio Source`, `Steam Audio Baked Source`. One per character, plus walla and PA variants. |
| `ReferencePlayer` | Plays `ref_wit_*` dry and centred, and ducks the room mixer group by 12 dB while it plays. |
| `CaseBoard` | Three multiple-choice questions. Option order is shuffled per session. Returns the number correct. |
| `HintSystem` | Timed hints from `GameFlow`. |
| `SessionLog` | Optional, off by default, local only. Writes `sessions/<timestamp>.csv` with position every 0.5 s and every answer attempt. Useful for the PSY475 write-up. Tell players if it is on. |
| `DebugOverlay` | Dev builds only (F1). Shows the current loop time, the lines playing now from `script/cues.csv`, and source positions. Never in the release build. |

Audio mixer groups: `Dialogue`, `Walla`, `Music`, `UI`, plus a `Room` parent so the reference player can duck the room. The music loops are about 8 dB hotter than the voices before spatialisation (music −13.7 dBFS RMS per PA feed, two feeds; voice stems about −19 dBFS RMS while speaking), so `GameFlow.musicDb` trims every Music-group source by −8 dB by default. Players and testers can change it from −24 to 0 dB in the pause menu; each change is logged (`music_db`). The room sizes were kept: resizing the dance room would change its RT60 and need a full re-bake, while a level trim fixes the masking directly. Stem import settings: Load Type Compressed In Memory, Vorbis quality 80, Preload on.

## 6. Content pipeline

```
script/dialogue.psv ──render_script.py──► docs/02 (by time), docs/03 (by person), script/cues.csv
        │
        ▼
record one character at a time ──Audacity Label Sounds + name_labels.py──► audio/dialogue/<clip_id>.wav
        │
        ▼
build_stems.py ──► audio/stems/<pair>_<speaker>.wav (8 × 5:00, dry, sample-locked)
        │          └─► audio/build/clip_durations.csv ──render_script.py --actual──► docs with real timings
        ▼
copy stems into game/Assets/Audio/Stems ──► Steam Audio bake ──► build
```

* `tools/render_script.py` checks the timing model on every run. It flags any clue line that would start late, any long silence, any pair that overruns 5:00, and any two puzzle lines from different pairs that overlap. The current script passes with 244 lines and no warnings.
* `tools/build_stems.py` uses the **real** recorded lengths. Clue lines keep their anchored start times, and the filler around them shifts. If a take is so long that a clue would start late, it says which line to cut.
* Recording is laid out in `docs/04-audio-asset-spec.md`.

## 7. Repository layout

```
Navigating-a-Noisy-Room/
├── README.md
├── docs/
│   ├── 01-architecture.md        this document
│   ├── 02-script-by-time.md      generated: conversations in order + master timeline
│   ├── 03-script-by-person.md    generated: recording sheets per character
│   ├── 04-audio-asset-spec.md    formats, naming, how to record
│   └── archive/                  earlier plan, kept for reference
├── script/
│   ├── dialogue.psv              THE script (edit this)
│   └── cues.csv                  generated cue sheet
├── tools/                        Python 3.10+: render_script, build_stems, name_labels
├── audio/
│   ├── dialogue/                 recorded line clips (not in git, see below)
│   ├── ambience/                 walla, music, room tone, one-shots
│   ├── stems/                    built stems
│   └── build/                    build reports
└── game/                         Unity 2022.3 project (Assets, Packages, ProjectSettings)
```

Audio is large (each stem is about 43 MB as 24-bit WAV). Either use Git LFS for `*.wav` or keep `audio/` out of git and back it up separately. The `.gitattributes` and `.gitignore` in the repo assume Git LFS.

## 8. Building and shipping

| Target | How |
| --- | --- |
| Windows | File > Build Settings > Windows, x86_64, Mono backend. Zip the output folder. Players unzip it and run `Navigating a Noisy Room.exe`. Windows SmartScreen may warn that the app is unsigned: choose More info > Run anyway. |
| macOS (Catalina and later) | Install the "Mac Build Support (Mono)" module. Build Settings > macOS, Architecture: Intel 64-bit + Apple Silicon, Mono backend (Unity can build this from Windows). The Catalina laptop is Intel, but the Universal build also runs on newer Macs. |
| First launch on a Mac | The app is unsigned, so Gatekeeper blocks a double-click. Right-click the app > Open > Open, once. If it still refuses, run `xattr -dr com.apple.quarantine "Navigating a Noisy Room.app"` in Terminal. |
| Mac build made on Windows | Zip it **on the Mac** or with a tool that keeps Unix permissions. If the app will not start, run `chmod +x "Navigating a Noisy Room.app/Contents/MacOS/"*`. |

Test on the actual Catalina machine in **week 1** with a "hello sound" build (one Steam Audio source, one baked probe batch), and again before the event. That is the single biggest risk, and it costs an hour to remove.

## 9. Fallback if Unity is not an option

If Unity turns out to be unworkable, use **Electron 32.x** (the last line that runs on Catalina) with plain Web Audio. Keep the same script, stems and tools. For reverb, bake impulse responses offline instead of at run time: use Steam Audio's C API, or Python `pyroomacoustics` for a simpler model, to export a first-order ambisonic impulse response per speaker at each 1 m grid point. In the browser, convolve each stem with the impulse response for the two nearest grid points, crossfade between them, and decode binaurally (for example with Omnitone). This is a lot more custom audio code than Steam Audio in Unity, which is why it is the fallback.

## 10. Plan for a solo developer

| Week | Work | Done when |
| --- | --- | --- |
| 1 | Unity 2022.3 and Steam Audio installed. Grey-box room. Catalina smoke test. | One source sounds right on the Catalina laptop |
| 2 | Movement, listener, `SceneClock`, placeholder stems (TTS or yourself reading). Probe bake. | You can walk the room with all 8 voices playing |
| 3 | Record the real voices (one character per session). Build stems. Walla and music. | Real stems in the game, timing report clean |
| 4 | Case board, briefing, headphone check, hints, art pass | Playable start to finish |
| 5 | Playtest with 3 to 5 people. Tune levels and walla. Final builds for both platforms. | Most testers finish in 4 to 8 minutes |

## 11. Risks

| Risk | Mitigation |
| --- | --- |
| Steam Audio or Unity 2022.3 misbehaves on Catalina | Week-1 smoke test. The Electron 32 fallback keeps every asset. |
| Puzzle too easy (proximity solves it) | Raise walla near each pair. Keep the 1.2 m minimum distance. Rely on the decoy voice. |
| Puzzle too hard | Lower walla first, then music. The hints at 6 and 9 minutes. |
| Players use one earbud or laptop speakers | Headphone check gate in step 1. |
| Recorded clips carry room echo, so reverb is doubled | Recording rules in `04-audio-asset-spec.md`. Check each session's first clip before recording the rest. |
| Clue line drifts late after real recording | `build_stems.py` reports it and names the line to trim. |

## Sources

* Electron 33 release notes, Catalina support dropped: https://electronjs.org/blog/electron-33-0
* Unity 2022.3 system requirements (player: macOS 10.14+): https://docs.unity3d.com/2022.3/Documentation/Manual/system-requirements.html
* Unity 6 player system requirements (macOS Big Sur 11+): https://docs.unity.com/en-us/engine/6000.0/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements
* Steam Audio Unity getting started (Unity 2017.3+, macOS 10.7+): https://valvesoftware.github.io/steam-audio/doc/unity/getting-started.html
* Steam Audio Unity user guide (baked static source, probes, pathing, transmission, materials, SOFA): https://valvesoftware.github.io/steam-audio/doc/unity/guide.html
* Steam Audio releases (4.8.1): https://github.com/ValveSoftware/steam-audio/releases
* Godot system requirements (macOS minimums by renderer): https://docs.godotengine.org/en/4.4/about/system_requirements.html
* godot-steam-audio (alpha, no macOS, archived): https://github.com/stechyo/godot-steam-audio
* Tauri webview versions (Catalina WebKit/Safari 13.x): https://v2.tauri.app/reference/webview-versions/
* three-steam-audio announcement (Steam Audio compiled to WASM): https://discourse.threejs.org/t/steam-audio-for-three-js-and-react-three-fiber/92219
