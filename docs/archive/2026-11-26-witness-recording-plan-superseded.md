# Witness Recording Puzzle: Plan and Audio Spec

Nov 26, 2026 · HighAmy

Living version (edit and comment here): https://claude.ai/artifact/PbUPQM79PpcsuD7vgrPdt8

## Verdict and top revisions

An offline desktop web app (plain HTML/JS + Web Audio API, packaged with Electron exactly like The Getaway Route) is the right call, and the room-listening idea is the right puzzle. The earlier discussion is sound on tech but leaves the puzzle itself under-specified. These are the changes I would make before anyone records a line:

1. **Make voice, not location, the filter that matters.** Put the witness in a conversation with a partner, so the right *spot* still holds two voices. Add a decoy whose voice is close to the witness's. The player must then select by pitch and timbre, which is the Broadbent story.
2. **Stop proximity from solving it.** Speakers sit in booths the player cannot enter (minimum 1.5 m). Distance rolloff is gentle, so walking up buys roughly 6 dB, not silence for everyone else. Skip the "directional mic" boost: it does the filtering *for* the player.
3. **Answer by picking, not typing, and seed the options with lures.** Each clue is a 4-option choice. Two wrong options are said by distractors, one is never said. A wrong pick then tells you *which* channel the player followed. That is a real measure of selective attention, and it gives you data for the presentation.
4. **Say every clue twice, in different words**, and schedule lines so no clue keyword overlaps a distractor's keyword. Hard to hear is fine; impossible to hear is a bug.
5. **Add a 60-second dichotic warm-up** (witness in one ear, decoy in the other). It is the classic shadowing task, it teaches the target voice, and it doubles as a headphone check.
6. **Add one "breakthrough" line** from a distractor (for example, someone noticing "the detective"). Players will hear it despite ignoring that channel. That lets you discuss where Broadbent's strict filter fails (Moray 1959, Treisman's attenuation model), which reads as critical understanding to a marker.
7. **The reference voice sample must not contain a clue**, or the player gets the answer in isolation.
8. **Fixed listener orientation.** Screen-up is always "forward" and screen-left is always the left ear. Rotating the listener with the character confuses people in top-down view.
9. **Add a "rewind 10 s" button** (limited uses) instead of a separate recorder. It replays the whole scene from where the player stands, so it still demands attention.
10. **Cut scope:** no PixiJS, no Steam Audio, no real occlusion in v1. One room, computed early reflections, and late reverb from impulse responses you capture from Relab 480L.

## Revised puzzle design

The player is an undercover detective in the lounge of a nightclub, around 2 AM. The dance floor is through an archway on the left, so bass and the DJ's announcements bleed in. The witness speaks guardedly: none of the three clues is stated outright. Each one only makes sense once the player finds a second speaker who explains it. That gives three evidence chains and takes a typical player about 5 minutes.

### Room and cast

The lounge is 16 m × 10 m (x → right, y → down). The player starts at the entrance, bottom centre (8, 9.2).

| ID | Role | Voice | Position (m) | Purpose |
| --- | --- | --- | --- | --- |
| `wit` | Witness (target) | Male, medium-low, slightly raspy, moderate pace | Right booth (15, 3) | Gives the three coded clues |
| `par` | Witness's friend | Female, medium pitch, clear | Right booth (15, 4.2) | Prompts the witness with questions |
| `dec` | Decoy (similar voice) | Male, medium-low, smooth, a bit faster | Centre high table (8, 5) | Spreads a false rumour |
| `dcf` | Decoy's friend | Female or male, medium-high | Centre high table (9, 5.5) | Doubts the rumour |
| `bar` | Bartender | Female, low-medium, calm | Behind the bar, top (7, 0.8) | Explains who Marco is |
| `reg` | Regular at the bar | Male, older, gravelly but not raspy like `wit` | Bar stool (7.5, 1.8) | Asks about Marco; Marcus lure |
| `dj` | DJ on the PA | Any, energetic | PA speaker by the archway (1, 2) | Says when last call was |
| `bnc` | Bouncer on a radio | Male, deep, slow | Entrance (9.5, 9.3) | Says tonight's VIP colour |

The DJ and bouncer are recorded dry like everyone else. The game adds the PA and walkie-talkie sound.

### The three evidence chains

| Question | Witness says | Explained by | Correct answer | Lures (who says them) | Never said |
| --- | --- | --- | --- | --- | --- |
| Where is the case? | "Where Marco works" | `bar`: Marco runs the stockroom by the fire exit tonight | Stockroom by the fire exit | DJ booth (`dec`, and `bar` about other weekends) · Coat check (`reg`, about *Marcus*) | Kitchen |
| When was it moved? | "Right after last call" | `dj`: last call was 1:30 | 1:30 AM | Midnight (`dec`) · 2:15 (`dj`, birthday shout-out) | 1:00 AM |
| What colour is it? | "Same colour as tonight's VIP wristbands" | `bnc`: VIP is blue tonight | Blue | Red (`dec`, and `bnc` about last weekend) · Green (`bnc`, general admission) | Yellow |

Each wrong option points to a specific mistake, which is useful for the write-up:

- **Decoy lures** (DJ booth, midnight, red from `dec`): the player followed the wrong voice. This is a failure of early selection on physical cues.
- **Same-speaker lures** (red from `bnc`, 2:15 from `dj`): right speaker, wrong detail. The failure is in processing meaning, not in selecting the channel.
- **Marcus vs Marco** (coat check): a near-identical name heard on an unattended channel.

### Player flow and timing

| Phase | What happens | Typical time |
| --- | --- | --- |
| Briefing + headphone check | Case brief, "left ear / right ear" test | 0:30 |
| Reference sample + dichotic warm-up | Hear the witness; pick his side in 4 short left/right trials | 1:00 |
| Find the witness | Walk the lounge, rule out the decoy | 1:00 to 1:30 |
| Three chains | Decode each clue by finding `bar`, `dj` and `bnc` | 2:00 to 2:30 |
| Submit | Three 4-option answers in the notebook | 0:15 |
| **Total** | | **about 5 min** |

The scene is a 150-second loop. Every clue and every explanation is said twice per loop, in different words. Players get 3 "rewind 10 s" uses. A wrong submission says how many answers are right, not which ones, and adds a 15-second lockout.

The dance-floor archway adds tension. The DJ's lines are clearest near the archway, which is also the loudest spot.

### Group play

Classmates will likely play in groups at one laptop. A 4-way headphone splitter (about $10, inside the $20 budget) lets everyone hear the same binaural mix. Speakers would break the left/right cues.

### Difficulty knobs (facilitator panel, like the maze)

- Distractor gain relative to target (0 dB default).
- Music bleed level.
- Distance rolloff (0.7 default).
- Rewinds allowed (3 default).
- Lockout after a wrong submission (15 s default).
- `?demo` mode: short loop, no lockout, for rehearsal.

## Course concept mapping

Each concept maps to a specific thing the player does, which is what the write-up should show.

| Concept | What the player does | Where in the game |
| --- | --- | --- |
| Cocktail party problem (Cherry, 1953) | Follows one talker among several in a noisy club | The whole lounge |
| Broadbent's filter model / early selection | Selects the channel by physical cues (pitch, timbre, side, distance) before meaning | Telling `wit` from `dec`, and from `par` in the same booth |
| Dichotic listening / shadowing | Tracks one ear's message, ignores the other | Warm-up |
| Goal-directed (top-down) attention | Holds a target template from the reference sample and searches for it | Reference sample, then the room |
| Goal updating / attention switching | Each coded clue sets a new search goal (find Marco's info, find last call, find the VIP colour) | The three evidence chains |
| Limits of the strict filter (Moray, 1959; Treisman's attenuation) | Notices a salient word on an ignored channel | "Detective" breakthrough line; Marcus vs Marco |
| Semantic processing + working memory | Holds the witness's riddles while hunting for their meaning | Notebook answers |

Lure picks give you evidence for the write-up: a player who picks "red" followed the decoy, which is an early-selection error on physical cues. One caution for the write-up: the game illustrates the model; it does not show that people actually filter this way.

## Technical architecture

Same setup as The Getaway Route: plain HTML/CSS/JavaScript, wrapped in Electron. GitHub Actions builds a portable Windows `.exe` and a macOS `.dmg` when a version tag is pushed. Nothing needs installing and it runs with no internet. The audio is bundled into JavaScript files at build time, so double-clicking `index.html` also works, as it does for the maze.

### Modules

| File | Job |
| --- | --- |
| `js/config.js` | Defaults for every facilitator setting |
| `js/scene.js` | Room geometry, wall materials, speaker positions, clip timeline, clues, answer options |
| `js/audio-engine.js` | Decodes clips, builds the audio graph, schedules the loop, handles rewind |
| `js/room-acoustics.js` | Early reflections (image sources) and the reverb buses |
| `js/room-view.js` | Top-down canvas of the lounge and the player |
| `js/player.js` | WASD/arrow movement at 2.5 m/s, collisions with furniture |
| `js/notebook.js` | Reference sample, three questions, rewinds, submit |
| `js/settings.js` | Gear-button facilitator panel with access code, as in the maze |
| `js/charts.js` | End screen: time per phase, lure picks, path heat map |
| `tools/bundle-audio.mjs` | Converts your WAVs to Opus and bundles them for offline use |

### Why VST3 plugins can't run inside the game

A browser, or Electron, cannot load VST3 plugins. Hosting them would need a separate native audio program, and Relab's licence is tied to your machine, so the game couldn't ship it. You can still get the 480L sound, in one of two ways:

1. **Capture its impulse response (recommended).** Run a single click through the 480L in Studio One and render the reverb tail. The game plays it through a convolver. This captures the 480L's tone and decay. It loses the slow pitch modulation, which matters little under dialogue.
2. **Pre-render the wet signal of every clip** through the 480L (100% wet, stereo), as extra files. The game mixes your wet render with its own spatialized dry voice. This keeps the full modulated character, at the cost of twice as many files. The reverb level still follows distance in the game.

Start with option 1. Switch to option 2 only if the tail sounds flat once real dialogue is in. You don't need extra EQ or compression either way: leave those off and I'll set levels in the game.

### How the room sound is built (per speaker)

1. **Direct sound.** The speaker's position relative to the player goes to an HRTF panner: ears at 1.6 m, seated mouths at 1.2 m, standing at 1.5 m. A lowpass filter darkens the voice with distance (16 kHz up close, about 5 kHz at 12 m).
2. **Early reflections.** One reflected copy per surface: 4 walls, floor and ceiling. Each copy is delayed by its extra path length (at 343 m/s), reduced by distance and by the surface's absorption, and panned from its mirror-image direction. These recompute as the player moves, which makes it feel like a real room. Reflections use cheaper equal-power panning, so 8 speakers stay light on a laptop.
3. **Late reverb.** A constant send to a shared convolver loaded with your `ir_lounge_480l.wav`. Since the direct sound falls with distance and the reverb doesn't, far voices sound more reverberant.
4. **Dance floor bleed.** The music plays through the dance-floor reverb, then a filter at the archway. When the player can see through the archway, the filter opens to about 2 kHz. Otherwise it is mostly bass below about 300 Hz.
5. **PA and radio voices.** The DJ gets a PA-speaker colour (bandpass plus a little saturation). The bouncer gets a walkie-talkie colour (300 Hz to 3.4 kHz plus squelch).

Surface absorption: bar counter and wood walls 0.15, upholstered booths 0.5, acoustic ceiling 0.3, floor 0.1. All are tunable in `scene.js`.

### Decisions that avoid known pitfalls

- **Fixed listener orientation.** Screen-up is always forward. The listener stays at the origin and the sources move relative to the player, which is the most reliable approach across browsers.
- **Loop timing on the audio clock.** Clips are scheduled from `AudioContext.currentTime`, never from timers.
- **Rewind** stops all scheduled sources and restarts the loop 10 s earlier.
- **Autoplay:** audio starts on the "Begin investigation" key press.
- **Occlusion:** only for the archway in v1. The furniture is too low to block voices.

## Audio you need to prepare

You need 45 voice files from 8 voices, 1 music loop, 2 ambience loops and 2 impulse responses from the 480L. I'll build the prototype with placeholder robot voices first, so recording does not block coding.

### Voice clips: format

| Property | Spec |
| --- | --- |
| Container | WAV (PCM) |
| Channels | Mono |
| Sample rate | 48 kHz |
| Bit depth | 24-bit (16-bit acceptable) |
| Processing | Dry: no reverb, no delay, no compression, no EQ beyond an 80 Hz high-pass. No PA or radio effect on the DJ or bouncer; the game adds it. |
| Loudness | Normalize each clip to −20 LUFS integrated, true peak ≤ −1 dBTP |
| Trim | 100 ms of silence at head and tail, no clicks |
| One line per file | Exactly the script line, one take, no slate |

**Naming:** `<speaker>_<line>.wav`, lowercase, two-digit numbers (`wit_03.wav`), in `audio/voices/`. For extra takes add a letter (`wit_03b.wav`) and tell me which to use.

**Recording tips:** quiet small room with soft furnishings, mic 15 to 20 cm away with a pop filter, same mic and room for everyone. Read conversationally. The club is loud, so characters can speak a little louder than normal (raised voice, not shouting). With TTS, keep one fixed voice and settings per character, and check the licence allows a course project.

**Casting rule:** `wit` and `dec` must be the two most similar voices, told apart mainly by rasp and pace. `reg` should be older and gravelly, but clearly not the witness. Everyone else should be easy to tell apart.

### Script

Tags: **[C]** = the witness's coded clue, **[E]** = the explanation that decodes it, **[L]** = lure, **[B]** = breakthrough line.

**Reference sample (played in the briefing, never in the room)**

| File | Line |
| --- | --- |
| `wit_ref` | "I've worked nights in this city for eleven years. I see everything, and I don't make mistakes." |

**Witness (`wit`) and friend (`par`), right booth**

| File | Line |
| --- | --- |
| `par_01` | "You look terrible. What happened tonight?" |
| `wit_01` | "Keep your voice down. They had me move the case before the inspection." |
| `par_02` | "The case? The one from the office?" |
| `wit_02` | "Yeah. Heavy thing. I didn't ask what was in it." |
| `par_03` | "So where is it now?" |
| `wit_03` | "I put it where Marco works. Nobody goes in there but him." **[C]** |
| `par_04` | "And when was this?" |
| `wit_04` | "Right after last call. The lights came up and nobody was watching." **[C]** |
| `par_05` | "How would anyone even find it?" |
| `wit_05` | "Same colour as the VIP wristbands tonight. Can't miss it." **[C]** |
| `par_06` | "You're sure nobody saw you?" |
| `wit_06` | "The cameras on that side have been dead all week." |
| `par_07` | "Okay. Say it again, slowly." |
| `wit_07` | "Where Marco works. Right after last call. VIP colour. That's all you get." **[C]** |
| `par_08` | "Fine. I never heard any of this." |

**Decoy (`dec`) and friend (`dcf`), centre high table**

| File | Line |
| --- | --- |
| `dec_01` | "You hear the rumour? Somebody moved a box out of the office tonight." |
| `dcf_01` | "What box?" |
| `dec_02` | "My cousin says it went to the DJ booth, around midnight." **[L]** |
| `dcf_02` | "Your cousin says a lot of things." |
| `dec_03` | "A red case, apparently. Big red thing." **[L]** |
| `dcf_03` | "Sure. And I'm the owner." |
| `dec_04` | "I'm telling you. DJ booth. Midnight. Ask anyone." **[L]** |
| `dcf_04` | "Can we please just go dance?" |
| `dec_05` | "One more drink. Then we dance." |

**Bartender (`bar`) and regular (`reg`), bar counter**

| File | Line |
| --- | --- |
| `reg_01` | "Where's Marco tonight? He usually makes my drink." |
| `bar_01` | "Marco's off the bar tonight. He's running the stockroom by the fire exit." **[E]** |
| `reg_02` | "The stockroom? Poor guy." |
| `bar_02` | "Most weekends he's on the DJ booth crew. Not tonight." **[L]** |
| `reg_03` | "Hey, is that Marcus at the coat check? He owes me twenty bucks." **[L]** |
| `bar_03` | "Leave Marcus alone, he's working." |
| `reg_04` | "I swear there's a detective in here tonight." **[B]** |
| `bar_04` | "Drink your drink." |
| `bar_05` | "If anyone's looking for Marco, he's in the stockroom by the fire exit." **[E]** |

**DJ (`dj`), over the PA**

| File | Line |
| --- | --- |
| `dj_01` | "Lounge, how we doing? Dance floor's open till three!" |
| `dj_02` | "Reminder, last call was one-thirty, so if you've got a drink, hold on to it!" **[E]** |
| `dj_03` | "Big shout-out to the birthday crew who rolled in at two-fifteen!" **[L]** |
| `dj_04` | "Last call was one-thirty, people. Bar's closed, floor's open!" **[E]** |

**Bouncer (`bnc`), on a radio, one side of the call only**

| File | Line |
| --- | --- |
| `bnc_01` | "Door to floor, copy. Line's down to about twenty." |
| `bnc_02` | "Heads up, VIP is blue tonight. Blue wristbands only upstairs." **[E]** |
| `bnc_03` | "No, red was last weekend. Nobody goes up with red." **[L]** |
| `bnc_04` | "Green is general admission. Green stays downstairs." **[L]** |
| `bnc_05` | "Say again? Copy. Blue for VIP. Out." **[E]** |

**System lines (any neutral voice)**

| File | Line |
| --- | --- |
| `sys_left` | "Left ear." |
| `sys_right` | "Right ear." |

That is 45 files: 8 `wit` (with the reference), 8 `par`, 5 `dec`, 4 `dcf`, 5 `bar`, 4 `reg`, 4 `dj`, 5 `bnc` and 2 system lines. I'll place them on the 150-second timeline once I can measure where each keyword falls.

### Music and ambience

| File | Spec |
| --- | --- |
| `mus_dancefloor.wav` | 2 to 3 min, seamless loop, **instrumental only** (no vocals), 120 to 128 BPM club track, stereo, 48 kHz, 24-bit. Dry or lightly mixed; no master limiter pushing it loud. Made in Studio One or royalty-free with a licence you can cite. |
| `amb_walla.wav` | 60 s, seamless loop, crowd chatter with **no intelligible words**, stereo, 48 kHz, about −30 LUFS |
| `amb_bar.wav` | 60 s, seamless loop, glasses, ice and bottle sounds, stereo, 48 kHz, about −35 LUFS |

Keep a list of the source URL and licence for anything you didn't make yourself, for the credits.

### Impulse responses from Relab 480L

Make two, using this method in Studio One:

1. On a mono track, place a single-sample click at 0 dBFS, or a 1-sample impulse file.
2. Put the 480L on it at **100% wet**, with pre-delay 0 ms, because the game makes its own early reflections. Turn modulation or chorus off if the preset allows it.
3. Bypass any EQ, compression or limiting after it.
4. Export the result as stereo WAV, 48 kHz, 24-bit, 4 seconds long, with the tail untrimmed.

| File | Character |
| --- | --- |
| `ir_lounge_480l.wav` | Small to medium room or club setting, decay about 0.8 to 1.2 s, warm (high frequencies damped) |
| `ir_dancefloor_480l.wav` | Large hall or club, decay about 1.8 to 2.5 s |

If you later want option 2 (the full 480L character), I'll send a separate list of wet renders to make.

## Plan: four steps

I build all of it. Each step ends with something you can try. I start Step 1 once you sign off on the script above.

1. **Lock the script and set up the project (me).** Apply your script edits, write `scene.js`, and set the timeline rules (each clue and explanation said twice per loop; no keyword overlaps a lure keyword). Set up the repo like the maze: Electron, the release workflow, and tests.
   - *Done when:* the script is signed off, so recording can start.
2. **Audio prototype with placeholder voices (me).** Top-down lounge, movement, 8 spatialized sources, early reflections, placeholder reverb, music bleed through the archway, the 150 s loop and rewind.
   - *Done when:* on headphones you can hear left/right, near/far and the archway effect, and you're happy with how the room feels.
   - *You, in parallel:* record the 45 voice files, make the music and ambience loops, and capture the two 480L impulse responses.
3. **Full puzzle (me).** Briefing, headphone check, reference sample, dichotic warm-up, notebook with lure options, lockout, end screen with charts, facilitator panel and `?demo`. Swap in your recordings and impulse responses, and time the loop from the measured keywords.
   - *Done when:* someone who has never seen it can solve it start to finish in about 5 minutes.
4. **Playtest, tune and release (you run, I adjust).** 4 to 6 classmates in small groups on a headphone splitter. Aim for 70% or more solving within 6 minutes, with some lure picks. I tune the knobs, then tag a release so GitHub builds the `.exe` and `.dmg`.
   - *Done when:* the solve rate is in range and the release is on GitHub.

### Settled

- Played on a laptop with headphones; I am the sole developer.
- The player is a detective. Finishing this puzzle hands over to The Getaway Route; no unlock code is needed yet.
- Offline desktop app, packaged like the maze.

### Open

- [ ] Is the club lounge setting and the script tone right? Edit any line directly.
- [ ] Should it share the maze's Cassette Futurism look (beige console, green CRT) so the two puzzles feel like one escape room? My recommendation is yes.
