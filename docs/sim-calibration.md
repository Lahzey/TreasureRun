# Simulation calibration

The in-game recording of `scenario sim-calibrate` (vanilla castle, 1 lane, 4 Ballistas and 2 Mortars along a 90-cell route, god mode) replayed in the arena with the real routes, tower stats and spawns; the simulation's average of 5 seeds. Damage by tower type is health + armor + shield taken. The test asserts leaks within 30% (or 3) and each tower type's damage within 35%.

| Wave | Spawns | Kills game / sim | Leaks game / sim | Castle damage game / sim | Seconds game / sim | Damage by tower, game / sim |
|---|---|---|---|---|---|---|
| 4 | 9 | 9 / 9 | 0 / 0 | 0 / 0 | 34 / 26 | Crossbow 1322 / 1140; Morter 416 / 598 |
| 8 | 15 | 8 / 7.2 | 7 / 7.8 | 7 / 7.8 | 56 / 57 | Crossbow 2717 / 2833; Morter 3629 / 2617 |
| 11 | 147 | 55 / 61.8 | 92 / 85.2 | 92 / 85.2 | 53 / 55 | Crossbow 3244 / 3301; Morter 8999 / 9564 |
| 13 | 4 | 0 / 0 | 4 / 4 | 20 / 20 | 83 / 84 | Crossbow 6890 / 6660; Morter 4660 / 4699 |
| 16 | 18 | 1 / 1 | 17 / 17 | 47 / 47 | 90 / 89 | Crossbow 5501 / 4685; Morter 7582 / 5760 |
| 18 | 28 | 0 / 0 | 28 / 28 | 28 / 28 | 84 / 85 | Crossbow 6235 / 6745; Morter 3972 / 4016 |
| 20 | 20 | 0 / 0 | 20 / 20 | 20 / 20 | 96 / 97 | Crossbow 5026 / 4495; Morter 4121 / 3040 |
