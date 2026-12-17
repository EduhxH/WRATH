# WRATH: developer guide

[← Back to the README](../README.md)

How the project is organised and the rules the code follows. Code comments and Inspector tooltips are in Brazilian Portuguese.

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

## Notes for the next developer

- **Editor menus:**
  - **WRATH → Criar Cena dos Atos 1-2** (Build Acts 1-2 Scene) rebuilds `Level1_2.unity` from code and **erases manual edits** to it. The scene only holds the player, the angel, lights and the `GameDirector`: the lobby and the sanctuary are built at runtime by `Level12World.cs`, so change the layout there.
  - **WRATH → Gerar Player_Master (prefab)** regenerates `Shared/Prefabs/Player_Master.prefab` (erases manual edits to it).
  - **WRATH → Criar Cena de Teste do Ato 3** rebuilds `Level3_Stub.unity`, a plain corridor with a `Spawn_Start`.
  - **WRATH → Criar Ato 4 (Up is Down)** and **Criar Epílogo (Vale)** build the Act 4 and epilogue scenes (and their materials) and add them to the build list; **Jogar Ato 4** / **Jogar Epílogo** open them and press Play. See [docs/ACT4_UP_IS_DOWN.md](ACT4_UP_IS_DOWN.md).
  - **WRATH → Utilitários → Gerar Materiais em Resources** regenerates the materials.
- **Menus, settings and saves:**
  - The menus are built in code: `UI/WrathMenu.cs`, camera in `UI/MenuCamera.cs`.
  - The lobby (x = 1000) and the sanctuary (x = 2000) are built in code by `Level1_2_Core/Scripts/Level12World.cs`.
  - `UI/UIKit.cs` is the UI kit: the palette (`Ink`, `Red`, `White`, `Grey`, `Dim`, `Gold`), the fonts (`UIKit.Font(Face)`: Bebas Neue, Barlow Condensed, Barlow), text helpers (`Label`, `Paragraph`, `Caption` and the stamped red `Header`), the procedural ink textures (`InkTexture`), menu items (`MenuItem`), value steppers (`Stepper`), key glyphs (`KeyGlyph`), the controls bar (`PromptBar`; the keys follow the last device used, through `InputGlyphs`) and the mesh effects (`LetterSpacing`, `VerticalGradient`, `Skew`, `AnimatedText`). `AnimatedText` must sit before any `Outline`/`Shadow` on a text; `UIKit.Animate(text)` handles that. Hint strings mark keys as `[KB|PAD]`, for example `HOLD [SHIFT|RB]`.
  - `UI/HudKit.cs` has the HUD pieces (`SlantBar`, slanted plates, the blood drop); `UI/HudWidgets.cs` the widgets the acts share (`HintPlate`, `KeyLine`, `InkPop`, `SubtitleView`); `UI/MenuGrade.cs` the red-and-black grade behind the menus (scripts that change the scene's Volume skip it with `MenuGrade.IsMenuVolume`); `UI/HudArt.cs` makes the weapon icons. `Editor/UICapture.cs` takes screenshots of every screen in Play mode from the command line (usage in its header); its `act4atk`, `act4dodge`, `act4hold` and `act4arm` sets play Act 4 by themselves and log what happens (`[Act4Sim]` lines) to hunt bugs.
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
  - Sounds: `Sfx.Play("category/name", position)` in the world, `Sfx.Play2D(...)` for the player and the UI (see [For the sound designer](AUDIO.md)).
  - Enemies use `EnemyHealth` plus `IDamageable`/`IParryable` from `Core/Damage.cs`.
  - New relics: add a factory to `SwordEnchantment.cs`, set its `circle` (0-8) and handle its `EnchantEffect` in `SwordOfEden.cs`.
  - Air combo: the rules and every number are in `Player/AerialCombat.cs` (`AirComboTuning`, on the player); an enemy's body in the air is `Combat/JuggleBody.cs`. To make a new enemy launchable, give it a `CharacterController`, add a `JuggleBody` and skip its own movement while `IsAirborne` (see `HuskEnemy`). **WRATH → Testes** spawns Husks in Play mode.
- Code comments and Inspector tooltips are in Brazilian Portuguese.
- If you ever install the glTFast package, delete `Editor/GlbImporter.cs`: both claim the `.glb` extension.


## Working as a team

- Pull before you start (`git pull`) and commit small changes often.
- Always commit the `.meta` files together with their assets.
- Two people must never edit the same scene at the same time: Unity scenes merge badly.
- Big binaries (png, wav, ogg, fbx, blend…) go through Git LFS automatically; see `.gitattributes`.
