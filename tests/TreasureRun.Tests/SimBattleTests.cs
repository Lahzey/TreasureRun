using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using TreasureRun.Balance;
using TreasureRun.Tests.Sim;
using TreasureRun.Waves;

namespace TreasureRun.Tests
{
    /// <summary>The balance simulation (B4, docs/custom-waves-plan.md §14): maps, arena, placement and headroom.</summary>
    public class SimBattleTests
    {
        [Test]
        public void MapsGrowLikeVanilla()
        {
            foreach (int lanes in new[] { 1, 4 })
                for (int seed = 1; seed <= 5; seed++)
                {
                    var m = new SimMap(lanes, 20, seed);
                    Assert.That(m.TileCount, Is.EqualTo(21), "a tile a wave");
                    Assert.That(m.Routes.Count, Is.GreaterThanOrEqualTo(1));
                    Assert.That(m.Routes.All(r => (r.Points[r.Points.Length - 1] - m.Castle).magnitude < 1e-3f), "every route ends at the castle");
                    Assert.That(m.PathLength, Is.InRange(PathStats.PathLength(20) * 0.7, PathStats.PathLength(20) * 1.3), "path length near the measured model");
                    Assert.That(m.FreeCells.Count, Is.GreaterThan(m.TileCount * 30), "most of each tile is buildable");
                }
            // 4 lanes: the same path length, but each route is much shorter than 1 lane's.
            double r1 = Enumerable.Range(1, 5).Average(s => new SimMap(1, 20, s).Routes.Average(r => r.Length));
            double r4 = Enumerable.Range(1, 5).Average(s => new SimMap(4, 20, s).Routes.Average(r => r.Length));
            Assert.That(r4, Is.LessThan(r1 * 0.6));
        }

        [Test]
        public void TheArenaKillsAndLeaks()
        {
            var map = new SimMap(1, 5, 1);
            Board b = ReferenceBoards.Get(5);
            var towers = SimBattle.Place(b, map, 1);
            Assert.That(towers.Count, Is.EqualTo(SimBattle.Whole(b).Count));
            var spawns = SimBattle.Vanilla(5, new TierClasses(1, 1, 1), 1, map);
            SimArena held = SimBattle.Play(b, map, towers, spawns, 1, 1);
            Assert.That(held.Kills, Is.GreaterThan(0));
            SimArena empty = SimBattle.Play(b, map, new System.Collections.Generic.List<ArenaTower>(), spawns, 1, 1);
            Assert.That(empty.Leaks, Is.EqualTo(empty.Spawned), "nothing stops them without towers");
            Assert.That(empty.CastleDamage, Is.GreaterThan(SimBattle.AllowedLeak));
        }

        [Test]
        public void HeadroomProbe()
        {
            var sw = Stopwatch.StartNew();
            foreach (int wave in new[] { 5, 15, 25, 35 })
                foreach (int lanes in new[] { 1, 4 })
                {
                    var map = new SimMap(lanes, wave, 7);
                    Board b = ReferenceBoards.Get(wave);
                    var towers = SimBattle.Place(b, map, 7);
                    var vanilla = SimBattle.Vanilla(wave, new TierClasses(1, 1, 1), 7, map);
                    double hv = SimBattle.Headroom(b, map, towers, vanilla, 7);
                    ResolvedWave r = WaveBookLogic.Get(wave).Resolve(new TierClasses(1, 1, 1));
                    var custom = SimBattle.Custom(r, map, 7);
                    double hc = SimBattle.Headroom(b, map, towers, custom, 7);
                    TestContext.WriteLine($"wave {wave} lanes {lanes}: {towers.Count} towers, routes {map.Routes.Count}, vanilla H {hv:0.00}, custom shape H {hc:0.00} (S {WaveCurve.Pressure(wave):0.00}) [{sw.Elapsed.TotalSeconds:0.0}s]");
                }
        }

        private static readonly TierClasses[] ReportClasses = { new TierClasses(1, 1, 1), new TierClasses(2, 2, 2), new TierClasses(3, 3, 3) };
        private const int ReportMaps = 3;

        private static double Median(IEnumerable<double> xs)
        {
            var l = xs.OrderBy(x => x).ToList();
            return l.Count == 0 ? double.NaN : l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2;
        }

        /// <summary>Median headroom of a board variant against a wave over maps and tier classes (vanilla draw or the book's shape).</summary>
        public static double MedianHeadroom(int wave, int lanes, BoardVariant v, bool custom)
        {
            var hs = new List<double>();
            for (int m = 1; m <= ReportMaps; m++)
                {
                    TierClasses c = ReportClasses[(m - 1) % ReportClasses.Length];
                    int seed = 1000 * wave + 100 * lanes + 10 * m + c.C2;
                    var map = new SimMap(lanes, wave, seed);
                    Board b = ReferenceBoards.Get(wave, v);
                    var towers = SimBattle.Place(b, map, seed);
                    var spawns = custom ? SimBattle.Custom(WaveBookLogic.Get(wave).Resolve(c), map, seed) : SimBattle.Vanilla(wave, c, seed, map);
                    hs.Add(SimBattle.Headroom(b, map, towers, spawns, seed));
                }
            return Median(hs);
        }

        /// <summary>Median castle health lost by the mixed board against the book wave's shape with every monster × <paramref name="k"/>.</summary>
        public static double MedianLoss(int wave, int lanes, double k)
        {
            var ls = new List<double>();
            for (int m = 1; m <= ReportMaps; m++)
            {
                TierClasses c = ReportClasses[(m - 1) % ReportClasses.Length];
                int seed = 1000 * wave + 100 * lanes + 10 * m + c.C2;
                var map = new SimMap(lanes, wave, seed);
                Board b = ReferenceBoards.Get(wave);
                var towers = SimBattle.Place(b, map, seed);
                var spawns = SimBattle.Custom(WaveBookLogic.Get(wave).Resolve(c), map, seed);
                ls.Add(SimBattle.Play(b, map, towers, spawns, k, seed).CastleDamage);
            }
            return Median(ls);
        }

        /// <summary>Early-game margins, every wave up to 20 (the early ease, custom-waves-plan.md §16): explicit, about a minute.</summary>
        [Test, Explicit("prints the margins of waves 1-20")]
        public void EarlyMargins()
        {
            for (int n = 1; n <= 20; n++)
            {
                var cells = new List<string>();
                foreach (int lanes in new[] { 1, 4 })
                {
                    double v = MedianHeadroom(n, lanes, BoardVariant.Mixed, false), c = MedianHeadroom(n, lanes, BoardVariant.Mixed, true);
                    cells.Add($"{lanes} lane(s): vanilla H {v:0.00}, shape H {c:0.00}, margin {c / WaveCurve.Pressure(n) / Math.Max(1e-3, v):0.00}");
                }
                Wave w = WaveBookLogic.Get(n);
                TestContext.WriteLine($"wave {n,2} {w.Kind,-8} {w.Name,-15} S {WaveCurve.Pressure(n):0.00}  " + string.Join("  |  ", cells));
            }
        }

        /// <summary>The simulation report (docs/sim-report.md): explicit, a few minutes.</summary>
        [Test, Explicit("writes tests/out/sim-report.md; a few minutes")]
        public void WritesTheSimReport()
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("# Simulation report");
            sb.AppendLine();
            sb.AppendLine("Generated by `SimBattleTests.WritesTheSimReport` (explicit test) from the balance simulation (`tests/TreasureRun.Tests/Sim`, docs/custom-waves-plan.md §14); copy `tests/out/sim-report.md` here after changes. Calibration against the game: [sim-calibration.md](sim-calibration.md).");
            sb.AppendLine();
            sb.AppendLine($"**H** is the toughness headroom: the largest factor on every monster's health, armor and shield at which the board holds the wave (at most {SimBattle.AllowedLeak} castle health lost; vanilla's castle starts with 10). Median of {ReportMaps} generated maps, each with its own tier classes (1/1/1, 2/2/2, 3/3/3); the reference board (`ReferenceBoards`) placed by coverage.");
            sb.AppendLine();
            sb.AppendLine("- **Vanilla:** the board against vanilla's own wave. The framework assumes an average board just holds it (H = 1); the simulation shows how far the authored boards are from that.");
            sb.AppendLine("- **Shape:** against the book's wave at vanilla scale (counts and multipliers, no stat factor).");
            sb.AppendLine("- **Margin** = (shape H / S(w)) / vanilla H: a Treasure Run board is the reference board × e^(P/100) and the wave the shape × e^(P/100) × S, so the power cancels; dividing by vanilla H normalises the board to one that just holds vanilla's wave in the same lane mode (the framework's average). Below 1 the average board falls short of the wave.");
            sb.AppendLine();
            var hv = new Dictionary<(int, int), double>();
            foreach (int lanes in new[] { 1, 4 })
                for (int n = 1; n <= WaveBookLogic.LastWave; n++) hv[(n, lanes)] = MedianHeadroom(n, lanes, BoardVariant.Mixed, false);
            sb.AppendLine("| Wave | Kind | H vanilla, 1 lane | H shape, 1 lane | margin 1 lane | H vanilla, 4 lanes | H shape, 4 lanes | margin 4 lanes |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            var waves = Enumerable.Range(1, 9).Select(i => i * 5).Concat(WaveBookLogic.Waves.Where(w => w.Kind == WaveKind.Key).Select(w => w.Number)).Distinct().OrderBy(n => n);
            foreach (int n in waves)
            {
                double S = WaveCurve.Pressure(n);
                double v1 = hv[(n, 1)], c1 = MedianHeadroom(n, 1, BoardVariant.Mixed, true);
                double v4 = hv[(n, 4)], c4 = MedianHeadroom(n, 4, BoardVariant.Mixed, true);
                Wave w = WaveBookLogic.Get(n);
                sb.AppendLine(string.Format(ci, "| {0} | {1} | {2:0.00} | {3:0.00} | {4:0.00} | {5:0.00} | {6:0.00} | {7:0.00} |",
                    n, w.Kind + (w.Name != null ? " " + w.Name : ""), v1, c1, c1 / S / Math.Max(1e-3, v1), v4, c4, c4 / S / Math.Max(1e-3, v4)));
            }
            sb.AppendLine();
            sb.AppendLine("Not shown yet: a whole run (cumulative castle health over 45 waves). A board normalised to *just* hold each vanilla wave loses up to about 1 health a wave by construction, so it would always fall; that answer needs boards of realistic absolute strength (recorded runs, B5, or playtests).");
            sb.AppendLine();
            sb.AppendLine("## Key rounds by board variant (4 lanes)");
            sb.AppendLine();
            sb.AppendLine("Shape H of each variant over the mixed board's, next to the formulas' fit (`WaveFit`). ↑ favoured and ↓ punished as declared in the book.");
            sb.AppendLine();
            sb.AppendLine("| Wave | Name | " + string.Join(" | ", WaveFit.Variants.Where(v => v != BoardVariant.Mixed)) + " |");
            sb.AppendLine("|---|---|" + string.Concat(WaveFit.Variants.Where(v => v != BoardVariant.Mixed).Select(_ => "---|")));
            foreach (Wave w in WaveBookLogic.Waves.Where(x => x.Kind == WaveKind.Key))
            {
                double mixed = MedianHeadroom(w.Number, 4, BoardVariant.Mixed, true);
                var cells = WaveFit.Variants.Where(v => v != BoardVariant.Mixed).Select(v =>
                {
                    double rel = MedianHeadroom(w.Number, 4, v, true) / Math.Max(1e-9, mixed);
                    double fit = WaveFit.Relative(w, v, 4);
                    string mark = w.Favours.Contains(v) ? " ↑" : w.Punishes.Contains(v) ? " ↓" : "";
                    return string.Format(ci, "{0:0.00} (fit {1:0.00}){2}", rel, fit, mark);
                });
                sb.AppendLine($"| {w.Number} | {w.Name} | " + string.Join(" | ", cells) + " |");
            }
            string dir = Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "..", "out");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "sim-report.md"), sb.ToString());
            TestContext.WriteLine(sb.ToString());
        }
    }
}
