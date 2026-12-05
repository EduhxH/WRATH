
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

Playable prototype of **Acts 1, 2 and 3**, with **Act 4: Up is Down** and the ending compiled but not play-tested yet: the lobby at the gate of hell, the first arena against the corrupted angel, **THE FIRST FALLEN**, and **Act 3: Run for Your Life**. When the angel loses its first health bar, the floor breaks and the player falls into Act 3: a chase on a night marble path that builds itself ahead of you and collapses behind the angel, up to a temple whose door of light leads to Act 4: a black-and-white ink-and-paper spiral around the Seraph Colossus, which you climb to drive the sword into its forehead. Its death opens a black hole, and the game ends in a quiet valley at sunset while the credits roll. How the levels connect: [docs/INTEGRATION.md](docs/INTEGRATION.md). Act 3 design: [docs/ACT3_RUN_FOR_YOUR_LIFE.md](docs/ACT3_RUN_FOR_YOUR_LIFE.md). Act 4 and ending design: [docs/ACT4_UP_IS_DOWN.md](docs/ACT4_UP_IS_DOWN.md). Where the work stands: [Development log](#development-log).
Code and gameplay are in place. Acts 1 to 4 and the epilogue are built in code with procedural PS1-style textures (no hand-made art yet); the weapons and the angel use the team's models. Music and sound effects are in: the music plays through `Scripts/Core/MusicPlayer.cs` and the effects through `Scripts/Core/Sfx.cs` (see [For the sound designer](#for-the-sound-designer)). Act 3 also synthesizes its own chase sounds (`Scripts/Act3/ChaseAudio.cs`), and Act 4 and the epilogue synthesize theirs (`Scripts/Act4/AbyssSynth.cs`).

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
5. Open `Assets/Level1_2_Core/Scenes/Level1_2.unity` and press **Play**, or use the menu **WRATH → Jogar** (Play). The game opens on the title over the lobby. To go straight into the fight while testing, tick **Start In Arena** on the `Level12Flow` component of the `GameDirector` object.

The project has no Windows-only code: the importers and assets use portable paths, with the same letter case as on disk. So far it has only been run on Windows.

**Making a build:** File → Build Profiles → pick Windows/Linux/macOS → Build. `Level1_2` is first in the scene list (the title). The **WRATH → Criar Ato 3** and **Criar Ato 4** menus add the Act 3, Act 4 and epilogue scenes to the end of the list; `Level3_Stub` stays as the Act 3 test scene.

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

## What is in the demo

- **Title menu:** the game opens in the lobby, seen from the high walkway with dust in the air. A dark vertical banner on the left holds the official WRATH logo (`Resources/UI/WrathLogo.png`, made from `docs/images/wrath-logo.webp`), the "Adapt or Die" tagline and a plain text menu: **Play / Settings / Quit**. Play flies the camera into the player's eyes and the game starts. Esc on the title also opens the settings.
  - **Font:** the whole game uses the blackletter font **Cloister Black** (`Resources/Fonts/CloisterBlack.ttf`). Blackletter is unreadable in ALL CAPS, so `GothicText` turns upper-case words into title case ("TITLE SCREEN" → "Title Screen", "ADAPT OR DIE" → "Adapt or Die"). Acronyms (WASD, LB, ESC...), Roman numerals and single letters stay as they are. Without the font file the game falls back to Unity's default font and the original casing.
    - **Get the font:** the `.ttf` is not in the repository (its licence lets the game embed it, but not publish the file, and this repository is public). Download Cloister Black from [1001 Fonts](https://www.1001fonts.com/cloister-black-font.html) and save it as `Assets/_Wrath/Resources/Fonts/CloisterBlack.ttf`; git ignores that folder. Builds made with the file in place include it.
  - **Look** (`UI/WrathMenu.cs`, art in `UI/GothicArt.cs`): the gothic style of the HUD. The same banner frames every menu (title, settings, pause): worn charcoal, iron edges with a bronze inlay, a crimson rim and embers drifting up inside; it slides in when a menu opens. The logo drops in large and settles with a red flash, then breathes. Screen titles come in like a mission title: spread-out letters close in with a white flash. Menu items slash in from the right, one letter at a time. On focus, a metal plate grows behind the item, with the red gem on its left end, a blade tip on its right and a crimson glow, and the letters spread and brighten. Dividers are a thin metal tube with the gem. The menus use a custom cursor.
  - **Difficulty** (Settings → Game): PILGRIM, PENITENT, DAMNED, WRATH. Each level scales damage taken, healing, and the angel's health, speed and Divine Judgement charge time.
  - **Saves:** the save keeps relics (a claimed relic is back on the sword at the start of the next run), best time, best rank, best style, runs, deaths and play time. `SaveSystem` still has 3 slots, but the menu no longer has a slot screen, so the game uses the active slot (slot 1 by default).
  - **Settings:** the banner holds the tabs (moving over a tab shows it), Reset Defaults and Back; the options sit in an iron-framed panel to the right, each row in a dark slot with a glass value bar. Everything applies immediately and is saved.
    - Screen: resolution, window mode, V-Sync, FPS limit, FOV, render scale/pixels.
    - Lighting: brightness, bloom, shadows, fog, vignette.
    - Controls: mouse and gamepad sensitivity, invert Y.
    - Audio: volumes, stored for the future audio system.
    - Game: difficulty, screen shake, gore, subtitles.
  - **Pause menu:** the banner with "Paused" and Resume, Settings, Restart, Title Screen; the frozen game stays visible on the right.
- **The acts** are built in code when the scene opens: `LobbyBuilder.cs` (Act 1) and `SanctuaryBuilder.cs` (Act 2), with the kit in `Level1_2_Core/Scripts/Kit/`:
  - `ProcTex.cs` draws the textures (ashlar, flagstones, mossy stone, bark, carved bands, veined marble, glazed tiles, water, waterfall, leaves, grass, vines, banners, feathers);
  - `LevelKit.cs` builds world-scale UV boxes and cylinders (so textures never stretch), fluted columns, real round arches and archivolts, two-sided plants, light shafts, particles and lights.
  - `Level12World.cs` holds each area's atmosphere (fog, ambient light, sun colour and direction) and the triggers. The flow is in `Level12Flow.cs`.
  - **Act 1, the lobby** (ruins at the gate of hell), also the tutorial:
    - a stone hall with a mossy plinth, a carved cornice and pilasters. The slab ceiling on stone beams has caved in over the tree and over the altar: sunlight comes through the holes as **light shafts** and lights patches of the floor;
    - three arched windows with iron bars on the west wall, bright outside;
    - six drum-built pillars with carved capitals; one is broken, with its drums and capital lying on the floor;
    - a **guide light** (`GuideWisp.cs`), a will-o'-the-wisp like Virgil leading Dante, flies ahead of you: first to the altar, then to the well. It moves only while you are within 8 m, waits and pulses brighter when you fall behind, circles the goal when it gets there, and dives into the well when the transition starts;
    - you start **unarmed**. The **stone altar** at the end of the high walkway (with real stairs) glows between two braziers: walk up to it to take the Sword of Eden and the guns;
    - taking the sword opens the **sword abilities panel** (`SwordTutorial.cs`) on the left: M1/RT slash (3-hit combo), M2/LT stab, hold M2/LT thrust, F/RB parry. A move's row lights up and gets a mark the first time you use it. The panel closes 1.6 s after you have used all four, after 20 s, or when you step into the water;
    - three **kneeling penitent statues** bleed and burst like enemies (shooting tutorial);
    - taking the weapons lights up the **octagonal well** at the foot of the dry tree in the middle (its roots climb over the rim, its branches go up through the hole in the ceiling) and sparks start to rise from it;
    - torn banners, ivy, hanging vines, grass, dead leaves, puddles, rubble, fallen slabs, dust in the air and leaves falling through the hole.
  - **Mirror Water transition** (about 5 s, `MirrorWaterTransition.cs`): step into the well's water.
    - You kneel at the rim and look down. The water turns into a mirror and you see your reflection: a knight leaning over the well, framed by the tree and the hole in the ceiling, while a heartbeat plays.
    - The reflection's eyes light up red and it reaches up toward you. A pale hand bursts out of the water with a splash and a ring wave, rises in front of your eyes and closes over the camera.
    - It pulls you under: the camera turns 180°, the sound is muffled (low-pass filter), the screen goes teal with bubbles, then a white-cyan flash covers it. You burst up out of the pool of Act 2 with a splash and drops running down the screen.
  - **Act 2, the sanctuary** (the angel's arena):
    - glazed tiles with a dark marble band and a light marble surround, a shallow pool with a curb and urns;
    - 8 fluted columns (cover) with bases and capitals; between them, round arches with archivolts and keystones; above, an entablature with a carved frieze, a cornice and 8 cherub statues;
    - a two-layer animated waterfall all around (it is also the wall), with mist, splashes and a water channel at its base; teal mist overhead and floating sparks; a reflection probe makes the tiles shine.
    - "CIRCLE I / LIMBO" shows and the angel descends. The fight timer starts here.
  - **Floor collapse → Act 3** (`FloorCollapse.cs`): at 50% the angel screams ("REALITY SHATTERS") and leaves.
    - The floor cracks with glowing red cracks, from the centre outward. Each piece shakes, floats up a little, puffs dust and stone chips and falls spinning, with the columns, arches and statues.
    - Over 2.5 s the teal light sinks into red: red light rises from below, the waterfall turns red, layers of red fog and embers fill the abyss and streaks rush past you as you fall.
    - Act 3 loads in the background while you fall. At 30 m down you reach `Trigger_To_Level3` and arrive at Act 3's `Spawn_Start`, running forward, with the same health and weapon (`Shared/Scripts/LevelHandoff.cs`).
  - **Restart (R):** once you have entered the arena it restarts straight into the fight, armed; before that it restarts in the lobby.
- **Sky:** an animated hell sky (`Shaders/HellSky.shader`): fire-lit clouds, a black eclipse with a burning corona, embers and lightning. Acts 1 and 2 don't use it (each has its own fog colour); it is kept for later circles.
- **HUD** (`UI/WrathHUD.cs`; art drawn in code by `UI/GothicArt.cs`), laid out like the HUDs of stylish action games, with WRATH's own art:
  - Top-left, the player: an emblem (an iron cross with red orbs, bronze claws, a riveted ring and a faceted red gem) with two metal tubes ending in blade tips.
    - Health: 10 green glass cells (10% each). Damage flashes the hit cells white and leaves an orange tail that holds and drains; hard damage darkens the cells at the end. Healing sends a glint across. Below 30% the cells and the gem pulse red.
    - Stamina: one gold cell per dash charge; a charging cell is dim and flashes when it is ready. Act 4 hides it (no dash there).
    - Relics: a row of 9 iron claws; a flame in the relic's colour lights up in a claw for each relic on the sword, and bursts when a new one arrives.
    - The HUD comes in animated: the emblem spins in, the tubes extend and the cells light up one by one. Hits shake the panel and flash the gem.
  - Top-right, style: the style score with a gem (it counts up), the rank letter in huge blackletter that fills from the bottom with the style meter, the rank word underneath and the bonus feed. Ranking up slams the new letter in (big, tilted, white, with a shake); ranking down shrinks it back in; losing the rank fades it out. The rank word and new bonus lines slash in from the right.
  - Bottom, the boss bar (`UI/BossBar.cs`), in pixel art drawn by `GothicArt.BossFrame`: a ram skull inside a curled horn, a red glass bulb, a sleeve bound with dark cords and dangling tendrils, then a long glass tube with a dark end cap. The health is the red liquid in the tube, moving in art-pixel steps, with bubbles drifting in it and a bright edge. The boss name sits above in blackletter and slashes in. The bar rises in and fills; hits shake it, flash the liquid white and splash drops at the edge, and the lost part stays as a lighter tail that drains away. Below 25% the bulb and the skull's eye beat like a heart. The phase change flashes and turns the liquid violet (the eye glows), and when the boss dies the glass shatters and the bar falls.
  - Mission titles ("Circle I / Limbo", "Act III"...): the letters close in with a white flash, a line of light opens under them and the subtitle slashes in.
  - Weapon corner: the current weapon appears bottom-right as a silhouette, like ULTRAKILL. It's a snapshot of its 3D model, so new weapons get an icon automatically.
- **Death screen** (`UI/DeathScreen.cs`, lines in `UI/DeathLines.cs`, sound in `Core/DeathSynth.cs`), in Acts 2 and 3 (Act 4 has no death: a fall takes you back to the last checkpoint):
  - After a second of slow motion the screen cuts to black, the world freezes and its sounds stop.
  - The player's soul appears in the middle: a pixel-art ember that beats like a heart and sheds sparks. It trembles, cracks and shatters into falling shards. A tiny ember stays behind, glowing.
  - Lines are typed letter by letter, with a voice blip per letter. They depend on the act and on what killed you (feathers, pillars of light, the dash, Divine Judgement, the Husks, your own rocket, falling, being caught in Act 3, the colossus in Act 4), sometimes count your deaths, and always end on "ADAPT... OR DIE.". The first death of a session gets two lines; later deaths get one.
  - Somber music plays from the cut to the end: "Embers", an original loop synthesized in code.
  - Then **RISE AGAIN** (the shards fly back, the ember flares white and the level restarts) or **TITLE SCREEN**.
  - Controls: R restarts and Esc goes to the title at any moment. Enter, Space, a click or A skip ahead, and arrows or W / S pick the option.
  - To change the text, edit the lists in `DeathLines.cs`.
- **Movement:** fast running, dash, slide, a slam with bounce and shockwave, wall jumps, momentum-keeping jumps and Quake-style air control.
- **Health:** enemy blood heals you when you are close, and parries heal too. Part of the damage you take is "hard damage", which blocks healing for a few seconds. Run from the fight and you don't heal: ADAPT OR DIE.
- **Weapons:**
  - **Sword of Eden:** a 3-hit combo; holding alt fire charges a thrust; strikes cut projectiles.
  - **Air combo** (sword only, Acts 1-2; off in Acts 3 and 4): the launcher throws an enemy about 4.8 m up, where it hangs for a moment at the top; hold the attack to jump up with it. Each sword hit in the air keeps you and the enemy floating (lower gravity and a small lift), up to 4 hits. The aerial slam drives the enemy into the ground with a shockwave. Bosses can't be launched. Design, numbers and a test checklist: [docs/AIR_COMBO.md](docs/AIR_COMBO.md).
  - Shotgun, nailgun and rocket launcher (rocket jumps work).
- **Sword of Eden 3D model** (`Resources/Models/sword_of_eden.glb`):
  - It is loaded at runtime in any scene.
  - Its 9 relics (`Relic_1` near the guard up to `Relic_9`) light up one per circle.
  - Killing the demo boss lights `Relic_1`.
- **Parry:** sends projectiles back with aim assist and interrupts melee attacks.
- **Style ranks:** D DAMNED → C CRUEL → B BLASPHEMOUS → A APOSTATE → S SACRILEGIOUS → **W WRATH**. Switching weapons between kills gives the ADAPTED bonus. The air combo adds LAUNCHER, AIR JUGGLE and AERIAL SLAM.
- **Boss: THE FIRST FALLEN** (3500 HP). Low-poly model: `Resources/Models/fallen_angel.glb`, animated in code by `AngelVisual`.
  - **Weak point:** its halo takes 2.5x damage from precise shots (hitscan and projectiles), with a WEAK POINT style bonus (`Enemies/WeakPoint.cs`).
  - **Phase 1 (ranged, hovering):**
    - *Golden Feather Rain*: glowing feather-blades fired in a fan or a spiral. They can be parried.
    - *Pillars of Light*: glowing circles fill on the floor, then a beam drops from the sky (chase, scatter and ring patterns).
    - *Celestial Dash*: it backs off, aims the sword (aim line), then charges in a straight line and leaves fire behind. Parry the end of the aim or the charge itself to stun it (GRACE REVOKED).
    - *Column Volley*: it fires three volleys of corrupted light at you. Hide behind a column. It never teleports in the first fight: it only flies, so you can always track it. Tick `canTeleport` (off by default; `Level12Flow` forces it off) to bring back the old version, where it teleports beside a column before the volley and between columns when it repositions.
  - **End of phase 1 (Act 2):** at 50% it raises `LevelEvents.OnBossPhase1Defeated`, screams and flies away; the floor breaks (see above). This is on while `endAfterPhase1` is ticked.
  - **Phase 2 (below 50%, only with `endAfterPhase1` unticked, kept for a later act):** the halo cracks, gold turns crimson/violet and it lands to fight on foot.
    - *Flaming Blade Combo*: two horizontal cuts plus an overhead strike that sends a shockwave along the floor. Jump over it or step aside. Each wind-up can be parried.
    - *Halo Nova*: it folds its wings, rises and releases floor-level energy rings. Jump over them or dash through.
    - *Divine Judgement* (at 35% and 12%): it rises, turns invulnerable and charges an orb whose light casts the pillars' shadows. Stay in a shadow, or shatter the 4 crystals to cancel it and stun the angel (JUDGEMENT DENIED).
    - It still uses the phase 1 attacks, faster, and summons Husks at 25%.
  - **Testing:** in Play Mode, right-click the `FallenAngelBoss` component and pick `Testar: …` to force any attack, end phase 1 (breaks the floor) or jump to phase 2.
  - It speaks an unreadable language.
  - It drops the **Halo Fragment**, which enchants the sword: the 3rd combo hit fires a radiant wave.

## Act III: Run for Your Life

A night chase on a marble path that **builds itself while you run**, across a valley of giant ruins. The Corrupted Angel is always right behind you, and the path collapses into the chasm behind him. At the end stands a Greek temple with a door full of light: run through it to reach Act IV, *Up is Down*.

- **Play it:** the menu **WRATH → Criar Ato 3** (Build Act 3) builds `Scenes/WRATH_Act3_RunForYourLife.unity` and adds it to the build list. **WRATH → Jogar Ato 3** (Play Act 3) opens it and presses Play. Opened on its own, the scene starts with the default weapon and settings; in the full game you reach it by falling through the arena floor in Act 2.
- **How it plays:**
  - You run on your own. A/D switch between 3 lanes, Space jumps (and vaults over fallen columns), Shift dashes, Ctrl slides for speed, hold Q to look back.
  - The angel summons the obstacles out of the path itself: columns that topple across the lanes, holes that open in the floor, the floor rising like a step, columns rising from below. Each one warns you about 4 s (60 m) ahead in the angel's ember red: the cursed column's veins light up and it wobbles, a red haze rises where something will come out or open, the joints around it pulse red.
  - The path assembles about 105 m ahead, inside the fog, so you watch it being built in the distance, never in your face. The pressure comes from the angel: he keeps about 11 m behind you, swoops past your side every few seconds and closes in after every mistake.
  - No instant death: a hit (or a fall into a hole) slows you down and hurts you, and only a second hit soon after lets the angel catch you. Two seals are checkpoints (R restarts from the last one).
- **Look:** night with divine light. Starry sky, the moon behind you, silver fog and a near-monochrome image; gold shows up only on holy things (the joints of the assembling slabs, the seals, the temple) and danger is ember red, the angel's color. Everything is generated in code, in the same PS1 style as the rest of the game.
- **Design and math:** [docs/ACT3_RUN_FOR_YOUR_LIFE.md](docs/ACT3_RUN_FOR_YOUR_LIFE.md) (in Portuguese) has the level flow, timings, obstacle patterns, rubber-band formulas, lighting and a map of the code.

## Act IV: Up is Down

The final fight, in **ink and paper** (pure black and white). You climb a spiral of white slabs around the **Seraph Colossus**, a living inverted cathedral, while its hand **sweeps** the slab (jump) and **slams** (leave the ink shadow). Mid-spiral it grabs the closed corridor and **flips it upside down** (hold Shift). At the top it lays its hand on the slab: climb the black fur of its forearm (hold Shift), hold on while it **turns the arm over**, get lifted to its face, hit **SPACE** in slow motion to leap and drive the Sword of Eden into its forehead, then **mash the right mouse button**. Death is only by falling, with quick respawns at checkpoints (C0-C4 on the slabs, C5 on the raised arm). Its death opens a **black hole**, and you wake up in a valley at sunset with a PS2 look (Bayer dither and 5-bit colour, spherical-harmonics ambient, sun shafts between the trees).

- **Play it:** **WRATH → Jogar Ato 4**. On the `Act4Director`: **Skip Intro** starts on the first slab, **Debug Start** jumps to a checkpoint, the raised arm (QTE), the impale or the ending.
- **Status:** the code compiles (`dotnet build` on copies of the Unity project files, 0 errors) and the shaders compile with FXC, but nobody has played it in the editor yet: the numbers were worked out on paper.
- **Design, controls, architecture and what to tune:** [docs/ACT4_UP_IS_DOWN.md](docs/ACT4_UP_IS_DOWN.md) (in Portuguese).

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
Assets/Shared/          shared by both levels (agree before changing): Player_Master prefab,
                        LevelEvents (public events) and LevelHandoff (Act 2 → Act 3, Act 3 → Act 4)
Assets/Level1_2_Core/   Acts 1-2: Scripts/ (world, lobby and sanctuary builders, flow, altar, guide light,
                        sword abilities panel, mirror transition, floor collapse) with Kit/ (procedural
                        textures, meshes, particles), Resources/ (the mirror water shader)
                        and Scenes/ (Level1_2.unity, Level3_Stub.unity)
Assets/_Wrath/          the base game, used by every level:
  Scripts/      Core (input, damage, events, time, game session, music), Player, Weapons, Combat,
                Enemies, Gore, Style, UI (HUD built in code), Quake (.mdl animation),
                Act3 (Run for Your Life: path, obstacles, angel pursuit, temple exit),
                Act4 (Up is Down: spiral, colossus, climbing, corridor, QTE, black hole),
                Epilogue (the valley at sunset: builder, credits, ambience, lens flare)
  Shaders/      HellSky (arena sky), TempleNight (Act 3 night sky), Abyss*, Ink* and BlackHole* (Act 4),
                Valley*, StreamWater and PS2Dither (epilogue)
  Editor/       WRATH menu: scene and prefab builders (arena, Act 3, Act 4 and epilogue), plus importers for .glb (glTF) and .mdl (Quake 1)
  Scenes/       WRATH_Act3_RunForYourLife.unity (Act 3); WRATH_Act4_UpIsDown.unity and
                WRATH_Epilogue_Valley.unity once built from the WRATH menu
  Resources/    Models/ (models loaded by the game), Audio/ (music, sound effects, ambience)
                and WrathMaterials/, Act4/, Epilogue/ (generated materials)
  Generated/    post-processing profiles (generated)
  ThirdParty/   LibreQuake models and palette (BSD-3)
ArtSource/music/  LMMS projects and the Python scripts that generate the music
ArtSource/sfx/    the Python script that synthesizes the sound effects
docs/           INTEGRATION.md (contract between the levels), the Act 3 and Act 4 design docs and README images
```

### Notes for the next developer

- **Editor menus:**
  - **WRATH → Criar Cena dos Atos 1-2** (Build Acts 1-2 Scene) rebuilds `Level1_2.unity` from code and **erases manual edits** to it. The scene only holds the player, the angel, lights and the `GameDirector`: the lobby and the sanctuary are built at runtime by `Level12World.cs`, so change the layout there.
  - **WRATH → Gerar Player_Master (prefab)** regenerates `Shared/Prefabs/Player_Master.prefab` (erases manual edits to it).
  - **WRATH → Criar Cena de Teste do Ato 3** rebuilds `Level3_Stub.unity`, a plain corridor with a `Spawn_Start`.
  - **WRATH → Criar Ato 4 (Up is Down)** and **Criar Epílogo (Vale)** build the Act 4 and epilogue scenes (and their materials) and add them to the build list; **Jogar Ato 4** / **Jogar Epílogo** open them and press Play. See [docs/ACT4_UP_IS_DOWN.md](docs/ACT4_UP_IS_DOWN.md).
  - **WRATH → Utilitários → Gerar Materiais em Resources** regenerates the materials.
- **Menus, settings and saves:**
  - The menus are built in code: `UI/WrathMenu.cs`, camera in `UI/MenuCamera.cs`.
  - The lobby (x = 1000) and the sanctuary (x = 2000) are built in code by `Level1_2_Core/Scripts/Level12World.cs`.
  - `UI/UIKit.cs` holds the palette (bone, crimson, ember), the game font (`UIKit.Font`, `GothicText` and the casing rules in `UIKit.Smart`), procedural sprites (glow, soft dot, menu banner...), the gothic `BannerButton` used by the menus, `Glass` (now the iron-framed panel) and the `AnimatedText` letter effect with the action-game entrances `UIKit.SlashIn` and `UIKit.TitleIn`. `AnimatedText` must sit before any `Outline`/`Shadow` on a text; `UIKit.Animate(text)` handles that. Every text made through `UIKit.Text` (or the HUD's `Txt`) gets the gothic font.
  - `UI/GothicArt.cs` paints the gothic art in code: the emblem, the metal tube, the blade tip, the glass cells, the claws and flames, the gem, the iron panel frame and the banner trim. `UI/HudArt.cs` makes the weapon icons.
  - `GameDirector` is the game session in every level: HUD, title screen, pause, death, restart and saves. Each level's flow is its own script: `Level12Flow` for Acts 1-2. On death, the directors of Acts 1-2 and 3 (`GameDirector`, `Act3Director`) call `WrathHUD.ShowDeath(DeathContext.For(player, act), this)`; the death screen calls back `Restart()` or `ReturnToMenu()`. `PlayerHealth` remembers the last hit (`LastHitKind`, `LastDamageId`...) so the lines can name the cause.
  - Settings live in `Core/GameSettings.cs`. Call `GameSettings.Apply()` after changing them. They are stored in `<persistentDataPath>/settings.json`.
  - Difficulty multipliers are in `Difficulty`, in the same file.
  - Saves live in `Core/SaveSystem.cs`, stored as `<persistentDataPath>/saves/slot_N.json`. On Linux that is `~/.config/unity3d/<company>/<product>/`.
  - To add a setting: add a field to `GameSettings`, apply it in `Apply()`, then add a row in the matching `Build...Rows` method of `WrathMenu`.
- **Performance rules** (measured; keep them when adding content):
  - Only the area the player is in is active (`Level12World.Enter`): the other area's renderers, lights, particles and colliders cost nothing.
  - Static geometry is built in batch mode (`kit.BeginBatch(root)` … `kit.EndBatch()`): one mesh per material and shadow mode, and a collider-only object per piece that needs collision. The arena floor stays combined in distance bands while it is whole (`FloorCollapse.CombineStatic`); each band turns back into separate pieces only when the domino reaches it.
  - Only objects whose shadow you can see cast shadows: floors, water, rubble, decals, plants and anything above the roof don't. The sky glow over the lobby must never cast shadows, or it blocks the sun.
  - URP (`Assets/Settings/PC_RPAsset.asset`): SSAO, depth texture and opaque texture are off, and the sun uses 2 shadow cascades at 45 m with medium soft shadows. The LOW shadow setting uses 1 cascade at 30 m. The Act 4 black hole turns the opaque texture on for the player's camera only.
  - UI: `AnimatedText` only rebuilds while something is animating (30 fps for continuous effects, never while invisible). Each HUD panel that changes every frame has its own nested `Canvas`, so changes don't rebuild the whole HUD.
  - Procedural textures are generated in parallel and cached across scene reloads; their pixel functions must stay pure.
- **Mirror water** (`MirrorWaterTransition.cs`):
  - During the transition a second camera sits under the water, at the mirrored position of the player's camera, and renders into a small texture (640 px wide, PS1 style). `Level1_2_Core/Resources/WRATH_MirrorWater.shader` puts that image on the well's water, with ripples and the hand's ring wave. The water gets its normal material back at the end.
  - The shader lives in `Resources` so that builds include it: the game loads it by name and no scene references it.
  - The reflection's body is drawn only by the mirror camera (layer 31), and the weapons in hand move to layer 30 until the transition ends. Keep layers 30 and 31 unused.
  - The timings are fields on the `MirrorWaterTransition` component (look, stare, hand, grab, pull, hold, emerge).
- **Domain Reload is disabled** (Enter Play Mode settings). Static state must be reset in a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` method; see `GameEvents.cs`.
- **Code structure:**
  - Gameplay talks through `Core/GameEvents.cs` (damage, kills, parries, style, subtitles, boss, enchantments).
  - Weapons derive from `Weapons/Weapon.cs`.
  - Sounds: `Sfx.Play("category/name", position)` in the world, `Sfx.Play2D(...)` for the player and the UI (see [For the sound designer](#for-the-sound-designer)).
  - Enemies use `EnemyHealth` plus `IDamageable`/`IParryable` from `Core/Damage.cs`.
  - New relics: add a factory to `SwordEnchantment.cs`, set its `circle` (0-8) and handle its `EnchantEffect` in `SwordOfEden.cs`.
  - Air combo: the rules and every number are in `Player/AerialCombat.cs` (`AirComboTuning`, on the player); an enemy's body in the air is `Combat/JuggleBody.cs`. To make a new enemy launchable, give it a `CharacterController`, add a `JuggleBody` and skip its own movement while `IsAirborne` (see `HuskEnemy`). **WRATH → Testes** spawns Husks in Play mode.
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
- **Licensing:** use only your own sounds or freely licensed ones (CC0, BSD…), and list any third-party sound in the Credits below. LibreQuake has BSD-3 sounds you can use as placeholders.

### Sound effects in the game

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

### Voice lines

- **Subtitles are synced to the recordings:** `VoiceLines.Timing` holds, for every line, the second each phrase starts in its `.ogg` (taken from the word timings in `ArtSource/voice/takes/*.words.json`); `VoiceCueRunner` swaps the subtitle phrase by phrase. If you change a line's text or its cut, regenerate the table.

The guide light (Act 1-2) and the fallen angel (Acts 3-4) speak in English, with subtitles. `VoiceLines.Say("guide_wake")` (`Scripts/Core/VoiceLines.cs`) plays `Resources/Audio/voice/<key>.ogg` in 2D, cuts the line before it and shows the subtitle (in the WrathHUD, or in its own overlay in Act 3); the subtitle text of every line is in the table at the top of `VoiceLines.cs`.

While a line plays, everything else ducks so the voice is clear: `VoiceLines.Duck` (1 normally, `DuckLevel` = 0.2 while someone speaks, down in 0.15 s, back in 0.9 s) multiplies `Sfx` (all but `voice/`), `MusicPlayer`, `ChaseAudio` (Act 3) and `AbyssAudio` (Act 4). New audio code should multiply its volume by `VoiceLines.Duck` too.

- **Guide** (`GuideVoice`, `Level12Flow`): only two lines of encouragement, "Wake, pilgrim" after the title and "There it is. A fallen one" before the angel in Act 2 (the controls are already on screen). A gentle, kind woman's voice with a faint shimmer and a cathedral echo.
- **Angel, Act 2** (`FallenAngelBoss.Speak` → `VoiceLines.SayTongue`): in Limbo it speaks the tongue of angels, an invented language recorded with the same voice (`tongue_*`: calm on arrival, furious at "REALITY SHATTERS", "THE HALO CRACKS", Divine Judgement and the summon). The subtitles stay Greek letters.
- **Angel, Act 3** (`Act3Director`): "Run, pilgrim" on landing (calm, then the titan), a taunt while it is right behind you, "Kneel!" on a stumble, "Up is down" at the inversion gate, "Rest" when it catches you, "Go, then" at the exit.
- **Angel, Act 4** (`Act4Director`, replaces the glossolalia): "Look at me" when it wakes, "I am the sky now" at the first checkpoint, "Can you not hear him laughing?" when the corridor flips, "You cling to me" when it lets go, "Off me, vermin!" when it lifts you to its face, "You blind me" on the impale, its last words before the black hole.

The voices were made with ElevenLabs (Voice Design voices "WRATH Guide" and "WRATH Angel"); the raw takes are in `ArtSource/voice/takes/`. `ArtSource/voice/make_voice_lines.py` cuts each line and gives it its sound: the angel turns into a titan (layers an octave and a fifth below, saturation, a 6.5 s hall, long echoes), with thunder, sub drops and the abyss rumble (`ArtSource/voice/beds/`) under it, like the approved demo. To change a line: generate a new take, update `LINES` in the script and the text in `VoiceLines.cs`, run the script.

### Audio so far

All tracks are original, in A minor (phase 2 in A Phrygian), and loop seamlessly (16 bars, peaks at about -1 dBFS). They are first drafts. `MusicPlayer` plays them like this, with a 1.5 s crossfade: menu → `music_sad`, intro and boss phase 1 → `music_industrial`, phase 2 → `music_wrath`, victory → `music_sad`. Pause lowers the music, death fades it out. Change the order in the track names at the top of `MusicPlayer.cs`. Sources and how to re-render them: `ArtSource/music/README.md`.

| File (`Assets/_Wrath/Resources/Audio/…`) | What it is | Length |
|---|---|---|
| `music/music_industrial.ogg` | Dark industrial techno, 128 BPM: distorted kick, rolling bass, metal clanks, eerie synth stabs. The main direction: it should scare, not make you dance. Candidate for combat or the boss. | 30 s |
| `music/music_wrath.ogg` | Phase 2, 140 BPM: it should scare you and make you want to keep hitting. A choir praying as if a god descends: it hums over a bass walking down A-G-F-E, then the full choir sings out (Am - Bb - Dm - E). Under it: a fast low piano, rare deep booms on the downbeat, timpani, taiko and a church organ. Sampled instruments (GeneralUser GS SoundFont). | 27 s |
| `music/music_epic.ogg` | Epic, 120 BPM: strings, pulsing bass, taiko-style drums, brass melody. Not used now (it was phase 2). | 32 s |
| `music/music_sad.ogg` | Slow sad ambient, 90 BPM: drone, organ chords, bell melody. Candidate for the menu or Limbo exploration. | 43 s |
| `ambience/thunder_near_01.ogg` | Close lightning strike: crack, then a rolling rumble. Synthesized. | 6 s |
| `ambience/thunder_far_01.ogg` | Distant thunder roll. Synthesized. | 7 s |

Planned: recorded pain groans layered into the climax of the industrial track (bars 9-16).

## Development log

Newest first: what changed, what is half done and what comes next, so anyone can pick the work up.

### 2026-12-05 (late night): the gothic HUD in every act

- **Done**
  - New shared pieces in `UI/GothicWidgets.cs`: `GothicMeter` (progress bar in a metal tube with the gem, a blade tip and marked glass; it animates, leaves an orange tail when it drops and pulses on danger), `GothicPlaque` (metal plate for hints that fits its text) and `GothicUI.KeyCap` (iron key). New art in `GothicArt`: the spiked iron `Seal`, the iron `Ring` and a `Disc`.
  - **Act 3:** the tracker shows "Temple · N m", the run to the temple as a gold meter and the angel's closeness as a crimson meter that pulses when it is on you; warnings come in like mission titles; hints sit on a metal plate.
  - **Act 4:** the comic bursts became spiked iron seals (dark core, crimson when urgent), the keys (Shift, Space, RMB) are iron keys, the QTE ring is an iron ring, the MASH bar is the metal tube with gold glass, and hints sit on a plate.
  - **Boss bars:** the Colossal Seraph now has the pixel-art boss bar too. It has no health, so the bar drains with each stage beaten (corridor, hand, arm, face) and empties while the sword is driven in; it hides during fades and scenes (`Act4Director.ShowColossusBar`). `BossBar` takes any health source (`WrathHUD.ShowBossBar`).
  - **Layout at the bottom:** boss bar (y 6-160), hint plates (y ~168), subtitles of the recorded voice lines moved up to y 225 so nothing overlaps.
  - **Credits:** the roll now opens with the official logo instead of "WRATH" in text.
- **Not tested in Play mode yet:** it compiles (0 errors, 0 warnings). The sword tutorial keeps its rows (it already gets the iron frame and the font).

### 2026-12-05 (night): air combo for the Sword of Eden

- **Done** (inspired by Devil May Cry and FlowSlayer; design and test checklist in [docs/AIR_COMBO.md](docs/AIR_COMBO.md))
  - **Launcher:** S + attack on the ground (or attack while sliding) throws an enemy up. Holding the attack makes the player jump with it, timed to reach the top together.
  - **Apex freeze:** the enemy hangs at the top of its arc for 0.32 s.
  - **Juggle:** each sword hit in the air restarts a 0.45 s window of ×0.2 gravity for the player and the enemy and lifts both a little, up to 4 hits per jump. Each hit has a short hitstop and the enemy slows down for a moment. Gun hits hold an enemy up a little.
  - **Aerial slam:** slam (or attack aiming down) near an enemy in the air drives it into the ground; the impact deals damage, sends out a shockwave and staggers it.
  - **Style:** LAUNCHER, AIR JUGGLE and AERIAL SLAM bonuses.
  - **Code:** `Player/AerialCombat.cs` (rules and `AirComboTuning`) and `Combat/JuggleBody.cs` (the enemy's body in the air). The Husk is launchable and the angel is not. Off in Act 3, Act 4 and the epilogue (by scene name, `autoRun`, `ExternalControl` and `ExternallyDriven`). No Act 3 or Act 4 file changed.
  - **Testing:** **WRATH → Testes → Spawnar Husk** and a 400 HP training Husk that doesn't move or attack (`HuskEnemy.trainingDummy`).
- **Not tested in Play mode yet:** runtime and editor code compile (checked with Roslyn against the project's references).
- **Next:** play the checklist in the Act 2 arena and tune `AirComboTuning`. Decide if air hits should deal less damage, since a 55 HP Husk dies in 2-3 sword hits. Add the launcher and the aerial slam to the Act 1 sword panel, and dedicated sounds (they reuse existing ones for now).
- **After pulling:** nothing to rebuild; the player adds `AerialCombat` by itself. To keep tuned numbers, add the component to `Shared/Prefabs/Player_Master.prefab` (regenerating it from the WRATH menu also adds it). Shared scripts that changed: `PlayerMotor.cs` (`ComboGravityScale`, `SlamStarted`, `TrySlam`), `WrathPlayer.cs`, `SwordOfEden.cs`, `HuskEnemy.cs`, `WrathArenaBuilder.cs`.

### 2026-12-05 (night): gothic HUD and menus, blackletter font, official logo

- **Done**
  - **Font:** Cloister Black (1001Fonts, "Free For Commercial Use" licence) for every text in the game, with title case instead of ALL CAPS (`GothicText`).
  - **HUD:** rebuilt in the layout of stylish action games: emblem, green glass health cells, gold stamina cells and relic claws top-left; the big filling rank letter, score and feed top-right; the boss bar at the bottom, redrawn afterwards as a pixel-art glass tube with a ram skull (from a reference image the user picked; redrawn in code, not copied). All the art is drawn in code (`UI/GothicArt.cs`), not taken from any other game. The slanted bars from the evening entry are gone (`HudShapes.cs` was deleted).
  - **Text animations:** `AnimatedText` gained slide, stretch, white-flash and spread entrances (`UIKit.SlashIn`, `UIKit.TitleIn`), used by mission titles, the rank word, the bonus feed, the boss name, menu titles and menu items.
  - **Menus:** the official logo on the title screen; buttons with a metal plate, the gem and a blade tip on focus; iron-framed panels and iron banner edges.
- **Not tested in Play mode yet:** it compiles; the art was checked in a mock-up rendered outside Unity.
- **Licence note:** the font licence allows embedding it in the game but not publishing the font file itself, and the repository is public, so the `.ttf` stays out of git (`.gitignore`).
- **After pulling:** download the font (see *Get the font* under the title menu), or the game shows Unity's default font.
- **Next:** check readability of the blackletter at small sizes (settings rows, hints) and the HUD layout next to the Act 3 tracker and the Act 4 HUD.

### 2026-12-05 (evening): new HUD, banner menus and a death screen

- **Done**
  - **HUD:** the health panel and the boss bar were redrawn in a slanted, glowing style (replaced later the same day by the gothic HUD above). The old pixel-art boss frames were removed from `HudArt`.
  - **Menus:** the title, settings and pause menus now sit in a dark banner on the left. The title has PLAY / SETTINGS / QUIT, so "press any key" is gone: `WrathMenu.OpenTitle(onPlay)` receives what PLAY does.
  - **Death screen:** cut to black, the ember soul cracks and shatters, typed lines with a voice, the "Embers" music, then RISE AGAIN / TITLE SCREEN. It replaces the old "ADAPT OR DIE" overlay in Acts 2 and 3 (Act 4 and the epilogue have no death).
- **Not tested in Play mode yet:** the scripts compile, but nobody has seen the new HUD, the menus or the death screen in the editor yet. Check them in Acts 2, 3 and 4 (Act 4 only has the HUD and the boss bar).
- **Next:** check the layout in 16:9, 16:10 and 21:9 and how loud the death music and voice are next to the game's mix.
- **After pulling:** nothing to rebuild; everything is built in code. Shared scripts that changed: `PlayerHealth.cs`, `GameDirector.cs`, `Act3Director.cs`, `WrathHUD.cs`, `WrathMenu.cs`, `UIKit.cs`, `BossBar.cs`, `HudArt.cs` (plus the new `GothicArt.cs`, the font and the logo from the entry above).

### 2026-12-05 (evening): Act 4 ink rebuild compiles, PS2 epilogue

- **Done**
  - **Compiles:** the only compile error of the ink rebuild was in `ShellFur.cs`; the game and editor assemblies now build with 0 errors. The Act 4 shaders (`AbyssBlock`, `InkSurface`, `InkFur`) and the valley shaders compile with FXC (Unity's `D3DCompiler_47`). The scene builder and `WRATH_Act4_PostFX.asset` match the runtime ink grade.
  - **Review fixes:** no ledges around the corridor (you could walk around Phase 2), no R respawn once the sword is in, the arm-turn event fires once, ShakeOff can't get stuck, the hand no longer jumps after a fall.
  - **PS2 epilogue:** `Shaders/PS2Dither.hlsl` (Bayer 4×4 + 5 bits per channel, in sRGB) at the end of every valley shader; spherical-harmonics ambient (`ValleyBuilder.UploadAmbientSH`, `ambientSunGlow`); additive sun shafts from the tree crowns (`ValleyShaft.shader`, `ValleyBuilder.BuildShafts`, `sunShafts`).
- **Not tested in Play mode yet.**
- **Next:** play each phase with **Debug Start** and tune with the table in [docs/ACT4_UP_IS_DOWN.md](docs/ACT4_UP_IS_DOWN.md#4-afinar-no-unity); look at the valley and adjust the shafts and the SH glow by eye; time Act 4 (2-3 minutes).

### 2026-12-05 (later): Act 4 climbing made demo-friendly

The game is shown in a 5-minute slot, so Act 4 has to play in about 2-3 minutes, and climbing the colossus was too hard.

- **Done**
  - **Grabbing** (`ColossusClimbAndStamina`): walking or jumping into the golden runes grabs them, and Shift / RB grabs and lets go (`holdToGrip` brings back hold-to-hang). It never grabs through a wall. When a shake is coming, a player standing on the colossus grabs the nearest runes. Climbing off the top of a rune wall finds a ledge in front, to the sides or sticking out. Falling off while the colossus flies brings you back to the last cream plate (white flash, *CAUGHT*), and cream plates are safe during shakes. You can stab while hanging.
  - **Route** (`ColossusBody`): the rune lane is 2.9 m wide, with a dark rail on its outer side, and the middle wings no longer collide. Sigil II's niche moved left, and its right fin retracts when Sigil II breaks, so you walk from the core to the lane. The four swinging back plates are now a fixed stair of cream rest plates. A cream plate on the collar and runes on the right side of the head lead to the crown. Checked against the colliders with the player's capsule: the lane is clear from x 1.6 to 3.0 from the belt to the collar.
  - **Tuning** (`Act4Tuning`, version 3): stamina drain 2.5/s (×2 in a shake), climbing 5 m/s, reach 2 m, leap cost 6. Shakes every 16-24 s (9-13 s on the crown), 1.6 s long after a 1.4 s warning. Two full stabs per Sigil (charge 0.7 s, range 3.4 m). The angel arrives 4.5 s after landing and transforms in 7 s; the glare takes 0.7 s and the ramp stays 6 s.
- **Not tested in Play mode yet:** the runtime and editor code compile and the route was measured against the collider layout, but nobody has climbed it in the editor.
- **Next:** play Act 4 from the plaza to the black hole and time it. If it is still too long, shorten `plantTime`, `staggerTime` or `transformTime`.
- **After pulling:** nothing to rebuild. The colossus is built in code, and the saved scene picks up the new numbers because `Act4Tuning.Version` went up (values changed by hand in the `Act4Director` Inspector are replaced).

### 2026-12-05: Act 4 "Up is Down" and the ending

- **Done**
  - **Act 4** (`Scripts/Act4/`, namespace `Wrath.Act4`), following the reference art: white and cream architecture with ink outlines in a peach-to-cyan sky, with spirals of dark red and petrol blue blocks.
    - The world builds itself around you in a domino wave (`ManifoldProceduralWorld`, `BlockAssembler`): look out from an edge and a bridge unfolds; fall off and a rescue island assembles under you.
    - The angel pulls blocks out of the sky and becomes the Colossal Seraph (`ColossusBossController`, `ColossusBody`, `Sigil`). Reflect the sword's light into its eyes and it plants a wing as a ramp; climb the golden runes with a stamina ring (`ColossusClimbAndStamina`, `MovingSurface`) and stab its three Sigils (`SotCSwordController`). Each broken Sigil is a checkpoint.
    - Every tuning number is in `Act4Tuning` (Inspector of the `Act4Director`). Sounds: CC0 recordings in `Resources/Audio/act4/`, the rest synthesized in code (`AbyssSynth`, `AbyssAudio`).
  - **The ending:** `BlackHoleEndingSequence` (slow motion, implosion, accretion disk and lensing, spiral pull, the sound distorting into silence, a white flash) loads the epilogue in the background.
  - **Epilogue** (`Scripts/Epilogue/`): `ValleyBuilder` generates the valley (terrain, stream, fence, trees, stones, ferns, grass, far hills); `EpilogueDirector` wakes the player by the path with no weapons or HUD; `CreditsRoll`, `EpilogueAmbience` (stream, breeze, birds) and `RetroLensFlare`.
  - **Shaders** (`Shaders/`): `AbyssBlock`, `AbyssSky`, `BlackHoleDisk`, `BlackHoleLens`, `ValleyTerrain`, `ValleyFoliage`, `ValleyProp`, `StreamWater`, `ValleySky`. All nine compile with FXC (the D3D11 compiler Unity uses) against the project's URP 17.6 includes, with each `multi_compile` keyword checked: no errors, no warnings.
  - **Editor:** **WRATH → Criar Ato 4 (Up is Down)**, **Jogar Ato 4**, **Criar Epílogo (Vale)**, **Jogar Epílogo** and **Utilitários → Gerar Materiais do Ato 4 / do Epílogo** (`Editor/Act4SceneBuilder.cs`).
  - **Act 3 → Act 4:** the temple door now carries health and hard damage (`LevelHandoff.StashPlayer` / `TakeStashedPlayer`). Shared scripts gained switches that only Act 4 turns on: `PlayerMotor.dashEnabled` and `ExternalControl`, `PlayerWeapons.switchingLocked`, `SwordOfEden.ExternallyDriven`, `EnemyHealth.SetHealth`, `WrathHUD.SetStaminaPipsVisible` and `WrathInput.GrabHeld`.
  - **Docs:** `docs/ACT4_UP_IS_DOWN.md` (flow, numbers, art and shader guide, assembly checklist, known risks) and `docs/INTEGRATION.md` (Act 3 → 4, Act 4 → epilogue).
- **Not tested in Play mode yet:** the C# and the shaders compile, but the two scenes have not been built or played.
- **Next**
  - Build both scenes, play from the temple door to the credits and tune `Act4Tuning` (shakes, stamina, ramp time) and the colossus's flight (it may clip through islands: `circleHeight`, `roamRadius`).
  - In the valley: grass footsteps (they sound like stone today) and a switch to turn off slide and slam.
- **After pulling:** run **WRATH → Criar Ato 4 (Up is Down)**: it generates the materials, builds the Act 4 scene and, if missing, the epilogue scene, and adds both to the build list. Tell the teammate that `Shared/Scripts/LevelHandoff.cs`, `PlayerMotor.cs`, `PlayerWeapons.cs`, `SwordOfEden.cs`, `Weapon.cs`, `EnemyHealth.cs`, `WrathHUD.cs`, `WrathInput.cs` and `Act3Director.cs` were edited.

### 2026-12-04 (later): Act 3 is harder, new hazards

- **Done**
  - Act 2 → Act 3 is wired: the sanctuary floor collapse preloads and lands in `WRATH_Act3_RunForYourLife` (`Spawn_Start`, health/armed state carried by `LevelHandoff`, a shorter intro fall when arriving). The abyss under the arena is now a dark starry void with pale gold motes and light shafts.
  - Harder run: fewer rest chunks (2 instead of 7) and a new hazard on most chunks, on a ramp (`ChunkPatterns.HazardTable`):
    - 0–30%: **light seals** (`DestructibleBarrier`): a golden wall with an orb; shoot the orb while running (weapons are back in Act 3, parry stays off). Running into the wall is a stumble.
    - 30–70%: **stone lintels** to slide under, **golden lasers** low (jump) or high (slide, or jump on time), **sweeping lasers** that come at you (`SweepingLaserHazard`), and **meteors** (`MeteorStrikeSpawner`, chunks 12–30): a gold ring marks the impact 1.4 s ahead, never next to a row or another hazard.
    - 70–100%: **low-gravity gates** over a 16 m gap with floating rocks to dodge in the air (`GravityFlipZone`, ×0.32 gravity for 2.6 s), and the **inversion gate**: the camera rolls 180° and A/D + mouse are mirrored to the end (a camera trick, the physics stay the same). The temple exit adds 90° more.
  - Hazards are pooled with their chunk, wake up by time-to-player (like the obstacle telegraphs), use pale gold (the angel's light; ground danger stays ember red) and show a one-time control hint.
  - Act 4 hook: after the ACT IV card the temple exit loads a scene named `WRATH_Act4_UpIsDown` if it is in the build, otherwise the title screen.
  - Docs: `docs/INTEGRATION.md` (Act 3 scene name, arrival, abyss, Act 3 → 4) and `docs/ACT3_RUN_FOR_YOUR_LIFE.md` (new chunk script, hazard table, setup checklist).
- **Not tested in Play mode yet** (code compiles). Tune in `ChunkPatterns.HazardTable`, `MeteorStrikeSpawner.intervalStart/End` and the constants at the top of each hazard script.
- **Next**
  - Play the whole run and tune distances (the low-gravity gap, the sweeping laser speed, meteor rate).
  - Build Act 4 "Up is Down" (scene `WRATH_Act4_UpIsDown`); the hand-off of health and weapon from Act 3 is not written yet.
- **After pulling:** run **WRATH → Utilitários → Gerar Materiais do Ato 3**, then **WRATH → Criar Ato 3 (Run for Your Life)** (the scene needs `Player_Master` + `Spawn_Start`). Tell the teammate that `Shared/Scripts/LevelHandoff.cs`, `SanctuaryBuilder.cs` and `Level12World.cs` were edited for the hand-off.

### 2026-12-04: Act 3 merged with Acts 1-2

- **Done**
  - Act 3 "Run for Your Life" is in the repository: `Scripts/Act3/`, `Scenes/WRATH_Act3_RunForYourLife.unity`, `Editor/Act3SceneBuilder.cs` and the design doc `docs/ACT3_RUN_FOR_YOUR_LIFE.md`.
  - Obstacles read from far away: danger uses the angel's ember red (veins in the cursed columns, cracks, a red haze where something will come out, red joints). Gold is kept for holy things.
  - Temple exit: a room of light behind the door, the white builds up over the last 9 m, and the health panel hides under the Act IV card.
  - Merged the teammate's Acts 1-2 (lobby, Mirror Water, sanctuary arena, floor collapse, `Player_Master`, `LevelHandoff`). Conflicts solved in `PlayerHealth`, `WrathHUD`, `WrathMenu` (their title screen kept; the old ACT III menu button is gone), `WrathArenaBuilder` (the Act 3 builder now places a `Player_Master`), the build list and this README.
- **Next**
  - Wire Act 2 → Act 3: the floor collapse must land in the Act 3 scene (`Spawn_Start`, running speed, `OnLevel3Spawned`) instead of `Level3_Stub`.
  - Make Act 3 harder: new hazards (barriers with an orb to shoot, meteors, sweeping lasers, beams to slide under, low-gravity jumps, the ceiling run at the end) on a difficulty ramp.
- **After pulling:** in Unity run **WRATH → Utilitários → Gerar Materiais do Ato 3**, then **WRATH → Criar Ato 3 (Run for Your Life)** to rebuild the scene with the shared `Player_Master`.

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
- [ ] Dedicated sounds for the Mirror Water transition (see [For the sound designer](#for-the-sound-designer))
- [x] Act 4: Up is Down (ink-and-paper spiral, the Seraph Colossus climb and impale, the black-hole ending); compiles, not play-tested yet
- [x] Epilogue: wake up in a valley at sunset and walk while the credits roll
- [ ] Hand-made art for the lobby and the sanctuary (the procedural textures and geometry stand in for now)
- [ ] Circles II-IX: one level, fallen angel and relic each (`Bloodthirst` and `Wrathfire` are already coded)
- [ ] The three-headed final boss and the ending
- [ ] Set Product/Company name (Project Settings → Player): saves and settings are stored under them (today `DefaultCompany/My project`), so set it before players have saves. Also test Linux builds and choose a license for the project

## Working as a team

- Pull before you start (`git pull`) and commit small changes often.
- Always commit the `.meta` files together with their assets.
- Two people must never edit the same scene at the same time: Unity scenes merge badly.
- Big binaries (png, wav, ogg, fbx, blend…) go through Git LFS automatically; see `.gitattributes`.

## Credits

- **Cloister Black** font by Dieter Steffmann, from [1001 Fonts](https://www.1001fonts.com/cloister-black-font.html), under the 1001Fonts Free For Commercial Use licence: it may be embedded in the game, but the font file may not be redistributed or sold on its own.
- **LibreQuake project:** viewmodel and gib models, palette (BSD-3-Clause). See `Assets/_Wrath/ThirdParty/LibreQuake/COPYING` and `ATTRIBUTION.txt`. Credit "LibreQuake project" in the game. Their GPL QuakeC code was not used.
- **Game by:** Eduardo C, Filipe R and Valeri K.
- **Act 2 battle music:** "S'LICONE" by YUNG EXU (`Resources/Audio/music/music_act2_slicone.ogg`, the `MusicPlayer` fight track; the file starts at 0:50 of the original, where the song kicks in).
- **Credits music:** "eu metaforicamente não sei nadar" by Mariposa Alice (`Resources/Audio/music/music_credits.ogg`, played by `CreditsRoll`).
- **Other music and thunder:** made by the team in LMMS and with Python scripts (`ArtSource/music/`). The drum and percussion one-shots come from the sample library bundled with LMMS; check their license before a public release.
- **Sound effects:** the core ones are CC0 recordings from [Freesound](https://freesound.org); the list of files and authors is in `ArtSource/sfx/CREDITS.md`. The rest are synthesized by the team in Python (`ArtSource/sfx/`).
- **Voices:** generated with [ElevenLabs](https://elevenlabs.io) (voices designed for the game); processed by the team (`ArtSource/voice/`). Check ElevenLabs' terms for the plan used before a commercial release.
- **Phase 2 music instruments:** [GeneralUser GS](https://github.com/mrbumpy409/GeneralUser-GS) SoundFont by S. Christian Collins (free; its license allows use in any music, commercial included).
- **Inspirations:** ULTRAKILL and Quake. No ULTRAKILL code or assets are used: the decompiled source was deliberately left out (copyright). Game mechanics are not copyrightable, so everything was reimplemented from scratch.
