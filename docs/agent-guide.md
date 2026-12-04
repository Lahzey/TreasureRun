# Playing Rogue Tower (Treasure Run) as an AI agent

A guide for an AI agent that plays the game through the dev console: the rules that matter, the commands, and how
experienced players win. The goal is to beat **wave 45** of a **1-lane Treasure Run** on the vanilla castle without
losing all castle health, and to report what a better automatic player (the bot, `src/TreasureRun/Debugging/AutoPlayer*.cs`)
should learn from it.

## 1. How to talk to the game

Everything goes through `tools/agent/game.py` (Python, run from the repository root):

| Command | What it does |
|---|---|
| `python tools/agent/game.py launch` | (Re)starts the game and a 1-lane Treasure Run on the vanilla castle, then prints `agent look`. Takes about 45 s. |
| `python tools/agent/game.py "agent look"` | The whole state: wave, castle health, gold, mana, the next wave, open choices, buildable things, towers, houses, crystals, Points of Interest, Expand buttons. **Start every turn with it.** |
| `python tools/agent/game.py "agent map"` | The board as text (north up): track `.`, free grass by height `1`-`9`, `#` blocked, towers by letter, `@` castle, `h` houses, `c` mana crystals, `g` graves, Expand buttons by index. |
| `python tools/agent/game.py "agent spots <tower> [n]"` | The best free cells for a tower kind, scored like the bot scores them (track in its real range per monster, height included). A hint, not an order. |
| `python tools/agent/game.py "agent build <name> <x> <z>"` | Builds (and pays) at a cell. Names as in the BUILDABLE line (`Ballista`, `Mortar`, `Frost`, `TeslaCoil`, `ManaSiphon`, `ManaBank`, `HauntedHouse`, ...). |
| `python tools/agent/game.py "agent priority <x> <z> <p1> <p2> <p3>"` | Sets a tower's targeting. Do it **after** building (the game resets it when the tower starts). Priorities: `Progress`, `NearDeath`, `MostHealth`, `MostArmor`, `MostShield`, `LeastHealth`, `LeastArmor`, `LeastShield`, `Fastest`, `Slowest`, `Marked`. |
| `python tools/agent/game.py "agent level <x> <z> <health|armor|shield>"` | Buys a level of that damage type (cheap on towers that have been fighting, see §2). |
| `python tools/agent/game.py "agent pick <slot>"` | Picks a card or treasure in an open level-up or treasure offer. |
| `python tools/agent/game.py "agent chests"` | Opens chests lying on the board (each one is a treasure offer). |
| `python tools/agent/game.py "agent trap <0-15>"` | Sets the mana a Lightning Trap draws per second. |
| `python tools/agent/game.py "agent buy <slot>"` | Buys from an open merchant. |
| `python tools/agent/game.py play <i>` | Places a tile on Expand button `i`, which **starts the next wave**; runs it at speed 12 and returns when it is over, with the castle's health, how deep the deepest monster got and how many leaked. Expand indexes change as the map grows: read them from the latest `agent look`. |

You act only **between waves**; the game is winnable that way. A turn:

1. `agent look`. Answer open choices first (`agent pick`), open chests (`agent chests`, then pick again).
2. Read the next wave. Build and set priorities, buy from a merchant, set trap rates.
3. `play <i>` with the Expand button you want to grow. Repeat until wave 45 is beaten or the castle falls (`gameover True`).

Rules for you: no selling (it wastes a tower's experience; a planned mode forbids it), no other console commands that
change the game (`gold`, `god`, `card`, `treasure`, `build ... free`, `waves factor` are cheats).

## 2. The game

- **The track:** monsters walk from the entrances along the track to the castle at 0,0. Each monster that arrives
  costs castle health (1 for most, more for elites and bosses). The castle starts with 20 in a Treasure Run.
- **Waves:** 45 of them; each Expand places a new tile at the end of a lane, which lengthens it, and starts the next
  wave. Some tiles fork, creating more entrances. `agent look` shows the next wave: its monsters, a key round's
  warning (The Horde: a crowd, bring area damage; Iron Line: armor; Shield Wall: shields; Stampede: fast monsters;
  Giants and Colossi: a few huge ones), bosses (waves 15, 25, 35, 45) and mini-bosses. Monsters get tougher every wave
  ("Monsters ×N vanilla toughness").
- **Damage layers:** a monster has shield, then armor, then health. A tower's damage against each layer is its damage
  times its multiplier for that layer (the `x10/5/5` in the tower list is health/armor/shield). Use towers good at
  the layer the wave has: Mortar and Cannon for armor, Tesla Coil, Monument and Particle Cannon for shields.
- **Towers** (price rises by the step with each copy you own):

| Tower | Price + step | Damage | x health/armor/shield | Seconds per attack | Range | Notes |
|---|---|---|---|---|---|---|
| Ballista | 10 + 15 | 10 | 10/5/5 | 3 | 5 | cheap, single target |
| Mortar | 200 + 75 | 20 | 10/15/5 | 6 | 10 | area blast, good vs armor and crowds |
| Tesla Coil | 200 + 75 | 10 | 6/3/10 | 2 | 2 | hits everything around it, shields; mana |
| Frost Keep | 250 + 100 | 6 | 10/5/5 | 0.33 | 2 | drops ice: **slows** monsters (crowd control); 2 mana/s |
| Flame Thrower | 300 + 75 | 6 | 6/9/3 | 1 | 4 | burn; mana |
| Poison Sprayer | 300 + 75 | 5 | 6/3/9 | 1 | 4 | poison; mana |
| Shredder | 500 + 100 | 10 | 20/10/10 | 6 | 5 | saw, bleed |
| Encampment | 500 + 100 | 20 | 10/15/5 | 12 | 2 | mines on the track |
| Lookout | 500 + 100 | 1 | 2/1/3 | - | 8 | marks monsters for others (support) |
| Vampire Lair | 750 + 150 | 12 | 10/5/5 | 10 | 9 | pulse; mana |
| Cannon | 750 + 150 | 20 | 10/20/5 | 3 | 6 | piercing shots; armor |
| Monument | 750 + 150 | 15 | 10/5/15 | 5 | 7 | shields; mana |
| Obelisk | 1000 + 250 | 8 | 5/10/2 | 1/6 | 5 | beam; mana |
| Radar | 1000 + 250 | 20 | 20/10/10 | - | whole map | a biplane strafes monsters |
| Particle Cannon | 1000 + 250 | 40 | 15/10/20 | 5 | 20 | long-range single target, shields; mana |

- **Height:** every step up adds 1 damage and half a cell of range. Range is a sphere round the tower, so height also
  helps reach track below. `agent spots` accounts for it.
- **Levels:** towers gain experience by fighting and level up on their own. A bought level costs (10 × level −
  experience in that layer) × the tower's cost multiplier, so a tower that has been fighting is nearly free to level
  (often 20-80 gold, against hundreds for a new tower); each level adds damage and the multiplier of its layer. Cheap
  levels are good value; a fresh tower's levels are not. Shield levels on Ballistas and Mortars are the answer when
  shielded monsters come and no tower is good against shields.
- **Targeting:** each tower picks its target by three priorities in order. Good defaults (the playtester's):
  - front of the track, shield specialists: `MostShield LeastArmor Progress`;
  - middle, armor specialists: `LeastShield MostArmor Progress`;
  - near the castle, health: `LeastShield LeastArmor Progress`;
  - Mortars and other area towers: `MostHealth Slowest MostArmor` (into the middle of a crowd, **not** `Progress`).
- **Houses:** houses appear on new tiles. A tower on a free side of a house at the **same height** defends it; each
  wave the house pays (wave + 1) gold per defender. Cheap towers (Ballistas) on house sides pay for themselves.
- **Mana:** some towers spend mana. Income: the starting kit's 2/s, Mana Siphons (1/s, only on a free side of a mana
  crystal at its height), Mana Banks (1/s and more storage, anywhere: put them on cells no tower wants), Sorcery cards
  (a percentage, not scalable). Without income, mana towers stop firing.
- **Slows:** a slowed monster moves slower, down to vanilla's cap of 60% (so it spends 2.5 times as long in range).
  Frost Keeps (and cards like Freezing Bolts) give the whole defence more time; put damage where monsters are slowed.
- **Haunted Houses:** next to graves, earn gold each wave per grave beside them.

## 3. Treasure Run specifics

- **Start:** 1,000 gold, castle 20, Ballista and Mortar unlocked, a treasure to pick before wave 1.
- **Level-ups** every 2 waves: 3 cards; one is always an **unlock** (a new tower or building) while any are left; slots
  can be **treasures** instead of cards (more often later). Treasures are usually stronger than cards. Unlock a mana
  source (Mana Siphon, Mana Bank) early if you plan to use mana towers.
- **Blueprint:** wave 5's Goblin Architect drops a blueprint: `agent chests` opens it as a choice of tower and building
  unlocks only (pick one with `agent pick`).
- **Chests:** bosses (waves 15, 25, 35) and the chest bearers drop a chest: one treasure offer of 3. The bearers are
  unique mini-bosses carrying the chest: the Treasure Troll (wave 10: slow, regenerates), the Treasure Turtle (20: slow,
  armored, a shell that takes 6 off every hit's base damage, so prefer big hits and damage over time), the Arcane Thief
  (30: fast, half shield, stunned 3 s when his shield breaks). If one gets through, its chest is lost. Odd waves from 17 have a mini-boss that drops a chest half the time.
- **Treasures:** passive effects (more damage for a tower kind, attack speed, range, economy, ...). Rarity from Common
  to Legendary; Mythical only through Prism of Ascendance. Ascensions are treasures that transform one tower kind
  (only useful if you have that tower).
- **Points of Interest** appear on some tiles (an omen on the Expand button tells which): a Lightning Trap (feed it
  mana: `agent trap`), merchants (`agent buy`), a Soul Urn (fills from kills nearby), a Wizard's Tower (casts spells
  at monsters by itself), and more. `agent look` lists them with their status.

## 4. How the playtester wins

- **Save gold, spend when the defence isn't adequate.** `agent look` shows how deep the last wave's deepest monster
  got along the shortest lane (100% = it reached the castle) and how much tougher the next wave is. If that depth times
  the toughness ratio comes near 60%, or the next wave hits a weak spot (shields, armor, a crowd), spend; otherwise keep
  the gold (always cover houses). As the map grows, spots appear that reach several sections of the track: spend
  there. Placing a tower is final (no selling).
- **Opening:** at wave 0 the only track is a stub on the castle's tile; the first Expand decides where the track
  really goes, always attaching at the stub's end. The playtester places two Ballistas on the castle tile's edge right
  beside the track there (one is enough for wave 1's single goblin) and nothing else until the track exists.
- **Lizard Nest omens are dangerous:** growing onto one brings lizards into that wave and they keep hatching. Only
  take it when your defence has a clear margin (the last wave's depth × the toughness ratio well under 40%); otherwise
  grow another lane.
- **Spots that reach several sections** of the track (a bend, a loop, lanes side by side) are worth far more than one
  by a straight. Track that **every entrance** uses (near the castle) matters more than a side branch. Spots that
  reach track early **and** late in the monsters' walk fire for more of the wave.
- **Grow the map down one long lane** that winds **back towards your defences**: then the same towers hit the
  monsters again. Keep the entrances at **different distances** from the castle, so their monsters arrive at
  different times instead of together; at a fork or two forks side by side, grow one of them a little to keep them
  staggered.
- **Specialists by position:** shield damage at the front, armor in the middle, health near the castle. If no tower
  you have is good against shields when shielded monsters come, buy a few cheap shield levels on front Ballistas and
  Mortars (and set their priorities).
- **Mix single target and area damage.** Mortars handle The Horde; aim them into the crowd.
- **Crowd control is a multiplier on everything:** Frost Keeps and slow cards are worth more than their damage.
- **Mana:** get some mana generation; Sorcery helps but doesn't scale, siphons and banks do.

## 5. When you are done

Report: the wave you reached (or that you won), the castle health over the run, your board (towers, where and why),
the picks you made, and what decided the run. Then read `src/TreasureRun/Debugging/AutoPlayer.cs`,
`AutoPlayerBuild.cs` and `AutoPlayerMap.cs` (the bot, which reaches waves 18-24 at 1 lane) and suggest concrete
improvements to it from what you did differently. Don't edit the code.
