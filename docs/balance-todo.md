# Balance TODO

Things known to need tuning, collected for M9 (content & balance). All numbers are first drafts.

## Castles

| Castle | Concern | Knobs |
|---|---|---|
| **Arcane Spire** | Too tanky: mana is easy to come by, so the 1-health fragility rarely shows. It is meant to collapse once the mana economy falters. | `ArcaneSpireBehaviour.ManaPerDamage` (5), regen 5 mana per 2.5 s pulse, full mana at start, free Mana Siphon + 4 corner crystals. Ideas: 8–10 mana per damage, no passive regen, or a cost that scales with level. 5 mana per damage is too generous (playtest feedback). |
| Gilded Vault | Flat income `8 × L + L²` and 4% interest (cap `25 × L`) are rough guesses at replacing kill gold. | `GildedVaultBehaviour` constants, vault card bonuses |
| Siege Workshop | The castle cannon is a vanilla Cannon tower (20 damage, 20 rpm) with range 12 that levels like any tower; Cannon cards also buff it. 2× tower prices may be too harsh or too soft. | `SiegeCastleTower` constants, `TowerPriceMultiplier` |
| Necropolis | Rise radius 10.5 and 20% health; minions only rise from kills near the castle, so value depends on the build. | `NecropolisBehaviour` constants |
| Druid Grove | 20 health; regrowth `1 + level/15` trees per wave; +1 health per chop (+1 per Heartwood card, +2 with Golden Sap). Possibly too strong, since health regenerates without limit. | `DruidGroveBehaviour` constants |
| Colosseum | Champion health = replaced wave × 1.2 (strongest monster type); damage to castle `+4 + level/5`. Check early champions (level 5/10) against a starter build. | `ColosseumBehaviour.HealthFactor`, damage formula |
| Crow's Nest | +10 high ground is huge early; the start tile is fully blocked with ore. | `PlatformHeight` |
| Glass Fortress | Free max-health costs are the only upside. Probably needs more, e.g. a damage bonus or extra treasure choices. | — |
| Castle Town | 1.5× spawns at 2/3 gold each; income 1.5 × level per adjacent building. | `CastleTownBehaviour` constants |

## Ascensions

| Ascension | Concern | Knobs |
|---|---|---|
| **Strike Fighter** | A bit too powerful (playtest feedback). It is a pure stat boost on the vanilla AI, so tone down one of speed, fire rate or magazine. | `StrikeFighter.SpeedFactor` (2.2), `TurnTime` (0.55), `FireIntervalFactor` (0.6), `Magazine` (30) |
| Carpet Bomber | Bomb rate (1 per 10 Radar shots) and 3× damage are guesses. Weak on short tracks early, possibly strong on long straights. | `CarpetBomber.BombIntervalFactor`, `BombDamageFactor`, `BlastRadius`, `MaxBombs` |
| Repeater | Measured 57 DPS vs. 37 for a vanilla Ballista on a dummy (≈ 1.5×, as designed). Bursts waste bolts on low-health targets. | `RepeaterLogic.DpsFactor`, `BoltSpacing` |
| Springald | Up to 3× a vanilla shot when 5 monsters line up (100+80+60+40+20%); 1× against single targets. | `SpringaldLogic.FalloffPerHit`, `MaxHits` |
| Lone Scout | 3 ticks/s × (1 + Lookout damage) × (1 + its health multiplier): 18 DPS at level 1, scaling with Lookout levels. Swift Scouts +1 tick each. | `LoneScoutLogic.BaseTicksPerSecond` |
| **Chain Lightning** | 20 full-damage hits per attack (vs. everything within range 2 in vanilla): very strong on dense waves. More Chains adds +5 each. | `ChainLightningLogic.BaseHits`, `HitsPerCard` |
| Supercharge | +30% attack speed per coil for 1 s; several coils around one tower stack without limit. Tesla range is small, so it needs tight clusters. | `SuperchargeBuffs.BonusPerCoil`, `Duration` |
| **Sealed Fate** | Swords never expire before the victim dies, so bosses collect a new sword every 5 s (5 swords after 25 s, each up to 3× damage). | `SealedFateLogic.MaxFactor` |
| **Nest of Bats** | **Far too strong as specified:** 10 bats × the lair's full damage once a second measured 1270 DPS on one dummy, vs. 12 for the vanilla pulse. Probably needs a fraction of the lair's damage per bite (e.g. 10–20%) or longer bite intervals. | `NestOfBatsLogic.BiteInterval`, `BaseBats`, bite damage |
| Icicle Cannon | 3x the keep's damage every 1.2 s, piercing everything on the line, plus the keep's slow (one icicle reaches the 60% slow cap). Measured 610 DPS over 4 stacked dummies at level 1-2. Range 6 instead of 2. | `IcicleCannonLogic.DamageFactor`, `BaseInterval`, `BaseRange` |
| Cluster Munitions | 5 bomblets x 50% = 2.5x a shell's damage on the centre monster (measured 68 DPS vs. 92 expected when all 5 hit; vanilla Mortar about 33). More Bomblets adds +50% each, up to 5 cards. | `ClusterMunitionsLogic.DamageShare`, `RadiusShare`, `BombletsPerCard` |
| Firing Line | Vanilla Cannon damage, but it fires all wave long, target or not, and its balls fly 1.75x faster and 3x its range. Its strength depends entirely on the aim; on a long straight it is very good. | `FiringLineLogic.BallSpeedFactor`, `TravelFactor` |
| Hwacha | 20 rockets x 55% = 11x per volley, every 6 s, +30% burn per rocket; blast 0.7 around the landing point; minimum range 2. Rockets scatter over 1.5 (intended), so a single monster takes about 40% of them (about 2.2x a vanilla Cannon); crowds take up to all of them (5.5x). Was 30% rockets with 0.6 blast (measured 53 DPS vs. about 67 for a Cannon). The rocket count is a config value and the damage per rocket stays, so more rockets = more damage. | `HwachaLogic.DamageFactor`, `Burn`, `Scatter`, `BlastRadius`, `MinRange`, `IntervalFactor`, config `HwachaRockets` |
| Magma Lobber | 4x damage in a 1.4 blast every 4 s, +100% burn on top of the Flame Thrower's 100%; range 8. The magma pool deals 20% of the shot's damage per second for 3.5 s to monsters in it, and adds burn worth the same. Not measured beyond "it hits and burns". | `MagmaLobberLogic` constants (`PoolBurnPerSecond`, pool times) |
| **Bladestorm** | **Way too powerful** (playtest feedback). Likely causes: every blade hits every monster under it (not one target), so crowds on the ring take full damage each; range cards add blades at a fixed spacing, so damage grows with range on top of coverage; 100% bleed stacks per pass. Ideas: fewer blades or wider spacing, lower damage per pass, a cap on monsters hit per blade per pass, or bleed only on the first pass. Earlier notes: whole saw blades on one ring at the range edge (3 at base range), 75% damage per pass with the Shredder's 100% bleed. A monster under the ring takes about 1.2 passes/s (about 0.9x the Shredder's damage per second); monsters close to the tower are never hit. Range adds blades at a fixed spacing (2.5), so range cards scale it. | `BladestormLogic.DamageFactor`, `BaseRevsPerSecond`, `BladeSpacing`, `BladeDiameter` |
| **Beam Cannon** | 1.3x vanilla DPS for 1.6x mana (measured 257 vs. 227 for the vanilla cannon on a dummy, 3.3 vs. 2.0 mana/s). **Risk:** the beam hits 10 times a second with a base damage of about 1, so flat per-hit bonuses (+X damage per hit, per-hit procs like Static Arc or Hemorrhage) apply about 50x as often as on a vanilla shot. | `BeamCannonLogic.TicksPerSecond`, `DpsFactor`, `ManaFactor` |
| **Dead Man's Land** | Charges pile up across waves without a cap (merging only bounds the number of mines, not their charges), so a camp next to a busy path builds very deep mines over a long run. | a charge cap per mine, merge radius |
| **The Saw Dimension** | Every monster on the map takes Σ(Shredder damage) / 10 per second (× the averaged layer multiplier, with 100% bleed), wherever it is. That scales with the number of monsters and Shredders; with many Shredders late in a run it is a map-wide damage aura. Shredders also level without attacking, as fast as a tower that always has a target. | `SawDimensionLogic.DamageDivisor` (10), `TicksPerSecond` |
| **Ley Line Network** | Reworked after playtest (18 siphons on 4 crystals made 72 mana/s; with the Arcane Spire's 4 corner crystals the Spire became untouchable). Now only siphons next to a crystal ("taps") gather, each rate × (1 + ½ per further crystal in the network), rounded down; other siphons only connect. At most 4 taps per crystal, so with C crystals the cap is about 4C × (C + 1) / 2: 4 crystals with 8 taps = 16 mana/s (vanilla 8). Rounding down means a 2-crystal network gives no bonus (1.5 → 1). Still to check in play: the Arcane Spire with it, and what big late networks unlock (Obelisks, Mana Bombs, the Particle Accelerator's drain). A lucky find, never banned. | `LeyLineLogic.TapIncome` (the ½), carrying fractions instead of rounding down |
| **Mega Mortar** | A fused N×N hits like its N² modules together (base damage × N², multipliers and level averaged) with an N× blast (N² area) and +2 range per extra row. Per shell that is what N² separate mortars deal, but on N² times the area, from further away. It only levels as one tower, and a level-up adds N² damage. Measured: a fresh 2×2 hits for 800 (4 × a module's 200). Mana Bombs cost scales with the multiplied damage. | `MegaMortarLogic.DamageFactor`, `BlastFactor`, `RangePerSide` |
| **Particle Accelerator** | One black hole per 30 s at most (60 mana/s, 1800 mana per charge; slower with less mana), 12x the pooled base damage (all Particle Cannons' damage summed) to every monster within 4 units of the target: 8x over 5 s of ticks plus a 4x burst. A vanilla cannon deals 6x its damage to one target in 30 s, so each capacitor brings 2x its vanilla damage per monster caught, without costing mana. 60 mana/s needs a strong mana economy early on (the user's estimate). Ley Line networks plugged into the core add their income to the drain and charge it faster (the only way past 30 s). Not measured in a real wave yet. | `ParticleAcceleratorLogic.BaseDrain`, `TickFactor`, `BurstFactor`, `CaptureRadius`, `ChargeSeconds` |
| **Ritual of the Sun** | A closed ring gives up its obelisks' single-target beams for one beam with the **average** obelisk damage (not the sum), at the obelisks' rate (6/s), on **every** monster inside, with 100% burn and Focus Fire per monster (up to double). So a ring trades n streams on one target each for one stream on everyone within 0.25 × n − 0.1 of its centre (narrowed after playtest from 0.5 × n to match the beam's look; a powered mana crystal triples it): weaker than its obelisks against a lone monster (a ring of 3 deals a third of their damage to it), stronger in crowds and for burn. Mana is one obelisk's cost per hit. Radius grows without the damage growing, so big rings mostly buy area. Measured: 480 damage in 2 s on a dummy from three level-1 obelisks (8 × 5 × 12 hits). The crystal easter egg's circle (3× radius) makes a ring on a crystal hit 9× the area. Obelisks outside rings only gain +25% burn. | `RitualLogic.RadiusPerObelisk`, `RadiusOffset`, `MaxRadius`, `CrystalCircleFactor`, `BeamBurn`, `ObeliskBurn`, `Average` (average vs. sum) |
| **War Blimp** | **Far too strong** (playtest feedback), even for a Mythical. Continuous gatling (about 3× the biplane's average fire) + bombs + a flying tower. The deck tower's +3 high ground and altitude-extended range are arbitrary. Mythical, so only via Prism/debug for now. | `WarBlimp` constants, `DeckHeightBonus` |

## Treasures and cards

- Starter treasures are M2 placeholders. Review all of them in M9 (see `docs/treasures.md`).
- Siege Workshop treasures (Wall Cannons … Trebuchet Battery) and Druid Grove treasures (Sapling Seeds, Ironbark, Golden Sap) are untested beyond a smoke test.

## Balance framework: first report

From [balance-report.md](balance-report.md) (M7.5). **No balance changes yet:** the treasures are mostly placeholders; the framework is there so the Points of Interest (M8) can be designed somewhat balanced. All constants are uncalibrated until the M8 simulation and the recorded runs of M9. Budgets: Common 12, Uncommon 18, Rare 24, Epic 30, Legendary 36, Mythical 54; ascensions 25% more.

**The model's own doubts (calibrate in M8/M9):**
- **Towers per gold:** with the density calibrated so that Tesla Coil and Mortar match Ballista, Obelisk and Particle Cannon (about 10–23 points per 1000 gold), Flame Thrower, Poison Sprayer, Shredder, Frost Keep and the Radar still come out about 3× higher. That comes from damage over time (the +1 layer multiplier for every tower, burn and poison doubling the damage up to the tick cap), slows, and the plane reaching the whole map, not from density. Encampment (2.5) and Lookout (2–3) come out very low.
- **The safety net** (0.35 weight) and the **mana price** (150 gold per mana/s) are chosen numbers.
- **Ascensions** are proxies ("about x times its tower") until the simulation measures them; they may be 25% above their rarity.

**Leads (likely real, check in play):**
- **Over:** Infinity Engine 88 vs 54 (twice the attack speed is ln 2 = 69 points by definition); Hoarder 39 vs 18 late (+4% per treasure, about 12 treasures by wave 45); Jackpot 42 vs 24 late; First Strike 24 vs 12 early; Trophy Hunter 27 vs 12 (+0.5 chests per mini-boss, about 7 more treasures per run); Monolith on a small board; the treasure cards Lucky Find and Blood Pact against the card budget of 2–6.
- **Under:** Prism of Ascendance 2.9 and Lucky Coin 2.2 (a rarity step is about 4 points per treasure, treasures come about every 4 waves); Quick Study 3.6 (one more card every 6 waves, about 4.5 points each); Thunderclap, Shatter and Permafrost (freezes rarely matter without the others); most economy cards late; Time Dilation 29 vs 54.
- **Mana Bolts** come out slightly negative (−2): the +4 Ballista damage is worth about 5 points, the mana it costs a bit more. Mana generation (Sorcery, siphons) is worth its building price.

## Points of Interest

**Odds** (docs/poi-plan.md §2, `PoiOddsLogic`): 4% per new Expand button, about 1.5 POIs in a run to wave 45 (from a simulation of the vanilla map growth, not measured in play); the POI by weight (Blood Ritual 0.3, Ascension Merchant 0.3, Legendary Merchant 0.1, Soul Urn 0.7, the rest 1).
- **Luck now reaches POIs:** an extra roll in category POI (Four-Leaf Clover gives +1 to all) raises the omen chance from 4% to 7.8%, nearly twice the POIs over the rest of the run (about 1.4 more if taken early), and keeps the rarer POI (Legendary Merchant 1.6% → 3.1%). In category WizardSpell it keeps the rarer spell (Goldify 2.6% → 5.1%; Fireball, Lightning and Ice Spikes weigh the same, so they tie and each goes 26% → 20%). Four-Leaf Clover's spec (`LuckReroll` plus a rarity upgrade of 0.3) counts none of this; at 15 points a POI, 1.4 more POIs is about 20 points early.
- **Check in play:** does 1.5 a run feel right? Runs that end early see fewer, and the player can steer towards omens on several lanes.

**Lightning Trap** (docs/poi-plan.md §4): 15.1 points against 15, rated at the best mana rate per wave.
- **The mana is the main cost:** 15 mana/s is about 2,250 gold of mana buildings. So the best rate on the reference boards is low early (1 mana/s up to wave 5) and on boss waves, and the full 15 late.
- **Value by wave** at the best rate: about 20–24 points from wave 4 to 10, about 12 late. It is strongest early and mid game.
- **Check in play:**
  - Does the slider feel useful, or does everyone just set it to 15 or 0?
  - Base regeneration is 2/s, so early high rates run in bursts (out of mana, it waits for a second's worth).
  - On one lane every monster passes through the centre; the model assumes 80% arrive alive (`TrapArrival`).
- **Uncalibrated:** `TrapArrival` 0.8; the best-rate table depends on the reference boards' mana (re-run the probe after mana or board changes).

**Wandering Merchant** (docs/poi-plan.md §5): Normal 15.0, Legendary 15.2, Ascension 14.9 points against 15.
- **Prices** follow the fair price from the framework (`Balance.FairPrice`: the gold whose payment costs as many points as the rarity's budget) within 9% at every rarity and wave; the markups (Normal 75%, Legendary 92%, Ascension 65%) are what brings each merchant to 15 under the assumed purchases.
- **Assumed purchases** (chosen, not measured): Normal and Legendary, the discounted offer and one more; Ascension, one ascension, the discounted one half the time. A player who buys all three at the Normal merchant gets about 19.
- **Paying hurts more than gaining helps:** the board loses towers it relies on, so the fair *price* is about 0.8 of the gold whose *gain* is worth the budget. Selling at 50% of the price therefore returns roughly 40% of a treasure's worth in gold.
- **Check in play:**
  - Early merchants (waves 2–8): a Legendary at about 500–800 gold against an income of 30–170 a wave. Is saving up for it (prices rise with the wave) fun or frustrating?
  - Is selling used? Sell prices differ per merchant (half of *this* merchant's price), so the Legendary Merchant pays more for the same treasure than the Normal one.
  - Ascension Merchant at 65%: is one cheap ascension of your choice too strong compared to finding it in an offer?

**Wizard's Tower** (docs/poi-plan.md §7): 17.0 points against 15 (P80 19.0, early 19.3, late 6.5), with a reach of 10. The spell weights changed to 1/1/1/0.5/0.25/0.1 (Fireball, Lightning, Ice Spikes, Tornado, Necromancy, Goldify); the power fitted for the old mix still holds (18.5 in the report before), so it wasn't refitted.
- **Power** (his base damage by wave, `WizardTowerLogic.Power`): solved per wave so the tower is worth 15 points when it appears (probe `BalanceProbe.WizardTowerPower`, tests/out/wizard-tower.txt), fitted by a cubic: about 6 at wave 5, 35 at 10, 190 at 20, 450 at 30, 795 at 40. The reach went from 8 to 10 (his value early rose, so his damage there fell; late it barely changes).
- **Late he can't reach the budget:** a spell every 5 s lands too few hits against the late boards, so even unlimited damage is worth about 15 points at wave 18, 9 at 30 and 6 at 40. From about wave 15 the power is the one that reaches 90% of that ceiling (his spells kill what they hit). Options if he should matter more late: more targets per spell (bigger blast, more spikes), a shorter interval that shrinks with the waves, or an omen window that ends (like the Soul Urn's, wave 40).
- **Modelled, not measured:**
  - the tornado as a slow (caught monsters held half its life on average and carried back);
  - the necromancy as hit points taken: a fifth of the max health of the monsters slain in his reach while the aura is up (`NecromancyShare`: kills near him are assumed twice as likely as the path average);
  - goldify's kill as the toughest monster in range (twice the average) and its gold as 25 times the kill gold (the wave model's gold plus four tower types).
- **Reach** 0.85 (he stands where his section landed, not where the defence is) and the fireball's group bonus (+30% targets) are hand estimates.
- **The ley link** (10 mana/s for a spell every 4 s, +25% spells) needs the Ley Line Network and isn't rated. At 10 mana/s it costs about as much as 1.5 Frost Keeps' worth of mana income a wave; check whether it's worth it.
- **Check in play:**
  - Is he too strong on waves 3-8 (he one-shoots early monsters, and the rating's early value is 19.3)?
  - The wind-up (0.5-0.75 s) delays each spell; targets are picked when it leaves the gadget, so a few spells fizzle when the last monster leaves his reach meanwhile (not in the rating).
  - Does his land, which can't be built on, cost a good spot often enough to matter (not in the rating)?
  - The tornado pushes monsters back into his reach and other towers' reach again: stronger than the slow model suggests?
- **Uncalibrated:** `Reach` 0.85, `GroupBonus` 1.3, the tornado slow's factor 0.5, the necromancy's kill share x2, goldify's x2 toughness.

**Laboratory** (docs/poi-plan.md §9): 8.3 points against 15 (P80 10.2, early 5.2, late 3.8, peak at wave 21): under, at +5% per wave (chosen in play; the copy in the chamber always costs like a tower).
- **Rated in its good case:** the "cannon line" board (one tower kind without mana costs carries most of the gold; breadth 0.8). On the mixed board the main kind without mana costs is the Mortar from wave 20 with 12-25% of the tower gold, so research on it moves little; and on a mana tower faster attacks cost more mana.
- **Rate by research per wave** (with the new value curve below, probe `BalanceProbe.LaboratoryLevers`, tests/out/laboratory.txt): 1% -3.2, 3% 3.4, **5% 8.3**, 8% 15.3.
- **The idle copy** costs most when the main kind is expensive and few: at wave 11-14 the cannon line's main kind turns from the Ballista to the Cannon (one 750-gold copy idle), the dip in the curve.
- **The Lookout's mark and the buildings' output aren't rated** (attack speed is the use a player picks). Check in play whether +5% a wave on a Haunted House or a University gets strong late.
- **Check in play:** which kinds players study; whether swapping the specimen to spread research gets used (a tower sells for the latest copy's price, a building for what it cost); whether the lab taking the section's middle 3x3, with the path round it, costs good tower spots.

**Blood Ritual** (docs/poi-plan.md §10): **16.4 points** against 15 (early 27.9, late 3.1), within the usual +25% now (it was 20.2, over); the test allows up to 1.5x the budget for it. Its strength was set in play at the user's request, not by the framework.
- **The costs** are the user's: 1500 mana, 1500 gold, a treasure, 100 kills. The mana is rated at a tenth of a gold (the slider spends spare mana; it was a third).
- **The target in play:** every attack, alone with no other tower, holds the waves for a few rounds after an early legitimate completion (about wave 13), starts leaking in the low 20s and loses many at 28; it must not win the rest of the run by itself. Damage grows as `1.73 w^1.6` (about an average monster per unit hit at wave 14, a fifth short at 28, a third at 40), every hit bleeds for half its damage.
- **Measured** with `poi ritual solo` (4x, god mode; monsters leaked at waves 14 / 18 / 22 / 28), last setting of each attack: Volley 0/0/2/52, Comet 0/11/4/8 (tight map), Storm 0/0/0/12, Hail 0/0/6/35, Boulder 0/10/39 (14/22/28), Rot 0/0/0/40, Feast 0/0/10/14, Blade 1/14/2/42, Ravens 0/0/5/24. Reworked after the next round of feedback, on other maps: Boiling Blood (four jets) 0/0/0/0 at x0.12, 0/0/1/30 at x0.07; Blood Rot (pools, same numbers) 0/0/0/18 on that map; Blood Maelstrom (the spiral, replacing the Saws) 0/0/6/29 at a blade every 0.06 s and x0.45, but the blades then left at most once a frame, so at 4x speed fewer than that; at a blade every 0.03 s (at that rate whatever the frame) 0/0/0/0 at x0.225 and x0.18, 3/1/9/20 at x0.12 (a generous map: 10 cells of path in reach); set at x0.14; Blood Thorns (planting all wave) 3/7/10/22; Blood Moon (pillars in turn, mega beam) 0/0/0/14 at x2, 0/5/22/37 at x1.8, 0/0/5/35 at x1.9; Blood Judgement (replacing the Hemorrhage Ray) 15/24/20/56 at a blast of x2.5 radius 2.4, 5/15/8/21 at x5 radius 3.2, 7/0/0/0 at radius 4.2, 0/0/3/14 at radius 3.6. Single waves are noisy (the wave's mix, a boss at 15 and 25, the map: each launch is a new one): the same setting can differ by 20 leaks at wave 22.
- **The placement matters as much as the attack:** on one map the path passed the centre at 2 cells with 7 cells of it in reach 6, on another 9; the same attack held about two waves longer on the second. Early on the circle is often the newest tile, with the monsters spawning in its reach.
- **The framework disagrees with play here:** at the first numbers (rated 13.1 last time) most attacks couldn't hold wave 10-15 alone, though the framework gave them a solo headroom of 1.5-2.5. At the play-tuned numbers it rated the attacks from -3.8 (Blood Boulder, the strongest in play) to 46.5 (the old Hemorrhage Ray, among the weaker; now -3.8 to 27.9, the Crimson Storm): its one-hit cliff misses slow hits that kill through bleed, repeat passes and big multipliers, and its saw model is the Shredder's (damage falling hit by hit). The POI is rated as any attack equally likely; the per-attack ratings are only printed by the test (`PoiTests.BloodRitualIsRatedAtThePoiBudget`). The model sees the circle's reach less 1.5 cells (`PathOffset`).
- **Check in play:** how soon a real run completes it (the rating assumes 4 waves after the omen); whether 1500 gold at wave 10-14 is the right weight; the Blood Hail and the Blood Boulder, which needed the most cutting (the Hail's freezes held every wave alone at a 30% chance: now 10%, x0.25, four icicles a second; the Boulder rolling through the whole queue held everything at x0.45 every 1.8 s: now x0.3 every 2.2 s); the Blood Judgement, whose strikes every 4 s kill nearly everything in the blast, so its strength is the blast's radius (2.4 to 4.2 swung it from far too weak to holding wave 28): the reach of 20 lets it strike near the spawn while fast monsters slip past ahead; how strong it is next to other towers, where its bleed feeds the bleed cards and treasures.
- **Rated roughly:** the Blood Maelstrom as a pulse on everything in reach, each blade hitting a given monster 3.4% of the time (its share of the circle at about 4 cells); the Blood Moon's turns at 4 in 5 with the mega beam as a second part. **Not rated:** the 100 kills (a delay, no cost).

**The value curve now looks past ten waves** (changed for the Laboratory): V(a) is the weighted average of the points over the rest of the run, wave a + k weighing 0.9^k (to a weight of 0.05). The weights add up to about ten waves, so steady items rate about the same; growing ones count their later waves. Ratings fitted on the old flat 10-wave horizon are off and wait for the final framework (their offline tests are skipped, `PoiTests.OldHorizon`):
- the merchants' prices (the fair-value fit is now 19% off) and the Legendary Merchant's rating (20.3, over);
- the Soul Urn's gold (now 0.82 of a chest's worth).
The balance report is regenerated with it: 36 items over budget and 470 under (30 and 467 before).

**Lizard Nest** (docs/poi-plan.md §8): 18.1 points against 15 (P80 18.9, early 10.9, late 17.9).
- **The chest dominates:** it counts from the wave after the nest's wave, nine of the ten waves the framework looks at, while the risk is a single wave. So the value is about a treasure pick less a tenth of that wave's extra toughness, and the only lever that moves it much is the lizards' toughness (probe `BalanceProbe.LizardNestLevers`, tests/out/lizard-nest.txt): 6 times the wave's average monster rated 19.6 (over budget), 12 times 18.1.
- **Its risk shrinks over the run.** Each lizard is a fixed multiple of the wave's average monster (as asked), but the waves grow faster than the lizards' count: the nest adds 240% of its wave's hit points at wave 3, about 100% at 10, 50% at 20, 40% at 30 and 20% at 40. Early it is a hard trade (value 10.9 from wave 3), late an almost free chest. Options if that feels wrong: start the omens later (wave 5 or 6), or let the toughness factor grow with the wave.
- **Modelled, not measured:**
  - the lizards and hatchlings as more health and armor spread over the whole wave's monsters. In play the health sits in a few slow lizards (speed 1: long in range, easy for single-target towers) and many fast hatchlings (speed 3.4: they leak, but die to any hit, and their overkill is wasted);
  - the lizards' 3 castle damage per leak (not in the rating);
  - their kill gold with 2 tower types per kill.
- **Check in play:**
  - Can an early board (waves 3-6) kill a 2,000-4,000 health lizard at all? A leak costs 3 health; is the chest worth it?
  - Late, do the 75 hatchlings of five lizards slip past area towers that killed their parents (they spread out fast)?
  - Does the chest in the nest feel like the reward for that wave, or like a free chest that turns up anyway?
- **Uncalibrated:** `LizardHealth` 12, `LizardArmor` 1.2, `HatchlingHealth` 0.12, `LizardGold` 4, `TypesPerKill` 2.

**Soul Urn** (docs/poi-plan.md §6): 12.8 points against 15.
- **Size:** all the monsters its lane sends over three waves (the wave model, death spawns included), times the lane's share of the spawn points: 30 at wave 3, 120 at wave 10, about 210 at wave 15, 280 at wave 20, 450 at wave 30. Twice the first version (half of three waves), to make filling it a real effort.
- **Rewards**, one in three each, valued at the urn's **first wave**, so stalling the fill to wait for a later wave pays nothing:
  - a treasure chest (18.5-23 points);
  - gold, 1.5 chests' worth at that wave (`GoldFactor`): about 1,000 at wave 10, 2,120 at 20, 5,430 at 30. The extra half makes up for the payout coming about four waves late; it is what brings the urn into the budget (without it 11.0, just under);
  - the soulfire rune: a fixed +100% attack speed for the tower on it. Rated with that tower as three average towers (`RuneTowerShare`): players put their strongest tower there (an Obelisk) and keep monsters in its range with slows.
- **The fill delay dominates the rating:** the framework values an item over its next 10 waves, so rewards that arrive after 4 waves count for 6 of them (probe `SoulUrnLevers`: delay 3 → 13.1 without the gold factor, 4 → 11.0, 5 → 9.1, 6 → 7.1).
- **Check in play:**
  - How long does it really take to fill with a reasonable kill zone (the rating assumes 4 waves)? Kills in its reach count wherever the monster dies within 7 cells.
  - Few-tower and single-tower builds (treasures allow them): there the rune doubles a large share of the board. It should be a highroll, not decisive.
  - The rune on a War Blimp's Radar powers the Radar's planes and the deck's tower, two towers for one rune (not in the rating).
  - Several lanes: the size is fixed at the lane share when its first wave starts; later splits elsewhere don't change it.
- **Uncalibrated:** `RuneTowerShare` 3, `KillShare` 1, `FillDelay` 4, `GoldFactor` 1.5.

## Custom waves (M8.5)

From W2 ([custom-waves-plan.md](custom-waves-plan.md) §12, [wave-report.md](wave-report.md)). The curve is computed, not measured: **B4 (the simulation) checks all of it**.

- **The power curve's constants are estimates** (`Balance/RunPower.cs`):
  - `HeldShare` 0.85 (from the treasures' mean timing breadth);
  - `Axes` 6 (items add up within an axis, multiply across). This is the biggest lever: at wave 45, plain log-additive points would give ×61 instead of ×28, and 3 axes about ×15;
  - `RampWaves` 3;
  - `VanillaCardPick` 1.5 (the report's vanilla cards: median 0–1, mean −0.5, with many flat stat cards);
  - the treasure budgets themselves (`Pools.Budget`), not the placeholder treasures' real points: today's treasures rate a mean of 15.4 against budgets of 12–36. If they stay under budget, the waves will be too hard.
- **Pressure S(w)** (1.0 to wave 10, 1.25 at 45) is a hand curve. It should become "what a skilled player recovers" (situational discounts b^0.3, synergies) once B4 can measure that.
- **1 lane meets the same waves with less power:** fewer boss chests (2 drops instead of 3.5), so P is 284 instead of 333 at wave 45 (×17 instead of ×28), while it plays at full density on one path. B4 has to show that 1 lane stays comfortable. If it doesn't, the fix is not per-lane waves (decided against) but e.g. more 1-lane boss drops.
- **The framework's pool rate disagrees with the counted sources:** `Pools.TreasuresPerWave` is 0.25 (11 treasures by 45, also `ReferenceBoards.TreasuresOwned`), but the counted sources give 23 at 4 lanes and 19 at 1 lane. Meta items (`TreasureOptions`, `RarityUpgrade`) and per-treasure scaling (Hoarder) are therefore underrated. Decide in B4 whether `Pools` should follow `RunPower.Treasures`; it moves many ratings.
- **Gold stays vanilla's** while toughness grows by F (×35 at 45): income per toughness falls behind on purpose. Check in W3 that economy items still feel worth taking late.
- **Heals aren't scaled:** battle-cry heals stay flat in game while the stats count them scaled (a small overestimate of late healer waves).
- **Variant checks the formulas can't make** (§12): Iron Line (armor) shows no variant difference; single-target boards aren't favoured by Giants and Colossi at 4 lanes; no variant is favoured by Shield Wall; Flank is read as density, not as lane coverage.
- **Huge numbers late:** wave 41's colossi have about 21M toughness each, and the boss at 45 is ×35. Health stays within int range (clamped at int.MaxValue/4), but tower damage numbers and health bars at that scale are untested in play.

### From the simulation (B4)

From [sim-report.md](sim-report.md) and [sim-calibration.md](sim-calibration.md) (custom-waves-plan.md §13).
- **Fixed (treasure pass): castle health units.** `GameManager.TakeDamage` takes `10 × damage`, so the base castle survives 10 leaks of 1; the framework counted 100. `BoardMods.MaxHealth` is now 10 (displayed points). Only survival items moved (Bulwark 13 → 52 before its retune, Sturdy Walls 4 → 25, Field Repairs 5 → 26, Retribution 25 → 76, Blood Pact 29 → 7).
- **Vanilla's 4-lane waves come 4× as fast:** `SpawnManager.Spawn` releases 2 monsters a second *per spawn point*. The evaluator's 4-lane variant divides density by the lanes (right for the custom waves, which keep 2 a second in total), but vanilla's 4-lane waves keep 1-lane density per lane in a quarter of the time.
- **The reference boards are too light late in absolute terms:** against vanilla's own waves (1 lane) the simulated board holds up to about wave 10, then falls short (headroom 0.5 at wave 15, where it can't kill the boss, and 0.5–0.9 to 45). The formulas use ratios only, so it never showed. Possible causes: invested gold, levels (1 + 0.45 a wave), the "modest" card bonuses, or towers levelling during a wave (the simulation has no XP). Recorded runs (B5) settle it.
- **Key rounds out of line** (margin against vanilla, 1 lane / 4 lanes): Colossi 0.23 / 0.22, The Rush 0.47 / 0.45, The Horde 0.86 / 0.00 (unholdable at 4 lanes: throughput), Battering Rams 1.33 / 0.62, Flank 1.39 / 0.71. Tune in W3.
- **Formulas against the simulation, on the variant boards:** the Rams don't favour the Cannon line (0.68 simulated, fit 1.79); Colossi favour damage over time (1.19, fit 0.70); The Rush favours no variant (area 0.65, fit 1.46). The simulation is calibrated for Ballistas and Mortars only.
- **Tall boards collapse at 4 lanes** (few high-level towers can't cover four lanes): items judged on the Tall variant may be overrated for 4 lanes.
- **The Arcane Spire** (already known as overtuned) caused the `scenario all` stall seen in W2. With 1 health, the first leak while its mana is empty ends the game, and the wave can never finish. Test launches now use the vanilla castle.

## Treasure pass (M8.5, for the first recorded runs)

Every general treasure now sits within ±25% of its rarity's budget in the current framework (docs/balance-report.md), except the two decided exceptions; the numbers are for recorded runs, not final design. In game, `scenario treasures` checks the new and reworked effects.
- **Exceptions (decided):** Four-Leaf Clover (now Legendary, 14.9) and Prism of Ascendance (Legendary, 4.5). The framework can't value luck and rarity upgrades much higher, and there is little to tweak in them.
- **Retuned** (effect and spec together): Whetstone +4 damage, Sturdy Walls +2/heal 2, Tithe Box 7 per tower, Scavenger +12, Cryo Conductor +2 per 15% slow, First Strike ×1.4, Keen Eye 20%, Bounty Board +3, Hemorrhage 150%, Hoarder 2% per treasure, Loan Shark 1800, Executioner ×3, Treasure Hoard 5 × level², Overkill +8% damage, Ricochet Bolts 2 bounces, Arcane Overflow ×1.75, Lightning Rod +80%, Supercapacitor ×5 / −30%, Veteran Training always (the extra level doesn't double again), Alchemist's Furnace +20, Golden Goblin 18%, Jackpot every 100th kill, Hex +3, Volatile Corpses 30%, Contagion 6, Glass Cannon +60%, Hivemind per 2 towers, Retribution 4%, Domino ×4, Legion +10% speed per neighbour and no damage penalty, Master of Elements 20%, Monolith 12% / 2.5%, Second Wind twice at full health, Infinity Engine +40%, Time Dilation 50%, Wingman +75% Radar speed, Druid Grove (Sapling Seeds 4 trees, Ironbark cap 16).
- **Moved rarity:**
  - Trophy Hunter Common → Epic; High Ground and Bulwark → Rare;
  - Prodigy (level 10), Seeker Rounds and Witch's Brew (125% burn) → Common;
  - Quick Study (cards every level), Fragmentation (full-strength fragments) and Wingman → Rare;
  - Bigger Bombs (+200% damage) → Uncommon;
  - Four-Leaf Clover → Legendary.
- **Redesigned, because the framework values their old effect at almost nothing** (freezes, stun, slows near the castle and interest are tiny in it):
  - Piggy Bank pays 7 × level gold per wave;
  - Moat slows all monsters 20%;
  - Permafrost and Frost Nova make every hit chill (+0.025 / +0.05 slow);
  - Shatter: +25% damage on slowed or frozen;
  - Thunderclap: +25% attack speed;
  - Lucky Coin: +10% crit.
  - Whether the framework undervalues freeze and stun is itself an open question for B4.
- **New placeholders** (`Treasures/Effects/PlaceholderTreasures.cs`, plain stat effects):
  - Common: Sharpened Bolts, Oiled Gears, Spyglass, Armor Piercers, Shieldbreaker, Field Rations, Mana Well, War Chest;
  - Uncommon: Quickdraw, Bloodletter, Tempered Steel, Iron Gate;
  - Rare: Arsenal, Eagle Eye;
  - Epic: Warlord's Banner.
- **Pools** (general, without castle and ascension treasures): 21 Common, 14 Uncommon, 22 Rare, 9 Epic, 7 Legendary, 3 Mythical. A 4-lane run takes about 23 treasures, about 10 of them Common.
- **Not done in this pass:**
  - **Ascensions:** 19 under and 2 over (Icicle Cannon 59.5 and Firing Line 37 against 22). Their specs are proxies for mechanics the formulas can't model, so retuning them needs the simulation or measured scenarios rather than the formulas.
  - **The Siege Workshop's castle treasures:** hand estimates at 10–18 against 18–36 budgets. They need the castle cannon modelled (as a fixed source, like the Lightning Trap) before they can be judged.

## First playtest (2026-11-30, two 1-lane runs, lost at waves 8 and 6)
Changes in custom-waves-plan.md §16. Still open:
- **1-lane waves 17, 18, 20 and 25** stay below vanilla in the simulation (margins 0.66, 0.87, 0.89, 0.72): 17 and 18 are mostly fast, shielded Witches (tier 2, class 1) and Cyclopes. W3.
- **Houses** count a tower as a protector only at exactly the same height (vanilla `Tower.CheckForHouse`, |Δy| ≤ 0.001). Not a mod bug; a treasure or card could relax it if hills make houses too hard to use.
- **The skill tree is ignored in a Treasure Run**: since the second playtest the starting kit stands in for it (§17 of the plan).

## Second playtest (2026-11-30): starting kit
Changes in custom-waves-plan.md §17. Open:
- **Is the kit enough?** The bot is too weak to tell (no economy buildings, random cards); a human playtest decides. Levers if not: kill gold (the bot's best single lever), the ease, more starting offers.
- **The 4-lane Horde** stays impossible in the simulation; spreading it breaks its area-damage identity in the formulas (fit 1.00–1.03 at 13–21 s).
- **Survival items rate lower** with the kit's castle of 20 (BoardMods.MaxHealth); check Sturdy Walls, Iron Gate, Field Rations and Bulwark against their budgets in the next report.

## Third playtest (2026-11-30): unlocks and gold
Changes in custom-waves-plan.md §18. Open:
- **Late gold sinks:** with unlocks every other level-up, check in the next runs whether gold still piles up late; if it does, all towers unlocked from the start is the user's fallback.
- **The armored-group approximation:** the balance model counts Iron Line's 70%-armor goblins as stock ones; give `WaveModel` per-layer shares if armor checks matter to the variant fits.
- **Survival items** still rate low against the castle of 20 (from §17).

## Fourth playtest (2026-12-01): treasures
Changes in custom-waves-plan.md §19. Open:
- **Ballistas late:** the reference boards (`ReferenceBoards.cs`) have Ballistas at 7% of the mixed board by wave 40; the playtest had 41 of 78 towers and half the damage. The model therefore rates every Ballista treasure low late (Sharpened Bolts 6.7 against 12, Ricochet Bolts 19.4 against 24 after the cuts) although they carried the run. Recorded boards (B5) should replace the authored mixes; until then, judge Ballista items by playtests.
- **Moat's share:** its spec assumes a third of the damage lands within 6 of the castle (`Spec.NearCastleShare`); measure it from recordings.
- **Late gold:** 40,600 gold unspent at wave 39 (kill gold at vanilla levels late plus Jackpot). With weaker treasures the late waves should cost more; check again before touching the income.
- **Chest bearers in the curve** are counted at the next boss, not when taken (the early waves stay as the playtest found them). Waves 16–25 at 1 lane are about 15% tougher than before; the bot's wall (17–22) is there.
- **The bot can't finish 1 lane yet**, even with +5% damage a wave (+100% at wave 20). It is short of the playtester's economy (houses, buildings, 24 towers by wave 15 against its 17) and card synergies.
- **Waves 17–19 at 1 lane** stay the bot's wall with a board like the playtester's (about 30 towers): wave 17 of tier-2 class 1 (14 Ghosts, 9 Cyclopes at ×1.5) and the Battering Rams. The simulation had 17 as the hardest 1-lane wave (margin 0.66) before. The 1-lane Horde still kills a bot with 3 low-level Mortars.
- **Treasures still a little strong** (fifth playtest, after the cuts): the waves feel right. Next candidates: the treasures that made that run trivial (repeater, Warlord's Banner, Thunderclap, Trophy Hunter, Bounty Board).

## Treasure buff pass (2026-12-04)
The playtester finds 1-lane runs a bit too hard; the treasures owned in played runs averaged about 83% of their budgets. Weak items raised to budget, common combat items nudged about 15%:
- **Ascensions:** Hwacha blast 0.6 → 0.7, rockets 30% → 55% (scatter back to 1.5 after a try at 1.0: the wide scatter is intended); Supercharge +50% for 2.5 s (was +30% for 1 s: now always on near a zapping coil); Beam Cannon 1.6x damage for 1.2x mana (was 1.3x / 1.6x); Cluster Munitions bomblets 70% damage, 60% radius (were 50% / 50%); Carpet Bomber bombs 4x (War Blimp's stay 3x). The Ascensions table above still quotes the old numbers and measurements.
- **Weak items:** Bulwark 2 a wave, Field Rations every wave, Iron Gate +6, Sturdy Walls +4, Retribution 10% within 6, Bloodthirst +2% a kill, Triple Threat 2.5x, Hex of Frailty +4, Quick Study (text and spec now for the kit's level-up every 2 waves), Supercapacitor 15% slower, Lightning Rod +100%, Arsenal 25%, Tempered Steel 18%, Quickdraw 25%, Frost Nova 6.5% chill, Ironbark +2 a chop (cap 24).
- **Combat nudge:** First Strike, Oiled Gears, Armor Piercers, Shieldbreaker, Permafrost, Keen Eye, Bloodletter, Hemorrhage, Eagle Eye, Executioner, Overkill, Shatter, Static Arc, Glass Cannon, Volatile Corpses, Master of Elements. Whetstone stays +4 (at +5 it rated 17.6 against a Common's 12).
- Left alone: the economy items and the treasures that made the fifth playtest trivial (Repeater, Warlord's Banner, Thunderclap, Trophy Hunter, Bounty Board), Sharpened Bolts, Ricochet Bolts, Legion, Moat, Time Dilation, Hivemind, Strike Fighter, Nest of Bats, Icicle Cannon, War Blimp.

**The audit's systematic findings (fix in the framework later):**
- **Tower-specific items and ascensions** are rated on the Mixed board's small share of their tower, which under-rates Ballista and Mortar items and their ascensions. Rate them on a tower-focused board or on recorded boards.
- **1-lane players field 40–86 towers**, far more than the reference boards: Hivemind, Tithe Box, Legion and Prodigy are under-rated.
- **Meta pools are stale for a Treasure Run:** `CardsPerWave` 1/3 against the kit's 1/2; `TreasuresPerWave` 0.25 against 0.3–0.5 recorded; `RarityStep` 4 against the budget step of 6.
- **Gold is valued as spent**, but players bank thousands: economy items are over-rated.
- **Burst protection is under-valued** (absorbs, heals, safety nets against a single bad wave).
- **RunRecorder records `interval` from vanilla rpm**, so stat-layer attack-speed changes don't show in recordings.
- **Owned treasures in played runs averaged about 83% of budget.** Consider a report-only budget target rather than raising budgets: raising `Pools.Budget` would raise `RunPower` and with it the waves' toughness.
