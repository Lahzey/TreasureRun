using System.Linq;
using NUnit.Framework;
using TreasureRun.Core;

namespace TreasureRun.Tests
{
    /// <summary>The Treasure Run starting kit (Core/StartingKitLogic, docs/custom-waves-plan.md §17).</summary>
    public class StartingKitTests
    {
        [Test]
        public void TheKitIsGeneralAndKeepsTheCardPace()
        {
            // A level-up every 2 waves (third playtest), still 3 cards and vanilla's start gold.
            Assert.That(StartingKitLogic.Keys.Keys.Any(k => k.StartsWith("CardDraw") || k.StartsWith("TreasureDraw")), Is.False);
            Assert.That(StartingKitLogic.CardEvery, Is.EqualTo(2));
            Assert.That(StartingKitLogic.StartGold, Is.EqualTo(1000));
            // Tower bonuses only as the same bonus for every tower.
            foreach (string layer in new[] { "PHealth", "PArmor", "PShield" })
                Assert.That(StartingKitLogic.TowerPrefixes.Select(t => StartingKitLogic.Value(t + layer)).Distinct().Single(), Is.EqualTo(StartingKitLogic.TowerBonus));
            Assert.That(StartingKitLogic.StartingCards, Does.Contain("Tower - Mortar"), "area damage before The Horde");
        }

        [Test]
        public void TheKeysAddUpToTheKit()
        {
            int Sum(string prefix) => Enumerable.Range(1, 20).Sum(i => StartingKitLogic.Value(prefix + i));
            Assert.That(1000 + 100 * Sum("StartGold"), Is.EqualTo(StartingKitLogic.StartGold));
            Assert.That(10 + Sum("TowerHealth"), Is.EqualTo(StartingKitLogic.CastleHealth));
            Assert.That(Sum("GoldDrop"), Is.EqualTo(StartingKitLogic.GoldPerKill));
            Assert.That(Sum("ManaGen"), Is.EqualTo(StartingKitLogic.ManaPerSecond));
            Assert.That(StartingKitLogic.Value("NotAKey"), Is.EqualTo(0));
            // Vanilla has 10 StartGold and TowerHealth nodes, 5 GoldDrop, 3 ManaGen and TowerRepair, 5 MaxMana.
            Assert.That(StartingKitLogic.StartGoldNodes, Is.LessThanOrEqualTo(10));
            Assert.That(StartingKitLogic.CastleHealthNodes, Is.LessThanOrEqualTo(10));
            Assert.That(StartingKitLogic.GoldPerKill, Is.LessThanOrEqualTo(5));
        }
    

        [Test]
        public void EveryLevelUpShowsAnUnlock()
        {
            // Natural odds: 3 of 150 cards with 10 unlocks.
            double p0 = Cards.UnlockBoostLogic.Natural(150, 10, 3);
            Assert.That(p0, Is.InRange(0.18, 0.2));
            Assert.That(Cards.UnlockBoostLogic.SwapChance(150, 10, 3), Is.EqualTo(1).Within(1e-9), "a draw without one always gets one");
            Assert.That(Cards.UnlockBoostLogic.SwapChance(150, 0, 3), Is.EqualTo(0), "none left");
            Assert.That(Cards.UnlockBoostLogic.SwapChance(5, 4, 3), Is.EqualTo(0), "already certain");
            // The first unlock shown is kept from becoming a treasure.
            Assert.That(Cards.UnlockBoostLogic.ProtectedSlot(new[] { false, true, true }), Is.EqualTo(1));
            Assert.That(Cards.UnlockBoostLogic.ProtectedSlot(new[] { false, false, false }), Is.EqualTo(-1));
        }

        [Test]
        public void EarlyWavesPayMoreUntilWave25()
        {
            Assert.That(Waves.WaveCurve.GoldBoost(1), Is.EqualTo(Waves.WaveCurve.GoldBoostStart).Within(1e-9));
            Assert.That(Waves.WaveCurve.GoldBoost(15), Is.InRange(1.5, 2.5));
            Assert.That(Waves.WaveCurve.GoldBoost(25), Is.EqualTo(1).Within(1e-9));
            Assert.That(Waves.WaveCurve.GoldBoost(45), Is.EqualTo(1).Within(1e-9));
        }
    }
}
