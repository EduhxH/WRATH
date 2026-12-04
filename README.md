<p align="center">
  <img src="docs/images/wrath-logo.webp" alt="WRATH" width="640">
</p>

<h3 align="center">ADAPT OR DIE</h3>

<p align="center">
A fast, gory first-person shooter made in Unity 6 for a game jam.<br>
A devout human carries the Sword of Eden down the nine circles of hell to kill the nine fallen angels.
</p>

---

## Status

Playable prototype: **Circle I (Limbo)**, a boss arena against **THE FIRST FALLEN**, and **Act III: Run for Your Life**, a chase level.
Code and gameplay are in place. Most arena visuals are placeholders built from primitives. The first music and ambience files are in (see [Audio so far](#audio-so-far)), but only Act III plays them so far: the arena's audio system is still to do.

## Getting started (Windows, Linux, macOS)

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
5. Open `Assets/_Wrath/Scenes/WRATH_Demo_Arena.unity` and press **Play**, or use the menu **WRATH → Jogar Demo** (Play Demo). The main menu opens first. To go straight into the fight while testing, untick **Show Main Menu** on the `GameDirector` object.

The project has no Windows-only code: the importers and assets use portable paths, with the same letter case as on disk. So far it has only been run on Windows.

**Making a build:** File → Build Profiles → pick Windows/Linux/macOS → Build. The demo scene is already first in the scene list.

## Controls

| Action | Keyboard / mouse | Gamepad |
|---|---|---|
| Move / look | WASD (or arrows) / mouse | sticks |
| Jump (3 wall jumps) | Space | A |
| Dash (3 stamina charges, invulnerable) | Shift | LB |
| Slide (ground) / Slam (air) | Ctrl or C | B |
| Fire / strike | Left mouse | RT |
| Alt fire (sword: hold = thrust) | Right mouse | LT |
| Parry | F or middle mouse | RB |
| Switch weapon | 1-4 / mouse wheel | Y |
| Pause menu / back one level in menus | Esc | Start |
| Restart (paused, dead or at the end) | R | Select |
| Main menu (dead or at the end) | Esc | Start |
| Menus | mouse, arrows + Enter | D-pad + A (LB / RB switch settings tabs) |

## What is in the demo

- **Main menu:** it opens over the arena, with the camera slowly circling the room while the angel floats above the seal. Play flies the camera into the player's eyes.
  - **Look:** glass buttons with glowing crimson borders. They glow, grow and get a light sweep on focus, and their letters spread and ripple. The "WRATH" title uses fire-gradient letters that flicker and glitch. Screens fade in with staggered buttons, and the menus use a custom cursor.
  - **Living background:** the camera follows the mouse a little, and the angel looks at the cursor. Focusing a button makes the angel react: Play raises the sword, Saves calls the judgement, Settings spreads the wings, Exit folds them. Clicking the arena drops a pillar of light with lightning. Embers drift up through the room.
  - **Difficulty:** PILGRIM, PENITENT, DAMNED, WRATH. Each level scales damage taken, healing, and the angel's health, speed and Divine Judgement charge time.
  - **Saves:** 3 slots. They keep relics (a claimed relic is back on the sword at the start of the next run), best time, best rank, best style, runs, deaths and play time.
  - **Settings:** everything applies immediately and is saved.
    - Screen: resolution, window mode, V-Sync, FPS limit, FOV, render scale/pixels.
    - Lighting: brightness, bloom, shadows, fog, vignette.
    - Controls: mouse and gamepad sensitivity, invert Y.
    - Audio: volumes, stored for the future audio system.
    - Game: difficulty, screen shake, gore, subtitles.
  - **Pause menu:** Resume, Settings, Restart, Main Menu.
- **Sky:** an animated hell sky (`Shaders/HellSky.shader`). It has fire-lit clouds, a black eclipse with a burning corona, embers and lightning that lights the clouds and the arena. Strikes are frequent in the menu and rare during the fight.
- **HUD:**
  - Boss bar: a pixel-art frame drawn in code (`UI/BossBar.cs`). Phase 1 uses bone with a winged halo. When the halo cracks it turns into dark iron with horned skulls.
    - The bar is animated: it drops in and fills up, and blood flows inside it with a passing sheen.
    - Hits shake it and knock chips off, and the lost part drains slowly.
    - The skull eyes and gems pulse, and below 25% the bar beats like a heart.
    - When the boss dies, the frame cracks and falls.
  - Weapon corner: the current weapon appears bottom-right as a silhouette, like ULTRAKILL. It's a snapshot of its 3D model, so new weapons get an icon automatically.
  - Animated letters on the title messages and on the death screen.
- **Movement:** fast running, dash, slide, a slam with bounce and shockwave, wall jumps, momentum-keeping jumps and Quake-style air control.
- **Health:** enemy blood heals you when you are close, and parries heal too. Part of the damage you take is "hard damage", which blocks healing for a few seconds. Run from the fight and you don't heal: ADAPT OR DIE.
- **Weapons:**
  - **Sword of Eden:** a 3-hit combo; holding alt fire charges a thrust; strikes cut projectiles.
  - Shotgun, nailgun and rocket launcher (rocket jumps work).
- **Sword of Eden 3D model** (`Resources/Models/sword_of_eden.glb`):
  - It is loaded at runtime in any scene.
  - Its 9 relics (`Relic_1` near the guard up to `Relic_9`) light up one per circle.
  - Killing the demo boss lights `Relic_1`.
- **Parry:** sends projectiles back with aim assist and interrupts melee attacks.
- **Style ranks:** D DAMNED → C CRUEL → B BLASPHEMOUS → A APOSTATE → S SACRILEGIOUS → **W WRATH**. Switching weapons between kills gives the ADAPTED bonus.
- **Boss: THE FIRST FALLEN** (3500 HP, 2 phases). Low-poly model: `Resources/Models/fallen_angel.glb`, animated in code by `AngelVisual`.
  - **Phase 1 (ranged, hovering):**
    - *Golden Feather Rain*: glowing feather-blades fired in a fan or a spiral. They can be parried.
    - *Pillars of Light*: glowing circles fill on the floor, then a beam drops from the sky (chase, scatter and ring patterns).
    - *Celestial Dash*: it backs off, aims the sword (aim line), then charges in a straight line and leaves fire behind. Parry the end of the aim or the charge itself to stun it (GRACE REVOKED).
  - **Phase 2 (below 50%):** the halo cracks, gold turns crimson/violet and it lands to fight on foot.
    - *Flaming Blade Combo*: two horizontal cuts plus an overhead strike that sends a shockwave along the floor. Jump over it or step aside. Each wind-up can be parried.
    - *Halo Nova*: it folds its wings, rises and releases floor-level energy rings. Jump over them or dash through.
    - *Divine Judgement* (at 35% and 12%): it rises, turns invulnerable and charges an orb whose light casts the pillars' shadows. Stay in a shadow, or shatter the 4 crystals to cancel it and stun the angel (JUDGEMENT DENIED).
    - It still uses the phase 1 attacks, faster, and summons Husks at 25%.
  - **Testing:** in Play Mode, right-click the `FallenAngelBoss` component and pick `Testar: …` to force any attack, or jump to phase 2.
  - It speaks an unreadable language.
  - It drops the **Halo Fragment**, which enchants the sword: the 3rd combo hit fires a radiant wave.

## Act III: Run for Your Life

A night chase on a marble path that **builds itself while you run**, across a valley of giant ruins. The Corrupted Angel is always right behind you, and the path collapses into the chasm behind him. At the end stands a Greek temple with a door full of light: run through it to reach Act IV, *Up is Down*.

- **Play it:** the menu **WRATH → Criar Ato 3** (Build Act 3) builds `Scenes/WRATH_Act3_RunForYourLife.unity` and adds it to the build list. **WRATH → Jogar Ato 3** (Play Act 3) opens it and presses Play. With the scene in the build, the main menu gets an **ACT III** button.
- **How it plays:**
  - You run on your own. A/D switch between 3 lanes, Space jumps (and vaults over fallen columns), Shift dashes, Ctrl slides for speed, hold Q to look back.
  - The angel summons the obstacles out of the path itself: columns that topple across the lanes, holes that open in the floor, the floor rising like a step, columns rising from below. Each one warns you about 4 s ahead: the column wobbles, the slab shakes, the gold joints around it pulse.
  - The path assembles about 105 m ahead, inside the fog, so you watch it being built in the distance, never in your face. The pressure comes from the angel: he keeps about 11 m behind you, swoops past your side every few seconds and closes in after every mistake.
  - No instant death: a hit (or a fall into a hole) slows you down and hurts you, and only a second hit soon after lets the angel catch you. Two seals are checkpoints (R restarts from the last one).
- **Look:** night with divine light. Starry sky, the moon behind you, silver fog and a near-monochrome image; gold shows up only on holy things (the joints of the assembling slabs, the warnings, the seals, the temple). Everything is generated in code, in the same PS1 style as the rest of the game.
- **Design and math:** [docs/ACT3_RUN_FOR_YOUR_LIFE.md](docs/ACT3_RUN_FOR_YOUR_LIFE.md) (in Portuguese) has the level flow, timings, obstacle patterns, rubber-band formulas, lighting and a map of the code.

## Protagonist knight (work in progress)

<p align="center">
  <img src="docs/images/knight_wip_turnaround.png" alt="Knight work in progress, four views" width="800"><br>
  <img src="docs/images/knight_wip_detail.png" alt="Knight helm close-up and texture atlas" width="800">
</p>

The knight is generated by code in `Tools/KnightGen/`, a .NET console app kept outside `Assets/` so Unity ignores it.
- **What it builds:**
  - low-poly rigid parts with pivots at the joints;
  - a 256×256 pixel-art texture;
  - a pose made with two-bone IK, holding the Sword of Eden in both hands.
- **Output:** `knight.glb` (full body) and `knight_arm_fp.glb` (the first-person arm; its origin is at the sword grip). Both are checked by reading them back with the game's own `.glb` importer.

- **Status: not approved and not in the game yet.** Feedback on this version: badly proportioned, not polished enough, and the texture still looks poor.
- **Target:** the ArtStation "Shotgun Knight" by Brian Van (artwork `8brzrx`) is the ideal.
  - Match its body proportions, symmetry, polygon layout and texture style as closely as possible.
  - That model has no license, so ours must stay our own mesh and texture, with no copied parts.
  - Keep the WRATH details: the Sword of Eden instead of the shotgun, the red Eden cross, the relic satchel.
- **Run it:** install the .NET SDK 11, then run `cd Tools/KnightGen` and `dotnet run -c Release -- out`. It writes the two `.glb` files, the texture atlas and preview renders to `out/`.
- **Next steps:**
  1. Rebuild the body with the reference's proportions and polygon flow.
  2. Repaint the texture closer to the reference.
  3. After approval: put `knight_arm_fp.glb` in `Assets/_Wrath/Resources/Models/` and attach it to the sword grip. Raise the sword's idle position so the hand shows on screen.

## Project layout

```
Assets/_Wrath/
  Scripts/      Core (input, damage, events, time, game flow), Player, Weapons, Combat,
                Enemies, Gore, Style, UI (HUD built in code), Quake (.mdl animation),
                Act3 (the chase level)
  Shaders/      HellSky (arena sky), TempleNight (Act III night sky)
  Editor/       WRATH menu: the arena and Act III builders, plus importers for .glb (glTF) and .mdl (Quake 1)
  Scenes/       WRATH_Demo_Arena.unity, WRATH_Act3_RunForYourLife.unity
  Resources/    Models/ (models loaded by the game), Audio/ (music, ambience)
                and WrathMaterials/ (generated)
  Generated/    environment materials, textures, meshes and post-processing (generated)
  ThirdParty/   LibreQuake models and palette (BSD-3)
ArtSource/music/  LMMS projects and the Python scripts that generate the music
docs/images/    README images
```

### Notes for the next developer

- **Editor menus:**
  - **WRATH → Criar Arena Demo** (Build Demo Arena) rebuilds the scene from code and **erases manual edits** to it. Put level changes in `WrathArenaBuilder.cs`, or make a new scene for hand-built levels.
  - **WRATH → Utilitários → Gerar Materiais em Resources** regenerates the materials.
- **Menus, settings and saves:**
  - The menus are built in code: `UI/WrathMenu.cs`, camera in `UI/MenuCamera.cs`.
  - `UI/UIKit.cs` holds the palette (bone, crimson, ember), the procedural glass sprites, the `GlowButton` and the `AnimatedText` letter effect. `AnimatedText` must sit before any `Outline`/`Shadow` on a text; `UIKit.Animate(text)` handles that.
  - `UI/HudArt.cs` draws the boss-bar frames pixel by pixel and makes the weapon icons.
  - `GameDirector` drives the flow: menu, run, pause, death and end.
  - Settings live in `Core/GameSettings.cs`. Call `GameSettings.Apply()` after changing them. They are stored in `<persistentDataPath>/settings.json`.
  - Difficulty multipliers are in `Difficulty`, in the same file.
  - Saves live in `Core/SaveSystem.cs`, stored as `<persistentDataPath>/saves/slot_N.json`. On Linux that is `~/.config/unity3d/<company>/<product>/`.
  - To add a setting: add a field to `GameSettings`, apply it in `Apply()`, then add a row in the matching `Build...Rows` method of `WrathMenu`.
- **Domain Reload is disabled** (Enter Play Mode settings). Static state must be reset in a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` method; see `GameEvents.cs`.
- **Code structure:**
  - Gameplay talks through `Core/GameEvents.cs` (damage, kills, parries, style, subtitles, boss, enchantments).
  - Weapons derive from `Weapons/Weapon.cs`.
  - Enemies use `EnemyHealth` plus `IDamageable`/`IParryable` from `Core/Damage.cs`.
  - New relics: add a factory to `SwordEnchantment.cs`, set its `circle` (0-8) and handle its `EnchantEffect` in `SwordOfEden.cs`.
- Code comments and Inspector tooltips are in Brazilian Portuguese.
- If you ever install the glTFast package, delete `Editor/GlbImporter.cs`: both claim the `.glb` extension.

## For the 3D artist

- **Units and orientation:** 1 unit = 1 metre. Export from Blender with the default **+Y Up**. The model's front must face Blender's Front view (Numpad 1).
- **Static models:** export `.glb` and embed the textures. The built-in importer turns each file into a prefab with URP materials. Textures get Point filtering (sharp pixels) by default.
- **Rigged or animated models:** export `.fbx`. The `.glb` importer does not read skeletons or animations.
- **Style:** low poly with small textures (64-512 px), in the spirit of Quake and the PS1.
- **Reference sizes:**
  - Player: 1.9 m tall, eyes at 1.65 m.
  - Husk: about 1.9 m.
  - The angel boss: about 4 m from hem to halo (feet at y = -2 in the model).
- **Sword:**
  - Overwrite `Assets/_Wrath/Resources/Models/sword_of_eden.glb`, keeping the same name, then press Play.
  - Model it standing up, blade pointing up.
  - Optional: add an Empty named `Grip` at the hand.
  - The relics must be named `Relic_1` … `Relic_9`.
- **Guns:** add an Empty named `Muzzle` at the barrel tip.
- **Blender source files:** keep `.blend` files **outside** `Assets/`, for example in `ArtSource/`. Unity cannot import `.blend` files on machines without Blender.
- **Models still needed:**
  1. The protagonist's first-person arms
  2. The Husk (rigged)
  3. The fallen angel. A low-poly version exists: `Resources/Models/fallen_angel.glb`, generated by `ArtSource/fallen_angel/build_fallen_angel.py` (Python 3 + numpy). To replace it, export a `.glb` with the same node names, all without rotation: `Pelvis`, `Spine`, `Head`, `Halo`, `HaloShard`, `Shoulder_L/R`, `Elbow_L/R`, `HandL/HandR`, `Sword` (blade along +Z in the bind pose, arms hanging down), `SwordBase`, `SwordTip`, `Wing_L/R` and `WingTip_L/R`. `Cape` (pivot at the shoulders) and `Tabard` (pivot at the belt) are optional: the code makes them sway with movement. The current model has about 12k flat-shaded triangles, with fingers, layered armour, a chain, folded and lined cloth, and about 190 feathers. The poses live in `AngelVisual.cs`. Keep the material names (`Angel_Gold`, `Angel_Glow`, …): the phase 2 recolour looks them up by name.
  4. The arena kit: floor, walls, pillars, seal, braziers
  5. The Halo Fragment pickup
  6. The team's own guns, to replace the LibreQuake ones

## For the sound designer

The arena is silent today (Act III has its own audio: `Scripts/Act3/ChaseAudio.cs` plays the industrial track and the thunder, and synthesizes its sound effects). A developer still has to add the audio system that loads clips by name. You can produce the files now:

- **Where:** `Assets/_Wrath/Resources/Audio/<category>/`. Categories: `player`, `weapons`, `enemies`, `boss`, `gore`, `ui`, `music`, `ambience`.
- **Names:** lowercase with underscores, no spaces or accents. Linux is case-sensitive. Number the variations: `husk_growl_01.wav`, `husk_growl_02.wav`.
- **Formats:**
  - Sound effects: `.wav`, 48 kHz, 16-bit. Mono for sounds in the world, stereo for UI.
  - Music and ambience: `.ogg`, stereo, with seamless loops.
- **Mixing:** no silence at the start of a file. Peaks at about -1 dBFS.
- **Gameplay cues need distinct sounds:** the Husk wind-up (its eyes glow: time to parry), the angel's dash aim line, the pillar-of-light circles, the halo nova charge and the Divine Judgement charge.
- **Sounds needed:**
  - **Movement:** footsteps, jump, land, wall jump, dash, slide (loop), slam impact.
  - **Player:** hurt, heal, death.
  - **Parry:** deflect, punch, stun.
  - **Sword:** 3 swings, flesh hits, projectile cut, thrust charge and release, radiant wave.
  - **Guns:** shotgun, nailgun and rocket shots, rocket flight loop, explosion.
  - **Husk:** growl, wind-up, lunge, death.
  - **Boss:** an unintelligible voice, feather volley, pillar of light (charge + strike), dash (aim + charge + fire trail), sword swings and shockwave, halo nova, Divine Judgement (charge, crystals shattering, blast), summon, teleport, the phase change ("THE HALO CRACKS"), death.
  - **Gore:** blood spray, gib burst and bounce.
  - **UI:** hitmarker, kill, style rank up, ADAPTED, title cards, pause, death screen.
  - **Music:** menu, boss phases 1 and 2, victory.
  - **Ambience:** Limbo ambience, fire crackle.
- **Licensing:** use only your own sounds or freely licensed ones (CC0, BSD…), and list any third-party sound in the Credits below. LibreQuake has BSD-3 sounds you can use as placeholders.

### Audio so far

All tracks are original, in A minor, and loop seamlessly (16 bars, peaks at about -1 dBFS). They are first drafts: the team still has to pick which one goes where (menu, boss phases, victory). Sources and how to re-render them: `ArtSource/music/README.md`.

| File (`Assets/_Wrath/Resources/Audio/…`) | What it is | Length |
|---|---|---|
| `music/music_industrial.ogg` | Dark industrial techno, 128 BPM: distorted kick, rolling bass, metal clanks, eerie synth stabs. The main direction: it should scare, not make you dance. Candidate for combat or the boss. | 30 s |
| `music/music_epic.ogg` | Epic, 120 BPM: strings, pulsing bass, taiko-style drums, brass melody. | 32 s |
| `music/music_sad.ogg` | Slow sad ambient, 90 BPM: drone, organ chords, bell melody. Candidate for the menu or Limbo exploration. | 43 s |
| `ambience/thunder_near_01.ogg` | Close lightning strike: crack, then a rolling rumble. Synthesized. | 6 s |
| `ambience/thunder_far_01.ogg` | Distant thunder roll. Synthesized. | 7 s |

Planned: recorded pain groans layered into the climax of the industrial track (bars 9-16).

## Roadmap

- [ ] Audio system plus hooks for the sounds above
- [x] Load the angel model the way the sword is loaded (`Resources/Models/fallen_angel.glb`), posed from named nodes by `AngelVisual`
- [ ] Load the Husk model the same way
- [ ] Protagonist model and first-person arms
- [ ] PS1-style shader (vertex snapping) to finish the look
- [x] Main menu, difficulty, save slots and settings (screen, lighting, controls, audio, game)
- [x] Act III: Run for Your Life (chase level, ends at the door to Act IV)
- [ ] Circles II-IX: one level, fallen angel and relic each (`Bloodthirst` and `Wrathfire` are already coded)
- [ ] The three-headed final boss and the ending
- [ ] Set Product/Company name (Project Settings → Player): saves and settings are stored under them (today `DefaultCompany/My project`), so set it before players have saves. Also test Linux builds and choose a license for the project

## Working as a team

- Pull before you start (`git pull`) and commit small changes often.
- Always commit the `.meta` files together with their assets.
- Two people must never edit the same scene at the same time: Unity scenes merge badly.
- Big binaries (png, wav, ogg, fbx, blend…) go through Git LFS automatically; see `.gitattributes`.

## Credits

- **LibreQuake project:** viewmodel and gib models, palette (BSD-3-Clause). See `Assets/_Wrath/ThirdParty/LibreQuake/COPYING` and `ATTRIBUTION.txt`. Credit "LibreQuake project" in the game. Their GPL QuakeC code was not used.
- **Music and thunder:** made by the team in LMMS and with Python scripts (`ArtSource/music/`). The drum and percussion one-shots come from the sample library bundled with LMMS; check their license before a public release.
- **Inspirations:** ULTRAKILL and Quake. No ULTRAKILL code or assets are used: the decompiled source was deliberately left out (copyright). Game mechanics are not copyrightable, so everything was reimplemented from scratch.
