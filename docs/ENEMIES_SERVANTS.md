# The Servants: goblin trial before the First Fallen (Act 2)

[← Back to the README](../README.md)

**Status:** first version for the team to review (branch `goblin-servants`). The code compiles and the models are generated, but **nobody has played it yet**: all numbers below are first guesses. Change anything you like.

**Design:** Valeri K. Idea: a goblin mage and several goblin warriors. When the hero kills the warriors, the mage raises a big goblin from their corpses. The big one cannot be killed while the mage lives, the mage never attacks the hero himself (he only buffs), and the big one is a bit slower than the hero. Meanwhile the angel watches from above.

## How the fight goes

The player comes out of the sanctuary pool as before. The angel no longer comes down straight away: it hovers about 17 m above the arena, inside its light shield, invulnerable, turning to watch the player. Three gold seals circle it.

| Wave | Who | Seal |
|---|---|---|
| 1 | 4 Acolytes | the 1st breaks |
| 2 | 3 Acolytes + 2 Lancers | the 2nd breaks |
| 3 | the Thurifer + 2 Acolytes + 2 Lancers, then the Ossuary if the Thurifer is still alive when the warriors are dead | the 3rd breaks, the shield drops, the angel fight starts as before |

- Enemies come out of the ground on an arc **opposite the player**, never behind them.
- **Spawn warning** (`GoblinSpawnBeacon.cs`): 1.6 s before each goblin comes out, a tall **red** pillar of light (taller for the Thurifer) and a closing ring on the ground mark the spot, with a rising sound; the wave banner says how many servants rise. Red so it is never mistaken for the angel's gold pillars, which hurt. The pillar stays 1.2 s after the goblin is out.
- The angel speaks the tongue of angels between waves (the existing `tongue_*` lines).
- **Restart (R) after the trial is won skips it** (the player goes straight to the angel). Back to the title brings it back.
- Turn it off: untick **Servants Trial** on the `Level12Flow` component.

## The enemies

All three models are gothic servants of the angel, not green goblins: ash-grey corpse skin with darker hands and feet, blackened iron, and the angel's own colours, crimson and gold: gold glowing eyes, a gold brand on the chest, crimson cloth with the angel's sigil (a halo with two small wings). They are its chained slaves: the warriors wear iron collars with broken chains.

<img src="images/goblins/lineup.webp" width="900" alt="The goblins at true scale next to the player and the angel">

| | Health | Speed | Damage | Notes |
|---|---|---|---|---|
| Husk (for comparison) | 55 | 8 | 20 | |
| **Acolyte** (cleaver) | 60 | 10 | 12 | one full sword combo (3 hits) |
| **Lancer** (spear) | 75 | 8 | 15 thrust, 12 throw | keeps 5–9 m |
| **Thurifer** (mage) | 90 | 9 (flees) | **none** | buffs, raises the Ossuary |
| **Ossuary** (big one) | 600 | 13 | 30 slam + 15 wave, 25 charge | invulnerable while the Thurifer lives |
| The First Fallen (for comparison) | 3500 (1750 in Act 2) | | | |

The player runs at 16 and has 100 health. Health scales with the difficulty like every enemy (`Difficulty.EnemyHealth`). The sword does 28 / 28 / 48 per combo hit.

### Acolyte and Lancer: `goblin_warrior.glb`

<img src="images/goblins/goblin_warrior_acolyte.webp" width="720" alt="Acolyte">
<img src="images/goblins/goblin_warrior_lancer.webp" width="720" alt="Lancer">

One model with two weapons; the code shows one. Hunched, long arms and bent knees, dark eye sockets with gold eyes, a grin of jagged teeth, long torn ears with iron rings, a crown of iron thorns, a crimson tabard and torn half-cape, a bone skull on the rope belt. Spear: a winged spear with a crimson pennant. Cleaver: jagged and saw-backed, with rust and a gold rune.
- **Acolyte:** runs at the player, raises the cleaver (the eyes flare = parry window) and slashes with a step forward.
- **Lancer:** circles the player at 5–9 m. Close: lowers the spear and thrusts (about 4 m reach, can be parried). Far (over 10 m): throws the spear (can be parried back) and is unarmed for 1.5 s.
- Both can be launched by the air combo, like the Husk. Parry: stagger, double damage.
- When a warrior dies, the place is remembered as a **corpse** for the Thurifer.

### Thurifer: `goblin_thurifer.glb`

<img src="images/goblins/goblin_thurifer.webp" width="720" alt="Thurifer">

The mage: an old hunched goblin bishop with a two-peaked mitre (gold cross and lappets), a crimson cope with a gold border and a gold morse, a long white beard with gold rings, a crozier with a glowing gem in the crook (right hand) and a gold censer on three chains (left hand). **He never attacks the player.**
- **Blessing of the Censer** (every ~6 s): raises his hand for 1.2 s, a gold beam reaches the 2 warriors closest to the player (or the Ossuary). Blessed: +35% speed, +50% damage, -40% damage taken for 6 s, gold aura and brighter eyes. **Hitting him for 15+ while he raises his hand interrupts it** and staggers him.
- **Ritual** (once): when every warrior is dead and there are 2+ corpses, he raises both arms for 3 s, the corpses glow and the **Ossuary** assembles itself (4.2 s, `OssuaryAssembly.cs`): a gold circle opens on the ground, bone shards tear out and swirl, its body parts rise from the corpse piles and slam into place one by one (pelvis, legs, torso, arms, head last), the swirl is sucked into its open chest, then the eyes and halo ignite and it roars with its arms spread. Kill him first and there is no Ossuary.
- **Gold chain:** while he lives, a chain of light runs from his censer to the Ossuary's chest, and the Ossuary takes no damage.
- Runs away from the player without leaving the arena. Cornered (player within 3.5 m for 0.8 s), he teleports to the far side (6 s cooldown).

### Ossuary: `goblin_ossuary.glb`

<img src="images/goblins/goblin_ossuary.webp" width="720" alt="Ossuary">

A hunched mass stitched from the warriors' corpses: a back hump with a ridge of vertebrae, an open ribcage on the belly with the angel's light inside (the Thurifer's gold chain ends there), glowing seams held by iron staples, three dead goblin heads and two small dead arms growing out of it, a left arm fused from several goblin arms, a right arm in an iron manacle with a broken chain, an open jaw full of teeth, a cracked gold halo, and the warriors' spears and cleaver stuck in it.
- **Invulnerable while the Thurifer lives.** When the Thurifer dies: "THE CHAIN BREAKS".
- **Overhead slam:** raises both fists for 1 s (very visible), hits the ground: 30 in front plus a low shockwave ring (15, jump over it). **Parry at the end of the wind-up:** stagger for 2.5 s, double damage.
- **Charge:** crouches 0.6 s, then runs straight for 0.6 s (25), when the player is 6–14 m away.
- **Weak points:** the three stuck weapons (`Stuck_1..3`), x2.5 for precise shots.
- Too heavy to be knocked back or launched.

## Files

| File | What |
|---|---|
| `Scripts/Enemies/Goblins/ServantsTrial.cs` | The waves, the watching angel, the seals |
| `Scripts/Enemies/Goblins/GoblinBase.cs` | Shared: movement, health setup, the blessing |
| `Scripts/Enemies/Goblins/GoblinWarrior.cs` · `GoblinThurifer.cs` · `GoblinOssuary.cs` | The three enemies (all numbers are public fields) |
| `Scripts/Enemies/Goblins/GoblinRig.cs` | Loads the `.glb`, finds the nodes, simple poses |
| `Level1_2_Core/Scripts/Level12Flow.cs` | 5 lines: runs the trial before `boss.Begin()` |
| `ArtSource/goblins/build_goblins.py` | Generates the 3 models and the previews (`python3 ArtSource/goblins/build_goblins.py`, needs numpy + Pillow) |
| `Resources/Models/goblin_*.glb` | The models (faceted low poly, solid colours like the angel: warrior 1,850, thurifer 2,320, ossuary 3,770 triangles; the angel has 12,300) |

The models have no skeleton: the code rotates named nodes (`Pelvis`, `Leg_L/R`, `Spine`, `Head`, `Eyes`, `Arm_L/R`, plus `Spear`, `Cleaver`, `Censer`, `Palm`, `Mitre`, `Halo`, `Stuck_1..3`). A hand-made model works if it keeps the node names and pivots. `ArtSource/goblins/previews/lineup.png` shows the three at true scale next to the player (1.9 m) and the angel.

## Still to do

- **Play-test it** and tune the numbers (wave sizes, health, blessing strength, slam timing).
- Dedicated sounds: for now they reuse the Husk and angel sounds with a different pitch.
- The Lancer's thrown spear uses the angel's feather projectile; it needs a spear mesh.
- Hand-made models and real animations, if someone has time (keep the node names).
