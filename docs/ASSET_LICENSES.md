# Third-party assets and licences

Everything in the game that we did not make ourselves. Keep this list in step with the assets: add a row before adding an asset.
Attribution lines marked **(in game)** are shown on the solved screen (`GameFlow.cs`, `Credits`).

## Voices

| Asset | Source | Licence / terms | Used for |
| --- | --- | --- | --- |
| Character dialogue and Wes's reference sample (246 clips) | [ElevenLabs](https://elevenlabs.io) text-to-speech, model `eleven_flash_v2_5`. Default voices: Callum (Wes), Eric (Theo), Bill (Frank), Brian (Dre), Jessica (Mia), Laura (June), Matilda (Rosa), Sarah (Priya). Settings: `tools/elevenlabs_voices.json` | Generated on the **ElevenLabs free plan**: free-plan output is for **non-commercial use only** and **requires attribution to ElevenLabs** (credit "elevenlabs.io"). Fine for the PSY475 class project; a paid plan is needed before any commercial use. **(in game)** "Voices generated with ElevenLabs (elevenlabs.io)." | `audio/dialogue/*.wav` → `audio/stems/` → game |

Placeholder voices made earlier with Windows text-to-speech (Microsoft David / Zira) are kept only as a local backup in `audio/dialogue_tts_backup/` and are not in the build.

## Music

| Asset | Author | Source | Licence | Used for |
| --- | --- | --- | --- | --- |
| "EDM Detection Mode" (instrumental) | Kevin MacLeod | https://incompetech.com/music/royalty-free/mp3-royaltyfree/EDM%20Detection%20Mode.mp3 | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). **(in game)** "EDM Detection Mode" Kevin MacLeod (incompetech.com), Licensed under Creative Commons: By Attribution 4.0 License, http://creativecommons.org/licenses/by/4.0/ | Dance-floor PA, looped to 5:00 from 0:20 with a 4 s crossfade (`tools/build_ambience.py`) → `mus_dancefloor_l/r.wav` |

## Crowd noise (walla) and glasses

All from Freesound, each page checked to show **CC0 1.0** (public domain, no attribution required; credited here anyway). Downloaded as Freesound's HQ previews. Since 2026-11-29 `tools/build_ambience.py` builds eight 5:00 loops (`amb_walla_01..08`), each from 11 high-passed layers drawn from all nine crowd recordings below: forward layers are granular-shuffled (180-450 ms grains reordered within ±1.5 s) and alternate layers time-reversed, all pitch-shifted ±4 %, so no word stays intelligible; slow ±3 dB swells, plus bursts of laughter, an occasional cheer, glass clinks and, in half the loops, one dropped glass.

| Freesound ID | Title | Author | URL | Used for |
| --- | --- | --- | --- | --- |
| 661686 | Ambience_Bar_No_Music.wav | Dokuta_Gerovv | https://freesound.org/s/661686/ | walla |
| 543913 | bar chatter | SoundsExciting | https://freesound.org/s/543913/ | walla |
| 478140 | crowd - bar 2 | canucklovingbrit | https://freesound.org/s/478140/ | walla |
| 478139 | crowd - bar 1 | canucklovingbrit | https://freesound.org/s/478139/ | walla |
| 445791 | Restaurant ambience V2.WAV | DDT197 | https://freesound.org/s/445791/ | walla |
| 325195 | Drinking Glasses contact (Clink) | EpicWizard | https://freesound.org/s/325195/ | glass clinks in the walla |
| 349691 | clink glasses.wav | Mikes-MultiMedia | https://freesound.org/s/349691/ | glass clinks in the walla |
| 647343 | Loud party, drunk crowd.wav | ProxValor | https://freesound.org/s/647343/ | walla (added 2026-11-29) |
| 629892 | crowd medium int restaurant bar pub busy active heavy tone walla loud | kyles | https://freesound.org/s/629892/ | walla (added 2026-11-29) |
| 394290 | Bar Crowd in Belgrade | EpicWizard | https://freesound.org/s/394290/ | walla (added 2026-11-29) |
| 338101 | Bar restaurant closing, chatter, glasses, walla, medium adult murmur.wav | SpliceSound | https://freesound.org/s/338101/ | walla (added 2026-11-29) |
| 346688 | Crowd laughters & clap.wav | (deleted user 2104797) | https://freesound.org/s/346688/ | laughter bursts in the walla (added 2026-11-29) |
| 875592 | CROWDS-LAUGHTER_ShortLaughterHysterical | zoway.sound | https://freesound.org/s/875592/ | laughter bursts in the walla (added 2026-11-29) |
| 397434 | Crowd Cheer | FoolBoyMedia | https://freesound.org/s/397434/ | occasional cheer in the walla (added 2026-11-29) |
| 378321 | broken_glass.wav | 13F_Panska_Tlolkova_Matilda | https://freesound.org/s/378321/ | rare dropped glass in the walla (added 2026-11-29) |

The one-shots baked into the loops sit 7-13 dB under the crowd bed (measured by `tools/build_ambience.py`) and were hardly audible, so the same CC0 clips (346688, 875592 laughter; 397434 cheer; 325195, 349691 clinks; 378321 broken glass) are also cut into short variations by `tools/crowd_events.py` → `game/Assets/Resources/CrowdEvents/` and played as positional events by `CrowdEvents.cs`.

Room tone (`amb_roomtone.wav`) is synthesised (filtered noise + mains hum), no third-party source.

## Textures (ambientCG, CC0)

All from [ambientCG](https://ambientcg.com) by Lennart Demes, [CC0 1.0](https://docs.ambientcg.com/license/). Since 2026-11-29 the **2K JPG PBR sets** are used (`https://ambientcg.com/get?file=<ID>_2K-JPG.zip`): Color, NormalGL, Roughness and AmbientOcclusion (where the set has one) are kept in `art_source/Textures/`; `tools/prepare_pbr.py` keeps the real-world colours (only a mild brightness trim), packs 1 − roughness into the albedo alpha as smoothness and writes them to `game/Assets/Art/Textures/` (2048 px for floor, walls, bar and dance room; 1024 px for furniture). The earlier 512 px graded colour maps are kept in `art_source/Textures_512/`. Same asset IDs as before:

| ambientCG asset | URL | Used as |
| --- | --- | --- |
| WoodFloor041 | https://ambientcg.com/view?id=WoodFloor041 | lounge floor |
| Wood049 | https://ambientcg.com/view?id=Wood049 | bar counter, tables, coat check |
| Fabric026 | https://ambientcg.com/view?id=Fabric026 | booth / stool upholstery |
| Leather026 | https://ambientcg.com/view?id=Leather026 | case board, fire-exit door |
| Bricks059 | https://ambientcg.com/view?id=Bricks059 | back and bar walls |
| Plaster001 | https://ambientcg.com/view?id=Plaster001 | other lounge walls |
| Concrete034 | https://ambientcg.com/view?id=Concrete034 | dance-room walls |
| Tiles074 | https://ambientcg.com/view?id=Tiles074 | dance floor (tinted magenta) |
| Carpet012 | https://ambientcg.com/view?id=Carpet012 | entrance rug |

## Characters (Kenney, CC0)

[Topdown Shooter pack](https://kenney.nl/assets/top-down-shooter) by Kenney (www.kenney.nl), [CC0 1.0](http://creativecommons.org/publicdomain/zero/1.0/), downloaded from the OpenGameArt mirror https://opengameart.org/content/topdown-shooter. "Stand" sprites only (idle, no animation): Man Brown (Wes), Man Blue (Theo), Man Old (Frank), Hitman 1 (Dre), Survivor 1 (player), and Woman Green recoloured four ways (Mia red, June purple, Rosa black, Priya yellow) by `tools/prepare_art.py` → `art_source/Characters/`, copied unchanged to `game/Assets/Art/Characters/` by `tools/prepare_pbr.py`. The gray "empty crowd" figure (`filler.png`) is a silhouette of Man Brown made by `tools/prepare_pbr.py`. Credit to Kenney is optional; given in game anyway.

## Engine and audio middleware

| Component | Licence |
| --- | --- |
| Unity 2022.3.62f3 (Personal) | Unity Terms of Service; shows the Unity splash screen |
| Steam Audio 4.6.1 Unity plugin, Valve | Apache 2.0 (`game/Assets/Plugins/SteamAudio`, THIRDPARTY.md in the release zip) |
| Fonts (UI) | **IBM Plex Mono** (Regular, SemiBold) and **IBM Plex Sans** (Regular), © IBM Corp., [SIL Open Font License 1.1](https://openfontlicense.org) (licence text in `game/Assets/Resources/Fonts/OFL.txt`). From https://github.com/google/fonts/tree/main/ofl/ibmplexmono and https://github.com/IBM/plex (packages/plex-sans). Bundled so the UI looks the same on Windows and Mac. **(in game)** credited on the solved screen. |
| Fonts (world labels) | Unity built-in LegacyRuntime (Arial) for the BAR / FIRE EXIT / CASE BOARD labels in the room |
