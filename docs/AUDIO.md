# WRATH: audio guide

[← Back to the README](../README.md)

## For the sound designer

Music plays through `MusicPlayer` (it loads tracks from `Resources/Audio/music/` by name) and sound effects through `Sfx` (`Scripts/Core/Sfx.cs`). In Acts 1-2 the menu track plays on the title and in the lobby, the fight track in the arena, and the music fades out while the floor collapses (`Level12Flow`).

The Mirror Water transition borrows existing sounds for now: `player/heartbeat_loop` while you look at the reflection, `boss/angel_voice` when its eyes light up, `gore/blood_spray` and `player/land` when the hand breaks the water, `player/parry_punch` on the grab, `boss/angel_teleport` on the pull and `player/jump` when you surface in Act 2. Dedicated sounds would fit better: water breaking, a wet grab, an underwater rush. To use new files, change the keys in `MirrorWaterTransition.Run`.

The sword's air combo also borrows sounds: `weapons/sword_swing_03` pitched down for the launcher and the aerial slam, `weapons/sword_thrust_release` pitched up when the launcher connects, `enemies/husk_growl` pitched up when a Husk is launched, `weapons/sword_hit_flesh` on the downward cut and `player/slam_impact` (3D) when the enemy hits the ground. Dedicated sounds would fit better: a launcher whoosh, a downward cut, flesh hitting stone. The keys are in `AerialCombat.cs`, `SwordOfEden.cs` (`StartLauncher`, `PlayHelmBreaker`), `HuskEnemy.OnLaunched` and `JuggleBody.SpikeImpact`.

Act 3 has its own audio on top of that: `Scripts/Act3/ChaseAudio.cs` plays the industrial track and the thunder, and `ChaseSynth.cs` gives the chase sound effects (stone, wind, the angel's scream).

The death screen synthesizes its own audio (`Scripts/Core/DeathSynth.cs`): the "Embers" loop (D minor, 72 BPM, 8 bars: organ chords, bass, a music-box melody with echo and a low bell every 2 bars), the per-letter voice blips, and the crack, shatter and re-ignite effects. It plays `ui/ui_death_screen` at the cut to black. Everything is rendered on a worker thread when a level opens. To use recorded files instead, return your `AudioClip` from `DeathSynth.Get`, `Voice` or `MusicClip`.

Act 4 and the epilogue synthesize all their sounds in code (`Scripts/Act4/AbyssSynth.cs`): the blocks and their glass chimes, the colossus, its attacks, the sword and the black hole, and in the valley the stream, the breeze and three birdcalls (played by `Scripts/Epilogue/EpilogueAmbience.cs`). The epilogue has no music. To use recorded sounds instead, return your `AudioClip` from `AbyssSynth.Get`, `Chime` or the loop properties.

**Recorded sounds for Acts 3 and 4.** `ChaseSynth` and `AbyssSynth` first look for a file in `Resources/Audio/act3/`, `act4/` or `epilogue/`, named after the sound in lower case with a variation number (`act3/rumble_01`, `act4/scrape_01..04`, `act4/wind_loop_01`, `epilogue/bird_01..03`; see `Scripts/Core/RecordedClips.cs`). Only when there is no file do they synthesize it. 37 files are CC0 recordings made by `ArtSource/sfx/import_recorded.py`, as loud as the synthesized sounds they replace (`ArtSource/sfx/synth_loudness.json`). Still synthesized on purpose: the tonal ones (Act 3 ring, swell, choir and slide; Act 4 chimes, stab, geyser, glare, whistle, reveal, implode, hum, beam and drone). To change a sound, drop a file with its name in the folder.

- **Where:** `Assets/_Wrath/Resources/Audio/<category>/`. Categories: `player`, `weapons`, `enemies`, `boss`, `gore`, `ui`, `music`, `ambience`.
- **Names:** lowercase with underscores, no spaces or accents. Linux is case-sensitive. Number the variations: `husk_growl_01.wav`, `husk_growl_02.wav`.
- **Formats:**
  - Sound effects: `.wav`, 48 kHz, 16-bit. Mono for sounds in the world, stereo for UI.
  - Music and ambience: `.ogg`, stereo, with seamless loops.
- **Mixing:** no silence at the start of a file. Peaks at about -1 dBFS. Balance the effects in the `Mix` table at the top of `Sfx.cs` (one volume per sound), not in each call.
- **Replacing a sound:** overwrite the file and keep the name and its `.meta`. For more variations add `_02`, `_03`…: the game picks one at random, never the same one twice in a row.
- **Playing a sound from code:** `Sfx.Play("enemies/husk_growl", position)` in the world, `Sfx.Play2D("ui/ui_kill")` for the player and the UI. A full name (`weapons/sword_swing_02`) plays that exact variation. Options:
  - `follow`: the sound moves with an object.
  - `loop`: keep the returned handle and stop it with `Sfx.Stop(handle)`.
  - `fitTo`: skip the start so the sound ends exactly N seconds later.
  - `maxInstances` and `minInterval`: limit how many copies of one sound play at once, and how often it restarts.
  - `Sfx.Attach(gameObject, key)`: a looping 3D sound on an object, removed with it (braziers, rockets).
- **Pause:** game sounds freeze; UI, ambience, thunder and music keep playing.
- **Limiter:** `MasterLimiter` sits on the AudioListener and keeps the whole mix under -1 dBFS. When many sounds stack, it ducks for ~150 ms instead of clipping. It adds itself in every scene.
- **Act 3:** `ChaseAudio` plays its own footsteps, heartbeat and slide, so `PlayerAudio` mutes those three there.
- **Echo:** `GameAudio` covers the arena with an `AudioReverbZone` (StoneCorridor preset). UI, ambience, music and the heartbeat stay dry. To try another preset, change it live on the `Arena Reverb` object during Play.
- **Changing a playing sound:** `Sfx.Set(handle, volume, pitch)` (the heartbeat gets louder and faster as health drops).
- **Gameplay cues grow and end exactly on the hit** (`fitTo`): the Husk wind-up (its eyes glow: time to parry), the angel's dash aim line, the mark under each pillar of light, the halo nova charge and the Divine Judgement charge. The judgement file is 11 s long: the game skips its start, so it ends on the detonation at every difficulty.
- **Licensing:** use only your own sounds or freely licensed ones (CC0, BSD…), and list any third-party sound in the Credits in the README. LibreQuake has BSD-3 sounds you can use as placeholders.

## Sound effects in the game

91 files. The core ones are real recordings; the rest are synthesized in Python:
- **Recorded (54 files):** movement, pain, weapons, impacts, the Husk, gore, hitmarker and kill. They are CC0 sounds from Freesound, trimmed and leveled by `ArtSource/sfx/import_recorded.py`. Sources and authors are in `ArtSource/sfx/CREDITS.md`.
- **Synthesized:** the angel, the cues that must end exactly on the hit (wind-up, charges), the heartbeat, the slide and rocket loops, UI stingers and ambience. They come from `ArtSource/sfx/make_game_sfx.py` (numpy + scipy), which skips the recorded names unless you pass `--synth-all`.

- `python3 make_game_sfx.py` rebuilds all of them.
- `python3 make_game_sfx.py shotgun` rebuilds only the names that contain "shotgun".
- `preview.wav` (not committed) plays every sound in a row.

| Folder (`Resources/Audio/…`) | Sounds (×N = variations) | Played by |
|---|---|---|
| `player/` | `footstep` ×4, `jump`, `land`, `wall_jump`, `dash`, `slide_loop`, `slam_impact`, `hurt` ×3, `heal`, `death`, `heartbeat_loop`, `parry_deflect`, `parry_punch`, `parry_stun` | `PlayerAudio` (steps follow the weapon bob; heavy landing above 10 m/s; heal only when enough blood healing adds up; heartbeat below 30% health), `PlayerParry` |
| `weapons/` | `sword_swing` ×3, `sword_hit_flesh` ×3, `sword_cut_projectile`, `sword_thrust_charge`, `sword_thrust_release`, `sword_radiant_wave`, `shotgun_fire`, `nailgun_fire` ×3, `rocket_fire`, `rocket_flight_loop`, `explosion` ×2, `impact_stone` ×4, `impact_flesh` ×3, `sword_draw`, `shotgun_draw`, `nailgun_draw`, `rocket_draw` | `SwordOfEden`, `GunWeapon` (`weapons/<weaponId>_fire`, or its `fireSound` field), `Projectile`, `Explosion`, `ImpactAudio` (in `Combat/Effects.cs`: shots on walls, enemies and crystals), `PlayerWeapons` (`weapons/<weaponId>_draw` when you switch) |
| `enemies/` | `husk_growl` ×2, `husk_windup`, `husk_lunge`, `husk_death` ×2 | `HuskEnemy` |
| `boss/` | `angel_voice` ×3, `angel_feather_volley`, `angel_pillar_charge`, `angel_pillar_mark`, `angel_pillar_strike`, `angel_dash_charge`, `angel_dash_aim`, `angel_dash_fire`, `angel_sword_swing` ×2, `angel_shockwave`, `angel_halo_nova_charge`, `angel_halo_nova`, `angel_judgement_charge`, `angel_judgement_shatter`, `angel_judgement_blast`, `angel_summon`, `angel_teleport`, `angel_halo_cracks`, `angel_death` | `FallenAngelBoss`, `JudgementPillar`, `JudgementCrystal` |
| `gore/` | `blood_spray` ×2, `gib_burst`, `gib_bounce` ×3 | `GoreSystem`, `Gib` |
| `ui/` | `ui_hitmarker`, `ui_kill`, `ui_rank_up`, `ui_adapted`, `ui_title_card`, `ui_pause`, `ui_death_screen` | `GameAudio` (created by `GameDirector`), `StyleMeter`, `GameDirector`, `DeathScreen` (`ui_death_screen` at the cut to black), the EFFECTS slider |
| `ambience/` | `limbo_ambience` (loop), `fire_crackle` (loop, on every brazier), `thunder_near`, `thunder_far` | `GameAudio`, `HellSky` (thunder after each lightning flash) |

## Voice lines

- **Subtitles are synced to the recordings:** `VoiceLines.Timing` holds, for every line, the second each phrase starts in its `.ogg` (taken from the word timings in `ArtSource/voice/takes/*.words.json`); `VoiceCueRunner` swaps the subtitle phrase by phrase. If you change a line's text or its cut, regenerate the table.

The guide light (Act 1-2) and the fallen angel (Acts 3-4) speak in English, with subtitles. `VoiceLines.Say("guide_wake")` (`Scripts/Core/VoiceLines.cs`) plays `Resources/Audio/voice/<key>.ogg` in 2D, cuts the line before it and shows the subtitle (in the WrathHUD, or in its own overlay in Act 3); the subtitle text of every line is in the table at the top of `VoiceLines.cs`.

While a line plays, everything else ducks so the voice is clear: `VoiceLines.Duck` (1 normally, `DuckLevel` = 0.2 while someone speaks, down in 0.15 s, back in 0.9 s) multiplies `Sfx` (all but `voice/`), `MusicPlayer`, `ChaseAudio` (Act 3) and `AbyssAudio` (Act 4). New audio code should multiply its volume by `VoiceLines.Duck` too.

- **Guide** (`GuideVoice`, `Level12Flow`, `ServantsTrial`, the goblins): Act 1 walk lines (wake, stay close / this way, relics, blade, well, breathe); Act 2 fight hints (servants, seal broken, thurifer, "Watch closely, pilgrim... the golem awakens", chain, unbound, and "Their blood will heal you" at low health, once a minute); "There it is. A fallen one" when the angel descends after the servants. The angel waits for the guide to finish. A gentle, kind woman's voice with a faint shimmer and a cathedral echo. The fight hints (`takes/guide_combat.mp3`) use a new Voice Design voice close to the original "WRATH Guide" (gone from the account), with the same guide effect.
- **Angel, Act 2** (`FallenAngelBoss.Speak` → `VoiceLines.SayTongue`): in Limbo it speaks the tongue of angels, an invented language recorded with the same voice (`tongue_*`: calm on arrival, furious at "REALITY SHATTERS", "THE HALO CRACKS", Divine Judgement and the summon). The subtitles stay Greek letters.
- **Angel, Act 3** (`Act3Director`): "Run, pilgrim" on landing (calm, then the titan), a taunt while it is right behind you, "Kneel!" on a stumble, "Up is down" at the inversion gate, "Rest" when it catches you, "Go, then" at the exit.
- **Angel, Act 4** (`Act4Director`, replaces the glossolalia): "Look at me" when it wakes, "I am the sky now" at the first checkpoint, "Can you not hear him laughing?" when the corridor flips, "You cling to me" when it lets go, "Off me, vermin!" when it lifts you to its face, "You blind me" on the impale, its last words before the black hole.

The voices were made with ElevenLabs (Voice Design voices "WRATH Guide" and "WRATH Angel"); the raw takes are in `ArtSource/voice/takes/`. `ArtSource/voice/make_voice_lines.py` cuts each line and gives it its sound: the angel turns into a titan (layers an octave and a fifth below, saturation, a 6.5 s hall, long echoes), with thunder, sub drops and the abyss rumble (`ArtSource/voice/beds/`) under it, like the approved demo. To change a line: generate a new take, update `LINES` in the script and the text in `VoiceLines.cs`, run the script.

## Audio so far

All tracks are original, in A minor (phase 2 in A Phrygian), and loop seamlessly (16 bars, peaks at about -1 dBFS). They are first drafts. `MusicPlayer` plays them like this, with a 1.5 s crossfade: menu → `music_sad`, intro and boss phase 1 → `music_industrial`, phase 2 → `music_wrath`, victory → `music_sad`. Pause lowers the music, death fades it out. Change the order in the track names at the top of `MusicPlayer.cs`. Sources and how to re-render them: `ArtSource/music/README.md`.

| File (`Assets/_Wrath/Resources/Audio/…`) | What it is | Length |
|---|---|---|
| `music/music_industrial.ogg` | Dark industrial techno, 128 BPM: distorted kick, rolling bass, metal clanks, eerie synth stabs. The main direction: it should scare, not make you dance. Candidate for combat or the boss. | 30 s |
| `music/music_wrath.ogg` | Phase 2, 140 BPM: it should scare you and make you want to keep hitting. A choir praying as if a god descends: it hums over a bass walking down A-G-F-E, then the full choir sings out (Am - Bb - Dm - E). Under it: a fast low piano, rare deep booms on the downbeat, timpani, taiko and a church organ. Sampled instruments (GeneralUser GS SoundFont). | 27 s |
| `music/music_epic.ogg` | "The Halo Breaks", Act IV from the Colossus waking to checkpoint 4 (then `music_wrath`), 132 BPM: the climb. Bars 1-8: the choir rises one step per bar over an A pedal, rising piano arpeggios; bars 9-16: the choir holds high (Am - F - Dm - Bb - Am - F - E), tubular bells, timpani, rare deep booms. Sampled instruments, `ArtSource/music/make_halo.py`. | 29 s |
| `music/music_act2.ogg` | Act 2 fight (phase 1, `MusicPlayer.fightTrack`), 140 BPM, crossfades into `music_wrath` for phase 2: low strings galloping, brass swells, men's choir shouts on the downbeats, taiko and toms; bars 9-16 horns take a slow theme over a shivering high piano. Sampled instruments, `ArtSource/music/make_act2.py`. | 27 s |
| `music/music_credits.ogg` | Epilogue and credits (`CreditsRoll`), 76 BPM, plays once: piano alone, then strings and a hummed choir, the full choir carries the theme, back to the piano, ends on A major with a bell. Sampled instruments, `ArtSource/music/make_credits.py`. | 2:46 |
| `music/music_sad.ogg` | Slow sad ambient, 90 BPM: drone, organ chords, bell melody. Candidate for the menu or Limbo exploration. | 43 s |
| `ambience/thunder_near_01.ogg` | Close lightning strike: crack, then a rolling rumble. Synthesized. | 6 s |
| `ambience/thunder_far_01.ogg` | Distant thunder roll. Synthesized. | 7 s |

Planned: recorded pain groans layered into the climax of the industrial track (bars 9-16).
