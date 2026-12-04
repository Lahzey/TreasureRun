# Treasures

Generated from the source (`src/TreasureRun/Treasures/Effects`, console command `treasuredoc`, which also writes the catalog `treasures.jsonl`). Treasures in the `Starter` and `Placeholder` modules are placeholders for the first recorded runs, not the intended design. Castle treasures only appear with their castle.


## Common

| Treasure | Effect | Module |
|---|---|---|
| **Armor Piercers** (`armor_piercers`) | All towers deal +7 damage multiplier against armor. | Placeholder |
| **Cryo Conductor** (`cryo_conductor`) | Slowed enemies take +2 damage from direct hits for every 15% slow on them. | Combat |
| **Field Rations** (`field_rations`) | At the end of every wave, the castle heals 1 health. | Placeholder |
| **First Strike** (`first_strike`) | The first hit against each enemy deals 50% more damage. | Combat |
| **Lucky Coin** (`lucky_coin`) | All towers gain +10% crit chance, and treasure rarity is rolled one extra time, keeping the best result. | Meta |
| **Mana Well** (`mana_well`) | +60 maximum mana, and +6 mana per second during waves. | Placeholder |
| **Oiled Gears** (`oiled_gears`) | All towers attack 18% faster. | Placeholder |
| **Permafrost** (`permafrost`) | Every direct hit chills (3% slow per 100 damage). Freezes last 50% longer and no longer get shorter when an enemy is frozen repeatedly. | Combat |
| **Piggy Bank** (`piggy_bank`) | At the end of each wave, gain 7 × level gold. | Starter |
| **Prodigy** (`prodigy`) | Newly built towers start at level 10. | Build |
| **Repeater** (`repeater`) | Fires 3-bolt bursts at one target: 50 % more damage per second. Bolts still in the air when their target dies are lost. | Ascension |
| **Scavenger** (`scavenger`) | Enemies killed by a critical hit drop +12 gold. | Economy |
| **Seeker Rounds** (`seeker_rounds`) | Ballista bolts and biplane bullets home in on their target. | Build |
| **Sharpened Bolts** (`sharpened_bolts`) | Ballistas deal 40% more damage. | Placeholder |
| **Shieldbreaker** (`shieldbreaker`) | All towers deal +7 damage multiplier against shields. | Placeholder |
| **Spyglass** (`spyglass`) | All towers gain +0.75 range. | Placeholder |
| **Sturdy Walls** (`sturdy_walls`) | +4 maximum castle health. Also heals 4. | Starter |
| **Tithe Box** (`tithe_box`) | At the start of each wave, gain 7 gold for every tower you own. | Economy |
| **War Chest** (`war_chest`) | Gain 300 + 20 × level gold now. | Placeholder |
| **Whetstone** (`whetstone`) | All towers deal +4 damage. | Starter |
| **Witch's Brew** (`witchs_brew`) | Direct hits on poisoned enemies also apply burn equal to 125% of the damage. | Combat |
| **Woodcutter's Luck** (`woodcutters_luck`) | Chopping a tree has a 15% chance to drop a treasure chest. | Economy |

## Uncommon

| Treasure | Effect | Module |
|---|---|---|
| **Bigger Bombs** (`bigger_bombs`) | Mortars gain +50% blast radius and deal 200% more damage. | Build |
| **Bloodletter** (`bloodletter`) | All towers deal +5 damage multiplier against health. | Placeholder |
| **Bloodthirst** (`bloodthirst`) | Towers gain +2% crit chance for every enemy killed this wave (max +30%). | Combat |
| **Bounty Board** (`bounty_board`) | Monsters drop +3 gold. | Starter |
| **Chain Lightning** (`chain_lightning`) | Each attack strikes one monster and chains 20 times to the nearest monster within the coil's range of the last one, never hitting the same monster twice. Chains can leave the coil's range. | Ascension |
| **Diverse Portfolio** (`diverse_portfolio`) | Enemies drop +1 extra gold for every different tower type that damaged them. | Economy |
| **Firing Line** (`firing_line`) | Adds a "Set Target" button to the Cannon: pick a spot on the map and the cannon fires in that direction non-stop while a wave is on, whether or not a monster is in range. Its balls fly faster and further. | Ascension |
| **Hemorrhage** (`hemorrhage`) | Critical hits apply bleed equal to 175% of the damage they dealt. | Combat |
| **Hoarder** (`hoarder`) | Towers deal 2% more damage for every treasure you own. | Build |
| **Icicle Cannon** (`icicle_cannon`) | Instead of dropping snowflakes, the keep fires icicles in a straight line that pierce every monster they pass (3x damage) and slow them. Base range 6. | Ascension |
| **Iron Gate** (`iron_gate`) | +6 maximum castle health. Also heals 6. | Placeholder |
| **Keen Eye** (`keen_eye`) | All towers gain +23% crit chance. | Starter |
| **Loan Shark** (`loan_shark`) | Gain 1800 gold now. Repay 150 gold at the start of each of the next 10 waves (you can go into debt). | Economy |
| **Lone Scout** (`lone_scout`) | A scout shoots the marked monster 3 times a second for 1 damage, which the mark turns into the Lookout's damage. | Ascension |
| **Long Sight** (`long_sight`) | All towers gain +1 range. | Starter |
| **Moat** (`moat`) | Enemies within 6 range of your castle take 50% more damage. | Build |
| **Quickdraw** (`quickdraw`) | All towers attack 25% faster. | Placeholder |
| **Tempered Steel** (`tempered_steel`) | All towers deal 18% more damage. | Placeholder |
| **Sapling Seeds** (`sapling_seeds`) | 4 more trees sprout after every wave. | Castle (Druid Grove) |
| **Wall Cannons** (`wall_cannons`) | Small cannons on the four corner towers take turns firing at monsters in range, dealing 40 % of the castle cannon's damage. | Castle (Siege Workshop) |

## Rare

| Treasure | Effect | Module |
|---|---|---|
| **Alchemist's Furnace** (`alchemists_furnace`) | Burning enemies drop +20 gold on death. Poisoned enemies restore 2 mana on death. | Economy |
| **Arcane Overflow** (`arcane_overflow`) | While your mana is above 90%, mana-using towers deal 75% more damage. | Combat |
| **Arsenal** (`arsenal`) | All towers deal 25% more damage. | Placeholder |
| **Bulwark** (`bulwark`) | Each wave, your castle ignores the first 2 damage it would take. | Build |
| **Cluster Munitions** (`cluster_munitions`) | Shells split into 5 bomblets in mid-air, each with 70 % of the damage and 60 % of the blast radius. They land close together: a monster in the middle can be hit by all of them. | Ascension |
| **Eagle Eye** (`eagle_eye`) | All towers gain +1.75 range. | Placeholder |
| **Executioner** (`executioner`) | Enemies below 20% health take 3.5x damage from everything. | Combat |
| **Fragmentation** (`fragmentation`) | Mortar shells burst into 3 extra blasts around the impact, each as large and as strong as the shell's own. | Build |
| **Frost Nova** (`frost_nova`) | Every direct hit chills (6.5% slow per 100 damage), and freezing an enemy slows all enemies within 2 range by 25%. | Combat |
| **Golden Goblin** (`golden_goblin`) | Each wave has an 18% chance to contain a golden goblin: a fast enemy that drops a treasure chest when killed. | Economy |
| **High Ground** (`high_ground`) | Elevation bonuses to damage and range are doubled. | Build |
| **Jackpot** (`jackpot`) | Every 100th enemy killed drops 15 × level gold. | Economy |
| **Lightning Rod** (`lightning_rod`) | Towers within 2.5 range of a Tesla Coil attack 100% faster. | Build |
| **Nest of Bats** (`nest_of_bats`) | 10 bats fly out to monsters in range and bite each once a second for the lair's damage, causing bleed equal to 100 % of it. They prefer nearby monsters. | Ascension |
| **Overkill** (`overkill`) | Towers deal 12% more damage, and excess damage from a killing blow hits the nearest enemy within 3 range. | Combat |
| **Proving Ground** (`test_ascension`) | Development test ascension: Ballistas wear the Siege Workshop cannon and gain +5 base damage. | Ascension |
| **Quick Study** (`quick_study`) | Level-up card draws happen every wave instead of every 2. | Starter |
| **Ricochet Bolts** (`ricochet_bolts`) | Ballista hits bounce to the 2 nearest other enemies within 3 range for 50% damage. | Build |
| **Shatter** (`shatter`) | Slowed or frozen enemies take 30% more damage from direct hits. | Combat |
| **Springald** (`springald`) | Fires heavy bolts that pierce up to 5 monsters: full damage to the first, 20 % less of it to each one after. | Ascension |
| **Static Arc** (`static_arc`) | Direct hits have a 14% chance to arc to 2 nearby enemies, repeating the hit on them. | Combat |
| **Strike Fighter** (`strike_fighter`) | Radar biplanes become jet fighters: 2.2x flight speed, much tighter turns, 67 % faster fire, a bigger magazine and instant retargeting. | Ascension |
| **Supercapacitor** (`supercapacitor`) | Tesla Coils attack 15% slower but deal 5x damage. | Build |
| **Supercharge** (`supercharge`) | Each attack also gives the other towers in the coil's range +50 % attack speed for 2.5 s. Buffs from different coils stack. | Ascension |
| **Thunderclap** (`thunderclap`) | All towers attack 25% faster and gain +6% stun chance. | Starter |
| **Treasure Hoard** (`treasure_hoard`) | Gain gold worth five tree chops (5 × level²). | Starter |
| **Veteran Training** (`veteran_training`) | Whenever a tower gains a level, it gains another one. | Build |
| **Wingman** (`wingman`) | Each Radar tower launches a second biplane, and Radars attack 75% faster. | Build |
| **Ironbark** (`ironbark`) | Chopping a tree also raises the grove's maximum health by 2 (up to +24). | Castle (Druid Grove) |
| **Catapult** (`catapult`) | A catapult on the castle hurls a boulder every 6 seconds at the monster farthest from the castle (range 18), dealing 2x the cannon's damage in a large area. | Castle (Siege Workshop) |
| **Grapeshot** (`grapeshot`) | Every castle cannon shot also fires 3 pellets at nearby monsters for 40 % damage each. | Castle (Siege Workshop) |

## Epic

| Treasure | Effect | Module |
|---|---|---|
| **Beam Cannon** (`beam_cannon`) | Fires a continuous beam at its target while there is mana: 1.6x the damage per second for 1.2x the mana. The beam hits the first monster in its way. | Ascension |
| **Bladestorm** (`bladestorm`) | Big saw blades circle the Shredder at the edge of its range and cut every monster they pass (75 % damage per pass, with bleed). More range means a bigger circle with more blades, more attack speed spins them faster. Monsters right next to it are safe. Base range 2. | Ascension |
| **Carpet Bomber** (`carpet_bomber`) | Radar biplanes become heavy bombers. Instead of shooting they store up to 20 bombs (built at the Radar's fire rate) and carpet-bomb the track along the line that hits the most monsters: one bomb every 0.2 s, 4x damage in a small area. | Ascension |
| **Contagion** (`contagion`) | When an enemy dies, its bleed, burn and poison spread to up to 6 nearby enemies. | Combat |
| **Dead Man's Land** (`dead_mans_land`) | Mines stay on the path after the wave ends. A mine thrown onto another one adds a charge to it: a mine with several charges explodes again and again while monsters stand on it. | Ascension |
| **Glass Cannon** (`glass_cannon`) | All towers deal 70% more damage. Your castle's maximum health is halved. | Combat |
| **Hex of Frailty** (`hex_of_frailty`) | Your first hit on an enemy hexes it. Hexed enemies take +4 to every damage multiplier. | Combat |
| **Hivemind** (`hivemind`) | Every tower deals +1 damage for every 2 towers you own. | Starter |
| **Hwacha** (`hwacha`) | Instead of cannonballs, fires a volley of 20 rockets that land around the target, each with a small blast (55 % damage, 30 % burn). Reloads 2x as long and cannot target monsters within 2 of the cart. | Ascension |
| **Magma Lobber** (`magma_lobber`) | Instead of flames, slowly lobs big balls of magma: 4x damage to every monster in a large blast, which also catch fire (+100 % burn). The magma pool left behind keeps hurting and burning monsters in it (20 % of the damage per second each). Base range 8. | Ascension |
| **Retribution** (`retribution`) | Whenever your castle takes damage, all enemies within 6 range of it take 10% of their maximum health. | Build |
| **Sealed Fate** (`sealed_fate`) | Each stab of a spirit sword does 1 more damage than the last instead of 1 less, up to 3× the first. Swords never let go before their victim dies. | Ascension |
| **Triple Threat** (`triple_threat`) | Enemies suffering from bleed, burn and poison at the same time take 2.5x damage. | Combat |
| **Trophy Hunter** (`trophy_hunter`) | Mini-bosses always drop a treasure chest. | Economy |
| **Volatile Corpses** (`volatile_corpses`) | Enemies explode on death, dealing 35% of their maximum health to enemies within 1.5 range. | Combat |
| **Warlord's Banner** (`warlords_banner`) | All towers deal 15% more damage and gain +1 range. | Placeholder |
| **Golden Sap** (`golden_sap`) | Chopping a tree gives double gold and heals 2 more health. | Castle (Druid Grove) |
| **Incendiary Shells** (`incendiary_shells`) | Castle cannon shots set monsters on fire, applying burn equal to their damage. | Castle (Siege Workshop) |
| **Siege Engineer** (`siege_engineer`) | The castle cannon deals +1 damage for every tower you own. | Castle (Siege Workshop) |

## Legendary

| Treasure | Effect | Module |
|---|---|---|
| **Domino Effect** (`domino_effect`) | On-death effects deal 4x damage, and kills caused by them trigger on-death effects again. | Combat |
| **Four-Leaf Clover** (`four_leaf_clover`) | Every luck roll is made one extra time, keeping the best result: crits, stuns, treasure slots and rarities, chests and more. | Meta |
| **Legion** (`legion`) | Towers attack 8% faster for every other tower within 3 range, and deal 0.5% more damage for every tower you own (up to 25%). | Build |
| **Ley Line Network** (`ley_line_network`) | Connect your siphons into one large network. Siphons next to each other link up with arcane pipes. A siphon next to a mana crystal gathers 1 mana per second, plus half a mana for every other crystal its network touches; siphons without a crystal of their own connect the network. | Ascension |
| **Master of Elements** (`master_of_elements`) | Every direct hit also applies 25% bleed, burn and poison. | Combat |
| **Mega Mortar** (`mega_mortar`) | How big is too big? Mortar Modules built in a full square (2x2, 3x3, ...) fuse for good into one Mega Mortar: it hits as hard as all its modules together, with their levels averaged, a blast as many times bigger as the square is wide and +2 range per extra row. It stands on the highest of its tiles and keeps growing as you build bigger squares around it. | Ascension |
| **Monolith** (`monolith`) | Towers deal 12% more damage and attack 2.5% faster for every tower fewer than 10 you own. | Build |
| **Particle Accelerator** (`particle_accelerator`) | Bends the fabric of space itself. Your strongest Particle Cannon becomes the Accelerator: during waves it charges 1800 mana at up to 60 per second (never below 25 %), then fires a black hole that pulls in every monster near its target for 5 s and bursts. Attack speed makes the hole hit faster. Every other Particle Cannon becomes a Capacitor: it stops firing and adds its damage to the black hole. | Ascension |
| **Prism of Ascendance** (`prism_of_ascendance`) | Every treasure offered by chests and level-ups is one rarity higher, so no more Commons (the merchant still sells them). Legendaries become Mythical. | Meta |
| **Second Wind** (`second_wind`) | Twice per run, when your castle would be destroyed, it survives with full health instead. | Starter |
| **The Saw Dimension** (`saw_dimension`) | The floor is saw. Saws cover the whole path and cut every monster on the map 5 times a second, for a tenth of your Shredders' combined damage per second (with their bleed). Shredders stop attacking but keep levelling up. Without Shredders, the saws sink into the floor. | Ascension |
| **Grand Bombard** (`grand_bombard`) | The castle cannon deals triple damage, but fires 30% slower. | Castle (Siege Workshop) |
| **Trebuchet Battery** (`trebuchet_battery`) | The catapult throws three boulders at once, each at a different monster. | Castle (Siege Workshop) |

## Mythical

| Treasure | Effect | Module |
|---|---|---|
| **Infinity Engine** (`infinity_engine`) | All towers attack 40% faster and use half as much mana. | Meta |
| **Midas Touch** (`midas_touch`) | Gold from monsters, income buildings and trees is doubled. | Starter |
| **Ritual of the Sun** (`ritual_of_the_sun`) | Show your devotion and be rewarded. Obelisks link with beams of light; close a circle and the sun strikes its centre, burning every monster inside with the circle's average damage (100% burn, wider with more obelisks). Outside circles: 25 % burn. | Ascension |
| **Time Dilation** (`time_dilation`) | All enemies move 50% slower. | Meta |
| **War Blimp** (`war_blimp`) | Radar biplanes become huge, slow war blimps that hover over the thickest crowd, fire a gatling gun without pause and drop bombs on the track. Each blimp carries a tower slot on its deck: build any tower there and it flies along (counts as +3 high ground). | Ascension |

Total: 110
