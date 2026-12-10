# Run recording

**Purpose:** real boards and real outcomes for balancing. The balance framework's reference boards are authored, and the simulation (B4) showed they are too light late ([custom-waves-plan.md](custom-waves-plan.md) §13). Recorded runs replace them with what players actually build (B5, [balance-framework.md](balance-framework.md) §9). Later the same recordings come from playtesters, sent to a server.

## 1. Using it

- **Setting:** *Record runs* in the Options menu (main menu and pause menu), or `Recording.Enabled` in the config file (`config Recording.Enabled on` in the dev console). Off by default.
- **What gets recorded:** every game while it is on, normal and Treasure Run, any castle and lane count. Switched on mid-run, it joins at the next wave; switched off, it closes the run.
- **Where:** `BepInEx/plugins/TreasureRun/recordings/`, one file per run, named `<date>-<time>_<tr|normal>_<lanes>lane_<castle>_<id>.jsonl`.
- **For me:** leave the files where they are (I can read that folder), or copy them into the repo. Notes about a run (what you were trying, what went wrong) are welcome; the file can't tell intent.

## 2. Format

JSON Lines: one JSON object per line, flushed line by line, so a crash keeps everything up to it. **Every line starts with `run` (the run's random id) and `seq` (its place in the run, from 0)**, so each line can be inserted into a database on its own (schema 4). Numbers use the invariant culture with up to 3 decimals. Every object has an `event`; `t` is seconds since the recording started. Castle health is in displayed units (the base castle has 10).

| Event | When | Fields |
|---|---|---|
| `run_start` | game start (or joining mid-run) | `schema` (4), `mod` and `game` versions, `utc`, `how` (`start`/`joined`), `mode` (`tr`/`normal`), `lanes`, `castle`, `monsterMode`, `customWaves`, `pois`, `wave`, `maxHealth`, `tierClasses`, `cardDraw` (cards per level-up), `cardEvery` (waves per level-up), `automated` and `automatedBy` (below) |
| `wave_start` | every wave start, after the wave began | `wave`, `t`, `statFactor` (custom waves' factor, 1 otherwise), `gold`, `mana`, `maxMana`, `health`, `maxHealth`, `towers` (below), `buildings` (count by class: `ManaSiphon`, `University`, `House`, …), `treasures` (owned ids, Treasure Run), `monsters` (vanilla monster upgrades: `health`/`armor`/`shield` %, `speed`, `castle` damage, `gold`), `routes` (each spawn point's path to the castle as flat `xz` pairs) |
| `wave_end` | the wave ends (or the run ends during it) | `wave`, `how` (`cleared`/`interrupted`/`overlapped`), `seconds`, `kills`, `leaks`, `castleDamage`, `health`, `gold`, `goldChange`, `damage` (health + armor + shield taken, by tower type, `DOT` for damage over time; castles that deal damage themselves under their own name: `Necropolis` for its minions' explosions, `SiegeWorkshop` for the castle cannon and its treasure weapons. Schema 3 counted those as `DOT` and `Cannon`), `pois` (each placed Point of Interest: `id`, its tile `x`/`y`, `since` (the wave it was found), `data`: its counters so far, cumulative over the run; the Wizard's Tower has `cast_<spell>`, `hits_<spell>`, `damage_<spell>`, `kills_<spell>`, `burn_Fireball` (burn applied), `damage_Goldify` (what the monsters had left), `gold_Goldify`) |
| `pick` | a card or treasure is chosen | `kind` (`level_up`/`treasure_offer`/`blueprint`: the Goblin Architect's unlock choice), `wave`, `t`, `offered` (`card:<title>` / `treasure:<id>`), `picked` (slot), `choice` |
| `treasure_gained` | any treasure gained (offers, merchants, POIs, …) | `wave`, `id`, `rarity`, `t` |
| `victory` | wave 45 is won (the run may go on in endless) | `wave`, `t` |
| `automated` | the first time a tool drives a run that started as played | `by`, `wave`, `t` |
| `run_end` | game over, quitting, a restart, or switching recording off | `result` (`defeat`/`quit`/`stopped`), `wave`, `t`, `health`, `automated` |

**A tower** in `towers`: `type` (vanilla `TowerType`), position `x`, `z`, `y` (height), `level`, `damage`, `h`/`a`/`s` (health/armor/shield multipliers), `interval` (seconds between attacks, with cards, treasures and buffs; schema 2 had the vanilla interval from `rpm`), `range`, `crit`, `stun`, `slow`, `bleed`, `burn`, `poison`, `blast`, `mana` (mana per shot factor, 0 if none), and `ascension` (id) when ascended. These are the tower's own current stats: cards and treasures are already in them.

**Automated runs** are flagged, so tests never pass for play. A run is automated when it was started by the dev console (`start`, `restart`: `run_start` has `automated: true` and `automatedBy`; the config's debug auto-start doesn't count, a human plays those runs), or when a tool drove it later: any command from the console file (`console/in.txt`), any console command typed in that changes the game (read-only ones such as `state` or `waves list` don't count), scenarios and the autoplay bot. The importer's `runs.automated` column; filter on it (`WHERE automated = 0`) for played runs.

**Leaks** are counted before any castle handles them (the Arcane Spire turns leaks into kills with mana), so `leaks` and `castleDamage` are what reached the castle, whatever happened to it.

Example (shortened):

```
{"run":"9c1e…","seq":0,"event":"run_start","schema":4,"mod":"0.1.0","mode":"tr","lanes":4,"castle":"rogue_tower",…}
{"run":"9c1e…","seq":40,"event":"wave_start","wave":12,"gold":840,"health":10,"towers":[{"type":"Crossbow","x":6,"z":-3,"y":0.33,"level":5,"damage":17,…}],"routes":[{"xz":[21,3.5,17.5,3.5,…]}],…}
{"run":"9c1e…","seq":41,"event":"wave_end","wave":12,"seconds":38.4,"kills":24,"leaks":1,"castleDamage":1,"damage":{"Crossbow":8120,"Morter":5340},…}
{"run":"9c1e…","seq":42,"event":"pick","kind":"level_up","wave":12,"offered":["card:Ricochet","treasure:hoarder","card:Longbow I"],"picked":1,"choice":"treasure:hoarder"}
```

## 3. How the balancing uses it (B5)

- **Reference boards from real runs:** towers, levels, heights and buildings per wave, as medians over runs per mode and lane count. They replace the authored mixes and investment in `Balance/ReferenceBoards.cs`.
- **The simulation:** a recorded board and its routes can be replayed in the arena (`tests/TreasureRun.Tests/Sim`) against the recorded wave, then compared with the recorded leaks. This is the same loop as `scenario sim-calibrate`, but on real boards.
- **Picks:** offer and pick rates per card and treasure (how often each is taken when offered) against their points in the balance report.
- **Survival:** health over the run, leaks per wave, and where runs end, against the targets in custom-waves-plan.md §6.

The database (§5) is the reader for all of this; an offline loader for the simulation comes with B5 (`tests/TreasureRun.Tests`, next to `SimCalibrationTests`).

## 4. Later: sending runs to a server

The recorder writes through an interface, `IRunSink` (`Recording/RunRecorder.cs`), so a server needs no change to the recording itself:
- **An upload sink:** keep the file sink, and at `run_end` post the finished file (gzipped JSON Lines) to a configured URL. Retry unsent files at the next start, from a `pending/` folder.
- **Consent:** a separate, explicit opt-in. *Record runs* stays local; a *Send runs to the developer* setting with a one-time explanation sends them, and both are off by default.
- **Identity:** a random anonymous player id (a GUID in PlayerPrefs), nothing else: no names, Steam ids, paths or hardware. A recording contains no personal data today; keep it that way. The `run` id is random per run.
- **Versioning:** `schema` goes up whenever a field changes meaning; the server keeps old schemas readable.
- **Size:** about 5–20 KB a wave late (the tower list and routes), so a full run is well under a megabyte; gzipped, a few hundred KB at most.

## 5. The database

`tools/runs/import_runs.py` loads recordings into SQLite (standard library only):

```
python tools/runs/import_runs.py "<game>/BepInEx/plugins/TreasureRun/recordings" --db runs.sqlite
```

- **Re-importing** a run replaces it (runs are keyed by their id), so the same folder can be imported again as runs come in.
- **The content tables come along:** the treasure catalog `docs/treasures.jsonl` (written by `treasuredoc`) and the balance report `docs/balance-report.csv`. Recorded ids join to names, rarities, tags and points.
- **A sample:** `tools/runs/sample.jsonl`, written by `scenario recording`.
- **A server later** keeps the same tables, with a `player` column added to `runs`.

**Tables** (one row per …):

| Table | Row | Key |
|---|---|---|
| `runs` | run: settings, result, last wave, health at the end, victory wave, `automated` (0/1) and `automated_by` | `run_id` |
| `waves` | wave of a run: the snapshot's gold, mana, health, tower and treasure counts, monster upgrades and stat factor, joined with the wave's outcome (kills, leaks, castle damage, seconds, gold change) | `run_id, wave` |
| `towers` | tower at a wave start, with all its stats | `run_id, wave, idx` |
| `buildings` | building kind at a wave start, with its count | `run_id, wave, kind` |
| `owned_treasures` | treasure owned at a wave start, with copies | `run_id, wave, treasure_id` |
| `wave_damage` | damage source of a wave (tower type, `DOT`, or a castle: `Necropolis`, `SiegeWorkshop`) | `run_id, wave, source` |
| `poi_stats` | a Point of Interest's counters at the end of a wave (cumulative; e.g. the Wizard's Tower's `damage_Fireball`) | `run_id, wave, poi_id, x, y, key` |
| `routes` | spawn point's route at a wave start (`xz` as JSON, its length) | `run_id, wave, idx` |
| `picks` | pick: kind, wave, slot, what was chosen | `run_id, seq` |
| `offers` | offered item of a pick: `item_kind` (`card`/`treasure`), `item_id`, `chosen` | `run_id, pick_seq, slot` |
| `treasures_gained` | treasure gained any way | `run_id, seq` |
| `catalog_treasures`, `catalog_tags` | treasure of the catalog; tag of a treasure | `id`; `id, tag` |
| `balance` | rated item of the balance report | `grp, id, name` |

**Views:**
- `pick_rates`: per offered item, how often it was offered and taken, with its rarity, points and budget;
- `wave_outcomes`: every wave with its run's mode, lanes, castle and mod version;
- `boards`: per wave, towers, average level, total damage, tower types and ascended towers;
- `run_ends`: runs by mode, lanes, castle, automated and result, with the average last wave.

**Examples:**

```sql
-- Treasures taken more or less often than their points suggest
SELECT item_id, rarity, offered, pick_rate, points, budget FROM pick_rates
WHERE item_kind = 'treasure' AND offered >= 10 ORDER BY pick_rate DESC;

-- Leaks per wave by lane mode (custom waves only)
SELECT o.lanes, o.wave, ROUND(AVG(o.leaks), 2) AS leaks, ROUND(AVG(o.castle_damage), 2) AS damage, COUNT(*) AS runs
FROM wave_outcomes o JOIN runs r USING (run_id) WHERE r.custom_waves = 1 GROUP BY o.lanes, o.wave;

-- Real boards per wave (towers and levels), the input for new reference boards
SELECT r.mode, r.lanes, b.wave, ROUND(AVG(b.towers), 1) AS towers, ROUND(AVG(b.avg_level), 1) AS level
FROM boards b JOIN runs r USING (run_id) GROUP BY r.mode, r.lanes, b.wave;

-- Share of damage by tower type in late waves
SELECT source, SUM(damage) * 1.0 / (SELECT SUM(damage) FROM wave_damage WHERE wave >= 30) AS share
FROM wave_damage WHERE wave >= 30 GROUP BY source ORDER BY share DESC;

-- Runs that owned a given treasure, and how far they got
SELECT r.lanes, ROUND(AVG(r.end_wave), 1), COUNT(*) FROM runs r
WHERE EXISTS (SELECT 1 FROM owned_treasures o WHERE o.run_id = r.run_id AND o.treasure_id = 'hoarder') GROUP BY r.lanes;
```
