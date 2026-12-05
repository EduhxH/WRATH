# Act IV "Up Is Down" — ink & paper rebuild: handoff

**State at this commit: work in progress. Most of the new Act IV code is written, but none of it has been compiled in Unity or play-tested. The project is expected to have compile errors until step 1 below is done.**

This file says exactly where the work stopped, what is done, what is left and how to finish it.
The code comments are in Brazilian Portuguese; in-game text is in English.

---

## 1. What we are building (the brief)

The final fight, rebuilt as a **100% black-and-white "ink & paper / cel-shaded"** level (pure white, deep black, ink hatching, thick outlines, no saturated colour):

- **Boss:** a monumental Gothic **Seraph Colossus**, a living inverted cathedral. It has:
  - broken marble armour, exposed architectural ribs, torn ink mantles and floating ring joints;
  - a statue-mask face with a crown of black monoliths and a double rotating halo;
  - 6 wings made of white blades and liquid-ink feathers;
  - chalk and ink dust falling constantly;
  - a massive right arm: smooth white plates (not grabbable) and a **continuous black fur path** on the back of the forearm (grab with Shift), ending in a colossal clawed hand.
- **Removed:** all old attacks, projectiles, chase beams, Sigils, light-reflection mechanic, stamina ring, health bars.
- **Death only by falling into the abyss**, quick respawn at checkpoints, no safety platforms.
- **Phase 1 — spiral climb:** run up a spiral of white slabs (jumps, auto-vault, Shift-slide) while the boss **sweeps** (jump over the hand) and **slams** (leave the ink shadow).
- **Phase 2 — corridor:** mid-spiral, the hand grabs the closed corridor, shakes it and flips it 180°. A cartoon "HOLD SHIFT!" warning appears; release = death.
- **Phase 3 — arm:**
  - at the top the boss lays its hand on the slab; run up the hand and climb the fur holding Shift;
  - mid-arm it rolls the arm upside down (release = death);
  - it raises the arm in front of its face: slow motion (`timeScale 0.2`), the camera focuses the forehead, and a God-of-War style **SPACE** prompt appears;
  - miss → it shakes you off (death, respawn on the arm); hit → motion-warped slow-mo leap that drives the sword into the forehead.
- **Phase 4 — impale:** mash the right mouse button; a cartoon bar fills (shake, ink gushing). A full bar kills the boss.
- **Ending:** implosion into a black sphere ringed with white light; everything (player included) spirals into the hole; then the existing colour **PS2-style valley epilogue**.
- **Pacing:** Act IV should take about 2–3 minutes of a 5-minute demo, so everything is forgiving.
- **References used:**
  - nbertoa ue5-climbing-system: surface averaging, forward projection, two-context input, motion warping;
  - Deema35 parkour: vault, wall/incline handling, slide;
  - ShellFurGodot: shells + fins fur with spring/gravity/wind;
  - gsimone PS2 gist: epilogue only — Bayer dither, god rays, SH lighting, golden light, lens flare.
- The original prompt was cut off at section 5.2; we assumed the existing colour valley epilogue follows the black hole.

---

## 2. Done (written, NOT yet compiled)

All paths are under `Assets/_Wrath/`.

| File | What it does |
|---|---|
| `Scripts/Act4/Act4Tuning.cs` | Every Act IV number (v4). Defaults can still change freely: v4 was never saved in a scene. |
| `Scripts/Act4/AbyssKit.cs` | B&W palette, material names (`Act4_InkBlack`, `Act4_Fur`, ...), procedural meshes (Prism, Torus, Blade, Ribbon, Mask...), `Part/Block/Limb/GlowObject`, `InkBurst`, easing. The old colour members (GoldGlow, Sigil*, Beam, Rune...) were removed. |
| `Shaders/AbyssBlock.shader`, `AbyssCommon.hlsl`, `InkSurface.shader`, `InkFur.shader` + `Resources/Act4/*.mat` | Ink shading: outlines, hatching, paper; fur shells. Checked with FXC (DX11 compiler), not in Unity. |
| `Scripts/Act4/AbyssAtmosphere.cs` | B&W sky, fog, ink motes. |
| `Scripts/Act4/ShellFur.cs` | Shells + fins fur with spring, gravity and wind; the ink hangs down when the surface is upside down. |
| `Scripts/Act4/ClimbableSurface.cs`, `MovingSurface.cs` | Tag for grabbable fur; kinematic surfaces that carry the player (`airborneFollow`, colossus flag). |
| `Scripts/Act4/ColossusBody.cs` | The procedural Seraph Colossus: two IK arms driven by world-space `Goal[side]` (wrist, hand rotation, pole, finger curl). It has no Update; the controller calls `Animate(dt)`. Also: `RestGoal`, `PalmPoint`, `WristForPalm`, `FurCollider` (capsule on the right forearm), `FurProgress`, `SetArmColliders`, `Flash`, `SetDust`, `DetachParts` (for the ending). |
| `Scripts/Act4/ManifoldProceduralWorld.cs` | 18-piece spiral (radius 22 m, θ from 95° decreasing): Start, Plain, Vault, Stairs, Slide, Check (C1), Ramp, Stairs, Check (C2), **Corridor** (CorridorRig: pivot, gates, `Inside`, `ResetPose`), Check (C3), **FurWall**, Vault, Stairs, Slide, Stairs, **Top** (C4). Also path math (`ThetaToS`, `SToTheta`, `HeightAtTheta`, `Locate`, `PathTangent`, `Radial`), `CheckpointPose`, `MarkCheckpoint`, `SetGates(closed, instant, seconds)`, distant scenery and `BeginSuction` for the ending. |
| `Scripts/Act4/ColossusClimb.cs` | **Replaces ColossusClimbAndStamina (deleted).** Hold Shift to grab fur, WASD to climb, Space + direction to lunge, Space alone jumps off. Uses N×N surface averaging, forward-projection steps, mantle onto ledges, frames on moving surfaces, `Pinned`, `Suspended`, `ForceGrip`, `BlockGrab`. Shift on the ground with no fur in reach = slide (via `PlayerMotor.AltSlideHeld`). |
| `Scripts/Act4/MotionWarp.cs` | Named warp targets (`AddOrUpdateWarpTargetFromLocation/Component`), arcs that re-target every frame (Arc / Mantle shapes), optional real-time clock. |
| `Scripts/Act4/ParkourVault.cs` | Auto-vault low walls, mantle ledges from the ground and from the air (uses MotionWarp target "Vault"). `Block(seconds)` disables it after a knockback. |
| `Scripts/Act4/HoldToSurvive.cs` | Phase 2: Warning → Lift → Shake → Flip 180° → InvertedShake → FlipBack → Lower → Release. Attaches the player to the corridor, drives camera roll (`PlayerCamera.ExtraRoll`), `WantsHand()` tells the boss where the hand must be. Releasing Shift too long → `Failed`. |
| `Scripts/Act4/ColossusBossController.cs` | Boss state machine: Dormant, Awakening, Hunting, GrabCorridor, Offering, Inverting, Raising, Inspecting, ShakeOff, Impaled, Dying. Hunting does sweeps (tangential, rides over steps/walls with a raycast profile) and slams (ink shadow disc that tracks and locks). Hits are analytic (box test against the hand), knockback flings you off the spiral. Exposes `Telegraph`, `SweepEta`, `SlamDanger`, `ArmMustHold`, `InversionWarning01` for the HUD, and `TryRespawnOnArm()` for checkpoint C5. |
| `Scripts/Act4/AbyssKillZone.cs` | The only death: falling `killDrop` m below the last support (or below `killFloor`). White fade, respawn at C0–C4, or C5 = pinned on the raised arm. `ForceDeath(delay)` is used when letting go is fatal (corridor, inverted arm, shaken off). Armed only after the intro landing. |
| `Scripts/Act4/SwordImpaleQTE.cs` | Lead (slow-mo, camera to forehead) → Window (SPACE, real-time `qteWindow`) → Leap (MotionWarp target "Forehead") → Impale → Mash (RMB fills `Mash01`, decays, `Struggle()` knocks it back) → Done. Drives the Sword of Eden pose (`ExternallyDriven`). |
| `Scripts/Act4/Act4HUD.cs` | B&W comic HUD: starburst warnings (HOLD SHIFT!, DON'T LET GO!, JUMP!, MOVE!, !!), "SHIFT — GRAB" keycap, SPACE ring QTE + focus vignette, MASH RMB bar, pops, hints, fades, death white-out. All sprites generated in code. |
| `Scripts/Act4/Act4Director.cs` | Builds everything at runtime and wires it. Also: intro fall, `DebugStart` enum, GodMode health, hides the health/weapon/stamina panels, **runtime ink grade** (global Volume: saturation −100, contrast +22), hints and pops, pause/restart (IGameFlow). **R** in game = back to the checkpoint. |
| `Scripts/Act4/BlackHoleEndingSequence.cs` | Adapted to the new API: white ring disk, `DetachParts`, `ColossusClimb.Suspended`, ink bursts. Keeps the A/B/C/D phase structure and the async epilogue load. |
| `Scripts/Player/PlayerMotor.cs` | Added `AltSlideHeld` (slide requested by another system; never turns into an air slam). File is CRLF; keep it CRLF. |

**Deleted in this commit:** `Sigil.cs`, `SotCSwordController.cs`, `ColossusClimbAndStamina.cs` (and their `.meta`).

**New scripts have no `.meta` yet.** Unity creates them on import. Nothing references their GUIDs: they are all added at runtime by the director.

---

## 3. What is left, in order, and how

### Step 1 — make it compile (do this first)

1. Search for leftovers of the removed API and fix or delete each hit:
   ```
   git grep -nE "GoldGlow|CyanGlow|EyeColor|BeamColor|SigilColor|AbyssKit\.(Red|Teal|Rune|RestPlate|SigilGlyph|Spark|Beam)\b|SotCSwordController|ColossusClimbAndStamina|\bSigil\b|CoreLight|DetachBlocks|Stagger|\.Frozen|RestoreAtSigil|BeginTransformation" -- Assets/_Wrath
   ```
   Known places:
   - `Editor/Act4SceneBuilder.cs`:
     - help text that mentions "Debug Start Sigil" → rename to `Debug Start` (the field is now the `DebugStart` enum);
     - the Act 4 post FX profile uses saturation +4 → set it to −100. The runtime grade already forces this, but keep the asset consistent.
   - Doc comments that still name `SotCSwordController` or the old flow, in:
     - `Weapons/SwordOfEden.cs`, `Weapons/Weapon.cs`;
     - `ColossusBody.cs` near line 25;
     - `Epilogue/EpilogueDirector.cs` near line 17.
2. Open Unity and read the Console. Fix the errors file by file. The most likely ones are small API mismatches in code written without the compiler.
3. Without Unity (this machine has 8 GB RAM, so never two Unity instances), the approach was:
   - check shaders with Microsoft FXC;
   - compile C# with `dotnet build` on a copy of the Unity-generated `Assembly-CSharp.csproj` (and `Assembly-CSharp-Editor.csproj`).
   Both helpers lived in a temp folder that is gone. Regenerate the project files in Unity (External Tools → Regenerate) and run `dotnet build Assembly-CSharp.csproj`.

### Step 2 — play-test each phase with the debug starts

On the `Act4Director` in `Scenes/WRATH_Act4_UpIsDown.unity`, set:
- `debugStart` = `C0_Start`, `C1`, `C2_BeforeCorridor`, `C3_AfterCorridor`, `C4_Top`, `C5_RaisedArm`, `Impale` or `Ending`;
- `skipIntro` to skip the fall.

Things that were computed on paper and most likely need tuning:

| What | Where | Note |
|---|---|---|
| Sweep fairness | `sweepHeight` 0.15, `sweepTime` 0.5, `sweepLength` 18; HUD "JUMP!" at `SweepEta ≤ 0.55 s` | Jump window ≈ 0.3 s. Near vault walls the hand rides higher (slide under it). |
| Attack frequency | `attackInterval` (4.5, 7), `attackMinHeight` 3 | No attacks behind the boss (θ 235°–305°), in the corridor, on the fur wall or the top. |
| Hand on the top slab | `ColossusBossController.BeginOffer()` | Palm at θ = lerp(top.thS, top.thE, 0.7). Check the arm IK reaches it (upper arm + forearm = 40 m) and the forearm points out over the abyss. |
| Inversion trigger | `inversionAt` 0.4 of the fur, or `inversionAfter` 7 s | Roll axis = forearm forward. |
| Raised pose | `RaisedGoal()`: wrist root-local (−3, 43, 15), elbow (17, 42, 16) | Player ≈ 11–13 m from the forehead. |
| Leap end point | `SwordImpaleQTE.PerchLocal` (0, −1.45, 1.35) in forehead space | |
| QTE timing | `qteSlowmo` 0.2, `qteLead` 0.45, `qteWindow` 1.6 (real seconds), `warpTime` 0.75, `warpSlowmo` 0.35 | |
| Mash | `mashPerPress` 0.085, `mashDecay` 0.1, `mashStruggle` 0.06 | ≈ 12–15 clicks. |
| Grab feel | `grabReach` 2.6, `gripDistance` 0.85, `climbSpeed` 5.5, `hopUp` 9 | |
| Wing clearance | — | Not checked: wing feathers vs the Slide arch at θ −40°…−70°. |

### Step 3 — PS2 epilogue (not started)

The valley already has golden sun light, fog, hemisphere ambient and a lens flare (`Epilogue/RetroLensFlare.cs`). Missing pieces from the gsimone PS2 gist:

1. **Bayer 4×4 dither + 5-bit colour quantisation.**
   - Safest (no render pass): add `float3 PS2Quantize(float3 c, float2 pixel)` to `Shaders/ValleyCommon.hlsl`. Add the Bayer threshold (`(bayer[x%4][y%4] + 0.5)/16 − 0.5`) divided by 31, then `floor(c*31 + 0.5)/31`.
   - Call it at the end of each fragment in `ValleyTerrain`, `ValleyFoliage`, `ValleyProp`, `StreamWater` and `ValleySky`, passing `positionCS.xy`.
2. **SH ambient.**
   - In `ValleyBuilder.ApplyLighting` (around line 1204), build a `SphericalHarmonicsL2`:
     - `AddAmbientLight(sky)`;
     - `AddDirectionalLight(sunDir, golden, k)`;
     - a ground term.
   - Upload the 7 vectors like Unity's `unity_SHAr..unity_SHC` as globals `_ValleySHAr.._ValleySHC`.
   - Evaluate them in `ValleyAmbient(n)` (L0+L1+L2 formula) instead of the hemisphere lerp.
3. **God rays.**
   - Either additive dithered light-shaft quads aimed along the sun direction between the trees (PS2-era trick, no risk),
   - or a URP RenderGraph `ScriptableRenderPass` enqueued from `RenderPipelineManager.beginCameraRendering` (`cameraData.renderer.EnqueuePass`) doing a radial blur from the sun's screen position. Riskier: test that it cannot black out the screen.

Validate the shaders with FXC or in Unity.

### Step 4 — docs

- Rewrite `docs/ACT4_UP_IS_DOWN.md` (Portuguese, pt-PT style like the other docs).
- Update the README's Act IV section, controls and dev log.
- Delete this file when done.

---

## 4. Controls (Act IV)

| Input | Action |
|---|---|
| WASD / mouse | Move / look |
| Space | Jump; lunge while gripping (Space + direction); **SPACE** at the QTE |
| Shift (hold) / RB | Grab black fur; slide on the ground; hold during the corridor flip and the arm inversion |
| Right mouse / LT | Mash to drive the sword in (Phase 4) |
| R | Back to the last checkpoint (in the pause menu: reload the scene there) |
| Esc | Pause |

---

## 5. Architecture notes (read before changing anything)

- **Execution order:**

  | Order | Component |
  |---|---|
  | −80 | Act4Director |
  | −74 | HoldToSurvive |
  | −70 | ColossusBossController, ManifoldProceduralWorld |
  | −60 | ColossusClimb |
  | −58 | ParkourVault |
  | −57 | MotionWarp |
  | −55 | AbyssKillZone (LateUpdate) |
  | −50 | PlayerCamera |
  | 0 | PlayerMotor |
  | 20 | SwordImpaleQTE |

  The boss writes the arm goals and animates the body before the climb reads the fur collider.
- **Domain reload is off:** every static is reset in `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`.
- **`Physics.autoSyncTransforms` is off:** call `Physics.SyncTransforms()` after moving colliders or the player by hand.
- **`queriesHitTriggers` is on:** every physics query passes `QueryTriggerInteraction.Ignore`.
- **Player:**
  - the CharacterController never rotates; camera roll goes through `PlayerCamera.ExtraRoll`;
  - `PlayerMotor.ExternalControl = true` means another system sets the transform (climb, warp, corridor, QTE perch, ending).
- **Hand-offs:** set `ColossusClimb.Suspended = true` before another system takes the player; it releases any grip.
- **Spiral geometry:**
  - `PathTangent(θ) = (sin θ, 0, −cos θ)`; the path walks with θ decreasing;
  - `Radial(θ)` points away from the boss, which stands at the origin with its pelvis at (0, 9, 0) facing +Z.
- **Conventions:** code comments in Brazilian Portuguese, game UI text in English, README and commits in English.
