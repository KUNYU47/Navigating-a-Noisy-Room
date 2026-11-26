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

All from Freesound, each page checked to show **CC0 1.0** (public domain, no attribution required; credited here anyway). Downloaded as Freesound's HQ previews. In `tools/build_ambience.py` they are high-passed, layered six deep at random offsets, alternate layers time-reversed and pitch-shifted ±4 % so no word stays intelligible, then looped to 5:00.

| Freesound ID | Title | Author | URL | Used for |
| --- | --- | --- | --- | --- |
| 661686 | Ambience_Bar_No_Music.wav | Dokuta_Gerovv | https://freesound.org/s/661686/ | walla |
| 543913 | bar chatter | SoundsExciting | https://freesound.org/s/543913/ | walla |
| 478140 | crowd - bar 2 | canucklovingbrit | https://freesound.org/s/478140/ | walla |
| 478139 | crowd - bar 1 | canucklovingbrit | https://freesound.org/s/478139/ | walla |
| 445791 | Restaurant ambience V2.WAV | DDT197 | https://freesound.org/s/445791/ | walla |
| 325195 | Drinking Glasses contact (Clink) | EpicWizard | https://freesound.org/s/325195/ | glass clinks in the walla |
| 349691 | clink glasses.wav | Mikes-MultiMedia | https://freesound.org/s/349691/ | glass clinks in the walla |

Room tone (`amb_roomtone.wav`) is synthesised (filtered noise + mains hum), no third-party source.

## Textures (ambientCG, CC0)

All from [ambientCG](https://ambientcg.com) by Lennart Demes, [CC0 1.0](https://docs.ambientcg.com/license/). The 1K colour maps are resized and colour-graded darker for the club by `tools/prepare_art.py` → `game/Assets/Art/Textures/`.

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

[Topdown Shooter pack](https://kenney.nl/assets/top-down-shooter) by Kenney (www.kenney.nl), [CC0 1.0](http://creativecommons.org/publicdomain/zero/1.0/), downloaded from the OpenGameArt mirror https://opengameart.org/content/topdown-shooter. "Stand" sprites only (idle, no animation): Man Brown (Wes), Man Blue (Theo), Man Old (Frank), Hitman 1 (Dre), Survivor 1 (player), and Woman Green recoloured four ways (Mia red, June purple, Rosa black, Priya yellow) by `tools/prepare_art.py` → `game/Assets/Art/Characters/`. Credit to Kenney is optional; given in game anyway.

## Engine and audio middleware

| Component | Licence |
| --- | --- |
| Unity 2022.3.62f3 (Personal) | Unity Terms of Service; shows the Unity splash screen |
| Steam Audio 4.6.1 Unity plugin, Valve | Apache 2.0 (`game/Assets/Plugins/SteamAudio`, THIRDPARTY.md in the release zip) |
| Fonts | Unity built-in LegacyRuntime (Arial) for labels and UI |
