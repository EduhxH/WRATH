<p align="center">
  <img src="docs/images/wrath-logo.webp" alt="WRATH" width="720">
</p>

<h3 align="center"><i>Adapt or Die</i></h3>

<p align="center">
  A fast, gory first-person action game about one pilgrim, one holy sword and nine fallen angels.<br>
  Made in Unity 6 for a game jam by <b>Eduardo C</b>, <b>Filipe R</b> and <b>Valeri K</b>.
</p>

<p align="center">
  <a href="#the-game">The game</a> ·
  <a href="#the-journey">The journey</a> ·
  <a href="#how-it-plays">How it plays</a> ·
  <a href="#look-and-sound">Look and sound</a> ·
  <a href="#controls">Controls</a> ·
  <a href="#run-it">Run it</a> ·
  <a href="#under-the-hood">Under the hood</a> ·
  <a href="#credits">Credits</a>
</p>

---

## The game

A devout human walks into hell carrying the **Sword of Eden**, a relic with nine empty sockets. Nine angels have fallen, one for each circle of hell. To reach the bottom, the pilgrim must kill them one by one, and every fallen angel leaves a relic that wakes a new power in the sword.

WRATH is built around one rule: **adapt or die**.

- **You heal by fighting.** Enemy blood heals you when you are close, and parries heal too. Run from the fight and you stay hurt.
- **Every hit leaves a scar.** Part of the damage you take is *hard damage*, which blocks healing for a few seconds, so trading blows is never free.
- **Style is power.** Kills, parries, air combos and switching weapons between kills push your rank from **D**amned to **W**rath.

It moves like the fast shooters it grew from (ULTRAKILL, Quake) and fights with the sword play and showmanship of stylish action games (Devil May Cry): dash, slide, slam, wall-jump, launch an enemy into the air, keep it there with the sword, then finish it with a shotgun on the way down.

> **Status:** a playable vertical slice of the first circle, Limbo. Acts 1 to 3 are playable; Act 4 and the epilogue are built and compile, but have not been fully play-tested yet. There is no hand-made art yet: the world is generated in code, in a PS1 / PS2 style. Progress is tracked in the [development log](docs/DEVLOG.md).

## The journey

| | | |
|:---:|---|---|
| **I** | **The gate of hell** | Ruins lit by shafts of sunlight. A guide light, like Virgil leading Dante, takes you to a stone altar, where you claim the Sword of Eden and your guns. At the well, your reflection's hand bursts out of the water and pulls you under. |
| **II** | **Limbo: The First Fallen** | A sanctuary of columns, arches and waterfalls. The corrupted angel descends: feather blades, pillars of light, a celestial dash, volleys of corrupted light. Strike its halo, parry its blade. At half health it screams *reality shatters*, and the floor falls away. |
| **III** | **Run for Your Life** | You land on a night path of white marble that builds itself ahead of you while the angel tears it down behind you. Jump, slide and shoot your way through seals, lasers and meteors to a temple door full of light. |
| **IV** | **Up Is Down** | The world turns to ink and paper. The angel returns as the Seraph Colossus. Climb the spiral around it, survive its sweeps and slams, hold on while it turns the world upside down, then leap at its face and drive the sword into its forehead. |
| | **Epilogue** | A black hole swallows everything. You wake up in a quiet valley at sunset, with no weapons, while the credits roll. |

## How it plays

- **Movement:** fast running, a dash with invulnerability (three charges), slide, a slam that bounces and sends out a shockwave, three wall jumps, momentum-keeping jumps and Quake-style air control.
- **The Sword of Eden:** a three-hit combo, a charged thrust, and strikes that cut projectiles out of the air. Its **air combo** launches an enemy, keeps it floating with each hit and slams it into the ground.
- **Guns:** shotgun, nailgun and rocket launcher (rocket jumps work). Switch between them mid-fight for the *ADAPTED* bonus.
- **Parry:** send projectiles back, interrupt melee attacks and stun the angel. It heals you too.
- **Style ranks:** D *Damned* → C *Cruel* → B *Blasphemous* → A *Apostate* → S *Sacrilegious* → **W *Wrath***.
- **Bosses:** *The First Fallen* fights from the air with feather blades, pillars of light and a celestial dash you can parry, and its halo is a weak point (a second, grounded phase with the *Divine Judgement* is already built for a later act). The *Seraph Colossus* is a climbing fight that ends in a slow-motion leap and a sword buried in its forehead.
- **Death is part of the show:** the screen cuts to black, your soul appears as an ember, cracks and shatters, a voice speaks about what killed you, and you choose to rise again.
- **Four difficulties:** Pilgrim, Penitent, Damned and Wrath.
- **Saves and settings:** relics stay on the sword between runs; best time, rank and style are kept; screen, lighting, controls, audio and game options apply instantly.

Every feature in detail: [game guide](docs/GAME_GUIDE.md).

## Look and sound

- **A world built in code.** The ruins, the sanctuary, the marble path, the ink spiral and the valley are generated when a level opens, with procedural PS1-style textures. Each act has its own palette: teal water and stone in Limbo, night and divine gold in the chase, pure black and white in Act 4, a dithered PS2 sunset in the epilogue.
- **A comic-book interface.** Menus of black ink with stamped red headers over the world turned red and black, and a HUD of slanted bars, dark plates and chunky numbers: health, dash charges, relics, the style rank that fills as you fight and a boss bar that chips and bursts into shards.
- **Sound.** Recorded and synthesized effects, music made by the team plus two songs by other artists (see [Credits](#credits)), and voiced lines for the guide and the angel, which also speaks an invented tongue of angels. Acts 3 and 4, the epilogue and the death screen synthesize much of their own audio in code.

## Controls

| Action | Keyboard / mouse | Gamepad |
|---|---|---|
| Move / look | WASD (or arrows) / mouse | sticks |
| Jump (3 wall jumps) | Space | A |
| Dash (3 stamina charges, invulnerable) | Shift | LB |
| Slide (ground) / Slam (air) | Ctrl or C | B |
| Fire / strike | Left mouse | RT |
| Alt fire (sword: hold = thrust) | Right mouse | LT |
| Sword launcher (hold = rise with the enemy) | S + left mouse on the ground, or left mouse while sliding | stick back + RT, or RT while sliding |
| Sword aerial slam (near a launched enemy) | Ctrl / C in the air, or left mouse aiming down | B, or RT aiming down |
| Parry | F or middle mouse | RB |
| Act 4: hold to grab the black fur and climb, release to let go; on the ground with no fur near, slide (dash and parry are off there) | Shift | RB |
| Switch weapon | 1-4 / mouse wheel | Y |
| Pause menu / back one level in menus | Esc | Start |
| Restart (paused, dead or at the end) | R | Select |
| Title screen (dead or at the end) | Esc | Start |
| Menus | mouse, arrows + Enter | D-pad + A (LB / RB switch settings tabs) |

## Run it

1. Install **Git** and **Git LFS**.
   - Windows: [Git for Windows](https://git-scm.com/download/win) (it includes LFS).
   - Linux (Debian/Ubuntu): `sudo apt install git git-lfs`.
   - macOS: `brew install git git-lfs`.
2. Install **Unity Hub**, then editor version **6000.6.12f1**. The project was made with this exact version.
   - Linux: install the Hub from the [official guide](https://docs.unity3d.com/hub/manual/InstallHub.html#install-hub-linux).
   - Add the "Linux Build Support" and/or "Windows Build Support" modules only if you want to make builds.
3. Clone the repository. Do **not** use "Download ZIP": GitHub's ZIP leaves out the LFS files.
   ```bash
   git lfs install
   git clone https://github.com/EduhxH/WRATH.git
   ```
4. In Unity Hub, choose **Add → Add project from disk** and select the `WRATH` folder. The first import takes a few minutes, because Unity rebuilds `Library/` locally.
5. Open `Assets/Level1_2_Core/Scenes/Level1_2.unity` and press **Play**, or use the menu **WRATH → Jogar** (Play). The game opens on the title over the lobby. To go straight into the fight while testing, tick **Start In Arena** on the `Level12Flow` component of the `GameDirector` object.

The project has no Windows-only code: the importers and assets use portable paths, with the same letter case as on disk. So far it has only been run on Windows.

**Making a build:** File → Build Profiles → pick Windows/Linux/macOS → Build. `Level1_2` is first in the scene list (the title). The **WRATH → Criar Ato 3** and **Criar Ato 4** menus add the Act 3, Act 4 and epilogue scenes to the end of the list; `Level3_Stub` stays as the Act 3 test scene.

## Under the hood

- **Engine:** Unity **6000.6.12f1** with URP, the Input System and uGUI. Keyboard, mouse and gamepad.
- **Procedural by design:** levels, textures, menus, HUD art and many sounds are generated by C# at runtime, so the repository stays small and every part can be tweaked in code.
- **Custom shaders:** the hell sky, Act 3's night sky, Act 4's ink surfaces and black hole (accretion disk and lensing), and the epilogue's valley with a PS2 dither.
- **Importers:** the editor imports `.glb` (glTF) models and Quake 1 `.mdl` models with their animations.

| Document | What is in it |
|---|---|
| [Game guide](docs/GAME_GUIDE.md) | Every feature of the demo, act by act |
| [Developer guide](docs/DEVELOPERS.md) | Project layout, editor menus, code structure, performance rules, team workflow |
| [Art guide](docs/ART.md) | Model formats and sizes, models still needed, the protagonist knight (work in progress) |
| [Audio guide](docs/AUDIO.md) | How to add sounds, the list of sounds, voice lines, music |
| [Level integration](docs/INTEGRATION.md) | How the acts hand the player over to each other |
| [Act 3 design](docs/ACT3_RUN_FOR_YOUR_LIFE.md) · [Act 4 design](docs/ACT4_UP_IS_DOWN.md) · [Air combo](docs/AIR_COMBO.md) | Design documents (Acts 3 and 4 in Portuguese) |
| [The Servants](docs/ENEMIES_SERVANTS.md) | Act 2 goblin trial before the angel: waves, the three goblin enemies, stats (first version, not play-tested) |
| [Development log](docs/DEVLOG.md) | What changed, what is half done and what comes next |

## Roadmap

- [x] Music (menu, boss phases 1 and 2, victory)
- [x] Sound effects, played by `Sfx` (`Scripts/Core/Sfx.cs`)
- [x] Load the angel model the way the sword is loaded (`Resources/Models/fallen_angel.glb`), posed from named nodes by `AngelVisual`
- [ ] Load the Husk model the same way
- [ ] Protagonist model and first-person arms
- [ ] PS1-style shader (vertex snapping) to finish the look
- [x] Title screen, difficulty, saves and settings (screen, lighting, controls, audio, game)
- [x] Acts 1-2: lobby with weapon altar, Mirror Water transition, sanctuary arena, floor collapse into Act 3
- [x] Act 1 guide light, sword abilities panel, and the mirror reflection with the hand that pulls you under
- [x] Act 3: Run for Your Life (chase level, ends at the door of light to Act 4)
- [ ] Dedicated sounds for the Mirror Water transition (see the [audio guide](docs/AUDIO.md))
- [x] Act 4: Up is Down (ink-and-paper spiral, the Seraph Colossus climb and impale, the black-hole ending); compiles, not play-tested yet
- [x] Epilogue: wake up in a valley at sunset and walk while the credits roll
- [ ] Hand-made art for the lobby and the sanctuary (the procedural textures and geometry stand in for now)
- [ ] Circles II-IX: one level, fallen angel and relic each (`Bloodthirst` and `Wrathfire` are already coded)
- [ ] The three-headed final boss and the ending
- [ ] Set Product/Company name (Project Settings → Player): saves and settings are stored under them (today `DefaultCompany/My project`), so set it before players have saves. Also test Linux builds and choose a license for the project

## Credits

**WRATH** is made by **Eduardo C**, **Filipe R** and **Valeri K**.

- **Fonts:** [Bebas Neue](https://fonts.google.com/specimen/Bebas+Neue) by Dharma Type and [Barlow](https://github.com/jpt/barlow) by The Barlow Project Authors, under the SIL Open Font License 1.1 (licence texts in `Assets/_Wrath/Resources/Fonts/Licenses`). The **Cloister Black** font by Dieter Steffmann (1001Fonts Free For Commercial Use licence) is still in the repository but no longer used.
- **LibreQuake project:** viewmodel and gib models, palette (BSD-3-Clause). See `Assets/_Wrath/ThirdParty/LibreQuake/COPYING` and `ATTRIBUTION.txt`. Credit "LibreQuake project" in the game. Their GPL QuakeC code was not used.
- **Music:** all made by the team: the LMMS tracks and thunder with Python scripts, and the sampled tracks (Wrath, The Halo Breaks, the Act 2 fight and the credits) written as MIDI in Python and played by FluidSynth (`ArtSource/music/`). The drum and percussion one-shots in the LMMS tracks come from the sample library bundled with LMMS; check their license before a public release.
- **Sound effects:** the core ones are CC0 recordings from [Freesound](https://freesound.org); the list of files and authors is in `ArtSource/sfx/CREDITS.md`. The rest are synthesized by the team in Python (`ArtSource/sfx/`).
- **Voices:** generated with [ElevenLabs](https://elevenlabs.io) (voices designed for the game); processed by the team (`ArtSource/voice/`). Check ElevenLabs' terms for the plan used before a commercial release.
- **Sampled music instruments:** [GeneralUser GS](https://github.com/mrbumpy409/GeneralUser-GS) SoundFont by S. Christian Collins (free; its license allows use in any music, commercial included).
- **Inspirations:** ULTRAKILL, Quake, Devil May Cry (the air combo and the look of the menus) and Borderlands (the look of the HUD). No code or assets from those games are used: the decompiled source was deliberately left out (copyright). Game mechanics are not copyrightable, so everything was reimplemented from scratch.
