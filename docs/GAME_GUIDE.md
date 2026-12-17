# WRATH: game guide

[← Back to the README](../README.md)

Everything that is in the demo, in detail: menus, the acts, the HUD, the death screen, movement, weapons and the boss. For a short overview, see the [README](../README.md).

## The demo, feature by feature

- **Title menu:** the game opens in the lobby, seen from the high walkway with dust in the air. The left of the screen is black ink with the official WRATH logo (`Resources/UI/WrathLogo.png`, made from `docs/images/wrath-logo.webp`), the "Adapt or Die" tagline and the menu: **Play / Options / Quit**. Play flies the camera into the player's eyes and the game starts. Esc on the title also opens the options.
  - **Fonts** (`Resources/Fonts`, all under the SIL Open Font License 1.1; licence texts in `Resources/Fonts/Licenses`): **Bebas Neue** for titles, headers and big numbers, **Barlow Condensed** (SemiBold and Bold) for menu items, labels, keys and the HUD, and **Barlow** for descriptions and subtitles. `UIKit.Font(Face)` picks the family. Without the files the game falls back to Unity's default font.
    - The old blackletter font, `CloisterBlack.ttf`, is no longer used, but it is still in `Resources/Fonts`, and everything in a `Resources` folder goes into builds. Its licence (1001Fonts "Free For Commercial Use") says the file should not be published on its own, so delete it or move it out of `Resources` before a public build.
  - **Look** (`UI/WrathMenu.cs`, kit in `UI/UIKit.cs`), in the style of the menus of stylish action games, with WRATH's own art: the left of every menu (title, options, pause) is black ink with a ragged, spattered edge, painted in code. On the right the world turns red and black (`UI/MenuGrade.cs`: a high-priority post-processing Volume that takes the colour out, tints the image red and adds contrast and a vignette; it works while the game is paused, also over the black and white of Act 4). Headers (OPTIONS, PAUSED) are stamped red capitals. Items are condensed capitals: grey at rest, white with a small white square when selected. The selected item's description sits at the bottom left; the controls sit at the bottom right, with the keys of the device used last (keyboard or gamepad). Panels slide in, short and dry. Under any menu, the HUD and the act overlays fade out.
  - **Difficulty** (Settings → Game): PILGRIM, PENITENT, DAMNED, WRATH. Each level scales damage taken, healing, and the angel's health, speed and Divine Judgement charge time.
  - **Saves:** the save keeps relics (a claimed relic is back on the sword at the start of the next run), best time, best rank, best style, runs, deaths and play time. `SaveSystem` still has 3 slots, but the menu no longer has a slot screen, so the game uses the active slot (slot 1 by default).
  - **Options:** the categories are in the ink (Screen, Lighting, Controls, Audio, Game, Reset Defaults, Back). On the right, a red band names the category (Q / E or LB / RB switch categories) over a box of black ink with its options: each row has its name on the left and its value on the right, between arrows, as a slider or as a box to tick; the selected row turns red. Everything applies immediately and is saved.
    - Screen: resolution, window mode, V-Sync, FPS limit, FOV, render scale/pixels.
    - Lighting: brightness, bloom, shadows, fog, vignette.
    - Controls: mouse and gamepad sensitivity, invert Y.
    - Audio: volumes, stored for the future audio system.
    - Game: difficulty, screen shake, gore, subtitles.
  - **Pause menu:** PAUSED with Resume, Options, Restart, Title Screen; the frozen game stays visible on the right, in red and black.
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
    - taking the sword opens the **sword abilities panel** (`SwordTutorial.cs`), a box of black ink on the left with a red header, like the menus: M1/RT slash (3-hit combo), M2/LT stab, hold M2/LT thrust, F/RB parry. A move's row lights up and gets a mark the first time you use it. The panel closes 1.6 s after you have used all four, after 20 s, or when you step into the water;
    - three **kneeling penitent statues** are stone practice targets: they chip and crumble into dust when shot, no blood and no healing (shooting tutorial);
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
- **HUD** (`UI/WrathHUD.cs`, pieces in `UI/HudKit.cs`), in the style of comic-book shooter HUDs, with WRATH's own art: slanted bars with cut ends, dark translucent plates and chunky condensed numbers.
  - Bottom-left, the player: a blood drop on a red plate, the health number and a long slanted red bar with 10 marks.
    - Damage flashes the bar white and leaves a light tail that holds and drains; hard damage (the part that can't heal for a while) shows striped at the end of the bar.
    - Above it, the dash charges (one gold bar per charge) and the 9 relics (small slanted marks that light up in each relic's colour). Act 4 hides this panel (no health and no dash there: only a fall can kill you).
    - The panel slides in from the left when the HUD appears, and the bar fills.
  - Bottom-right, the weapon: the current weapon as a silhouette, like ULTRAKILL. It's a snapshot of its 3D model, so new weapons get an icon automatically. The slots 1-4 and a plate with its name sit beside it.
  - Top-right, style: the style points (they count up), the rank letter that fills from the bottom with the style meter, the rank word and the bonus feed. Ranking up slams the new letter in, big, with a shake; ranking down eases it back in; losing the rank fades it out; kills give it a small punch.
  - Top-centre, the boss bar (`UI/BossBar.cs`): a red BOSS tag and the boss name above a long slanted bar with four marks. It drops in from the top and fills; hits shake it, flash it white and chip slanted shards off its end, and the lost part stays as a light tail that drains away. Below 25% it pulses; the phase change flashes and turns it violet; when the boss dies it bursts into shards and falls away.
  - Centre: the crosshair and the hitmarker. Title cards ("Circle I / Limbo", "Act III"...) are a stroke of black ink with the big title and a red subtitle.
  - Subtitles of the voice lines (`SubtitleView` in `UI/HudWidgets.cs`, the same in every scene): the speaker's name (gold for the guide, red for the angel) and the line, over a dark band at the bottom.
  - Each thing has its own place on screen, so nothing overlaps: title cards above the centre, Act 4 warnings below the crosshair, key hints above the subtitles. Pops wait until a title card is gone, and an urgent warning or the final QTE closes it. The HUD hides under the menus and under the Act 3 and 4 fades (`WrathHUD.Cover`).
- **Death screen** (`UI/DeathScreen.cs`, lines in `UI/DeathLines.cs`, sound in `Core/DeathSynth.cs`), in Acts 2 and 3 (Act 4 has no death: a fall takes you back to the last checkpoint):
  - After a second of slow motion the screen cuts to black, the world freezes and its sounds stop.
  - The player's soul appears in the middle: an ember shaped like a flame that beats like a heart and sheds sparks. It trembles, cracks and shatters into falling shards. A tiny ember stays behind, glowing.
  - Lines are typed letter by letter, with a voice blip per letter. They depend on the act and on what killed you (feathers, pillars of light, the dash, Divine Judgement, the Husks, your own rocket, falling, being caught in Act 3, the colossus in Act 4), sometimes count your deaths, and always end on "ADAPT... OR DIE.". The first death of a session gets two lines; later deaths get one.
  - Somber music plays from the cut to the end: "Embers", an original loop synthesized in code.
  - Then **RISE AGAIN** (the shards fly back, the ember flares white and the level restarts) or **TITLE SCREEN**, as menu items like the pause menu's, with the controls at the bottom right.
  - Controls: R restarts and Esc goes to the title at any moment. Enter, Space, a click or A skip ahead, and arrows or W / S pick the option.
  - To change the text, edit the lists in `DeathLines.cs`.
- **Movement:** fast running, dash, slide, a slam with bounce and shockwave, wall jumps, momentum-keeping jumps and Quake-style air control.
- **Health:** enemy blood heals you when you are close, and parries heal too. Part of the damage you take is "hard damage", which blocks healing for a few seconds. Run from the fight and you don't heal: ADAPT OR DIE.
- **Weapons:**
  - **Sword of Eden:** a 3-hit combo; holding alt fire charges a thrust; strikes cut projectiles.
  - **Air combo** (sword only, Acts 1-2; off in Acts 3 and 4): the launcher throws an enemy about 4.8 m up, where it hangs for a moment at the top; hold the attack to jump up with it. Each sword hit in the air keeps you and the enemy floating (lower gravity and a small lift), up to 4 hits. The aerial slam drives the enemy into the ground with a shockwave. Bosses can't be launched. Design, numbers and a test checklist: [docs/AIR_COMBO.md](AIR_COMBO.md).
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
- **Design and math:** [docs/ACT3_RUN_FOR_YOUR_LIFE.md](ACT3_RUN_FOR_YOUR_LIFE.md) (in Portuguese) has the level flow, timings, obstacle patterns, rubber-band formulas, lighting and a map of the code.


## Act IV: Up is Down

The final fight, in **ink and paper** (pure black and white). You climb a spiral of white slabs around the **Seraph Colossus**, a living inverted cathedral, while its hand **sweeps** the slab (jump) and **slams** (leave the ink shadow). Mid-spiral it grabs the closed corridor and **flips it upside down** (hold Shift). At the top it lays its hand on the slab: climb the black fur of its forearm (hold Shift), hold on while it **turns the arm over**, get lifted to its face, hit **SPACE** in slow motion to leap and drive the Sword of Eden into its forehead, then **mash the right mouse button**. Death is only by falling, with quick respawns at checkpoints (C0-C4 on the slabs, C5 on the raised arm). Its death opens a **black hole**, and you wake up in a valley at sunset with a PS2 look (Bayer dither and 5-bit colour, spherical-harmonics ambient, sun shafts between the trees).

- **Play it:** **WRATH → Jogar Ato 4**. On the `Act4Director`: **Skip Intro** starts on the first slab, **Debug Start** jumps to a checkpoint, the raised arm (QTE), the impale or the ending.
- **Status:** the code compiles (`dotnet build` on copies of the Unity project files, 0 errors) and the shaders compile with FXC, but nobody has played it in the editor yet: the numbers were worked out on paper.
- **Design, controls, architecture and what to tune:** [docs/ACT4_UP_IS_DOWN.md](ACT4_UP_IS_DOWN.md) (in Portuguese).
