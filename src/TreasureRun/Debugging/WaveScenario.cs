using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TreasureRun.Core;
using TreasureRun.UI;
using TreasureRun.Waves;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Custom waves (docs/custom-waves-plan.md): for a few book waves (a plain one, a rush, elites, a mini-boss wave,
    /// hasted, shielded, one lane), the panel announces the wave between waves, every group spawns its count on its
    /// lane and schedule with its stats and modifiers, only one mini-boss comes, and the kills pay the wave's gold.
    /// Monsters are killed as they come, so nothing leaks before it is counted.
    /// </summary>
    internal sealed class WaveScenario : Scenario
    {
        public override string Name => "waves";
        public override string Description => "Custom waves: announcement, spawns per group (count, stats, lanes, timing), mini-boss, gold.";
        public override bool Permanent => true;

        private static readonly int[] Tested = { 5, 6, 10, 11, 13, 17, 22, 28, 31 };

        private sealed class Seen
        {
            public Enemy Enemy;
            public ResolvedGroup Group;
            public float Time;
            public Vector3 At;
            public int Health, Armor, Shield, BaseTotal;
            public bool Chest, Mini;
            public float Haste, Scale;
        }

        public override IEnumerator Run(ScenarioContext c)
        {
            c.Expect(CustomWaves.Active, "custom waves are on (Treasure Run, Waves.Custom)");
            if (!CustomWaves.Active) yield break;
            DevConsole.Execute("god");
            DevConsole.Execute("active UniverseLibCanvas 0");
            c.Info($"tier classes {CustomWaves.Classes}");
            int startLevel = SpawnManager.instance.level;
            // The skill tree's (the starting kit's) gold a kill comes in Enemy.Start, a frame after the spawn: monsters that
            // 'killall' catches in their first frame miss it. The waves' own gold is measured without it.
            int perKill0 = ResourceManager.instance.enemyBonusGoldDrop;
            ResourceManager.instance.enemyBonusGoldDrop = 0;

            foreach (int n in Tested)
            {
                yield return PoiScenarios.OpenButtons(c);
                DevConsole.Execute($"waves jump {n}");
                yield return c.Wait(0.3f);
                ResolvedWave r = CustomWaves.Resolve(n);
                string panel = WavePanel.Text ?? "";
                c.Expect(panel.Contains("Next: wave " + n), $"wave {n}: the panel announces it before it starts");
                if (r.Def.Kind == WaveKind.Key)
                    c.Expect(panel.Contains(r.Def.Name.ToUpperInvariant()) && panel.Contains(r.Def.Warning), $"wave {n}: with its name and warning ({r.Def.Name})");
                if (n == 11) DevConsole.Execute("shot waves_panel_key");

                var seen = new List<Seen>();
                void OnSpawn(Enemy e, ResolvedGroup g) => seen.Add(new Seen
                {
                    Enemy = e, Group = g, Time = Time.time, At = e.transform.position,
                    Health = e.health, Armor = e.armor, Shield = e.shield,
                    BaseTotal = Waves.BearerLogic.ByName(g.Monster) is Waves.BearerLogic.Def bd ? bd.Total
                              : Prefab(g.Monster) is Enemy p ? p.baseHealth + p.baseArmor + p.baseShield : 0,
                    Haste = e.hastePercentage, Scale = e.transform.localScale.x,
                    Chest = (e.deathObjectSpawn != null && e.deathObjectSpawn == SpawnManager.instance.treasureChest) || e.GetComponent<Waves.BearerCreature>()?.Drop != null,
                    Mini = Combat.IsMiniBoss(e),
                });
                WaveSpawner.Spawned += OnSpawn;
                int miniBosses = 0, kills = 0;
                void OnAny(Enemy e) { if (Combat.IsMiniBoss(e)) miniBosses++; }
                void OnKill(KillInfo k) => kills++;
                Combat.EnemySpawned += OnAny;
                Combat.EnemyKilled += OnKill;

                int gold0 = ResourceManager.instance.gold;
                DevConsole.Execute("wave");
                gold0 = ResourceManager.instance.gold; // after the wave's start (houses and other income pay then)
                float t0 = Time.time;
                float limit = (float)r.Length + 20f;
                yield return c.Wait(0.1f);
                while (WaveSpawner.Spawning && Time.time - t0 < limit)
                {
                    DevConsole.Execute("killall");
                    yield return c.Wait(0.25f);
                }
                for (int i = 0; i < 12 && SpawnManager.instance.currentEnemies.Count > 0; i++)
                {
                    DevConsole.Execute("killall");
                    yield return c.Wait(0.25f);
                }
                int gold = ResourceManager.instance.gold - gold0;
                WaveSpawner.Spawned -= OnSpawn;
                Combat.EnemySpawned -= OnAny;
                Combat.EnemyKilled -= OnKill;
                // Card bonuses per kill come on top of the wave's gold (a level-up pick between waves can bring one).
                int perKill = ResourceManager.instance.enemyBonusGoldDrop + MonsterManager.instance.extraGoldDrop + MonsterManager.instance.goldDropPenalty;
                double expectedGold = r.Gold + kills * perKill;

                c.Expect(!WaveSpawner.Spawning, $"wave {n}: the spawner finished");
                foreach (ResolvedGroup g in r.Groups)
                {
                    List<Seen> of = seen.Where(s => s.Group.Def == g.Def).ToList();
                    string what = g.Def.Chest ? "mini-boss" : $"{g.Count} {g.Monster}";
                    c.Expect(of.Count == g.Count, $"wave {n}: {what} spawned ({of.Count})");
                    if (of.Count == 0) continue;
                    {
                        // Every monster gets the wave's stat factor (WaveCurve.StatFactor), on top of its group's multiplier
                        // (a mini-boss: its tier, from vanilla's SpawnMiniBoss).
                        Seen s = of[0];
                        double expected = s.BaseTotal * r.StatFactor * g.Mult * (1 + g.Def.Shield);
                        c.ExpectNear(s.Health + s.Armor + s.Shield, (float)expected, (float)(expected * 0.02 + 3),
                            $"wave {n}: {(g.Def.Chest ? "the mini-boss" : g.Monster)} at ×{F(r.StatFactor * g.Mult)} vanilla stats (×{F(r.StatFactor)} wave, ×{F(g.Mult)} group){(g.Def.Shield > 0 ? $", +{g.Def.Shield:0%} shield" : "")}");
                    }
                    if (g.Def.Chest) continue;
                    if (g.Def.Bearer)
                    {
                        Seen s = of[0];
                        c.Expect(s.Chest && s.Mini, $"wave {n}: the {CustomWaves.BearerName(g.Monster)} is a mini-boss and carries its drop");
                    }
                    if (g.Def.Armor > 0)
                    {
                        Seen s = of[0];
                        c.ExpectNear(s.Armor / (float)Mathf.Max(1, s.Health + s.Armor), (float)g.Def.Armor, 0.03f,
                            $"wave {n}: {g.Monster} is {g.Def.Armor:0%} armor ({s.Health} health, {s.Armor} armor)");
                    }
                    if (g.Def.Elite) c.Expect(of.All(s => s.Scale > 1.4f), $"wave {n}: elites are 1.5x the size");
                    if (g.Def.Hasted) c.Expect(of.All(s => s.Haste > 0.5f), $"wave {n}: hasted from the start");
                    // The wave's spawn points, read now: a new tile's waypoints learn their distance a moment after it lands.
                    List<Waypoint> points = SpawnManager.instance.spawnPoints.Where(p => p != null).ToList();
                    if (g.Def.Route == LaneRoute.Nearest && points.Count > 0)
                    {
                        float shortest = points.Min(p => p.distanceFromEnd);
                        List<Waypoint> nearest = points.Where(p => p.distanceFromEnd <= shortest + 0.01f).ToList(); // ties are fine
                        bool ok = of.All(s => nearest.Any(p => (s.At - p.transform.position).sqrMagnitude < 0.5f));
                        c.Expect(ok, $"wave {n}: {g.Monster} came down the shortest lane");
                        if (!ok)
                            c.Info("spawn points " + string.Join(", ", points.Select(p => $"{p.transform.position.x:0},{p.transform.position.z:0} d{p.distanceFromEnd:0.#}")) +
                                   "; spawned at " + string.Join(", ", of.Select(s => $"{s.At.x:0},{s.At.z:0}").Distinct()));
                    }
                    if (of.Count > 2)
                    {
                        float span = of.Max(s => s.Time) - of.Min(s => s.Time);
                        float planned = (float)(g.Gap * (g.Count - 1));
                        c.ExpectNear(span, planned, planned * 0.15f + 0.5f, $"wave {n}: {g.Monster} spread over {F(planned)} s");
                    }
                }
                int plannedMini = r.Groups.Count(g => g.Def.Chest);
                c.Expect(miniBosses == plannedMini, $"wave {n}: {plannedMini} mini-boss(es), not vanilla's on top ({miniBosses})");
                c.ExpectNear(gold, (float)expectedGold, (float)(r.Gold * 0.1 + 6), $"wave {n}: the kills paid the wave's gold ({gold} of {r.Gold:0}{(perKill != 0 ? $" + {kills} kills x {perKill} card bonus" : "")})");
                c.Info($"wave {n} ({r.Def.Kind}{(r.Def.Name != null ? " " + r.Def.Name : "")}): {seen.Count} spawns, gold {gold}/{r.Gold:0}, length {F((float)r.Length)} s");
            }
            yield return PoiScenarios.OpenButtons(c);

            // Endless: wave 46 is vanilla's generated wave, every monster tougher by the endless factor. Vanilla's endless
            // flag stays off while the wave starts (its EndlessBuff would stay for the rest of the run) and is set while it
            // ends (or vanilla would declare victory after wave 45).
            SpawnManager sm = SpawnManager.instance;
            sm.level = WaveBookLogic.LastWave;
            var endless = new List<Enemy>();
            void OnEndless(Enemy e) => endless.Add(e);
            Combat.EnemySpawned += OnEndless;
            DevConsole.Execute("wave");
            yield return c.Wait(1.5f);
            Combat.EnemySpawned -= OnEndless;
            c.Expect(CustomWaves.Resolve(sm.level) == null && sm.level == WaveBookLogic.LastWave + 1, $"wave {sm.level} is past the book: vanilla generates it");
            Enemy first = endless.FirstOrDefault(e => e != null);
            Enemy prefab = first != null ? Prefab(first.gameObject.name.Replace("(Clone)", "").Trim()) : null;
            c.Expect(first != null && prefab != null, "vanilla spawned its monsters");
            if (first != null && prefab != null)
            {
                float ratio = (first.baseHealth + first.baseArmor + first.baseShield) / (float)Mathf.Max(1, prefab.baseHealth + prefab.baseArmor + prefab.baseShield);
                c.ExpectNear(ratio, (float)CustomWaves.StatFactor(sm.level), 0.02f, $"endless monsters are x{F(CustomWaves.StatFactor(sm.level))} tougher ({prefab.gameObject.name})");
            }
            // Vanilla's endless spawning outlasts the kill loop (the scenarios after this one need the Expand buttons): stop it.
            sm.StopAllCoroutines();
            sm.enemiesLeftToSpawn = false;
            sm.endless = true;
            yield return PoiScenarios.OpenButtons(c);
            sm.endless = false;
            // Drops left on the board (the Goblin Architect's blueprint, chests) would be picked up by later scenarios.
            foreach (Waves.BlueprintPickup b in Waves.BlueprintPickup.All.ToList()) if (b != null) Object.Destroy(b.gameObject);
            foreach (TreasureChest t in Object.FindObjectsOfType<TreasureChest>()) Object.Destroy(t.gameObject);

            // Back to where the run was: late waves make vanilla close the map with dead ends, which the scenarios after
            // this one need open.
            SpawnManager.instance.level = startLevel;
            ResourceManager.instance.enemyBonusGoldDrop = perKill0;
        }

        private static Enemy Prefab(string monster)
        {
            SpawnManager sm = SpawnManager.instance;
            foreach (GameObject[] list in new[] { sm.tier1, sm.tier2, sm.tier3, sm.tier4 })
                foreach (GameObject go in list)
                    if (go != null && go.name == monster) return go.GetComponent<Enemy>();
            return null;
        }

        private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
