# Balance TODO

Things known to need tuning, collected for M9 (content & balance). All numbers are first drafts.

## Castles

| Castle | Concern | Knobs |
|---|---|---|
| **Arcane Spire** | Too tanky (playtest: 5 mana per damage too generous). Now 10 mana per damage (2026-12-04); regen and the free siphon stay. Bot runs compare it with the other castles. | `ArcaneSpireBehaviour.ManaPerDamage` (10), regen 5 mana per 2.5 s pulse, full mana at start, free Mana Siphon + 4 corner crystals |
| Gilded Vault | Bot runs (big balance test): 3 waves short, tower levels ~20% behind from wave 5. Flat income raised from `8L + L²` to `10L + 1.25L²`; 4% interest (cap `25 × L`). The income ignores the lane count, while kill gold grows with lanes: check multi-lane. | `GildedVaultBehaviour` constants, vault card bonuses |
| Siege Workshop | The castle cannon is a vanilla Cannon tower (20 damage, 20 rpm) with range 12 that levels like any tower; Cannon cards also buff it. Bot runs: 2× tower prices cost 3.7 waves (15 towers at wave 15 against 20, the cannon dealt 8%); now 1.5×. | `SiegeCastleTower` constants, `TowerPriceMultiplier` |
| Necropolis | Rise radius 10.5 and 20% health; minions only rise from kills near the castle, so value depends on the build. Bot runs (big balance test): 3 waves short, as deep as the Glass Fortress, with the Rogue Tower's leaks but 6 health → 8 health. Its minions' explosions now record as their own damage source (`Necropolis`). Using it needs kills near the castle; the bot now values covering track there, but a human will do better: not every castle needs to be balanced to the bot. | `NecropolisBehaviour` constants, `StartingHealth` (CastleCatalog) |
| Druid Grove | Reworked after the big balance test (designer): every tree pays 33% of the vanilla chop gold, wild trees grow 2.4x as often, the grove regrows `1.2 + 0.08 × level` trees a wave, weighted towards the grove, and towers next to a tree or the grove get +20% attack speed (not stacking). The rates aim at about 20% less tree gold than before (wild 1.5x at 67%, grown `1 + level/15` at 50%) to pay for the haste; chopping now trades a tower's speed for gold and health. Expect the bot to do worse than a human here (it chops only trees with no tower or great spot beside them). Castle treasure specs (Golden Sap, Sapling Seeds) still assume vanilla tree gold. | `DruidGroveLogic` (`TreeGold`, `HasteBonus`, `TreeChanceMultiplier`, `Regrowth*`, `GrowthFalloff`) |
| Colosseum | Champion health = replaced wave × 1.2 (strongest monster type); damage to castle `+4 + level/5`. Check early champions (level 5/10) against a starter build. | `ColosseumBehaviour.HealthFactor`, damage formula |
| Crow's Nest | +10 high ground is huge early; the start tile is fully blocked with ore. | `PlatformHeight` |
| Glass Fortress | **Meant to be a hard castle** (like the Lost in The Binding of Isaac): no extra upside beyond free max-health costs. Bot runs: about 5 waves short of the others, which is intended. A +30% damage try (big balance test) was reverted. | — |
| Castle Town | 1.5x monsters at exactly 2/3 kill gold (the 0.8 of the big balance test was dropped: designer); income 2 × level per building next to the castle. The extra income comes from the land: houses 2x as often, the hamlet tile (RHamlet, 42 house slots) with 4 extra copies in tile choices and forced from wave 4 until one stands. Needs area damage: the bot now wants 55% area towers here. | `CastleTownBehaviour` constants |

## Ascensions

| Ascension | Concern | Knobs |
|---|---|---|
| Strike Fighter | Playtest: a bit too powerful. Fire interval 0.6 → 0.7 of the Radar's (2026-12-04). The bench can't judge planes well (vanilla planes fire once a frame, so its 10x speed cripples them). Why planes differ so much: a Radar plane spends most of its time circling to get onto an approach line to its target, so its paper DPS is mostly never realised. The fighter's speed and turning get it onto the line much sooner, so far more of the paper DPS lands; speed and turn time decide how much of it lands. **Tuning order (designer):** speed and turning are the ascension's identity and stay about as they are, and the fire rate should stay high too. Its hits deal the Radar's full damage (no damage factor, so 1x); with damage at 1, the fire interval is the knob (0.7 now), and the turn time may give a little if the interval would otherwise have to drop a lot. | `StrikeFighter.SpeedFactor` (2.2), `TurnTime` (0.55), `FireIntervalFactor` (0.7), `Magazine` (30) |
| Carpet Bomber | Bombs back to 3x (the 4x of the buff pass benched at about 5x a plain plane). Bomb rate 1 per 10 Radar shots. | `CarpetBomber.BombIntervalFactor`, `BombDamageFactor`, `BlastRadius`, `MaxBombs` |
| Repeater | Measured 57 DPS vs. 37 for a vanilla Ballista on a dummy (≈ 1.5×, as designed). Bursts waste bolts on low-health targets. | `RepeaterLogic.DpsFactor`, `BoltSpacing` |
| Springald | Up to 3× a vanilla shot when 5 monsters line up (100+80+60+40+20%); 1× against single targets. | `SpringaldLogic.FalloffPerHit`, `MaxHits` |
| Lone Scout | 3 ticks/s × (1 + Lookout damage) × (1 + its health multiplier): 18 DPS at level 1, scaling with Lookout levels. Swift Scouts +1 tick each. | `LoneScoutLogic.BaseTicksPerSecond` |
| **Chain Lightning** | 20 full-damage hits per attack (vs. everything within range 2 in vanilla): very strong on dense waves. More Chains adds +5 each. | `ChainLightningLogic.BaseHits`, `HitsPerCard` |
| Supercharge | +30% attack speed per coil for 1 s; several coils around one tower stack without limit. Tesla range is small, so it needs tight clusters. | `SuperchargeBuffs.BonusPerCoil`, `Duration` |
| **Sealed Fate** | Swords never expire before the victim dies, so bosses collect a new sword every 5 s (5 swords after 25 s, each up to 3× damage). | `SealedFateLogic.MaxFactor` |
| Nest of Bats | Was 10 bats biting once a second for the lair's full damage: benched 17x a plain lair on single monsters, 7x on clumps. Now 15% of the lair's damage every 1.5 s (about 2.7x / 1.9x). | `NestOfBatsLogic.BiteInterval`, `BiteDamage`, `BaseBats` |
| Icicle Cannon | Was 3x damage every 1.2 s: benched 6x a Frost Keep on single monsters, 15x on clumps (range 6 instead of 2, pierces). Now full damage every 2 s (about 1x single, 3-4x clumps). | `IcicleCannonLogic.DamageFactor`, `BaseInterval`, `BaseRange` |
| Cluster Munitions | Bomblets 55% damage, 60% radius (70% after the buff pass benched 3.5x a Mortar on clumps). Vanilla Mortars mostly miss single walking monsters, so the bench's single-target factor (3-11x) means little. | `ClusterMunitionsLogic.DamageShare`, `RadiusShare`, `BombletsPerCard` |
| Firing Line | Vanilla Cannon damage, but it fires all wave long, target or not, and its balls fly 1.75x faster and 3x its range. Its strength depends entirely on the aim; on a long straight it is very good. | `FiringLineLogic.BallSpeedFactor`, `TravelFactor` |
| Hwacha | 20 rockets x 55% = 11x per volley, every 6 s, +30% burn per rocket; blast 0.7 around the landing point; minimum range 2. Rockets scatter over 1.5 (intended), so a single monster takes about 40% of them (about 2.2x a vanilla Cannon); crowds take up to all of them (5.5x). Was 30% rockets with 0.6 blast (measured 53 DPS vs. about 67 for a Cannon). The rocket count is a config value and the damage per rocket stays, so more rockets = more damage. | `HwachaLogic.DamageFactor`, `Burn`, `Scatter`, `BlastRadius`, `MinRange`, `IntervalFactor`, config `HwachaRockets` |
| Magma Lobber | Was 4x every 4 s: benched 0.75x a plain Flame Thrower (0.86x on clumps). Now 8x every 3 s: about 3x / 2.6x. The magma pool deals 20% of the shot's damage per second for 3.5 s and adds burn worth the same. | `MagmaLobberLogic` constants (`PoolBurnPerSecond`, pool times) |
| **Bladestorm** | Playtest: way too powerful. Benched 5.8x a Shredder on single monsters, 7.3x on clumps at 75% per pass; now 40% per pass. Its ring sits at the range edge, so the bench depends a lot on where the track crosses it (0.3 measured 0.3x on one map). Check in play. | `BladestormLogic.DamageFactor`, `BaseRevsPerSecond`, `BladeSpacing`, `BladeDiameter` |
| **Beam Cannon** | 1.3x vanilla DPS for 1.6x mana (measured 257 vs. 227 for the vanilla cannon on a dummy, 3.3 vs. 2.0 mana/s). **Risk:** the beam hits 10 times a second with a base damage of about 1, so flat per-hit bonuses (+X damage per hit, per-hit procs like Static Arc or Hemorrhage) apply about 50x as often as on a vanilla shot. | `BeamCannonLogic.TicksPerSecond`, `DpsFactor`, `ManaFactor` |
| **Dead Man's Land** | Charges pile up across waves without a cap (merging only bounds the number of mines, not their charges), so a camp next to a busy path builds very deep mines over a long run. | a charge cap per mine, merge radius |
| **The Saw Dimension** | Every monster on the map takes Σ(Shredder damage) / 10 per second (× the averaged layer multiplier, with 100% bleed), wherever it is. That scales with the number of monsters and Shredders; with many Shredders late in a run it is a map-wide damage aura. Shredders also level without attacking, as fast as a tower that always has a target. | `SawDimensionLogic.DamageDivisor` (10), `TicksPerSecond` |
| **Ley Line Network** | Reworked after playtest (18 siphons on 4 crystals made 72 mana/s; with the Arcane Spire's 4 corner crystals the Spire became untouchable). Now only siphons next to a crystal ("taps") gather, each rate × (1 + ½ per further crystal in the network), rounded down; other siphons only connect. At most 4 taps per crystal, so with C crystals the cap is about 4C × (C + 1) / 2: 4 crystals with 8 taps = 16 mana/s (vanilla 8). Rounding down means a 2-crystal network gives no bonus (1.5 → 1). Still to check in play: the Arcane Spire with it, and what big late networks unlock (Obelisks, Mana Bombs, the Particle Accelerator's drain). A lucky find, never banned. | `LeyLineLogic.TapIncome` (the ½), carrying fractions instead of rounding down |
| **Mega Mortar** | A fused N×N hits like its N² modules together (base damage × N², multipliers and level averaged) with an N× blast (N² area) and +2 range per extra row. Per shell that is what N² separate mortars deal, but on N² times the area, from further away. It only levels as one tower, and a level-up adds N² damage. Measured: a fresh 2×2 hits for 800 (4 × a module's 200). Mana Bombs cost scales with the multiplied damage. | `MegaMortarLogic.DamageFactor`, `BlastFactor`, `RangePerSide` |
| **Particle Accelerator** | One black hole per 30 s at most (60 mana/s, 1800 mana per charge; slower with less mana), 12x the pooled base damage (all Particle Cannons' damage summed) to every monster within 4 units of the target: 8x over 5 s of ticks plus a 4x burst. A vanilla cannon deals 6x its damage to one target in 30 s, so each capacitor brings 2x its vanilla damage per monster caught, without costing mana. 60 mana/s needs a strong mana economy early on (the user's estimate). Ley Line networks plugged into the core add their income to the drain and charge it faster (the only way past 30 s). Not measured in a real wave yet. | `ParticleAcceleratorLogic.BaseDrain`, `TickFactor`, `BurstFactor`, `CaptureRadius`, `ChargeSeconds` |
| **Ritual of the Sun** | A closed ring gives up its obelisks' single-target beams for one beam with the **average** obelisk damage (not the sum), at the obelisks' rate (6/s), on **every** monster inside, with 100% burn and Focus Fire per monster (up to double). So a ring trades n streams on one target each for one stream on everyone within 0.25 × n − 0.1 of its centre (narrowed after playtest from 0.5 × n to match the beam's look; a powered mana crystal triples it): weaker than its obelisks against a lone monster (a ring of 3 deals a third of their damage to it), stronger in crowds and for burn. Mana is one obelisk's cost per hit. Radius grows without the damage growing, so big rings mostly buy area. Measured: 480 damage in 2 s on a dummy from three level-1 obelisks (8 × 5 × 12 hits). The crystal easter egg's circle (3× radius) makes a ring on a crystal hit 9× the area. Obelisks outside rings only gain +25% burn. | `RitualLogic.RadiusPerObelisk`, `RadiusOffset`, `MaxRadius`, `CrystalCircleFactor`, `BeamBurn`, `ObeliskBurn`, `Average` (average vs. sum) |
| War Blimp | Playtest: far too strong (a full Radar bullet every Radar interval: about 4,300 damage a second from a level-1 Radar). The blimp is slow and stays over its target, so (unlike a plane, which spends most of its time lining up an approach) almost all of the gatling's paper DPS is realised. Now (big balance test): a fast gatling, one bullet every 2 Radar intervals at 25% of the Radar's damage, and **no bombs** (the gatling and the flight deck are its identity). Bench: 2.5-3.7x a plain Radar single, 2.8-3.8x on clumps (the bench cripples plain planes, so the true factor is lower). Mythical, so only via Prism/debug for now. **Tuning order (designer):** keep the fire rate high, tune `GatlingDamageFactor`. | `WarBlimp.GatlingIntervalFactor` (2), `GatlingDamageFactor` (0.25), `DeckHeightBonus` |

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

## Responsive targeting (2026-12-11)
- Towers now target a monster the physics step it enters their range (vanilla took 0.36–0.43 s on average, up to 0.7 s), drop dead or departed targets at once and start every wave ready to fire. Defenses get a little stronger, most on fast monsters crossing a range edge and on early multi-lane waves (the reason for the change: wave-1 monsters on an unbuilt lane walked past). The next bot batch (big test) shows how much; the wave curve and the bot's own normal-mode baseline were measured with vanilla targeting.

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
- **Fixed (big balance test): meta pools were stale for a Treasure Run:** `CardsPerWave` 1/3 against the kit's 1/2; `TreasuresPerWave` 0.25 against 0.3–0.5 recorded; `RarityStep` 4 against the budget step of 6.
- **Gold is valued as spent**, but players bank thousands: economy items are over-rated.
- **Burst protection is under-valued** (absorbs, heals, safety nets against a single bad wave).
- **Fixed (schema 3): RunRecorder recorded `interval` from vanilla rpm**, so stat-layer attack-speed changes didn't show.
- **Owned treasures in played runs averaged about 83% of budget.** Consider a report-only budget target rather than raising budgets: raising `Pools.Budget` would raise `RunPower` and with it the waves' toughness.

## Big balance test (2026-12-04)
**Ascension bench** (`bench [ids or towers]`, scenario `ascension-bench`): one level-1 tower beside the track, monsters too tough to die walking past for 40 s, spaced (one every 3 s) and clumped (6 every 6 s), mana kept full; damage per second against the plain tower on the same spot. Maps differ per launch, so plain values vary up to 2x between runs; read factors, not absolutes. Ascensions that need several towers (Mega Mortar, Ritual of the Sun, Supercharge, Ley Lines) or time (Dead Man's Land, Sealed Fate) read low.

| Ascension | First bench (single / clumps) | Change |
|---|---|---|
| War Blimp (Mythical) | 46x / 54x (4,300 damage/s) | gatling a bullet per 8 Radar shots, bombs 2x |
| Nest of Bats (Rare) | 17x / 7x | bites 15% every 1.5 s |
| Icicle Cannon (Uncommon) | 6x / 15x | full damage every 2 s (re-bench: 1.6x / 4.3x and 1.1x / 5.4x; a plain Frost deals little, so clumps read high: ~440/s, a plain Shredder's) |
| Bladestorm (Epic) | 5.8x / 7.3x | 40% per pass (re-bench on two maps: 2.1x / 3.0x and 0.9x / 1.5x) |
| Particle Accelerator (Legendary) | 6.9x / 16x with free mana, one cannon | none: it needs 60 mana/s, which the bench gives for free |
| Carpet Bomber (Epic) | 2.6x / 7.2x | bombs back to 3x |
| Cluster Munitions (Rare) | 11x (Mortars miss walkers) / 3.5x | bomblets 55% |
| Strike Fighter (Rare) | 2.2x / 2.0x | fire interval 0.7 |
| Magma Lobber (Epic) | 0.75x / 0.86x | 8x every 3 s |
| Hwacha (Epic) | 2.2x / 1.8x | (scatter 1.5, rockets 55%) |
| Beam Cannon (Epic) | 2.2x / 1.4x | none |
| Chain Lightning (Uncommon) | 2.1x / 0.9x | none |
| Sealed Fate (Epic) | 1.7x / 1.3x | none (swords pile up on bosses) |
| Repeater (Common) | 1.4x | none |
| Springald (Rare) | 1.0x / 3.0x | none (as designed) |
| Lone Scout (Uncommon) | 70 damage/s (a Lookout deals none) | none |
| Firing Line (Uncommon) | 1.1x / 1.0x (no aim set) | none |
| Saw Dimension (Legendary) | 1.0x / 1.5x with one Shredder | none (map-wide; scales with Shredders) |
| Dead Man's Land (Epic) | 0.8x / 1.7x in 40 s | none (charges pile up over waves) |

**Castles** (bot, 1 lane, speed 12; mean wave reached; the bot chops trees from wave 15, and in the Druid Grove whenever a chop's heal fits):

| Castle | Batch 1 (6 runs each) | Change | Batch 2 (8 runs) | Batch 3 (8 runs) |
|---|---|---|---|---|
| Rogue Tower (reference) | 21.7 | — | 23.9 | 20.7 (25 runs, random picks) |
| Druid Grove | 29.0 (one victory) | grown trees yield half gold | 24.5 | |
| Colosseum | 24.8 | — | 21.5 | |
| Crow's Nest | 22.8 (the bot builds on the platform) | — | | 23.1 |
| Necropolis | 21.5 | — | | 19.8 |
| Arcane Spire | 21.0 | (10 mana per damage, before batch 1) | | 20.5 |
| Castle Town | 19.7 | bot now values cells beside the castle | 20.1 | 19.5 (the bot gets only 0-3 buildings beside the castle: the track takes cells) → kill gold 0.8 a monster (1.2x total), 2 × level per adjacent building |
| Gilded Vault | 18.7 | income `10L + 1.25L²` | 21.5 | 20.6 |
| Siege Workshop | 18.0 | towers 1.5x | 22.6 | |
| Glass Fortress | 16.5 (meant to be hard) | +30% damage tried, reverted | 21.0 with the bonus | 19.8 with the bonus (reverted after it) |

**Treasures** (batch 1) flagged by depth residuals (runs with it against runs alive at the same wave) where the framework agrees: Eagle Eye (+4.1 waves, rated 28/24) now +1.5 range; Static Arc (+2.7, rated 29/24) now 12%. Trophy Hunter (+2.8, rated 36/30) stays for now.

**Treasures after batch 3** (all three batches, 230 runs incl. 25 with random picks; residual in waves ± se): Eagle Eye and Static Arc fell back to +0.7 / +0.6. Flagged strong: Second Wind (Legendary, +3.9 ± 1.0; fine for a Legendary), Legion (+3.7 ± 2.0), Hivemind (Epic, +3.2 ± 1.2, playtests found it strong too) → +1 damage per 3 towers; Icicle Cannon (Uncommon, +2.2 ± 1.0, bench 5x on clumps) → one icicle every 2.5 s; Bigger Bombs (+3.2) and Fragmentation (+2.6) look strong because the bot leans on Mortars (45% of its damage), while the framework rates them under budget: left alone, but the framework's Mortar share may be too low. Whetstone (+1.9), Glass Cannon (+1.8), Keen Eye, Hex of Frailty, Bloodletter (+1.2 to +1.3) are mildly above. Weak: Armor Piercers (−1.4 ± 0.6, n 8), Mega Mortar (n 4): too few runs.

**Batch 4** (10 rated runs each, seed 12000, after the Castle Town gold change and the Glass Fortress revert): Rogue Tower 22.4 (rated reference over batches 1-4: about 22.7), Castle Town 20.7 (−2; the bot rarely gets the buildings beside the castle that pay it, so a player should do better: left alone), Glass Fortress 18.6 (−4, as intended). 25 more random-pick Rogue Tower runs: 20.8.

**Treasures after batch 4** (244 runs, 1,697 picks; every pick's mean residual is +0.6, so read residuals against that): Prodigy (Common, +3.1 ± 1.1, n 9; 1-lane boards build far more towers than the framework assumes) → new towers start at level 8 instead of 10; Armor Piercers (Common, −1.5 ± 0.5, n 10, while Shieldbreaker sits at +1.0) → +10 against armor; Woodcutter's Luck (Common, −1.2 ± 0.5, n 15; the bot chops little before wave 15, but 15% was thin anyway) → 20%. Hivemind after its nerf: +1.3 (n 4). Hex of Frailty (+1.6 ± 0.5, n 42), Warlord's Banner (+1.5 ± 0.5) and Keen Eye (+1.4 ± 0.6) stay about 1 wave above the mean: mild, left alone. Mega Mortar (−2.7, n 4) needs several Mortars working together: too few runs. The framework disagrees on all three: after the changes it rates Prodigy under budget (7.6 / 12; it already under-rates many-tower effects) and Armor Piercers (15.8) and Woodcutter's Luck (15.6) over a Common's 12. Armor matters little against the custom waves the bot meets, and the bot chops rarely: playtests decide.

**Batch 5** (10 rated runs each, seed 14000): Druid Grove 25.2, Arcane Spire 22.2, Colosseum 21.8, Crow's Nest 21.6, Siege Workshop 21.2, Necropolis 19.7; 25 random-pick Rogue Tower runs 22.2. Since the batch 1 fixes (batches 2-5), rated Rogue Tower averages about 23: Druid Grove +2 (24.9 over 18 runs), Crow's Nest, Siege, Colosseum and Arcane within 2 waves, Gilded Vault −2, Castle Town −3, Necropolis −3 (19.7, as deep as the Glass Fortress).
- **Druid Grove** still had 2.7x the Rogue Tower's gold at wave 20 (1,550 against 580): its wild trees grow 50% more often and paid full gold → wild trees yield 67% (`WildTreeGold` = 1 / `TreeChanceMultiplier`, so all of them together pay what vanilla's trees would), grown trees stay at 50%.
- **Necropolis** leaked no more than the Rogue Tower (wave 17: 2.9 against 3.1 leaks; wave 22: 7.3 against 8.6) but has 6 health against 20 → 8 health. Minion explosions aren't recorded as a damage source, so their share is unknown (recording todo).
- **The Horde at 2 lanes** (5 runs each, Rogue Tower and Gilded Vault, handicap 0.02): 6 of 10 runs fell at wave 11 from full health (the survivors lost a quarter of their health); at 1 lane only 9 of 328 runs ended there, mostly fragile castles. This is the open W3 step 1 of custom-waves-plan.md §14 (the 4-lane Horde can't be held). Tried: stretching its stream by √lanes (11 s at 2 lanes, 16 s at 4): the 4-lane variant check fails (Area 0.99, Cannon line 1.00 of the mixed board's fit, needs 1.05), because The Horde only just favours Area (1.06) at 4 lanes. Reverted. **Designer's decision:** The Horde now spawns lane by lane in blocks (AABBCCDD at 4 lanes) instead of in turn, so each lane meets a full horde for a while (`Wave.LaneBlocks`, only The Horde); not yet measured at 2 lanes. The 2-lane Gilded Vault (12.2 against 15.6) can't be judged while The Horde decides those runs.

**Batches 6-7** (seeds 17000 and 18000, after the Druid Grove and Necropolis changes): Rogue Tower 22.8 (26 runs), Druid Grove 22.5 (23), Necropolis 21.5 (26), Castle Town 23.6 (10). One run varies by about ±4 waves, so a 10-run batch is good to about ±1.3 (Castle Town read 20.7 in batch 4 and 23.6 in batch 6 with no change): every castle except the Glass Fortress (hard on purpose) now sits within that of the reference. Keep watching Necropolis (−1.3) and the Gilded Vault (−2 in batches 2-5) in playtests.

**War Blimp:** gatling a bullet every 2 Radar intervals at 25% damage (the same damage as one bullet per 8 at full, but a gatling's fire rate). Bench with bombs: 770-1,050/s single, 1,800-2,900/s on clumps (4.5-11x / 12-17x a plain Radar, whose planes the bench cripples): still the strongest ascension, so the bombs are gone (designer's next lever). Without bombs (two maps): 440-465/s single, 560-625/s on clumps (2.5-3.7x / 2.8-3.8x): in line with the other high-rarity ascensions, so the gatling damage stays at 25%. Strike Fighter 1.6-2.1x, Icicle Cannon at 2.5 s 1.2-1.5x / 3.8-4.1x.

**Framework:** `Pools.CardsPerWave` 1/2 (the kit's level-up every 2 waves), `TreasuresPerWave` 0.4 (recorded 0.3-0.5), `RarityStep` 6 (the budget step). Recordings now store the real attack interval (`interval` with cards and buffs, schema 3).

