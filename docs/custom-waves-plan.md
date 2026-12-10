# Custom waves: design proposal

**Status:** **W0, W1, W2 and B4 (first version) built**: the wave format (§10), the waves in game (§11), the Treasure Run curve with the wave report and variant checks (§12), and the balance simulation, calibrated against the game (§13, [sim-report.md](sim-report.md), [sim-calibration.md](sim-calibration.md)). **Next: W3**, tuning (§14 says where to start), and one open question for you there.

**Goal:** Treasure Run gives the player much more power than vanilla (treasures, ascensions, POIs, custom cards), so the vanilla waves get easy. Fixed, authored waves replace them:
- **4 lanes:** very hard but doable with skill and some luck. A board of *average* power is not quite enough, especially late, so the player has to use conditional effects, synergies and the counters to the upcoming checks.
- **1 lane:** stays relatively easy, as in vanilla. It plays the same waves (§3.2).
- **Key rounds** that check one property of the defence (area, single target, armor, shield, speed, lane coverage, ...), like BTD6's round 63.

---

## 1. What vanilla does (the facts we build on)

From `SpawnManager` and [vanilla-monsters.md](reference/vanilla-monsters.md):
- **The budget is wave², whatever the lane count.** `Spawn(level * level)` spends it on random monsters: the highest unlocked tier first (tier 2 from wave 16, 3 from 26, 4 from 36), each taken with chance tier/level and costing level/tier.
- **Timing:** one monster per spawn point every 0.5 / points seconds, so **two monsters a second in total**, split over the lanes.
- **So 4 lanes are not more monsters, only more spread.** The same monsters arrive from four directions, and the defence has to cover four paths that only merge near the castle. The lane count otherwise only changes the start tile, the score and how long splits are forbidden at the start (lanes × 3 waves).
- **Tier classes:** tiers 2–4 have three classes each, and one class per tier is picked at random per run (27 combinations). Each class has a character:

  | Tier | Class 1 | Class 2 | Class 3 |
  |---|---|---|---|
  | 2 | fast and regenerating (Witch, Bat, Vampire) | armor and undead (Zombie, Skeleton, Mummy) | shield and ghosts (Ghost, Orb, Phantom) |
  | 3 | regenerating demons, teleports | armored bots, missiles | elementals with immunities |
  | 4 | polyhedra that split on death | invaders: armor, spawned missiles | shields and eyes, heals |

- **Bosses** at 15/25/35/45 (by the run's class), mini-bosses on odd waves from 17 (tier stat multiplier, scale 1.5).
- **Gold:** a kill pays its level + the number of tower types that damaged it + bonuses. So the wave's composition sets the income.
- **Monster properties a wave can test:** health/armor/shield mix, speed, regeneration, immunities (bleed, burn, poison, slow), spawning on death, teleports, haste and fortify battle cries, healers, castle damage.

## 2. What BTD6's rounds teach

From the standard round table ([Blooncyclopedia: List of rounds in BTD6](https://www.bloonswiki.com/List_of_rounds_in_BTD6)):

| Lesson | Evidence |
|---|---|
| **Introduce a new property alone and small**, then mix it in later | round 24 is a single Camo Green (plus 20 Blues); 28 is 6 Leads; 40 is one MOAB; 60 one BFB; 80 one ZOMG; 46 is only 6 Fortified Ceramics; Camo and Lead are only combined at 59 |
| **Single-unit rounds alternate with mass rounds**, so both single target and area get checked | 40/60/80/100 are one big bloon each; 49 is 343 Greens plus more; 63 is 75 Leads and 122 Ceramics |
| **Difficulty is a sawtooth, not a line.** A key round is followed by a breather | total health (RBE) 63: 14,413 → 64: 6,264; 79: 45,804 → 80: 16,656; 41 → 42 drops from 2,040 to 517 |
| **Density is a weapon.** The same bloons are much harder packed tight | round 76 is 60 Regrow Ceramics in 1.8 s; 63 is 42 s for 197 bloons; 100 is one BAD in 0.1 s |
| **Key rounds are telegraphed** a round ahead | game hints after 38 (Regrow Rainbows next), 39 (first MOAB next), 58 (Camo Lead), 62 (round 63 is coming) |
| **Key rounds check one property** each; late rounds combine them | 33 camo only; 28/30 lead only; 95 combines camo, regrow, fortified, lead and DDTs |
| **Each difficulty ends on a big single unit** | Easy at 40 (MOAB), Medium 60 (BFB), Hard 80 (ZOMG), Impoppable 100 (BAD) |
| **Income falls behind difficulty late**, so efficiency matters | cash per pop drops to 50% from 51, 20% from 61, 10% from 86, while RBE keeps climbing |
| **Endless gets a formula** on top of fixed rounds | from 81: +2% speed and +2% MOAB health per round, rising later; random rounds after 140 with a few fixed ones (163 echoes 63) |

What doesn't transfer: BTD's layers (a Ceramic bursts into children) map only loosely onto Rogue Tower's spawn-on-death monsters, and there is no Camo. Rogue Tower's equivalents of the BTD "properties" are the layer mix (armor/shield), speed, regeneration, immunities, splitting and battle cries. **Lanes are our own axis:** BTD has no "all monsters on one entrance" check.

## 3. Difficulty target

### 3.1 How much tougher: the power curve
The balance framework already measures power in **points**: 1 point ≈ 1% tougher monsters held ([balance-framework.md](balance-framework.md) §1). So:
- **P(w):** the points an average Treasure Run has gained by wave *w* over vanilla: the expected treasures by then (offer frequency, rarity mix, rarity budgets), cards, ascensions and POIs (1.5 a run × 15).
- **Toughness to neutralise it:** ×e^(P(w)/100). Computed in W2 (§12): ×2.7 at wave 20, ×10.5 at 35, ×28 at 45 (4 lanes). It is also a test of the framework itself: summing 20+ items assumes they add up, and the simulation will show whether they do.
- **Pressure on top, S(w):** the share by which the waves exceed average power, rising over the run. The framework can say what skill is worth: situational items are discounted for their breadth (b^0.3), and a player who builds around them recovers that discount; synergies are the excess on top (§8 of the framework). S(w) is set to about what a skilled player recovers.

### 3.2 Lane modes (decided)
- **The same waves in every lane mode, split over the lanes**, as in vanilla (one budget over all spawn points) and on BTD6's multi-lane maps (the rounds don't change). No toughness or count factor per mode: a swarm round is one swarm, spread over the four entrances, not a full swarm on each.
- **Several lanes are harder by nature:** the defence has to cover entrances that only merge near the castle.
- **The curve is tuned for 4 lanes:** S(w) from about 1.0 early to about 1.2–1.3 at wave 45. Average power holds the early game, falls short from about wave 25, and needs the counters to the key rounds.
- **1 lane** then comes out comfortable on its own; the simulation checks that it does (§6). 2 and 3 lanes fall in between.
- Lane checks (§4.3) only bite with several lanes; in 1 lane they are ordinary waves.

### 3.3 Income
- **Gold is set per wave, not left to the composition.** Otherwise a single-unit round would pay nothing and a swarm round a fortune.
- Each wave has a target gold G(w). Kills pay their vanilla gold scaled so the wave's total is G(w); the castle and treasure bonuses stay on top.
- **G(w) is vanilla's expected income (decided in W2).** Treasure Run's economy items are part of its power P(w), so paying more gold would count them twice. Income per toughness therefore falls behind by the stat factor on its own, the BTD lesson; tune in W3.

## 4. A wave

### 4.1 Groups
A wave is a list of **groups**, each with:
- **who:** a selector (below) and a count;
- **when:** start time and spacing (seconds between monsters; a rush is 0.1, the vanilla stream 0.5);
- **where:** the lanes (below);
- **modifiers:** below.

**Selectors**, because the tier classes are random:
- tier 1 by name (its roster is fixed);
- tiers 2–4 by position in the class (`T2#3` = the third: Vampire, Lich or Orb);
- or by role, resolved for the run's class: `Fastest`, `MostArmor`, `MostShield`, `Regen`, `Splitter`, `Healer`, `Immune`.
- Regular waves are authored by position. To keep every class combination at the same difficulty, their counts come from a toughness budget (§5).
- Key rounds use roles where the property matters ("the class's shield monster").

**Modifiers**, all built from vanilla mechanics:
- `Elite(m)`: the mini-boss treatment: stat multiplier m, scale 1.5, extra castle damage;
- `Hasted`, `Fortified`: the vanilla battle-cry effects from spawn;
- `Regen(+x)`;
- `Shielded(x)`: adds a shield layer (a Rogue Tower answer to BTD's Fortified);
- `Bounty(x)`: its share of the wave's gold.

### 4.2 Timing and density
- Group spacing and start times replace the vanilla 2-a-second stream.
- Static metrics per wave: total toughness by layer, count, length, density, and a **rush index** (the toughness arriving in its densest 5 s).

### 4.3 Lanes
Groups can be sent:
- `All` (split like vanilla);
- `Furthest` (the longest path);
- `Nearest` (the shortest: little time in range);
- `One` (a random lane, the same one for the whole group);
- `Rotate` (lane by lane).

Lane checks ("Flank": everything down one lane) test whether the defence covers its weakest entrance.

### 4.4 Rhythm
- **Per decade:** build-up waves, a key round or boss, then a breather.
  - Bosses stay at 15/25/35/45 with authored escorts.
  - Tier unlocks at 16/26/36 open with an **introduction**: a few of the new tier alone.
- **Sawtooth:** a key round at 1.2–1.5× the curve, the next wave at 0.7–0.8×.
- About **10–12 named key rounds** in 45 waves; none of the 4-lane mode's late checks can be beaten by raw average power alone.

### 4.5 Telegraphing (decided: a development aid, removed before release)
- Between waves (while the Expand buttons show), a **next-wave panel** lists the groups: counts, lanes and modifiers. A key round shows its **name and a one-line warning**.
- **Decided:** like BTD6's rounds, the waves are meant to be **learned**, so the preview goes before release. It stays for now because it helps development. It has its own setting (`Waves.Preview`); turn it off by default in M9.
- Whether a short key-round warning should remain without the full preview is open for that point.

### 4.6 Key rounds of the draft (to refine together)

In the first draft (`WaveBookLogic`). Key rounds avoid multiples of 5, the Colosseum's champion waves; each is followed by a breather (0.75–0.85).

| Wave | Name | Pressure | Checks | Contents (classes 1/1/1, shapes at vanilla scale; ×F on top, §12) |
|---|---|---|---|---|
| 6 | Iron Line | 1.25 | armor damage | 8 Armored Goblins |
| 11 | The Horde | 1.3 | area | 98 Goblins and 49 Orcs in 10 s |
| 13 | Giants | 1.25 | single target | 4 Cyclopes at ×4 stats, 4 s apart |
| 15 | boss | 1 | | Boss15 with Cyclopes, Armored Orcs and Rams |
| 16 | (introduction) | 0.85 | | 3 of the tier-2 class's first monster lead the wave |
| 19 | Battering Rams | 1.3 | overflow | 40 Rams (each breaks into five) |
| 22 | Stampede | 1.25 | speed, slows | the class's fastest, hasted (102 Bats) |
| 25 | boss | 1 | | |
| 26 | (introduction) | 0.85 | | tier 3 |
| 28 | Shield Wall | 1.25 | shield damage | the most shielded of tiers 2 and 3, +50% shield |
| 31 | Flank | 1.15 | lane coverage | a normal wave, all down the nearest lane |
| 33 | Unyielding | 1.25 | burst damage | the immune monsters (or healers, or regenerators, by class) |
| 35 | boss | 1 | | |
| 36 | (introduction) | 0.85 | | tier 4 |
| 38 | The Rush | 1.4 | area under density | 180 tier-3 monsters in 19 s, then 2 elites (the round-63 analogue) |
| 41 | Colossi | 1.3 | single target | 5 of the class's toughest at about ×45 |
| 43 | Everything | 1.35 | all of it | fast, shielded, armored, immune and splitting groups, rotating lanes (the round-95 analogue) |
| 45 | final boss | 1 | | boss with escorts |

### 4.7 Interactions
- **Castles:**
  - Castle Town's 1.5× monsters multiplies group counts.
  - The Colosseum's champion wave replaces every 5th wave (it already uses that wave's toughness × 1.2), so key rounds should avoid multiples of 5, or the Colosseum keeps them and shifts its champion.
- **POIs:**
  - The Lizard Nest's wave and the Blood Ritual's attacks stay on top.
  - The Soul Urn, Lizard Nest and Wizard's Tower read `WaveModel` for their numbers; in Treasure Run they must read the custom waves instead.
- **Monster Mode** cards still stack on top.
- **Endless (after 45, decided, not a priority):** vanilla's generated waves (with vanilla's own +5% a wave), every monster times `WaveCurve.EndlessFactor` = wave 45's stat factor (power × pressure, ×34.8), so they stay non-trivial (§11, §12).

## 5. Authoring

Waves are pure data in one file (`src/TreasureRun/Waves/WaveBookLogic.cs`), linked into the offline tests like the other `*Logic.cs` files. One line per wave or group:

```csharp
// regular wave: a mix; counts come from the wave's toughness budget, so retuning the curve rescales it
Regular((T(3, 3), 0.3), (T(4, 4), 0.4), (T(4, 5), 0.3)),

// key round: hand-authored, with its pressure against the curve and its warning
Key("The Rush", "A packed rush of monsters with two elites behind it: area damage under pressure.", 1.4)
    .Add(Share(T(3, Role.Weakest), 0.4).Every(0.15))
    .Add(Share(T(3, 4), 0.4).Every(0.15).At(2))
    .Add(Elites(T(3, 5), 2, 0.2).Every(1).At(18).Via(LaneRoute.Furthest)),

Breather(0.75, (T(4, 1), 0.5), (T(4, 2), 0.5)),
```

- **Regular waves** are mixes. Their counts are solved from the curve, so the whole run stays consistent when the curve moves, and every class combination gets the same toughness.
- **Key rounds** are written in full: their *pressure* against the curve is explicit, and so is the breather after them.
- Bosses keep their vanilla monster; the wave line adds the escort.

## 6. Checking the waves

Five layers, from instant to slow. The first three need no game:

1. **Static metrics** (offline, instant, every build). For each wave and each of the 27 class combinations: toughness by layer, count, length, density, rush index, gold.
   - A test checks the shape: smooth growth along the curve, the sawtooth where it is authored and nowhere else, gold on G(w).
   - The output is a **wave report** (`docs/wave-report.md`, like the balance report) with the curve and each key round marked.
2. **Formulas on board variants** (offline, seconds). The evaluator's headroom of each reference-board variant against each wave.
   - **A key round is a real check when the variants disagree:** The Horde must be held by the area-heavy variant and missed by the single-target one, Colossi the reverse. Each key round declares the variants it should pass and fail, and a test checks them.
   - Absolute numbers are uncalibrated here (the framework normalises to its reference boards), so this layer judges waves *against each other*.
   - It needs **Treasure Run reference boards** (average power by wave) and **4-lane variants** (coverage over four entrances): new boards, authored like the current ones.
3. **Simulation (B4).** `SimWorld` plays the waves: spawner, several lanes merging towards the castle on generated maps, vanilla towers, leaks and castle health. This answers the absolute question: *does an average board hold wave w, and how much does it lose?*
   - Targets in 4 lanes:
     - the average board holds the early waves with small leaks, loses more at the key rounds, and would fall around waves 35–40;
     - the right variant for each check (the "skilled" board) survives.
   - Target in 1 lane: the average board survives with health to spare.
4. **In game.** A `waves solo` scenario, as `poi ritual solo` did for the Blood Ritual: it builds a reference board in game (god mode, other effects off), plays waves at ×4 and counts the leaks per wave.
   - It calibrates the simulation the way the Blood Ritual's solo runs calibrated its attacks.
   - Dev commands: `waves list`, `waves show <n>`, `waves jump <n>`.
5. **Playtests and recordings.** Your 4-lane runs, then the run recorder (B5): leaks per wave against the prediction.

## 7. Order: together with B4

**Decision:** together with the balance simulation, wave system first.
- **Waves before B4 would be tuned blind.** The formulas only judge relative to the reference boards; they can't say whether a board *holds* a wave. Tuning "average power is not quite enough" needs absolute leaks, and only the simulation (or many playtests) gives them.
- **B4 before waves would calibrate against the wrong waves.** B4 needs a wave spawner model, reference boards and benchmark waves. Building it around vanilla's random waves, then replacing them, wastes the calibration.
- **They feed each other.**
  - Fixed waves make the simulation deterministic (no random composition), so its results are cleaner.
  - Authored key rounds are the best benchmarks for its calibration loop: the "does the area variant hold The Horde" checks are exactly what the formula/simulation comparison needs.
- **The wave system doesn't need the simulation:** the format, spawner, telegraph panel, power curve and static report come first, and a first draft can be tuned by the formulas and a few playtests meanwhile.

## 8. Steps

| Step | Content | Needs |
|---|---|---|
| **W0 Format** (built, §10) | `WaveBookLogic` (groups, selectors, modifiers, lanes, budgets, gold); resolution for all 27 class combinations; offline tests | — |
| **W1 In game** (built, §11) | the Treasure Run spawner replacing `SpawnManager.Spawn` (bosses, castle and POI hooks, `WaveModel` switched for POIs and the balance framework, endless); the next-wave panel and key-round warnings; dev commands; scenario | W0 |
| **W2 Curve and draft** (built, §12) | the power curve P(w) from the framework; pressure for 4 lanes; static wave report; 4-lane board variants; the first full 45-wave draft with key rounds; variant checks | W0, the framework |
| **B4 Simulation** (first version built, §13) | as planned ([balance-framework.md](balance-framework.md) §6), built around the waves: spawner, multi-lane maps (the map-growth simulation from the POI odds), leaks; calibrated by `waves solo` | W1, W2 |
| **W3 Tuning** | iterate the waves against the targets in the simulation; playtests in 4 and 1 lanes | B4 |
| **B5 Recordings** | unchanged (M9): recorded boards and leaks confirm it | W3 |

## 9. Decisions (answered 2026-11-30)
1. **Next-wave preview:** it goes away eventually; the waves are meant to be learned, like BTD6's. It stays during development (setting `Waves.Preview`, §4.5).
2. **Lane scaling:** the same waves in every mode, split over the lanes, no factor (§3.2).
3. **Bosses:** free to move, duplicate or change the vanilla bosses, or **invent new ones** (models, animations and sounds are ours to make) wherever one serves a purpose. For now the vanilla bosses stay at 15/25/35/45.
4. **Endless:** not a priority. Vanilla's generated waves with a modifier so they aren't trivial (§4.7, §11).
5. **Key rounds:** keep the draft's (§4.6). You will play a whole run once M8.5 is done; wishes come then. **Custom monsters** are an option too, when one serves a purpose (testing the defence for a specific weakness).
6. **Review points:** you play a full run after M8.5. Until then, tune with the tools (§6).

## 10. Built: W0 (the format)

All pure, offline-tested; nothing runs in game yet.

| File | Content |
|---|---|
| `src/TreasureRun/Waves/WaveLogic.cs` | the model (`Wave`, `Group`, `Pick`, `Role`, `LaneRoute`, `WaveKind`, `TierClasses`), the builders (`W`), the curve (`WaveCurve`), the resolution (`WaveResolver`), the rules (`WaveRules`) and a readable summary (`WaveReport`) |
| `src/TreasureRun/Waves/WaveBookLogic.cs` | the 45 waves of the first draft |
| `src/TreasureRun/Balance/WaveModel.cs` | `WaveModel.Of`: the balance framework's stats for explicit monsters, so the custom waves are counted exactly like vanilla's (children, periodic spawns, heals) and can replace `WaveModel.Get` for the framework and the POIs in W1/W2 |
| `tests/TreasureRun.Tests/WaveTests.cs` | the rules on the whole book, the selectors per class, budgets, elites, timing, the accounting; writes `tests/out/wave-report.md` (W2: also the curve and the variant checks) |

**How a wave resolves** (`WaveResolver.Resolve(wave, classes)`, the same in every lane mode):
- **Who:** each group's `Pick` becomes a monster for the run's classes. Only monsters whose level the wave has reached count, as in vanilla: an index past them, or a role with no candidate, is an error.
- **Budget:** the target is `WaveCurve.Toughness(wave) × pressure`.
  - Fixed groups (a count alone, such as introductions and mini-bosses) are taken off first.
  - Share groups split the rest: their counts are rounded, or, for `Elites(who, count, share)`, their stat multiplier is solved.
  - Toughness is a monster's own layers × its multiplier (+ `Shielded`), plus its children, periodic spawns and heals (`WaveResolver.Unit`, from `WaveModel.Of`).
- **Timing:** groups without `Every` share the vanilla pace (two monsters a second in total, interleaved); groups with `Every` run on their own, from `At`.
- **Gold:** the wave's target (`WaveCurve.Gold × pressure`) is split by vanilla kill gold × `Bounty`; each group gets a multiplier on its kills' gold.
- **Rush index:** the toughness in the densest 5 s over an even spread.
- **Mini-bosses:** odd waves from 17 get the vanilla mini-boss (the class's monster in turn, ×tier, +4 castle damage, 50% chest) as a fixed group.

**The curve** was vanilla strength in W0 and W1; W2 added the stat factor (§12).

**Rules** (`WaveRules.Check`, a test), for every wave and all 27 class combinations:
- waves 1–45 exist; the vanilla boss is on 15/25/35/45 exactly;
- key rounds are named, carry a warning and sit at or above the curve; regular waves sit on it; breathers and introductions below it;
- a key round above 1.15 is followed by a wave at most 0.9 (or a boss);
- every group resolves; tiers 2–4 only from their unlock waves (16/26/36);
- toughness within 12% of the target, plus half a monster per rounded group;
- gold exactly on its target; no stream longer than 150 s.

Also checked: pressure averages about 1 over the run, there are 10–12 key rounds, and none falls on a multiple of 5.

## 11. Built: W1 (in game)

Treasure Run plays the book's waves 1–45 when the setting `Waves.Custom` is on (default); later waves (endless) stay vanilla.

| File | Content |
|---|---|
| `src/TreasureRun/Waves/WaveSpawner.cs` | the spawner (Harmony): swaps `SpawnManager.Spawn`, holds back vanilla's mini-boss, spawns the groups, sets the kill gold |
| `src/TreasureRun/Waves/CustomWaves.cs` | on/off, the run's tier classes, a wave as it spawns in this run, the castle's count multiplier, the announcement text |
| `src/TreasureRun/UI/WavePanel.cs` | the wave panel |
| `src/TreasureRun/Debugging/WaveScenario.cs` | scenario `waves` |

**Spawning** (`WaveSpawner`):
- `SpawnManager.Spawn`, the wave's coroutine, is swapped for the custom one whenever the book has the wave.
- **Bosses:** the vanilla boss still comes from `StartNextWave`. Its mini-boss call there is held back, and the wave's mini-boss group calls `SpawnMiniBoss` at its time instead: same monster, name, 1.5× size, +4 castle damage and 50% chest.
- **Schedule:** monsters are released by the wave's game time, frame by frame (waiting once per monster would stretch a rush at high game speed).
- **Lanes:**
  - `All`: monster by monster over the spawn points, like vanilla;
  - `Furthest` / `Nearest`: by the spawn point's distance from the castle. A new tile's waypoints only learn that distance in their `Start`, a frame after the wave begins, so the spawner calls `UpdateDistance()` on them first (without it, the first monsters of a Flank went to the newest lane);
  - `One`: a random point for the whole group;
  - `Rotate`: the group split into consecutive blocks, one per point.
- **Stats:** a stat multiplier or extra shield scales the spawned monster's base stats, then `SetStats(1)`, so monster cards still apply on top.
  - Elites: 1.5× size, extra castle damage, "Elite" before the name.
  - `Hasted`: vanilla haste 60% from the start; `Fortified`: 6 s; `Regen`: extra health regeneration.
- **Gold:** each monster's vanilla gold (level + bonus) is scaled by its group's factor, rounded at random so the average is exact. The tower-type part and card bonuses stay on top.
  - Monsters a battle cry spawns (children, missiles) inherit their parent's factor (`BattleCry.Cry` sets it for the `SetStats()` call of each child).
- **Castles:** counts are multiplied by the castle's `SpawnCountMultiplier` (Castle Town 1.5), keeping each group's length. A Colosseum champion wave is 0: only the mini-boss and the boss come, beside the champion.
  - The champion's strength also takes `WaveCurve.Power`, and so do the Lizard Nest's lizards (`LizardNestLogic.MeanMonster`): both keep up when W2 makes the waves tougher.

- **Stuck waves:** vanilla ends a wave only when its enemy list is empty, so a monster destroyed without being taken off the list would hold the wave forever. During a Treasure Run, destroyed entries are dropped every frame (`SpawnManager.Update` prefix). A scenario did exactly that (`balance-area`'s dummies; fixed too).

**Endless** (`WaveSpawner`, `WaveCurve.EndlessFactor`):
- Past wave 45 the book has no wave, so vanilla's spawner generates it, with vanilla's own endless scaling.
- Every monster spawned then, battle-cry children included, gets its base stats × `EndlessFactor`. In W1 that was ×1.3; since W2 it is the last book wave's stat factor (×34.8, §12).
- The scaling hooks `Enemy.SetStats(int)`, once per monster per wave (since W2 for every custom wave, §12).

**The wave panel** (`WavePanel`): a framed panel at the top left. It only exists with `Waves.Preview` on (a development aid, §4.5).
- **Between waves:** the next wave: "Next: wave n", a key round's name in red and its warning, "New monsters lead this wave" for an introduction, the boss and the mini-boss (by its vanilla name), then a line per group.
  - Each line: count, elite, monster, and in brackets its stat multiplier, hasted, fortified, extra shield or regeneration, rush (under 0.3 s apart) and lane.
  - The counts include the castle's multiplier; the Colosseum's champion waves say so.
- **During a wave:** the running one.

**Dev commands:**
- `waves` or `waves list`: the book for this run's classes;
- `waves show <n>`: one wave in full, with its toughness, gold, length and rush index;
- `waves jump <n>`: wave n comes next.

**Scenario `waves`:** for waves 5, 11, 13, 17, 22, 28 and 31, killing monsters as they come so nothing leaks before it is counted:
- the panel announces the wave (a key round with its name and warning);
- every group spawns its count, with its stat multiplier and shield (2%), elite size and haste;
- the Flank comes down the shortest lane, and groups spread over their planned time (15%);
- exactly the planned mini-boss, not vanilla's on top;
- the kills pay the wave's gold (10%), plus any per-kill card bonus picked between waves. In practice they were within a few gold.
- **Endless:** wave 46 is generated by vanilla, and its monsters come with ×`EndlessFactor` their prefab's stats. Vanilla's endless flag is off while the wave starts (its EndlessBuff would stay for the rest of the run) and on while it ends (or vanilla would declare victory).
- It restores the level it started from, since late waves make vanilla close the map with dead ends, which later scenarios need open.

**Other scenarios with custom waves:** a custom wave of many weak monsters can stream for up to 150 s (Stampede: 102 Bats over 51 s), longer than a vanilla wave of the same budget.
- The shared helper that ends a wave (`PoiScenarios.OpenButtons`) now waits up to 180 s of game time, and so does the Blood Ritual's.
- Bladestorm, Beam Cannon and the Particle Accelerator end a wave left running before they measure against dummies.
- The Blood Ritual refills the bank before measuring its infusion. Its "no more mana" check now reads the ritual's own count, because towers spend mana on their shots.
- `scenario all` with custom waves: 705 passed, 2 failed. Both (`bladestorm`'s safe dummy, the Laboratory's Haunted House tax) fail with vanilla waves too.

## 12. Built: W2 (the curve)

**The power curve** (`Balance/RunPower.cs`, pure, linked into the tests): P(w), the points a Treasure Run has gained over vanilla in wave *w*, counted from the real reward sources rather than an average rate.
- **What Treasure Run adds over vanilla** (castles and meta upgrades are the same in both modes and left out):
  - **level-up draws** every 3 waves with 3 slots, each slot a treasure with `LevelUpTreasureSlots.Chance` (3% + 0.6%/wave). With *j* treasures the player takes the best (pick factor 1 / 1.075 / 1.15); with none, a whitelisted card (`Pools.CardPick` 4.5). Vanilla would have given a vanilla card (`VanillaCardPick` 1.5, an estimate: the report's vanilla cards have a median of 0–1);
  - **boss chests** at 15/25/35: vanilla's `Random.Range(1, 3 + lanes)` drops, so 3.5 at 4 lanes and 2 at 1 lane, each a 1-of-3 treasure offer (`Pools.TreasurePick`) where vanilla offers a card;
  - **mini-boss chests:** 50% on odd waves from 17;
  - **Points of Interest:** `SectionsPerRun × OmenChance` (about 1.47 a run) at `Pools.PoiBudget` (15), spread evenly over the run.
  - Not counted: tree chests (they need a tree card first), luck and Treasure Sense (part of their items' points).
- **Held share 0.85:** item points are taken at a good moment (the 80th percentile of the value curve). A pick at a random wave realises about b_t^0.7 of that; the treasures' mean timing breadth is 0.78, giving 0.84.
- **Ramp of 3 waves:** a new item counts a third, two thirds, then all of its worth (gold becomes towers, the player builds around it). Without it, boss 15's chests would double the curve in one wave.
- **Stacking over 6 axes:** P = 100·K·ln(1 + Σ(e^(p/100) − 1)/K) with K = 6 (damage, attack speed, reach, control, economy, survival). Items add up within an axis and multiply across axes. Plain log-additive points would treat ten +20% damage items as ×6 instead of ×3. At wave 45 this gives 333 points instead of 411 (×28 instead of ×61).
- All its constants are uncalibrated estimates (listed in `balance-todo.md`); B4 checks them.

**The curve** (`WaveCurve`, at 4 lanes, the tuning target):

| Wave | 10 | 15 | 16 | 20 | 25 | 28 | 35 | 38 | 45 |
|---|---|---|---|---|---|---|---|---|---|
| P (points) | 14 | 25 | 45 | 100 | 130 | 196 | 235 | 296 | 333 |
| Power e^(P/100) | ×1.1 | ×1.3 | ×1.6 | ×2.7 | ×3.7 | ×7.1 | ×10.5 | ×19.2 | ×27.8 |
| Pressure S | 1.00 | 1.01 | 1.02 | 1.05 | 1.10 | 1.13 | 1.20 | 1.22 | 1.25 |
| **Stat factor F** | ×1.1 | ×1.3 | ×1.6 | ×2.9 | ×4.0 | ×8.0 | ×12.6 | ×23.5 | ×34.8 |

- The boss chests dominate: at 4 lanes they bring 10.5 of the 23 treasures by wave 45. 1 lane has fewer (18.7 treasures by 45, P 284, ×17 instead of ×28), so it meets the same waves with less power but at full density on one path. B4 has to show that it stays comfortable (open in `balance-todo.md`).
- **Pressure S(w):** 1 up to wave 10, rising smoothly to 1.25 at 45 (1.10 at 25, 1.20 at 35). A hand curve standing for what a skilled player recovers; uncalibrated.

**How the factor is applied** (decided in W2):
- **Shapes stay at vanilla scale:** counts, elite multipliers and timing are solved against vanilla's budget × the wave's own pressure, so the monster counts stay vanilla-like and readable (wave 45: 89 monsters).
- **Every monster of the wave** is multiplied by F = Power × S: health, armor, shield and regeneration. That covers groups, the boss, the mini-boss, battle-cry children, Lizard Nest creatures and Colosseum champions. It happens in `Enemy.SetStats`, once per monster per wave (`WaveSpawner`), the same hook endless uses (endless: wave 45's F). The Colosseum and the Lizard Nest no longer apply a power factor of their own.
  - Periodic heals from battle cries are flat in game and not scaled. The stats count them scaled, a small overestimate.
- **POI damage follows F in game:** the Wizard's Tower, the Blood Ritual and the Lightning Trap multiply their `*Logic` damage by `CustomWaves.Scaled(damage, wave)`, so a POI keeps its share of the monsters' health. The `*Logic` values stay at vanilla scale, because the balance framework rates them against vanilla's waves.
- **The framework stays at vanilla scale** (decided): items and POIs are rated on vanilla boards against vanilla waves. Under log-additive points a Treasure Run board is the vanilla board × e^(P/100) and a custom wave the shape × F, so the ratings carry over. B4 tests exactly this.
- **Gold stays vanilla's** (§3.3).
- **The wave panel** shows the factor ("Monsters ×12.6 vanilla toughness").

**The wave report** ([wave-report.md](wave-report.md)): written by `WaveTests.WritesTheReport` to `tests/out/wave-report.md`; copy it to `docs/` after wave or curve changes. It holds:
- the curve with its sources;
- every wave with its F, toughness range, ×vanilla, counts, length, rush and gold;
- the variant checks.

**Variant checks** (`Waves/WaveFitLogic.cs`, §6.2). A fit compares how a reference-board variant meets the key round's shape with how it meets vanilla's wave in the same lane mode, relative to the mixed board's fit. It is averaged over the 27 class combinations.
- **4-lane boards** are the reference boards with `Lanes = 4`: the evaluator splits the density over the lanes. A wave whose toughness mostly takes one lane (Flank) is met at full density. Lanes are modelled as density, not coverage.
- **The comparison is in the same lane mode**, because 4 lanes thin out every wave and favour single-target boards in general. That is the mode's property, not the round's.
- The stat factor cancels out, so the shapes are compared at vanilla scale (`Board.Faces`, a new evaluator input: the wave a board faces instead of vanilla's).
- **Each key round declares** the variants it favours (fit ≥ 1.05) and punishes (fit ≤ 0.95), with `Favouring` and `Punishing` in the book. `WaveTests.KeyRoundsTestWhatTheyClaim` checks them at 4 lanes. All pass:

| Round | Favours | Punishes |
|---|---|---|
| The Horde | Area 1.06, Cannon line 1.15 | Single target 0.85, Tall 0.68 |
| Giants | — | Damage over time 0.67, Area 0.92, Cannon line 0.87 |
| Battering Rams | Area 1.40, Cannon line 1.79, Damage over time 1.31 | Single target 0.69, Tall 0.58 |
| Stampede | — | Damage over time 0.76, Area 0.88 |
| Shield Wall | — | Area 0.85, Cannon line 0.87 |
| Flank | — | Single target 0.63, Tall 0.66 |
| Unyielding | — | Damage over time 0.93 |
| The Rush | Area 1.46, Damage over time 1.24, Cannon line 1.15 | Single target 0.77, Tall 0.79 |
| Colossi | — | Area 0.66, Damage over time 0.70, Cannon line 0.80 |

- **What the formulas don't see:**
  - Iron Line (armor) and Everything (by design) show no variant difference.
  - Single-target boards don't come out favoured by Giants and Colossi at 4 lanes (0.91, 0.93; at 1 lane 1.05, 1.07).
  - Shield Wall favours no variant; the Mana board, with its shield-hitting Tesla Coils, is at 1.01.
  - Flank is read as density, not as a test of covering the shortest lane.
  - These are noted for B4, which models lanes and placement.

**Tests:** `ThePowerCurveGrowsFromTheRewards` (P only grows; ×2–4 at wave 20; boss 25 shows; more lanes give more; stacking is below the plain sum; the stats carry F) and `KeyRoundsTestWhatTheyClaim`.

**In game:** `scenario waves` now checks that every group (the mini-boss included) comes with F × its group multiplier of its prefab's stats, and that endless monsters come with ×F(45). The Lizard Nest, Wizard's Tower, Blood Ritual and Lightning Trap scenarios expect the scaled values.
- Scenario dummies (`ScenarioContext.Dummy`, named `TR_Dummy`) keep the stats they are given: the factor skips them.
- `waves state` also prints game over and castle health.
- Results: `scenario waves` 84/84. `scenario all` 694 passed, 5 failed:
  - two baseline failures (`bladestorm`'s safe dummy, the Laboratory's Haunted House tax);
  - three that don't involve monster stats: a Ballista's damage from its tile's height, no free 3×3 for the Mega Mortar on that map, and the Ley Line's mana over a short wave. Run alone, `ascension-attach` and `ley-line` pass; `mega-mortar` depends on the random map (it passed once and failed once on its own).
  - A first run stalled after wave 2 (a wave left running by `mega-mortar-hill` never ended, so the POI scenarios found no Expand button). It did not happen again in the second run or in a shorter reproduction; `waves state` now prints game over and health to catch it if it returns.

## 13. Built: B4 (the simulation, first version)

**What it is:** an offline simulation of whole waves on generated maps, in `tests/TreasureRun.Tests/Sim`, built on the vanilla damage port (`SimDamage`). Five layers:
- **Maps** (`SimMap`): 7×7 tiles grown from the start tile one per wave, as `TileManager.SpawnNewTile` does. Turns are weighted left / straight / right 8 / 16 / 8, splits 2 each when allowed, and a dead end where nothing fits or where the open ends would outlast the waves. The player extends the shortest lane first. Every open end and dead end is a spawn point with its route to the castle.
- **Boards** (`SimBattle.Place`): a reference board's whole towers placed on free cells. Groups take turns; each tower takes the best of 4 random cells, scored by the path it covers on each route with diminishing returns per route (√), so every lane gets covered before one is stacked. Tower stats come from the evaluator (`Evaluator.StatsOf`, now public), so the simulation and the formulas share one source.
- **Arena** (`SimArena`):
  - towers by attack shape: single, blast, pulse, line, pierce, dropper, mines, saw, sword, mark and plane; with accuracy and mana; towers start each wave ready to fire, as vanilla's timer keeps counting;
  - monsters from the roster, × multiplier × stat factor, with their death children, armor- and shield-break spawns, periodic cries (spawns, heals, haste, fortify), regeneration and immunities; speed = base × (1 − slow + haste), as vanilla's;
  - leaks cost their castle damage.
- **Waves:**
  - custom ones from `ResolvedWave` (timing, routes, modifiers);
  - vanilla ones from `WaveModel.Draw`, a new concrete draw with the same rules as the model, at vanilla's pace: 2 monsters a second **per spawn point**.
- **Headroom** (`SimBattle.Headroom`): the largest factor on every monster's health, armor and shield at which the board holds the wave (at most 1 castle health lost), by doubling and bisecting.

**Calibration** (`scenario sim-calibrate` → `console/sim-calibration.txt` → `tests/TreasureRun.Tests/Data/` → `SimCalibrationTests.ReplaysTheGame`, [sim-calibration.md](sim-calibration.md)):
- **The recording:** in game, on the vanilla castle and with god mode, the scenario grows the map by 10 tiles and builds 4 Ballistas and 2 Mortars along the longest route. It then plays waves 4, 8, 11, 13, 16, 18 and 20. It records the real routes, the towers' real stats, every top-level spawn with its stats and time, and the result: kills, leaks, castle damage, seconds and damage by tower type.
- **The replay:** the offline test plays exactly that in the arena and asserts leaks within 30% (or 3) and each tower type's damage within 35%.
- **Result:** leaks, kills, castle damage and wave length match (Horde: 55 kills in game, 62 simulated). Ballista damage agrees within about 15%. The Mortar needed one fitted constant: `SimArena.BlastFactor` 0.85, the effective share of its blast radius (the shell lands where the crowd has moved on).
- **Not calibrated yet:** the other tower types (the Tesla Coil found no free cell; flame, cannon, obelisk, frost and the rest have no recording) and 4-lane maps.
- **Leaks are counted at `Enemy.AtEnd`,** through a new event `CastlePatches.EnemyReachedCastle`, before any castle handles them: the Arcane Spire turns leaks into kills with mana. Test launches now use the vanilla castle (`start 1 rogue_tower tr`).

**The report** ([sim-report.md](sim-report.md), explicit test `SimBattleTests.WritesTheSimReport`, about 2.5 minutes). Each value is the median of 3 maps, each with its own tier classes.
- **The absolute level of the reference boards is too low late.** Against vanilla's own waves in 1 lane they hold up to about wave 10 (H 2.2 at wave 5, 1.0 at 10). After that they fall short: H 0.5 at wave 15 (they don't kill the first boss), 0.5–0.9 from 20 to 45. An average vanilla player finishes vanilla, so the authored boards are lighter than real ones. The formulas never noticed, because they only use ratios.
- **So the waves are judged relative to vanilla:** margin = (shape H / S) / vanilla H, which is the board normalised to just hold vanilla's wave in the same lane mode (the framework's "average"). Above 1 the Treasure Run wave is no harder for an average board than vanilla's; below 1 it falls short.

| | regular waves | bosses | key rounds below 0.8 |
|---|---|---|---|
| **1 lane** | 0.9–1.2 | 0.7–1.05 | Colossi 0.23, The Rush 0.47, Iron Line 0.77, Giants 0.82 |
| **4 lanes** | 0.9–1.3 | 0.8–1.4 | The Horde 0.00, Colossi 0.22, The Rush 0.45, Battering Rams 0.62, Flank 0.71, Everything 0.77 |

- **What that says:**
  - The power curve and the pressure leave regular waves about as hard as vanilla's. The custom shapes are a little easier than vanilla's random waves of the same toughness, which offsets S.
  - Most key rounds land where intended: harder, but not hopeless.
  - **Colossi and The Rush are far too hard in both modes.**
  - **The Horde can't be held at 4 lanes** at any toughness. 147 monsters in 10 s over four short lanes outrun the towers' rate of fire: a throughput check, not a toughness one.
- **Variant boards against the key rounds (4 lanes)** sometimes disagree with the formulas' fits:
  - The Battering Rams favour damage over time (2.83) and area (1.35), as declared, but not the Cannon line (0.68 against a fit of 1.79).
  - Colossi favour damage over time (1.19) where the formulas punish it (0.70).
  - The Rush favours no variant, while the formulas expected area 1.46.
  - The Tall boards (few, high-level towers) hold nothing at 4 lanes: they can't cover four lanes.
- **A whole run** (cumulative castle health, "falls around wave X") isn't answered yet. A board normalised to *just* hold each wave loses up to about 1 health a wave by construction, so it always falls. That answer needs boards of realistic absolute strength: recorded runs (B5) or your playtests.

**Findings for the framework** (in `balance-todo.md`):
- vanilla's castle takes 10 × the damage per leak, so it survives 10 leaks, not 100 as the framework counts;
- vanilla releases 2 monsters a second per spawn point, so its 4-lane waves come 4× as fast, which the evaluator's "density ÷ lanes" gets wrong for vanilla waves;
- the reference boards' absolute strength (above).

## 14. Next: W3 (tuning, where to start)

**Open question for you: the pace of 4-lane waves.** Vanilla spawns 2 monsters a second *per spawn point* (`SpawnManager.Spawn` waits 0.5 / spawn points seconds), so its 4-lane waves arrive 4× as fast as its 1-lane waves. The custom waves keep 2 a second *in total* in every mode, split over the lanes, which follows your "split them up". So a 4-lane custom stream is 4× thinner per lane than vanilla's. The simulation sees that: regular 4-lane waves come out slightly easier relative to vanilla 4-lane (margins 0.9–1.3). Keep it, or speed streams up with the spawn points as vanilla does (much harder at 4 lanes)?

**Steps:**
1. **Key rounds out of line** (§13): soften Colossi and The Rush (pressure, or fewer and weaker elites); give The Horde at 4 lanes a pace the towers can answer (a longer stream, or Every scaled by lanes); re-check Iron Line and Giants at 1 lane.
   - Bot data (big balance test, balance-todo.md): at 2 lanes 6 of 10 runs fell to The Horde from full health; at 1 lane 9 of 328. Stretching its stream by √lanes fails the 4-lane variant check (Area 0.99), since The Horde only just favours Area there (1.06): a pace change needs the claim re-checked too.
   - **Decided (designer):** The Horde spawns lane by lane in blocks (AABBCCDD at 4 lanes; first a quarter of the wave from one spawn point, then the next) instead of in turn (`Wave.LaneBlocks`, `WaveSpawner`); every other wave keeps the normal split. The formulas and the simulation don't model the order, so the variant checks are unchanged; measure it in game.
2. **The variant checks:** where simulation and formulas disagree (Rams and the Cannon line, Colossi and damage over time, The Rush), trust the simulation for Ballistas and Mortars. Record the other tower types first (extend `scenario sim-calibrate` with a Tesla Coil, Flame Thrower, Cannon, Obelisk and Frost Keep layout) before trusting it for theirs.
3. **4-lane calibration:** one recording on a 4-lane map, to check routes and spawn sharing.
4. **The bosses** sit at margin 0.7–1.4. A boss that gets through ends the run (999), so decide whether boss waves keep the pressure S.
5. **Then playtests**, your full run after M8.5, for the absolute level, which the simulation can't give without realistic boards.

**How to iterate:**
- edit `WaveBookLogic`, then `dotnet test` (rules, variant fits, calibration);
- the explicit `WritesTheSimReport` (copy `tests/out/sim-report.md` to `docs/`);
- `scenario waves`.

## 15. Handoff: after the first recorded runs (2026-11-30)

**Done since §14:**
- **Run recording** (docs/run-recording.md);
- **The treasure pass:** general treasures on budget, 15 placeholders, the castle health unit fix (balance-todo "Treasure pass");
- **The SQLite importer** (`tools/runs/import_runs.py`).

**Uncommitted:** everything since W0.

**When recordings arrive:**
1. Import them: `python tools/runs/import_runs.py "<game>/BepInEx/plugins/TreasureRun/recordings" --db runs.sqlite`.
2. Read them against the targets:
   - leaks per wave and where runs end, by lane mode (§6);
   - real boards per wave (`boards` view, towers, levels, buildings) against `ReferenceBoards`, which the simulation found too light late (§13);
   - pick rates against points (`pick_rates`).
3. Then either:
   - rebuild the reference boards from the recorded medians (B5) and rerun `WritesTheSimReport`;
   - or tune the waves (W3: Colossi, The Rush, the 4-lane Horde, §14).
4. Still open:
   - the 4-lane pace question (§14);
   - ascension tuning and the Siege Workshop castle treasures (balance-todo);
   - `ley-line-hill` failed on a map with a hill (2 mana/s; the higher siphons don't connect), not investigated.

## 16. First playtest (2026-11-30)

**What happened:** two 1-lane runs on the Rogue Tower castle, lost at wave 8 and wave 6 (recordings in `plugins/TreasureRun/recordings`). Boards of 9–11 Ballistas, levels 1–4, no other towers.
- Run 1 leaked 1 a wave from wave 3, 3 at Iron Line (wave 6) and 4 at wave 8. Its Sorcery card did nothing, so the Lightning Trap it found had no mana.
- Run 2 held until wave 5. A Lizard Nest found at wave 5 added two full-size lizards (3,000 health each) to Iron Line: 16 monsters instead of 8, all 8 armored goblins leaked.
- The stat factor was ×1.0–1.1 in both runs, so the waves themselves were the problem, not the curve.

**Why** (the simulation, waves 1–20, explicit test `SimBattleTests.EarlyMargins`): at 1 lane the early book waves were harder than vanilla's for the same board. Their monsters come bigger and closer together (Iron Line's armored goblins fortify each other at the spawn). Margins: wave 3 0.75, Iron Line 0.77, waves 9–13 0.82–0.94. At 4 lanes they were easier (vanilla's 4-lane stream is 4× faster, §14). Also, the curve used 4-lane power for every mode, but a 1-lane run drops fewer boss chests: from wave 16 a 1-lane run met monsters up to ×1.6 tougher than its own power.

**Changes:**
- **The early ease** (`WaveCurve.Ease`): every monster ×0.75 up to wave 8, back to ×1 by wave 20 (part of S). A run starts without treasures and without the skill tree; the waves reach the curve as the treasures come in. Gold stays vanilla's, so early income per toughness is higher.
- **Key rounds phase in** (`WaveCurve.WavePressure`): a key round's pressure above 1 is scaled by a smoothstep from wave 5 (none) to wave 20 (all). Iron Line plays at 1.00, The Horde 1.11, Giants 1.14; from Battering Rams (19) on, as authored. `WaveRules` still check the authored pressures.
- **The stat factor follows the run's lane count** (`WaveCurve.Power(wave, lanes)`, `CustomWaves.Lanes`): F = e^(P(w, lanes)/100) × S. The 4-lane curve stays the tuning target and the reports' default. At wave 45 F is ×34.8 at 4 lanes and ×21.4 at 1 lane.
- **The Lizard Nest** is smaller early: one lizard until wave 11, and half-size lizards up to wave 5, full size from 15 (poi-plan §8).
- **Sorcery fixed** (`Patches/ManaRegenPatches.cs`): a vanilla quirk, percent mana regeneration only ticks when the skill tree's Mana Generation is owned (game-architecture.md).

**Result** (1 lane, margins from docs/sim-report.md): waves 1–16 at 1.0–2.1 (Iron Line 1.20, The Horde 1.27, Giants 1.08, wave 15's boss 1.16). Still below 1: waves 17 (0.66), 18, 20 and 25 (balance-todo).

**Houses:** vanilla counts a tower as a house's protector only at exactly the same height. Not changed.

## 17. Second playtest: the starting kit and the bot (2026-11-30)

**What happened:** one more 1-lane run (with §16's changes), lost at wave 11 on a good map: 14 Ballistas of levels 1–3, no other tower, **no treasure by wave 10** (the three level-ups offered only cards). Wave 10 cost 7 health, The Horde the rest.

**The bot** (`Debugging/AutoPlayer.cs`, console `autoplay [seed] [speed] [runs] [random]`): plays whole runs with a mortal castle. It builds random unlocked towers on the better third of cells by path in range (`random`: anywhere near the path), buys a level when it costs under a third of the cheapest tower, picks cards and treasures at random (a new tower kind preferred while it has few), opens chests and starts the next wave. It prints a line per wave (`#auto wave n: castle …, gold …, towers …`) and flags its runs as automated. No economy buildings, trees or card synergies, so it is a weak player; it serves as a yardstick, not as proof.

**What the bot showed** (1 lane, Rogue Tower castle):
- **Normal mode with a full skill tree** (vanilla waves, cards every wave): lost at waves 12–14.
- **Treasure Run with a small kit** (1,500 gold, castle 15): lost at 8–11, on vanilla waves and on the book's alike.
- **Lower toughness alone doesn't save it:** at 0.6× it still leaked 3–4 at waves 9–10 and died to The Horde. Its board stalls at 10–12 towers from wave 2 on: a Ballista costs 160 gold by the tenth, and kills paid about 1,550 gold over ten waves.
- **Double kill gold** got one run to the wave-15 boss.
- So without the skill tree's card every wave, a normal board stalls at 10–15 towers, which is what the reference boards also hold (the simulation: H vanilla 1.03 at wave 10, 0.49 at 15). The waves outgrow it from about wave 10.

**Changes:**
- **The starting kit** (`Core/StartingKitLogic.cs`): a Treasure Run reads these skill-tree keys instead of 0 (`MetaKeys`), so vanilla's own code applies them:
  - start gold 2,000;
  - castle health 20;
  - +3 gold a kill;
  - castle repair (2 nodes: 68% × the missing share, each wave);
  - 2 mana a second and +60 maximum mana;
  - +1 damage against health, armor and shield for every tower (all the per-tower "P" nodes alike, so nothing tower-specific).
  - Not the card pace (decided): a level-up every 3 waves with 3 cards.
- **Mortar from the start** (`StartingKitLogic.StartingCards`, granted like a castle's starting cards, unless the castle bans it): area damage before The Horde.
- **A treasure offer before wave 1** (`StartingOffers`). It is not counted in `RunPower`: it stands in for the skill tree, so the waves don't answer it.
- **A deeper, longer early ease:** ×0.7 up to wave 12, back to ×1 by wave 25 (was ×0.75 to 8, ×1 by 20). Key rounds' extra pressure now phases in between waves 8 and 25.
- **The balance framework's castle** is the kit's (`BoardMods.MaxHealth` = 20), so survival items rate lower.
- **Dev knobs for calibration** (not saved): `waves factor <x>` multiplies the stat factor, `waves gold <x>` the waves' kill gold.

**Not changed:**
- **The Horde's density.** Spread over 13–21 s, the formulas no longer find it favouring area damage (fit 1.00–1.03). You asked for Mortar from the start as the fix; at 4 lanes it is still impossible in the simulation (§14).

**The bot with everything in** (three runs, seed 7):
- **Two runs** held waves 1–10 (18 and 20 of 20 health at wave 10), then lost 19–20 health to The Horde with 3–4 Mortars, out of 126 monsters.
- **The third** started with Legion, built 73 mostly level-1 Ballistas, leaked nothing at The Horde and fell at wave 19.
- **Tower count decides** for this kind of board.

**Still open:**
- **The Horde at 1 lane:** Mortar alone doesn't carry it for the bot. Your call: leave it, halve its swarm (half the budget as an ordinary stream), or move it later.
- **Whether a human now gets through the early game:** the bot is a floor.
- **The 4-lane Horde**, and waves 17–25 at 1 lane (balance-todo).
- **Legion** looks strong for its rarity in play.

## 18. Third playtest: tower unlocks, the gold curve, specialists (2026-11-30)

**What happened:** a 1-lane run (with §17's kit), lost at wave 22 with **7,410 gold to spare**.
- No leaks until wave 16; The Horde was no problem with Mortars aimed into the crowd.
- Late there was nothing to buy: only Ballistas and Mortars were unlocked, and tower unlocks came too rarely.
- The 2,000 start gold was far too much early.
- The run was flagged as automated by mistake: the config's debug auto-start (`AutoStartGameMode`) starts runs that a human then plays. The auto-start no longer flags a run, and that recording is corrected.

**Changes:**
- **Level-ups every 2 waves** (the starting kit's CardFreq node), still 3 cards. Not counted in the curve (`RunPower.CardDrawEvery` stays vanilla's 3): it stands in for the skill tree.
- **Tower unlocks in half the level-ups** (`Cards/UnlockBoostLogic`, `CardRules.BoostTowerUnlocks`): while any tower unlock is left, a draw without one swaps a random slot for one, with the chance that tops the natural odds up to 50%. Buildings (Mana Siphon, University, …) are not boosted.
- **Start gold back to 1,000; the early waves pay more instead** (`WaveCurve.GoldBoost`): kill gold ×3 up to wave 5, ×2 at 15, vanilla from wave 25, like BTD6's income cut for its late rounds. Not counted in the curve. The kit's +3 gold a kill is gone.
- **Iron Line is an armor check again:** its Armored Goblins are 70% armor (a new group option, `Armored(share)`: that share of health and armor is armor, the same toughness). At wave 6 that is 133 health and 312 armor each. Before, the stock goblin was a third armor, about 150 at the eased toughness, gone in a few hits. The balance model counts an armored group as the stock monster (it understates the armor).
- **The bot plays like the playtester** (`Debugging/AutoPlayer.cs`):
  - towers beside houses (same height) count as much better spots;
  - single-target towers specialise by where they stand: shield levels and *most shield > least armor > progress* at the front third of the path, armor levels and *least shield > most armor > progress* in the middle, health levels and *least shield > least armor > progress* near the castle;
  - area towers (Mortar, Tesla, Flame Thrower, Cannon) target *most health > slowest > most armor*, into the crowd rather than its front;
  - tower unlocks preferred while it has fewer than 8 kinds.

**The bot with these changes** (1 lane, seed 8, three runs):
- **Tower unlocks:** 12 of 22 level-ups offered one.
- **Two runs** cleared The Horde with no leaks and held waves 1–16 almost clean (1 health lost at waves 5 and 12), then lost 14 health each at **wave 17** and fell at 18 and 20 with 20–24 towers.
- **The third** had a single Mortar by wave 11 and fell to The Horde.
- **Wave 17 is the wall now**, as the simulation's 1-lane margin of 0.66 predicted (22 fast, shielded Witches and 9 Cyclopes for the class-1 tier 2). W3.

## 19. Fourth playtest: treasures too strong, chests, speed (2026-12-01)

**What happened:** a 1-lane run, given up at wave 39 because it took too long (over an hour): castle 15/15, **40,600 gold**, nothing left worth building. No leaks until wave 21, then 2–3 now and then. The waves felt right; the treasures were the problem:
- **Time Dilation and Moat stacked** (×0.5 × ×0.8: monsters at 40% speed).
- **Two or three treasures per boss** (1 lane: vanilla's 1–3 drops; at wave 35 four offers with the mini-boss's).
- **Ballistas carried the run to the end:** Sharpened Bolts (+80%, Common) with Ricochet Bolts (2 bounces at 75%, Rare). 41 of 78 towers were Ballistas, with about half the damage at wave 39. Legion (no price increases) was offered and left alone: with the Ballista's base price it would have meant an army for nothing.
- **The board** (recording `20261201-000553_tr_1lane_rogue_tower_39c837`): the map grown into **7 spawn routes of very different lengths** (41 to 183 waypoints), so monsters from different entrances arrive at different times; the path winds round the castle, and towers stand where it passes several times (the loop north-east of the castle had Frost Keeps and Shredders on three sides, the Mortars a range-12 block in the middle). Ballistas in rows along the straights, Radars (Carpet Bomber) by the castle.

**Changes:**
- **Time Dilation is the only treasure that slows every monster** (50%, unchanged: the playtest's slow was both together). **Moat** now: monsters within 6 of the castle take 50% more damage (the playtester's style puts much of the damage there; spec: a third of the damage).
- **Every chest is one treasure offer** (`CardAndChestPatches.OffersPerChest`), a boss's too. **Chest bearers** make up for it: an elite on waves 5, 10, 20 and 30 that always drops a chest (Treasure Orc ×3, Treasure Troll ×2, a tier-2 and a tier-3 monster; `WaveBookLogic.ChestBearerWaves`), announced as "Mini-boss: Treasure Orc, carrying a chest". With the bosses a chest comes every five waves up to 35. A bearer leaking costs its chest, not extra castle health. `RunPower` counts every chest as one treasure, so the curve no longer depends on the lane count; **a bearer's treasure is counted at the next boss** (5 and 10 at 15, 20 at 25, 30 at 35). Counted at its own wave, the 1-lane curve came out a third tougher at wave 15 (×1.3 instead of ×1.0) and the bot lost there in all three runs, while the playtest found the early waves right. Now at 1 lane: unchanged up to 15, about 15% tougher from 16 to 25 (three treasures from the wave-15 chests instead of two: P 81 instead of 66 at 18, 123 instead of 109 at 25), within a few percent from 28 on. At 4 lanes it is lower from 16 on (fewer boss treasures: ×17.8 instead of ×26.5 at wave 40). The simulation's 1-lane margins at 20 and 30 drop to 0.87 and 0.81 (from 0.99 and 0.93): an elite carries a share of the wave's toughness.
- **Sharpened Bolts** +40% (was 80%), **Ricochet Bolts** bounces for 50% (was 75%). The balance model rates both under their budgets: its reference boards drop Ballistas to 7% of the board late, the playtest kept them at half its damage (balance-todo).
- **Legion:** no more price effect; towers attack 8% faster for every other tower within 3 range and deal 0.5% more damage for every tower owned (up to 25%). 40.9 points against 36.
- **Prism of Ascendance** upgrades **every** slot of chest offers, level-up treasure slots and treasure cards, once per Prism: no Commons any more, Legendaries become Mythical. The merchant's stock is rolled without it, the only place a Prism owner still finds Commons.
- **An unlock in every level-up** (follow-up): while any are left, every level-up shows at least one tower or building unlock (`UnlockBoostLogic.Target` 1, buildings included: the mana buildings came so late that much of the game stayed locked), and that slot never becomes a treasure (`ProtectedSlot`); treasures fill more slots later and used to push unlocks out.
- **Game speed button** (all modes): 1× → 2× → 5× at the bottom right, key F (`UI/SpeedControl.cs`, `scenario speed`).
- **The bot** (`Debugging/AutoPlayer.cs`): cards and treasures picked by the balance framework's value at the current wave (tower unlocks first while it has fewer than 8 kinds; `randompicks` for the old behaviour); expansions on the shortest route 70% of the time; at least one area tower in five (the Horde); spare gold goes into the cheapest tower instead of waiting for a dear one; an optional handicap `h=<x>`: its towers deal x more damage per wave.

**Bot (1 lane, seed 8, speed 8, after the changes):**

| Setup | Result |
|---|---|
| Rated picks, chest bearers counted when taken (first version), 3 runs | all defeated at wave 15 (the boss; stat factor ×1.3 there) |
| Rated picks, bearers counted at the next boss, 2 runs | defeat at 11 (one Mortar at the Horde), defeat at 17 (clean to 16, then 20 health lost in wave 17) |
| + one area tower in five, handicap `h=0.03` | clean to 16; lost 5 and 12 on waves 17–18; defeat at 22 |
| + spare gold into cheap towers, `h=0.05` | clean to 19 (castle 23/23); lost 8 and 9 on waves 20–21; defeat at 22 |

So the bot can't finish 1 lane yet, even with twice the damage at wave 20. Waves 17–22 are its wall (fast shielded tier-2 monsters, the wave-20 bearer, the Stampede), where the playtester's run first leaked too (wave 21). It has about 17 towers at wave 15 against the playtester's 24 and builds no economy (houses, Mana Banks, Universities). The next steps for it are economy and a wider, lower-level board like the playtester's (average level 2–3 at wave 15 against its 7).

**Follow-up (the playtester's advice for the bot):** towers level by themselves, so the playtester buys new towers and spends on levels only for a specialist that is missing (shield levels on Ballistas and Mortars when shields come and no anti-shield tower is unlocked). The bot now does the same: no levels unless the next wave is at least a quarter shield (armor) and no tower on the board hits that layer harder than health; then shield (armor) levels on its front (middle) specialists and area towers. Placement picks one of the three cells that see the most path per monster (shared trunks count for every lane that uses them, so spots by several sections of track win). It runs at speed 12 without trouble.

| Setup (1 lane, speed 12, no handicap) | Result |
|---|---|
| bot seed 8, classes 3/1/2 | run 1: lost 16 at The Horde, defeat at 17 (34 levels bought for shields); run 2: clean to 16 with 31 towers at level 3, lost 13 at 17 (14 Ghosts, 9 Cyclopes, ×1.5), defeat at 18 |
| bot seed 9, classes 1/3/3 and 2/2/1 | run 1: defeat at The Horde (11) with 3 Mortars at level 3; run 2: lost 4, 6 at 17, 18, defeat at 19 (Battering Rams) |

Its board now looks like the playtester's (about 30 towers by wave 16, average level 3), but it still falls at 17–19 at 1 lane. Not built yet: economy (Mana Siphons, Banks, Universities, Mines), wave-aware preparation (Mortars before The Horde, anti-shield before shield waves), treasure picks that fit its board, tile choices that bend the path back past its towers, and using POIs.

**Second follow-up: the bot rebuilt on the playtester's notes** (`Debugging/AutoPlayer.cs`, `AutoPlayerMap.cs`, `AutoPlayerBuild.cs`; every purchase logged as `#autobuy` in the BepInEx log):
- **Placement by real range:** vanilla targets with a sphere of the tower's range round the tower, and height adds range (`baseRange + heightBonus / 2 × the height multiplier`, from a built tower of the kind when there is one so cards count). Every free cell within reach of the track is scored by the track it covers per monster (3D distance; a trunk shared by all lanes counts fully, a branch its share; ×1.3 inside a Frost Keep's range); the best cell is taken. Before, only cells 1–2.6 from the track were considered, with the prefab's range and no height, which is why it missed obvious spots.
- **Houses:** every house gets a defender: the cheapest tower, or the wanted kind when it covers at least 80% of its best spot there; a cell beside a house with fewer than two defenders counts a third more.
- **Tower choice:** the kind worth most per gold for the next two waves: damage a second × monsters hit × its fit to their health/armor/shield mix × reach, over its current price; ×1.8 for area towers while under 30% of the board, ×2 before a crowd, ×2.5 (×2) for shield (armor) specialists while fewer than three; mana towers only with mana to spare. It saves up for the kind for a wave before taking an affordable one.
- **Levels:** only cheap shield (armor) levels on its specialists and area towers when the coming waves are a quarter shield (armor) and fewer than three towers are good at it.
- **Mana:** siphons on free crystal sides, else banks on the cells no tower wants, when its towers spend more than comes in (it saves up for that), or with gold to spare for a Lightning Trap; traps get the mana the towers leave over. **Haunted Houses** by graves when they pay back within 8 waves. **Merchants:** a treasure worth 8+ points if the gold leaves a tower's price over.
- **Picks:** unlocks by what the board lacks (shield damage +20–50, a mana source 18–53 with mana towers or a trap about, mana towers once mana comes in, Haunted Houses with 3+ graves, less once it has 4–7 kinds, since a treasure is usually better), treasures for a tower kind by that kind's share of the board.
- **Map:** at 1 lane the Expand button on the longest route (one long branch, staggered lanes); with more lanes, the shortest first until every lane is 30 long.

| Run (1 lane, speed 12, no handicap) | Tier classes | Result |
|---|---|---|
| 1 | 3/1/2 | clean through The Horde, defeat at **24** (41 towers, 5 Mortars) |
| 2 (saving for dear kinds) | 1/3/3 | 12 lost on wave 18 (Witches, Bats), defeat at 20 |
| 3 (fewer unlocks over treasures) | 1/1/1 | 17 lost on wave 17, defeat at 18 |
| 4 | 1/1/3 | defeat at 22 (8 treasures, 11 Mortars) |
| 5 | 1/2/1 | 15 lost on wave 17, defeat at 18 |

Two things stop it. **Wave 17 with tier-2 class 1** (22 fast, shielded Witches or Ghosts and 9 Cyclopes at ×1.5) takes 15–17 health from a board without shield damage, every time; the simulation had it as the hardest 1-lane wave too. And **no mana source in six runs**: Siphon and Bank are 2 of the 18 unlocks, so with one random unlock a level-up about a third of runs see neither by wave 20, and the mana towers it unlocks (Frost Keep, Particle Cannon, Obelisk, Cannon, Vampire Lair) stay too dear in mana to build much.

**Third follow-up (fifth playtest, 2026-12-01):** the waves felt right; treasures still a little strong; the Wizard's Goldify paid about 4,000 gold off one elite (now half the bonus and a quarter as likely, poi-plan.md). The bot learned:
- **Frost Keeps:** vanilla caps slow at 60% (`Enemy.AddSlow`, plus card modifiers), so track inside a Frost Keep's range counts 2.5× (was 1.3×); the first Frost Keeps (up to one in eight towers) are worth 4× their damage, a Frost Keep unlock +25, and every card or treasure's crowd-control share counts double.
- **Uptime:** a spot reaching track early and late in the walk scores up to 50% more (the spread of the covered track's progress).
- **Saving gold:** between waves it keeps half the gold it had when the wave ended (a quarter from wave 20) unless it lost health last wave or finds a spot 25% better than where it usually builds that kind; during a wave it builds only while losing health. Houses and specialist levels are always paid.
- **Map:** entrances within 8 of each other in length (a fresh fork, forks side by side) are staggered by growing the one closest to its towers (it becomes the long lane, winding back past the defence); otherwise the longest lane grows.
- **Mana:** Sorcery is worth 30 without a mana source; siphons and banks 30–65 until it has one of them (with Sorcery too); cards that spend mana a third without a source. The mana tower it wants counts in its mana need, so it builds the mana first (before, it picked siphon and bank unlocks but never built one: no tower needed mana yet, and it avoided mana towers for lack of mana).

| Run (1 lane, speed 12, no handicap) | Tier classes | Result |
|---|---|---|
| 1 | 1/2/1 | defeat at 22 (32 towers, 12 Mortars, no mana) |
| 2 | 3/3/1 | defeat at **28** (59 towers, 16 Mortars, 7 Radars, 20 treasures) |
| 3 | 2/3/2 | defeat at 17 |

**An AI agent player:** `agent …` console commands (`Debugging/AgentCommands.cs`) give a text view of everything (`look`, `map`, `spots`) and paid actions; `tools/agent/game.py` sends them and runs waves (`play <expand index>`); `docs/agent-guide.md` teaches the game and the playtester's strategy. A Sonnet agent played a run with it: **defeat at wave 25** (the boss, with Pumpkin Men and Werewolves), castle 20 through wave 14, leaks from 18 on, all from fast or flying monsters. Its board: 36 towers in one cluster at the castle end of a long straight lane (16 Mortars, 7 Cannons, 3 Shredders, about 10 Ballistas); no Frost Keep was ever offered, and its mana stayed at the kit's 4/s.
- **It found a bug:** vanilla keeps building unlocks (siphons, banks, Haunted Houses) in `TowerUnlockManager.unlockedBuildings`, apart from towers, so neither it nor the bot could ever build one after picking the card. Fixed in both.
- From its suggestions the bot took: diminishing value past six towers of a kind, and track already covered by many towers counting a little less (÷ 1 + 0.08 per tower), so later towers also open a second kill zone. Still open from its list: a "fast monsters coming" flag (Progress/Fastest on some area towers and Cannons), a low-health emergency, ascensions only for kinds with about 5 towers, more value for Quick Study and Trophy Hunter early.
- Interface notes it made (to do): Expand buttons don't show while a level-up is open; no per-wave list of what leaked; `play` with no towers should warn.

After the building fix, the bot builds mana and Haunted Houses (one run: 8 siphons and 2 banks for 3 Tesla Coils and 2 Frost Keeps; another: 10 Haunted Houses). Two more fixes on the way: no gold held back before a key round or boss (two runs had died at The Horde with 3 Mortars), and the mana demand of towers that pay per shot (vanilla's `rps` is seconds per shot; it was multiplied instead of divided, so it built up to 18 siphons).

| Run (1 lane, speed 12, no handicap) | Tier classes | Result |
|---|---|---|
| building fix | 2/2/2, 1/3/2, 1/3/2 | 11 (The Horde), **29**, 11 (The Horde) |
| + no saving before key rounds | 1/3/2, 2/1/1, 1/3/2 | 18, 18, 21 (overbuilt mana) |
| + mana demand fixed | 2/3/1, 2/2/2, 2/1/1 | 19, 22, 15 |

Across 15 runs since the rebuild it reaches waves 15–29 (median about 20); it has never won at 1 lane. Its runs vary more with the map and the monster classes than with any single rule.

**Fourth follow-up: towers by the castle, spending by adequacy (2026-12-01).**
- **Why towers stood beside the castle:** all seven (5 Ballistas, 2 Mortars round the castle) were built before wave 1, when the only track is the stub on the castle's own tile; every cell near the castle scored the same, and the first Expand then sent the track out on one side, leaving the rest beside or behind the castle. Now (the playtester's opening) it places two of the cheapest towers on the castle tile's edge right beside the stub's end, where the first tile always attaches, and nothing else before the track exists.
- **Spending by adequacy** (`NeedsMore`, `Debugging/WaveWatch.cs`): every frame of a wave it records how close the deepest monster got to the castle along the shortest lane (1 = a leak) and what leaked. Between waves it predicts the next wave's depth as that depth × how much tougher the next wave is (resolved toughness), and spends only when that reaches 0.6, buying until its rough defence power (damage a second × monsters hit × track covered, per tower) has grown by predicted / 0.6; or when the next wave hits a weak spot (a lot of shield or armor and under 15% of its towers good at it, a crowd and under 25% area towers); during a wave only while monsters get 75% deep; and while it has fewer than three towers. Houses are always covered; spots 25% better than usual are always taken. Levels and the mana for a planned mana tower only while it needs more (before: up to 76 levels and 27 siphons a run).
- **Lizard Nests:** growing onto a Lizard Nest omen is taken only when the predicted depth is under 0.4 and there is no weak spot; otherwise another Expand button (if there is none, it spends to that stricter limit first).
- The agent's view shows the same numbers (`agent look`: the last wave's depth and leaks, the next wave's toughness ratio, Lizard Nest omens flagged as dangerous), and `agent expand` refuses with no towers.

| Run (1 lane, speed 12, no handicap) | Tier classes | Result |
|---|---|---|
| adequacy (levels and mana not yet gated) | 3/2/3, 3/1/2, 3/3/1 | 19, 20, 22 (about 21 towers; 42–76 levels; one run 27 siphons) |
| + levels and mana only while it needs more, cheap levels (under a tenth of a tower) | 1/2/1, 1/3/3, 2/2/2 | 11 (The Horde), 18, 21 (16–22 towers) |
| + margin: spend from a predicted depth of 0.45 (Lizard Nest 0.3), 15% more power than predicted | 2/3/2, 2/1/3, 1/3/3 | **24**, 21, 22 (30–41 towers) |

**The agent's second run** (with the depth numbers and the building fix): defeat at wave 21; castle full to wave 19, then 7 Liches (4,000 health, 1,000 shield each) and Skeletons leaked 9 on wave 20, and wave 21 took the rest. One long lane without a single fork all run (one Expand button every turn); never offered a mana building; 30 towers (15 Ballistas with Repeater, 9 Mortars, 3 Cannons). It followed depth × toughness and found that waves 18–19 (94% and 84% deep) were the warning it acted on too late. Its main finding: levels on towers that have been fighting cost 20–80 gold (their experience pays most of the price), against 700–1,200 for a new tower; the guide said levels were expensive and is corrected, and the bot now buys such cheap levels while it needs more. Its other suggestions (open): a falling-margin trigger (depth over 0.6 two waves running means spend everything), weak spots judged by the toughest monster's layers (a Lich wave), the leak point's end of a long lane weighted more, a per-monster stats command and a "still locked" list in `agent look`.

## 20. The bearer monsters (2026-12-04)

The chest bearers were vanilla elites with a chest; they are now four unique monsters (`Waves/BearerLogic.cs`, pure; `Waves/BearerCreature.cs`, `BearerRig.cs`, `Blueprint.cs` in game; models `tools/VoxTool/Recipes/BearerRecipes.cs` → `models/monsters/`). Each carries its drop as part of its model; when it dies the drop falls off and lands on the path, and becomes the thing you pick up. A bearer that leaks takes its drop with it (castle damage 1).

| Wave | Monster | Stats at vanilla scale (the wave's stat factor on top) | Its own trait | Drop |
|---|---|---|---|---|
| 5 | **Goblin Architect**: a goblin in a vest with round glasses, a flat cap, a pencil behind his ear, a hammer and a folding rule on his belt, a set square in one hand and a rolled-up blueprint (papyrus, a red ribbon) under the other arm | 600 health, speed 1.75 | — | the **blueprint**: a card choice of tower and building unlocks only |
| 10 | **Treasure Troll**: big and green like the goblins, a studded club like the Cyclops's, the chest strapped on its back | 2,000 health, 40 regeneration a second, speed 1.25 | slow, regenerates | the chest |
| 20 | **Treasure Turtle**: the chest on a wooden frame roped to its shell | 2,500 health, 7,500 armor, speed 1 | a **hard shell**: 6 off every hit's base damage (like fortify, never below 1; burns, bleeds and poison untouched) | the chest |
| 30 | **Arcane Thief**: a hooded figure in a purple robe with glowing runes and eyes, a glowing dagger, the chest under his right arm | 8,000 shield, 8,000 health, speed 2.75 | fast; **stunned for 3 s** when his shield breaks (once) | the chest |

- **Numbers:** about the old bearers' toughness (Orc ×3: 900; Troll ×2: 1,600 + 25 regeneration; a tier-2 elite ×2: 8,000–16,000; a tier-3 elite ×2: 14,000–20,000). The shell was sized on played runs' wave-20 towers (recorded base damage, waves 19–21: Ballista 21, Mortar 44, Radar 29, Cannon 25, Frost 11, Poison Sprayer 8): it takes about a third off a Ballista's hits, a seventh off a Mortar's, most of a Frost Keep's or a sprayer's (their damage over time still bites). The roster lists them (`MonsterRoster.Get` includes `BearerLogic.All`), so the wave model, the report and the simulation see them; the simulation doesn't model the shell or the stun.
- **The chest is the real one:** the troll, turtle and thief are drawn at the vanilla chest's voxel size (0.1 × 0.625 × 0.75 = 0.047 world units), and the chest they carry is a copy of the chest prefab's meshes at its own scale (nothing on it to click). Where the drop lands, the real prefab replaces the copy in exactly its pose. A drop thrown sideways tumbles back along the path instead, so it never lands in the bank beside it.
- **Models:** every part of a creature is drawn in the creature's whole grid, so a part's pivot is its joint and the parts line up at rest; `VoxTool compose <dir>` assembles each with the chest for checking. Gaits follow the distance walked: the troll's heavy rolling stomp, the turtle's diagonal paddle (head poking out and drawing back), the thief's low run with his cape flying (dazed and reeling while stunned, with sparks over his hood), the architect's waddle.
- **The blueprint** is clicked like a chest (`BlueprintPickup`, the chest's layer) and sparkles with the chest's own particles; a click shows the chest's popup titled "Goblin Blueprint" with its Open button, and clicks on it win over the castle behind it (`UI/ClickPriority`). Opening it gives a vanilla card draw from the unlock cards only (as many as a level-up shows; `BlueprintOffer`), with no treasure slots. With nothing left to unlock it says "Every tower is already unlocked" and is used up. The bot and the agent (`agent chests`) open blueprints too.
- **`RunPower`** counts the chest bearers at 10, 20 and 30 (still at the next boss); wave 5's treasure is gone (the blueprint is an unlock, which stands in for the skill tree and isn't counted). The curve from wave 15 on is therefore a little lower.
- **Checked by** the scenario `bearers`: stats, model, the carried chest (the real mesh, the prefab's size, not clickable), the turtle's shell on a hit of 20 (14), of 3 (1) and on damage over time (untouched), the thief's stun (3 s, standing still, then running on), the troll's regeneration, every drop falling and landing (a real chest at its size on the ground; the blueprint where the architect fell, its choice all unlocks, no treasure slot, used up; the message with nothing left), and screenshots of each walking, falling and landed.

**The bot with the bearers and the treasure buffs (2026-12-04).** Every run now ends with a placement report (`console/bot_placement.txt`): each tower's cell, height, range, the track it reaches, when and why it was built; towers under a third of their kind's median coverage are flagged.

| Run (1 lane, speed 12, no handicap, seed 7101) | Result | Flagged towers | Finding |
|---|---|---|---|
| first three | 25, 19, 18 | 2, 5, 0 | All flagged towers were house guards ("cheapest tower beside a house") far from the track, one a Tesla Coil (cheaper than the 19th Ballista). Run 1 also spent about 10,000 gold on 30 siphons and 20 banks for 10 mana towers while monsters got 87–99% of the way in: the mana towers' demand grows with their levels, so "short of mana" never ended, and mana came before towers. |
| after the fixes | 18, 21, **28** | 1, 0, 0 | Mana: three quarters of the demand covered, at most 1.5 mana buildings per mana tower, none while the defence is short unless the tower it is about to build uses mana, Lightning Traps fed only from spare gold (run 3: 14 siphons, 3 banks for 11 mana towers). Houses: guarded only when the guard pays back within 8 waves ((wave + 1) gold a wave) or its spot is half as good as usual, never by a mana tower. The one flagged tower: a Mortar built at wave 1 by the castle (the best spot then; later spots reaching several sections raised the median). |

Still never a win at 1 lane; the spread (18–28) is mostly the map and the classes.

