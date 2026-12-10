using System.Linq;
using NUnit.Framework;
using TreasureRun.Treasures;

namespace TreasureRun.Tests
{
    /// <summary>Ascensions' share of a rarity's pool (Treasures/TreasureWeightLogic).</summary>
    public class TreasureWeightTests
    {
        [Test]
        public void AscensionsHoldTheSameShareAtEveryRarity()
        {
            // A Common pool with many treasures and few ascensions, a Legendary one with few and many: the same share.
            foreach (var (normal, asc) in new[] { (40, 2), (8, 6), (3, 1), (20, 20) })
            {
                double[] w = Enumerable.Repeat(1.0, normal + asc).ToArray();
                bool[] isAsc = Enumerable.Range(0, normal + asc).Select(i => i >= normal).ToArray();
                double[] b = TreasureWeightLogic.Balance(w, isAsc);
                double share = b.Where((x, i) => isAsc[i]).Sum() / b.Sum();
                Assert.That(share, Is.EqualTo(TreasureWeightLogic.AscensionShare).Within(1e-9), $"{normal} normal, {asc} ascensions");
            }
        }

        [Test]
        public void OwnWeightsStayRelativeAndOneKindPoolsAreUntouched()
        {
            // Ascensions keep their own weights among each other; normal treasures keep theirs.
            double[] b = TreasureWeightLogic.Balance(new[] { 1.0, 3.0, 2.0, 1.0 }, new[] { false, false, true, true });
            Assert.That(b[0], Is.EqualTo(1.0));
            Assert.That(b[1], Is.EqualTo(3.0));
            Assert.That(b[2] / b[3], Is.EqualTo(2.0).Within(1e-9));
            Assert.That(TreasureWeightLogic.AscensionFactor(0, 5), Is.EqualTo(1));
            Assert.That(TreasureWeightLogic.AscensionFactor(5, 0), Is.EqualTo(1));
        }

        [Test]
        public void AboutTwoAscensionsARunFromChests()
        {
            double seen = TreasureWeightLogic.AscensionShare * TreasureWeightLogic.ShownPerRun;
            Assert.That(seen, Is.EqualTo(2).Within(0.3));
        }
    }
}
