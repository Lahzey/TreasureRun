# Treasure Run (Rogue Tower mod)

BepInEx 5 + Harmony mod for Rogue Tower. The plan and roadmap are in `PLAN.md`; the game internals are in `docs/game-architecture.md`.
Building, regenerating assets (models, the accelerator transformation, sounds) and deploying them to the game: `README.md`. Only the mod build deploys: after regenerating anything, build the mod again.

## Rules that must always hold
- **Content rules:** follow `docs/content-rules.md` for every card and treasure, including:
  - max-health costs are declared and paid via `HealthCost`, and unaffordable options are never offered
  - content tags drive castle bans
  - castle-exclusive content
- Balance concerns go into `docs/balance-todo.md`, not into ad-hoc tweaks. Visual improvements for later go into `docs/visual-todo.md`, sound problems into `docs/sound-todo.md`.
- Every new treasure and custom card gets a balance spec in `src/TreasureRun/Balance/Specs/ContentSpecs.cs` (one line, `docs/balance-framework.md` §7); `dotnet test` and `scenario balance` check coverage. After content changes, regenerate the report (`balance report`, then copy `console/balance.md` and `.csv` to `docs/balance-report.*`).
- Castles work in every mode (normal and Treasure Run). Treasure Run–only logic checks `TreasureRunMode.Active`.
- Castle models are generated from code (`tools/VoxTool/Recipes`, `dotnet run -- build ../../models`). They must be grounded (`VoxCanvas.Grounded()`), because the grass layer hides the lowest ~4 voxels.
- Ascensions follow `docs/ascension-plan.md`: register through `AscensionRegistry` (exclusion group per tower), behaviour in an `AscendedTower` component, mechanics in a pure `*Logic.cs` file (only `System`, `Vector3`/`Mathf`, `IRng`) with offline tests.
- Sounds are generated from code (`tools/SfxTool/Recipes`, see `docs/sound-workflow.md`); check the analysis `.png`/`.txt` against `SoundReference/reference.md` before asking the user to listen.
- Icons are SVG written as text (`tools/IconTool/Icons`), rendered to `icons/` by IconTool (README); check them with `IconTool sheet`.
- Treasures that change the vanilla state when taken declare how they are sold (`Kit.OnSell` undo, or `Kit.NoSale` with a reason for gold, health or other one-time effects); see `docs/poi-plan.md` §5.
- Points of Interest follow `docs/poi-plan.md`: register in `PoiRegistry`, a `SectionStyle` that works for **every** exit combination (the generator and `Validate` must pass for all seven), an icon (`icons/poi/<id>.png`), a spec in `ContentSpecs.Pois` (budget 15), and a scenario. Treasure Run only. No purely negative POIs.
- Custom Treasure Run waves follow `docs/custom-waves-plan.md`: authored in `Waves/WaveBookLogic.cs`, tiers 2–4 picked by position or role (their class is random), and `WaveRules` (offline test) must pass for all 27 class combinations.
  - Shapes are authored at vanilla scale; every monster of the wave gets `WaveCurve.StatFactor` for the run's lane count (`CustomWaves.StatFactor`) in `Enemy.SetStats` (`WaveSpawner`). Code that spawns monsters must not add a power factor of its own.
  - POI damage that follows the wave goes through `CustomWaves.Scaled(damage, wave)` in game. The `*Logic` values stay at vanilla scale for the balance framework.
  - Key rounds declare what they test (`Favouring` and `Punishing`), and the variant checks must pass. After wave or curve changes, copy `tests/out/wave-report.md` to `docs/wave-report.md`.
- Commit only when asked.

## Testing without the game
- `dotnet test tests/TreasureRun.Tests` runs in seconds: `SimDamage` (vanilla damage formula port), `SimWorld` (path, enemies, towers) and the mod's linked `*Logic.cs` files. Unity engine calls (Random, Time, Physics, GameObject) throw there; `Vector3`/`Mathf` work.
- The balance simulation (B4) is in `tests/TreasureRun.Tests/Sim` (`SimMap`, `SimArena`, `SimBattle`). Its calibration replays the in-game recording of `scenario sim-calibrate` (copy `console/sim-calibration.txt` to `tests/TreasureRun.Tests/Data/`). The explicit test `SimBattleTests.WritesTheSimReport` writes `tests/out/sim-report.md`; copy it and `sim-calibration.md` to `docs/` after wave or simulation changes.
- Launch test runs on the vanilla castle (`start 1 rogue_tower tr`): `default` reuses the menu's last castle, and some castles change leaks.
- Run recording (`Recording/RunRecorder.cs`, setting *Record runs* / `Recording.Enabled`, off by default) writes JSON Lines to `plugins/TreasureRun/recordings`; the format is in `docs/run-recording.md`. Keep recordings free of personal data. Raise `RunRecorder.Schema` when a field changes meaning; `scenario recording` checks it. `tools/runs/import_runs.py` loads recordings into SQLite (tables and example queries in the format doc, §5); keep it in step with the format.
- **Automated runs are flagged in recordings** (`automated`, docs/run-recording.md): the console's `start`/`restart`, every command from `in.txt`, game-changing commands typed in, scenarios and the bot. The config's debug auto-start does not flag a run (a human plays it). Recordings with `automated` false are played runs; never mix them up.
- **The bot** (`autoplay [seed] [speed] [runs] [random] [randompicks] [h=<per wave>] | off | status`, `Debugging/AutoPlayer.cs`) plays whole runs with a mortal castle (it turns god mode off) and prints `#auto wave …` lines and `#autoplay run …` results. It plays like the playtester (`AutoPlayer*.cs`): towers on the cells whose real range (height included) covers the most track, a defender for every house, levels only for missing specialists, mana buildings for its mana towers and Lightning Traps, Haunted Houses by graves, the map grown down one long branch at 1 lane, picks valued by what the board lacks. Each purchase is logged as `#autobuy` in the BepInEx log. At each run's end it writes a **placement report** (`console/bot_placement.txt`, `#autoplace` in the log; `autoplay placement` for the board now): every tower's cell, height, range, the track it reaches now, when and why it was built, with towers far under their kind's median coverage flagged. Check it after every bot run and investigate flagged towers. `h=0.02` gives its towers 2% more damage per wave (a handicap, off by default; meant for multi-lane). Run it at speed 12 or more (projectiles move in fixed steps, so speed doesn't cost it damage). Use it to check difficulty without a human (custom-waves-plan.md §17); it is a weak player, so compare it with its own normal-mode result rather than reading it as absolute. `waves factor <x>` and `waves gold <x>` scale toughness and kill gold for calibration (not saved).
- **An AI agent can play** through `agent …` console commands (`Debugging/AgentCommands.cs`: `look`, `map`, `spots`, paid `build`, `level`, `priority`, `pick`, `chests`, `expand`, `trap`, `buy`) wrapped by `tools/agent/game.py` (`launch`, a command, `play <expand index>` runs a wave and waits). The rules and strategy it gets are in `docs/agent-guide.md`; keep both in step with the game.
- **Treasure Run ignores the player's skill tree** and applies the starting kit instead (`Core/StartingKitLogic.cs`: castle 20, repair, mana, +1 damage for every tower, a level-up every 2 waves, Mortar, a starting treasure offer; start gold stays 1,000). The early waves pay more (`WaveCurve.GoldBoost`) and every level-up offers an unlock, tower or building, that never turns into a treasure slot (`Cards/UnlockBoostLogic`). None of it counts in `RunPower`: it stands in for the skill tree.
- **Every chest is one treasure offer** in a Treasure Run (`CardAndChestPatches.OffersPerChest`), a boss's too; chest bearers make up for it: unique mini-bosses that carry their chest in their model and drop it when slain (`Waves/BearerLogic.cs`, custom-waves-plan.md §20: the Treasure Troll at 10, the Treasure Turtle at 20, the Arcane Thief at 30). Wave 5's Goblin Architect drops a blueprint instead (a card choice of unlocks only). `RunPower` counts the chests.
- In game, `scenario all` runs every in-game scenario in one launch (`Debugging/Scenarios.cs`); results end with `#scenarios finished: …` in `console/out.txt`.

## Driving the game (dev console)
- With `Debug.DebugTools = true`, `UI/DevConsole.cs` runs commands from:
  - the in-game console (`§`, `` ` `` or F10)
  - the file `BepInEx/plugins/TreasureRun/console/in.txt`, with output appended to `console/out.txt` and each command ending with `#done <command>`
- `help` lists commands. Useful ones:
  - `start <lanes> <castle> tr|normal`, `restart`, `state`, `wave`, `god`, `gold`, `treasure`, `card`
  - `offer [size | id id ...]` opens a treasure offer (exactly the given treasures with ids); `pick <slot>`
  - `towerui <x> <z>` opens a tower's popup; `scenario [name|all]` (scenarios grant ascensions temporarily via `ScenarioContext.Ascend`); `sound <name>`
  - right after a launch, wait a few seconds before the first command: the console clears `in.txt` while starting
  - `config [key] [value]` lists or sets mod settings (bools accept 1/0/on/off)
  - `build <name> <x> <z>`, `shot <name>` (screenshots go to `plugins/TreasureRun/screens`)
  - `active UniverseLibCanvas 0` hides the UnityExplorer bar for clean screenshots
  - `zoom <size> [x z]` for close-ups, `speed 0` to freeze a moment, `closeui`, `bounds <name>` to check overlaps
  - `waves [list | show <n> | jump <n> | state]` for the custom Treasure Run waves (the book for this run's classes, one wave in full, which wave comes next, the spawner's state)
  - `planes` lists Radar planes (ascension, target, bomber phase, blimp deck); `deckbuild <name>` builds on a free War Blimp deck
  - `treasuredoc` writes `console/treasures.md` and the catalog `console/treasures.jsonl`; copy both to `docs/` after treasure changes (the offline balance preview reads the rarities from `docs/treasures.md`)
  - `balance <id|title>` prints an item's points, curve and breakdown; `balance report` writes the balance report; `balance pathstats` measures the map's path statistics
  - `poi list | omen <id> [all] | next <id> | exits <L|T|R|LT|LR|TR|LTR> | rate <0-15> | shop | buy <slot> | sell <id> | press <buy n|sell id> | close | souls [n] | fill [chest|gold|rune] | cast [spell] | hatch | research [n] | ritual [mana [n] | rate n | gold | sacrifice [id] | kills [n] | new <tower> | omen <tower> | done <tower> | solo [attack|all] [waves] [speed]]` for Points of Interest (merchant ids: `merchant`, `legendary_merchant`, `ascension_merchant`; the Soul Urn is `soul_urn`, the Wizard's Tower `wizard_tower`, the Lizard Nest `lizard_nest`, the Laboratory `laboratory`, the Blood Ritual `blood_ritual`; `poi ritual new <tower>` expands the nearest Expand button into a ritual already entombing that tower, `poi ritual solo` measures how it holds waves alone); `cells <x> <z>` prints a tile's height map; `dump <object>` its hierarchy
- Test castle mechanics under realistic conditions (e.g. a few ballistas on an early wave) and use `god` so the run survives the test.
