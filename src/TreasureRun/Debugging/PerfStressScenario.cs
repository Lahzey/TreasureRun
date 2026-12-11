using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TreasureRun.Core;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// A heavy late-game scene to measure frame time (<c>perf stress [wave] [towers] [seconds] [speed]</c>, not part of
    /// <c>scenario all</c>): the map grown by a few tiles, many towers of every kind on the cells nearest the track, god
    /// mode, then a late wave (many monsters, battle cries spawning more) while <see cref="FrameProfiler"/> times every
    /// Update. Prints <c>#perf</c> lines. Compare runs of the same launch settings: maps and waves differ per launch.
    /// </summary>
    internal sealed class PerfStressScenario : Scenario
    {
        public override string Name => "perf-stress";
        public override string Description => "Frame time on a late wave with many towers and monsters (#perf lines).";
        public override bool Manual => true;
        public override bool Permanent => true;

        public static int Wave = 38, Towers = 60, Expansions = 9;
        public static float Seconds = 25f, Speed = 1f, Toughness = 30f;
        /// <summary>After the measurement: the same scene with health bars, monster models and physics switched off in turn.</summary>
        public static bool Experiments = true;
        /// <summary>Monster classes of tiers 2-4 for the run (null: keep the run's own).</summary>
        public static int[] Classes = { 2, 2, 2 };

        private static readonly string[] Kinds =
        {
            "CrossbowTower", "Morter", "TeslaCoil", "FrostTower", "FlameThrower", "PoisonSprayer", "Shredder", "Obelisk",
            "Cannon", "Lookout", "VampireLair", "Monument", "ParticleCannon", "RadarTower", "Encampment",
        };

        public override IEnumerator Run(ScenarioContext c)
        {
            if (!DevConsole.GodMode) DevConsole.Execute("god");
            DevConsole.Execute("gold 100m");
            Time.timeScale = 10f;
            for (int i = 0; i < Expansions; i++)
            {
                yield return PoiScenarios.OpenButtons(c);
                TileSpawnLocation far = PoiScenarios.FarMarker();
                if (far == null) break;
                far.SpawnTile();
                yield return c.Wait(0.5f);
            }
            yield return PoiScenarios.OpenButtons(c);

            // Towers on the free cells nearest the track, kinds in turn.
            var track = Object.FindObjectsOfType<Waypoint>().Select(w => w.transform.position).ToList();
            var cells = new List<(int x, int z, float d)>();
            foreach (Vector3 w in track)
                for (int dx = -2; dx <= 2; dx++)
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        int x = Mathf.RoundToInt(w.x) + dx, z = Mathf.RoundToInt(w.z) + dz;
                        cells.Add((x, z, track.Min(t => (new Vector2(t.x - x, t.z - z)).sqrMagnitude)));
                    }
            var prefabs = new HashSet<string>(DevConsole.BuildPrefabs().Select(p => p.Key));
            int built = 0, kind = 0;
            foreach (var cell in cells.GroupBy(t => (t.x, t.z)).Select(g => g.First()).OrderBy(t => t.d).ThenBy(t => t.x * 7 + t.z))
            {
                if (built >= Towers) break;
                if (cell.d < 0.6f) continue; // the track itself
                string prefab = Kinds[kind % Kinds.Length];
                if (!prefabs.Contains(prefab)) { kind++; continue; }
                if (DevConsole.BuildAt(prefab, cell.x, cell.z, false, out _) == null) continue;
                built++;
                kind++;
                if (built % 10 == 0) yield return null;
            }
            c.Info($"{built} towers built");

            // Tough monsters, so they pile up instead of dying (the measurement is about many of them at once).
            DevConsole.Execute("waves factor " + Toughness.ToString(System.Globalization.CultureInfo.InvariantCulture));
            // Tier classes 2/2/2: armored bots with missiles (wave 38: 219 WheelBots, 42 TankBots that keep spawning missiles).
            // (vanilla SetTiers also swaps the monster lists; it applies the first value to all three tiers when given).
            if (Classes != null) SpawnManager.instance.SetTiers(Classes[0], Classes[1], Classes[2]);
            DevConsole.Execute($"waves jump {Wave}");
            yield return c.Wait(0.5f);
            DevConsole.Execute("wave");
            Time.timeScale = Speed;
            // Patched methods compile on first use: start early, let the wave fill the map, then count from zero.
            if (!FrameProfiler.Running) DevConsole.Print(FrameProfiler.Start());
            yield return new WaitForSecondsRealtime(8f);
            FrameProfiler.Reset();
            yield return new WaitForSecondsRealtime(Seconds);
            DevConsole.Print(FrameProfiler.Report());
            DevConsole.Execute("perf segments");
            // Timed without the profiler's hooks (they cost about a microsecond a call themselves).
            FrameProfiler.Stop();
            DevConsole.Print(Benchmark());
            DevConsole.Print(FrameProfiler.Start());
            yield return new WaitForSecondsRealtime(2f);
            // Targeting, vanilla against responsive, in the same scene (a few rounds each, alternating).
            bool wasResponsive = Targeting.TowerTargeting.Enabled;
            var cost = new Dictionary<bool, List<string>> { [false] = new List<string>(), [true] = new List<string>() };
            foreach (bool responsive in new[] { false, true, false, true })
            {
                ModConfig.ResponsiveTargeting.Value = responsive;
                FrameProfiler.Reset();
                long searches = Targeting.TowerTargeting.Searches;
                yield return new WaitForSecondsRealtime(5f);
                // Tower.FixedUpdate's time includes the searches and rankings it runs (DetectEnemies, SelectEnemy).
                double targeting = FrameProfiler.MsPerFrame("Tower.FixedUpdate");
                cost[responsive].Add($"{targeting:0.000} ms a frame in targeting (frame {FrameProfiler.FrameMs:0.00} ms, " +
                                     $"{SpawnManager.instance.currentEnemies.Count} monsters" +
                                     (responsive ? $", {(Targeting.TowerTargeting.Searches - searches) / 5f:0} searches a second)" : ")"));
            }
            ModConfig.ResponsiveTargeting.Value = wasResponsive;
            DevConsole.Print("#perf targeting vanilla:    " + string.Join(" | ", cost[false]));
            DevConsole.Print("#perf targeting responsive: " + string.Join(" | ", cost[true]));

            if (Experiments)
            {
                // Where the rest of the frame goes: the same scene with parts of the monsters switched off, a few seconds each.
                foreach (string phase in new[] { "health bars off", "monster models off too", "physics paused too" })
                {
                    foreach (Enemy e in SpawnManager.instance.currentEnemies.Where(e => e != null))
                    {
                        foreach (Canvas cv in e.GetComponentsInChildren<Canvas>()) cv.enabled = false;
                        if (phase != "health bars off")
                            foreach (Renderer r in e.GetComponentsInChildren<Renderer>()) r.enabled = false;
                    }
                    if (phase == "physics paused too") Physics.autoSimulation = false;
                    FrameProfiler.Reset();
                    yield return new WaitForSecondsRealtime(6f);
                    DevConsole.Print("#perf experiment: " + phase + "\n" + string.Join("\n", FrameProfiler.Report(3).Split('\n').Take(3)));
                }
                Physics.autoSimulation = true;
            }
            FrameProfiler.Stop();
            Physics.autoSimulation = true;
            foreach (Enemy e in SpawnManager.instance.currentEnemies.Where(e => e != null))
                foreach (Renderer r in e.GetComponentsInChildren<Renderer>()) r.enabled = true;
            DevConsole.Execute("waves factor 1");
            c.Expect(true, "measured");
        }

        /// <summary>
        /// One search for every tower in the scene, many times over, timed without the profiler: vanilla (OverlapSphere and
        /// SelectEnemy with GetComponent per candidate) against the grid (a query and the cached scoring), plus building
        /// the grid once.
        /// </summary>
        internal static string Benchmark()
        {
            Tower[] towers = Object.FindObjectsOfType<Tower>().Where(t => t.range > 0f).ToArray();
            if (towers.Length == 0) return "#perf bench: no towers";
            bool was = Targeting.TowerTargeting.Enabled;
            var found = new List<int>();
            const int Rounds = 200;
            int candidates = 0, searches = 0;
            var sw = new System.Diagnostics.Stopwatch();

            ModConfig.ResponsiveTargeting.Value = false;
            sw.Restart();
            for (int r = 0; r < Rounds; r++)
                foreach (Tower t in towers)
                {
                    Collider[] hits = Physics.OverlapSphere(t.transform.position, t.range, t.enemyLayerMask, QueryTriggerInteraction.Collide);
                    if (hits.Length > 0) t.SelectEnemy(hits);
                    if (r == 0) candidates += hits.Length;
                    searches++;
                }
            double vanilla = sw.Elapsed.TotalMilliseconds * 1000.0 / searches;

            ModConfig.ResponsiveTargeting.Value = true;
            sw.Restart();
            for (int r = 0; r < Rounds; r++) Targeting.TargetIndex.RebuildNow();
            double build = sw.Elapsed.TotalMilliseconds * 1000.0 / Rounds;
            sw.Restart();
            for (int r = 0; r < Rounds; r++)
                foreach (Tower t in towers) t.DetectEnemies();
            double grid = sw.Elapsed.TotalMilliseconds * 1000.0 / searches;
            sw.Restart();
            int valid = 0;
            for (int r = 0; r < Rounds; r++)
                foreach (Tower t in towers) if (Targeting.TowerTargeting.CheckForBenchmark(t)) valid++;
            double check = sw.Elapsed.TotalMilliseconds * 1000.0 / searches;
            ModConfig.ResponsiveTargeting.Value = was;
            return $"#perf bench {towers.Length} towers, {Targeting.TargetIndex.Grid.Count} monsters, {candidates / (double)towers.Length:0.0} in range on average: " +
                   $"a search costs {vanilla:0.0} us vanilla, {grid:0.00} us with the grid ({vanilla / System.Math.Max(0.001, grid):0}x); " +
                   $"the check of a target every physics step {check:0.00} us ({valid * 100 / System.Math.Max(1, searches)}% valid); building the grid {build:0} us a physics step";
        }
    }
}