using System;
using System.Linq;
using NUnit.Framework;
using TreasureRun.Castles;

namespace TreasureRun.Tests
{
    /// <summary>The Druid Grove's rules (Castles/DruidGroveLogic).</summary>
    public class DruidGroveTests
    {
        [Test]
        public void TreesPayAboutAFifthLessThanBefore()
        {
            // Before: wild trees 1.5x as often at 67% gold, grown trees 1 + level/15 a wave at 50%.
            double wild = DruidGroveLogic.TreeChanceMultiplier * DruidGroveLogic.TreeGold;
            Assert.That(wild, Is.EqualTo(0.8).Within(0.05));
            foreach (int level in new[] { 1, 10, 20, 40 })
            {
                double grown = DruidGroveLogic.Regrowth(level, 0) * DruidGroveLogic.TreeGold;
                double before = (1 + level / 15.0) * 0.5;
                Assert.That(grown / before, Is.EqualTo(0.8).Within(0.05), $"level {level}");
            }
        }

        [Test]
        public void HasteIsTwentyPercentAndNeedsANeighbour()
        {
            Assert.That(DruidGroveLogic.HasteFactor(true), Is.EqualTo(1.2f).Within(1e-5));
            Assert.That(DruidGroveLogic.HasteFactor(false), Is.EqualTo(1f));
            Assert.That(DruidGroveLogic.NextTo(1, 0) && DruidGroveLogic.NextTo(0, -1), Is.True);
            Assert.That(DruidGroveLogic.NextTo(1, 1) || DruidGroveLogic.NextTo(0, 0) || DruidGroveLogic.NextTo(2, 0), Is.False);
            // The grove is 3x3: the 12 cells sharing an edge with it, not its corners or itself.
            int ring = 0;
            for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                    if (DruidGroveLogic.NextToGrove(x, z)) ring++;
            Assert.That(ring, Is.EqualTo(12));
            Assert.That(DruidGroveLogic.NextToGrove(2, 2) || DruidGroveLogic.NextToGrove(1, 1), Is.False);
        }

        [Test]
        public void GrowthFavoursCellsNearTheGrove()
        {
            Assert.That(DruidGroveLogic.GrowthWeight(0), Is.EqualTo(1f));
            Assert.That(DruidGroveLogic.GrowthWeight(DruidGroveLogic.GrowthFalloff), Is.EqualTo(0.5f).Within(1e-5));
            Assert.That(DruidGroveLogic.GrowthWeight(20), Is.LessThan(DruidGroveLogic.GrowthWeight(5)));

            // Near cells (weight 1) against far ones (weight 0.1): picked about ten times as often.
            var rng = new Random(7);
            var weights = Enumerable.Repeat(1f, 10).Concat(Enumerable.Repeat(0.1f, 10)).ToList();
            int near = 0, far = 0;
            for (int i = 0; i < 2000; i++)
                foreach (int p in DruidGroveLogic.PickWeighted(weights, 1, rng.NextDouble))
                    if (p < 10) near++; else far++;
            Assert.That((double)near / far, Is.EqualTo(10).Within(2.5));

            var three = DruidGroveLogic.PickWeighted(weights, 3, rng.NextDouble);
            Assert.That(three.Distinct().Count(), Is.EqualTo(3), "without replacement");
            Assert.That(DruidGroveLogic.PickWeighted(weights, 50, rng.NextDouble).Count, Is.EqualTo(20), "never more than the cells");
        }

        [Test]
        public void FractionalRegrowthIsRolled()
        {
            Assert.That(DruidGroveLogic.Count(1.2f, 0.1), Is.EqualTo(2));
            Assert.That(DruidGroveLogic.Count(1.2f, 0.5), Is.EqualTo(1));
            Assert.That(DruidGroveLogic.Count(0f, 0.0), Is.EqualTo(0));
            Assert.That(DruidGroveLogic.Regrowth(10, 4), Is.EqualTo(1.2f + 0.8f + 4f).Within(1e-4));
        }
    }
}
