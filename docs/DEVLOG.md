# WRATH: development log

[← Back to the README](../README.md)

Newest first: what changed, what is half done and what comes next, so anyone can pick the work up.

## 2026-12-17: a new interface in every scene

- **Done**
  - **Menus and text boxes** (title, options, pause, the sword panel, the death screen, the end of the demo, the credits): black ink with a ragged, spattered edge, stamped red headers, condensed capitals (grey at rest, white with a small square when selected), the description at the bottom left and the controls at the bottom right. Behind the menus the world turns red and black (`UI/MenuGrade.cs`), Act 4 included.
  - **HUD** (`UI/WrathHUD.cs`, `UI/HudKit.cs`, `UI/BossBar.cs`): slanted bars, dark plates and chunky numbers replace the iron-and-bronze art. `GothicArt.cs` was deleted and `GothicWidgets.cs` is now `HudWidgets.cs`.
  - **Fonts:** Bebas Neue and Barlow (SIL OFL) replace Cloister Black, which the game no longer loads.
  - **Overlaps fixed** (the end of the game had several): Act 4 warnings, the title card and the pops each have their own place on screen; pops wait for the title card, and warnings and the final QTE close it; the climb hint hides during the QTE; the HUD hides under the menus and under the Act 3 and 4 fades (`WrathHUD.Cover`); the end-of-demo screen hides the boss bar; the credits hide under the pause menu; the sword panel waits under the pause menu.
  - **Subtitles:** one view for every scene (`SubtitleView`), with a darker band so the speaker's name reads on the white of Act 4.
  - **Act 4 fixes:** the Colossus's flailing hands no longer drift toward the camera while the sword is in its head (the noise on one axis was not centred); after unpausing, the "hold Shift" moments give half a second to grab again instead of dropping you; the crosshair hides during the leap and the impale.
  - **`Editor/UICapture.cs`:** takes screenshots of every screen in Play mode from the command line (`-executeMethod Wrath.EditorTools.UICapture.Run -captureOut <folder> -captureSet main|act3|act4|act4b|act4end|epilogue`); `act4end` plays the whole ending, from the QTE to the epilogue.
- **Checked:** it compiles (0 errors, 0 warnings in `Assets`), and every screen was reviewed in screenshots taken in Play mode: title, options, HUD, combat, pause, death, end of the demo, Acts 3 and 4, the ending and the credits.
- **Act 4 bug hunt (simulated runs, `UICapture` sets `act4hold`, `act4arm`, `act4atk` and `act4dodge`):**
  - **Fixed, the sweep on stairs and ramps could not be jumped.** The hand rode at the highest step under it, so on a rising staircase it came at chest height and a jump went into it: jumping on "JUMP!" never saved you there. Near the player the hand now skims the floor they stand on (or jumped from), so a jump clears it; away from the player it still rides over the steps (`ColossusBossController.SweepPose`).
  - **Fixed, "JUMP!" came too early.** A jump clears the hand when pressed 0.37 s to 0.07 s before it arrives; the warning showed at 0.55 s, so a quick reaction landed before the hand had passed. It now shows at 0.47 s: jumping 0.11 s to 0.38 s after it works (`Act4HUD`).
  - **Checked:** the whole spiral has floor under every piece (the only holes are the jumps between pieces); the sweep and the slam warn, hit and throw the player off, who falls and respawns; with the fix the dodge test took 10 attacks (sweeps on stairs and on flat ground, with reactions from 0.11 s to 0.38 s, and slams left by running out of the shadow) with no hit; the corridor goes through every phase (warning, lift, shake, flip, upside-down shake, flip back, lower) and the player survives with Shift held; on the arm, the grip, the warning, the inversion, the raise, checkpoint C5 and the inspection all happen in order. Letting go in the corridor or on the arm falls, respawns and resets the event (read in the code). No errors in the logs.
  - **Subtitles:** the speaker's name has a dark outline, so it reads on the white of Act 4.
- **Not done:** play-testing by hand.

## 2026-12-05 (late night): the gothic HUD in every act

- **Done**
  - New shared pieces in `UI/GothicWidgets.cs`: `GothicMeter` (progress bar in a metal tube with the gem, a blade tip and marked glass; it animates, leaves an orange tail when it drops and pulses on danger), `GothicPlaque` (metal plate for hints that fits its text) and `GothicUI.KeyCap` (iron key). New art in `GothicArt`: the spiked iron `Seal`, the iron `Ring` and a `Disc`.
  - **Act 3:** the tracker shows "Temple · N m", the run to the temple as a gold meter and the angel's closeness as a crimson meter that pulses when it is on you; warnings come in like mission titles; hints sit on a metal plate.
  - **Act 4:** the comic bursts became spiked iron seals (dark core, crimson when urgent), the keys (Shift, Space, RMB) are iron keys, the QTE ring is an iron ring, the MASH bar is the metal tube with gold glass, and hints sit on a plate.
  - **Boss bars:** the Colossal Seraph now has the pixel-art boss bar too. It has no health, so the bar drains with each stage beaten (corridor, hand, arm, face) and empties while the sword is driven in; it hides during fades and scenes (`Act4Director.ShowColossusBar`). `BossBar` takes any health source (`WrathHUD.ShowBossBar`).
  - **Layout at the bottom:** boss bar (y 6-160), hint plates (y ~168), subtitles of the recorded voice lines moved up to y 225 so nothing overlaps.
  - **Credits:** the roll now opens with the official logo instead of "WRATH" in text.
- **Not tested in Play mode yet:** it compiles (0 errors, 0 warnings). The sword tutorial keeps its rows (it already gets the iron frame and the font).

## 2026-12-05 (night): air combo for the Sword of Eden

- **Done** (inspired by Devil May Cry and FlowSlayer; design and test checklist in [docs/AIR_COMBO.md](AIR_COMBO.md))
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

## 2026-12-05 (night): gothic HUD and menus, blackletter font, official logo

- **Done**
  - **Font:** Cloister Black (1001Fonts, "Free For Commercial Use" licence) for every text in the game, with title case instead of ALL CAPS (`GothicText`).
  - **HUD:** rebuilt in the layout of stylish action games: emblem, green glass health cells, gold stamina cells and relic claws top-left; the big filling rank letter, score and feed top-right; the boss bar at the bottom, redrawn afterwards as a pixel-art glass tube with a ram skull (from a reference image the user picked; redrawn in code, not copied). All the art is drawn in code (`UI/GothicArt.cs`), not taken from any other game. The slanted bars from the evening entry are gone (`HudShapes.cs` was deleted).
  - **Text animations:** `AnimatedText` gained slide, stretch, white-flash and spread entrances (`UIKit.SlashIn`, `UIKit.TitleIn`), used by mission titles, the rank word, the bonus feed, the boss name, menu titles and menu items.
  - **Menus:** the official logo on the title screen; buttons with a metal plate, the gem and a blade tip on focus; iron-framed panels and iron banner edges.
- **Not tested in Play mode yet:** it compiles; the art was checked in a mock-up rendered outside Unity.
- **Licence note:** the font licence allows embedding it in the game but not publishing the font file itself. The `.ttf` was first kept out of git; it was added later at the team's request (see *The font file* under the title menu).
- **Next:** check readability of the blackletter at small sizes (settings rows, hints) and the HUD layout next to the Act 3 tracker and the Act 4 HUD.

## 2026-12-05 (evening): new HUD, banner menus and a death screen

- **Done**
  - **HUD:** the health panel and the boss bar were redrawn in a slanted, glowing style (replaced later the same day by the gothic HUD above). The old pixel-art boss frames were removed from `HudArt`.
  - **Menus:** the title, settings and pause menus now sit in a dark banner on the left. The title has PLAY / SETTINGS / QUIT, so "press any key" is gone: `WrathMenu.OpenTitle(onPlay)` receives what PLAY does.
  - **Death screen:** cut to black, the ember soul cracks and shatters, typed lines with a voice, the "Embers" music, then RISE AGAIN / TITLE SCREEN. It replaces the old "ADAPT OR DIE" overlay in Acts 2 and 3 (Act 4 and the epilogue have no death).
- **Not tested in Play mode yet:** the scripts compile, but nobody has seen the new HUD, the menus or the death screen in the editor yet. Check them in Acts 2, 3 and 4 (Act 4 only has the HUD and the boss bar).
- **Next:** check the layout in 16:9, 16:10 and 21:9 and how loud the death music and voice are next to the game's mix.
- **After pulling:** nothing to rebuild; everything is built in code. Shared scripts that changed: `PlayerHealth.cs`, `GameDirector.cs`, `Act3Director.cs`, `WrathHUD.cs`, `WrathMenu.cs`, `UIKit.cs`, `BossBar.cs`, `HudArt.cs` (plus the new `GothicArt.cs`, the font and the logo from the entry above).

## 2026-12-05 (evening): Act 4 ink rebuild compiles, PS2 epilogue

- **Done**
  - **Compiles:** the only compile error of the ink rebuild was in `ShellFur.cs`; the game and editor assemblies now build with 0 errors. The Act 4 shaders (`AbyssBlock`, `InkSurface`, `InkFur`) and the valley shaders compile with FXC (Unity's `D3DCompiler_47`). The scene builder and `WRATH_Act4_PostFX.asset` match the runtime ink grade.
  - **Review fixes:** no ledges around the corridor (you could walk around Phase 2), no R respawn once the sword is in, the arm-turn event fires once, ShakeOff can't get stuck, the hand no longer jumps after a fall.
  - **PS2 epilogue:** `Shaders/PS2Dither.hlsl` (Bayer 4×4 + 5 bits per channel, in sRGB) at the end of every valley shader; spherical-harmonics ambient (`ValleyBuilder.UploadAmbientSH`, `ambientSunGlow`); additive sun shafts from the tree crowns (`ValleyShaft.shader`, `ValleyBuilder.BuildShafts`, `sunShafts`).
- **Not tested in Play mode yet.**
- **Next:** play each phase with **Debug Start** and tune with the table in [docs/ACT4_UP_IS_DOWN.md](ACT4_UP_IS_DOWN.md#4-afinar-no-unity); look at the valley and adjust the shafts and the SH glow by eye; time Act 4 (2-3 minutes).

## 2026-12-05 (later): Act 4 climbing made demo-friendly

The game is shown in a 5-minute slot, so Act 4 has to play in about 2-3 minutes, and climbing the colossus was too hard.

- **Done**
  - **Grabbing** (`ColossusClimbAndStamina`): walking or jumping into the golden runes grabs them, and Shift / RB grabs and lets go (`holdToGrip` brings back hold-to-hang). It never grabs through a wall. When a shake is coming, a player standing on the colossus grabs the nearest runes. Climbing off the top of a rune wall finds a ledge in front, to the sides or sticking out. Falling off while the colossus flies brings you back to the last cream plate (white flash, *CAUGHT*), and cream plates are safe during shakes. You can stab while hanging.
  - **Route** (`ColossusBody`): the rune lane is 2.9 m wide, with a dark rail on its outer side, and the middle wings no longer collide. Sigil II's niche moved left, and its right fin retracts when Sigil II breaks, so you walk from the core to the lane. The four swinging back plates are now a fixed stair of cream rest plates. A cream plate on the collar and runes on the right side of the head lead to the crown. Checked against the colliders with the player's capsule: the lane is clear from x 1.6 to 3.0 from the belt to the collar.
  - **Tuning** (`Act4Tuning`, version 3): stamina drain 2.5/s (×2 in a shake), climbing 5 m/s, reach 2 m, leap cost 6. Shakes every 16-24 s (9-13 s on the crown), 1.6 s long after a 1.4 s warning. Two full stabs per Sigil (charge 0.7 s, range 3.4 m). The angel arrives 4.5 s after landing and transforms in 7 s; the glare takes 0.7 s and the ramp stays 6 s.
- **Not tested in Play mode yet:** the runtime and editor code compile and the route was measured against the collider layout, but nobody has climbed it in the editor.
- **Next:** play Act 4 from the plaza to the black hole and time it. If it is still too long, shorten `plantTime`, `staggerTime` or `transformTime`.
- **After pulling:** nothing to rebuild. The colossus is built in code, and the saved scene picks up the new numbers because `Act4Tuning.Version` went up (values changed by hand in the `Act4Director` Inspector are replaced).

## 2026-12-05: Act 4 "Up is Down" and the ending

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

## 2026-12-04 (later): Act 3 is harder, new hazards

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

## 2026-12-04: Act 3 merged with Acts 1-2

- **Done**
  - Act 3 "Run for Your Life" is in the repository: `Scripts/Act3/`, `Scenes/WRATH_Act3_RunForYourLife.unity`, `Editor/Act3SceneBuilder.cs` and the design doc `docs/ACT3_RUN_FOR_YOUR_LIFE.md`.
  - Obstacles read from far away: danger uses the angel's ember red (veins in the cursed columns, cracks, a red haze where something will come out, red joints). Gold is kept for holy things.
  - Temple exit: a room of light behind the door, the white builds up over the last 9 m, and the health panel hides under the Act IV card.
  - Merged the teammate's Acts 1-2 (lobby, Mirror Water, sanctuary arena, floor collapse, `Player_Master`, `LevelHandoff`). Conflicts solved in `PlayerHealth`, `WrathHUD`, `WrathMenu` (their title screen kept; the old ACT III menu button is gone), `WrathArenaBuilder` (the Act 3 builder now places a `Player_Master`), the build list and this README.
- **Next**
  - Wire Act 2 → Act 3: the floor collapse must land in the Act 3 scene (`Spawn_Start`, running speed, `OnLevel3Spawned`) instead of `Level3_Stub`.
  - Make Act 3 harder: new hazards (barriers with an orb to shoot, meteors, sweeping lasers, beams to slide under, low-gravity jumps, the ceiling run at the end) on a difficulty ramp.
- **After pulling:** in Unity run **WRATH → Utilitários → Gerar Materiais do Ato 3**, then **WRATH → Criar Ato 3 (Run for Your Life)** to rebuild the scene with the shared `Player_Master`.
