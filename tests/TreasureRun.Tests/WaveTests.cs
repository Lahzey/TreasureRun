using System.IO;
using System.Linq;
using NUnit.Framework;
using TreasureRun.Balance;
using TreasureRun.Waves;
using static TreasureRun.Waves.W;

namespace TreasureRun.Tests
{
    /// <summary>The custom Treasure Run waves (docs/custom-waves-plan.md): the model, its resolution and the book's rules.</summary>
    public class WaveTests
    {
        [Test]
        public void TheBookKeepsItsRules()
        {
            var problems = WaveRules.Check(WaveBookLogic.Waves, WaveBookLogic.LastWave).Distinct().ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems.Take(40)));
        }

        [Test]
        public void WritesTheReport()
        {
            string dir = Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "..", "out");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "wave-report.md"), WaveReport.Markdown(WaveBookLogic.Waves));
        }

        [Test]
        public void KeyRoundsTestWhatTheyClaim()
        {
            // The variant checks (docs/custom-waves-plan.md §6.2), declared for 4 lanes.
            var problems = WaveFit.Check(WaveBookLogic.Waves, WaveCurve.Lanes);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            int declared = WaveBookLogic.Waves.Count(w => w.Kind == WaveKind.Key && w.Favours.Length + w.Punishes.Length > 0);
            Assert.That(declared, Is.GreaterThanOrEqualTo(8), "most key rounds declare what they test");
        }

        [Test]
        public void ThePowerCurveGrowsFromTheRewards()
        {
            // P(w) only grows; boss chests make it jump after 15/25/35 (ramped in over a few waves).
            for (int w = 2; w <= WaveBookLogic.LastWave; w++)
                Assert.That(RunPower.Points(w, 4), Is.GreaterThanOrEqualTo(RunPower.Points(w - 1, 4)), $"wave {w}");
            Assert.That(WaveCurve.Power(1), Is.EqualTo(1).Within(1e-9), "nothing gained before the first wave");
            Assert.That(WaveCurve.Power(20), Is.InRange(2.0, 4.0), "about x2-3 by wave 20 (the plan's guess)");
            Assert.That(RunPower.Points(28, 4) - RunPower.Points(25, 4), Is.GreaterThan(RunPower.Points(25, 4) - RunPower.Points(22, 4)),
                "the boss at 25 shows");
            // Every chest is one treasure offer (fourth playtest), so the rewards no longer grow with the lane count.
            Assert.That(RunPower.Points(40, 4), Is.EqualTo(RunPower.Points(40, 1)).Within(1e-9));
            // Stacking: less than the plain sum late.
            Assert.That(RunPower.Points(45, 4), Is.LessThan(RunPower.LinearPoints(45, 4)));
            // The stat factor multiplies a wave's resolved toughness, and the stats carry it.
            ResolvedWave r = WaveBookLogic.Get(20).Resolve(new TierClasses(1, 1, 1));
            Assert.That(r.StatFactor, Is.EqualTo(WaveCurve.StatFactor(20)).Within(1e-9));
            Assert.That(r.Stats.Total, Is.EqualTo(r.Toughness).Within(r.Toughness * 0.02));
            Assert.That(WaveCurve.EndlessFactor, Is.EqualTo(WaveCurve.StatFactor(WaveBookLogic.LastWave)).Within(1e-9));
        }

        [Test]
        public void PicksFollowTheClass()
        {
            var c111 = new TierClasses(1, 1, 1);
            var c222 = new TierClasses(2, 2, 2);
            var c333 = new TierClasses(3, 3, 3);
            Assert.That(T(2, 3).Resolve(c111, 30), Is.EqualTo("Vampire"));
            Assert.That(T(2, 3).Resolve(c222, 30), Is.EqualTo("Lich"));
            Assert.That(T(2, 3).Resolve(c333, 30), Is.EqualTo("Orb"));
            Assert.That(T(2, 5).Resolve(c111, 20), Is.Null, "Werewolf (level 24) hasn't come yet at wave 20");
            Assert.That(T1("Cyclops").Resolve(c111, 12), Is.Null, "nor the Cyclops (13) at 12");
            Assert.That(T(2, Role.Fastest).Resolve(c111, 30), Is.EqualTo("Bat"));
            Assert.That(T(2, Role.MostArmor).Resolve(c222, 30), Is.EqualTo("Skelleton"));
            Assert.That(T(2, Role.MostShield).Resolve(c333, 30), Is.EqualTo("Orb"));
            Assert.That(T(4, Role.Splitter).Resolve(c111, 45), Is.EqualTo("Icosahedron").Or.EqualTo("Dodecahedron").Or.EqualTo("Octahedron").Or.EqualTo("Hexahedron"));
            Assert.That(T(3, Role.Immune).Resolve(c333, 40), Is.EqualTo("BoronElemental"), "the most immunities");
            Assert.That(T(3, Role.Immune).Resolve(c222, 40), Is.EqualTo("Technomancer"), "no immunities in the class: the healer");
            Assert.That(T(4, Role.Toughest).Resolve(c222, 45), Is.EqualTo("Walker"));
            Assert.That(T(3, Role.Weakest).Resolve(c111, 40), Is.Not.Null);
            Assert.Throws<System.ArgumentException>(() => T1("Bat"), "tier 2-4 monsters aren't picked by name");
        }

        [Test]
        public void SharesFillTheBudgetAndFixedGroupsComeFirst()
        {
            var w = new Wave { Number = 20, Kind = WaveKind.Intro, Pressure = 0.9 }
                .Add(Count(T(2, 1), 3))
                .Add(Share(T1("Ram"), 0.5))
                .Add(Share(T1("Cyclops"), 0.5));
            ResolvedWave r = w.Resolve(new TierClasses(1, 1, 1));
            Assert.That(r.Problems, Is.Empty);
            Assert.That(r.Target, Is.EqualTo(WaveCurve.Toughness(20) * 0.9).Within(1e-6));
            Assert.That(r.Groups[0].Count, Is.EqualTo(3), "fixed");
            double rest = r.Target - r.Groups[0].Toughness;
            Assert.That(r.Groups[1].Toughness, Is.EqualTo(rest / 2).Within(r.Groups[1].Each), "half the rest, to a monster");
            Assert.That(r.Groups[2].Toughness, Is.EqualTo(rest / 2).Within(r.Groups[2].Each));
            // Gold: the wave's target, split by vanilla kill gold.
            Assert.That(r.Gold, Is.EqualTo(r.TargetGold).Within(1e-6));
        }

        [Test]
        public void ElitesSolveTheirMultiplier()
        {
            var w = new Wave { Number = 13, Kind = WaveKind.Key, Name = "x", Warning = "y", Pressure = 1.25 }.Add(Elites(T1("Cyclops"), 4, 1));
            ResolvedWave r = w.Resolve(new TierClasses(1, 1, 1));
            Assert.That(r.Count, Is.EqualTo(4));
            Assert.That(r.Toughness, Is.EqualTo(r.Target).Within(r.Target * 1e-9).Or.GreaterThan(r.Target), "exact unless the multiplier floors at 1");
            Assert.That(r.Groups[0].Def.ExtraCastle, Is.EqualTo(4), "elites hurt the castle like mini-bosses");
        }

        [Test]
        public void StreamAndRush()
        {
            // Two interleaved groups at the vanilla pace: two monsters a second in total.
            var even = new Wave { Number = 10 }.Add(Mix((T1("Troll"), 0.5), (T1("Armored Orc"), 0.5)));
            ResolvedWave e = even.Resolve(new TierClasses(1, 1, 1));
            Assert.That(e.Length, Is.EqualTo(e.Count * WaveResolver.StreamGap).Within(1.0));
            Assert.That(e.Rush, Is.LessThan(1.6), "an even stream is not a rush");
            // The same monsters ten times as packed.
            var rush = new Wave { Number = 10 }.Add(Share(T1("Troll"), 0.5).Every(0.05)).Add(Share(T1("Armored Orc"), 0.5).Every(0.05));
            ResolvedWave q = rush.Resolve(new TierClasses(1, 1, 1));
            Assert.That(q.Length, Is.LessThan(e.Length / 5));
        }

        [Test]
        public void ExplicitStatsMatchTheVanillaAccounting()
        {
            // WaveModel.Of counts a monster like the vanilla wave model does: a Ram brings its five children.
            WaveStats ram = WaveModel.Of(new[] { ("Ram", 1.0, 0, 1.0) }, 0);
            Assert.That(ram.Count, Is.EqualTo(6));
            Assert.That(ram.Total, Is.EqualTo(1800 + 600 + 300 + 3 * 100).Within(1e-6));
            WaveStats two = WaveModel.Of(new[] { ("Goblin", 2.0, 4, 3.0) }, 10);
            Assert.That(two.Health, Is.EqualTo(600));
            Assert.That(two.CastleDamage, Is.EqualTo(15));
            Assert.That(two.SpawnEvents, Is.EqualTo(20));
        }

        [Test]
        public void TheBookFollowsTheCurve()
        {
            // Over the run the pressure averages out near the curve: the key rounds are paid for by the breathers.
            double mean = WaveBookLogic.Waves.Average(w => w.Pressure);
            Assert.That(mean, Is.EqualTo(1).Within(0.08));
            int keys = WaveBookLogic.Waves.Count(w => w.Kind == WaveKind.Key);
            Assert.That(keys, Is.InRange(10, 12), "10-12 key rounds");
            Assert.That(WaveBookLogic.Waves.Where(w => w.Kind == WaveKind.Key).All(w => w.Number % 5 != 0), "key rounds avoid the Colosseum's champion waves");
        }
    }
}
