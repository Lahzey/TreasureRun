using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TreasureRun.Core;
using TreasureRun.Pois;

namespace TreasureRun.Tests
{
    /// <summary>Luck's arithmetic (LuckLogic) and the odds that go through it: POI omens and the Wizard's spells.</summary>
    public class LuckTests
    {
        private static double[] Simulate<T>(IReadOnlyList<T> items, Func<T, double> weight, Comparison<T> better, int extra, int n = 200000)
        {
            var rng = new Random(7);
            var counts = new double[items.Count];
            for (int i = 0; i < n; i++)
            {
                T pick = LuckLogic.Best(extra, () => LuckLogic.Weighted(items, weight, rng.NextDouble()), better);
                counts[items.ToList().IndexOf(pick)]++;
            }
            return counts.Select(c => c / n).ToArray();
        }

        [Test]
        public void WeightedPickFollowsTheWeights()
        {
            var w = new[] { 1.0, 3.0, 0.0, 6.0 };
            var idx = new[] { 0, 1, 2, 3 };
            double[] p = Simulate(idx, i => w[i], LuckLogic.Rarer<int>(i => w[i]), 0);
            Assert.That(p[0], Is.EqualTo(0.1).Within(0.005));
            Assert.That(p[1], Is.EqualTo(0.3).Within(0.005));
            Assert.That(p[2], Is.EqualTo(0), "weight 0 never comes up");
            Assert.That(p[3], Is.EqualTo(0.6).Within(0.005));
            Assert.That(LuckLogic.Weighted(idx, i => 0.0, 0.5), Is.EqualTo(0), "nothing weighs anything: default");
        }

        [Test]
        public void LuckKeepsTheRarerAndTiesKeepTheFirstRoll()
        {
            // Two equally rare outcomes keep their 1:1 share with luck; the common one loses to both.
            var w = new[] { 4.0, 1.0, 1.0 };
            var idx = new[] { 0, 1, 2 };
            Comparison<int> rarer = LuckLogic.Rarer<int>(i => w[i]);
            foreach (int extra in new[] { 0, 1, 2, -1 })
            {
                double[] sim = Simulate(idx, i => w[i], rarer, extra);
                double[] exact = LuckLogic.Chances(idx, i => w[i], rarer, extra);
                for (int i = 0; i < 3; i++) Assert.That(sim[i], Is.EqualTo(exact[i]).Within(0.005), $"extra {extra}, item {i}");
                Assert.That(exact[1], Is.EqualTo(exact[2]).Within(1e-12), "ties keep their own odds");
                Assert.That(exact.Sum(), Is.EqualTo(1).Within(1e-9));
            }
            Assert.That(LuckLogic.Chances(idx, i => w[i], rarer, 1)[0], Is.EqualTo(4 / 9.0).Within(1e-9), "common only if both rolls are");
            Assert.That(LuckLogic.Chances(idx, i => w[i], rarer, -1)[0], Is.EqualTo(1 - 1 / 9.0).Within(1e-9), "bad luck: common unless both are rare");
        }

        [Test]
        public void BetterIsTheCallersNotTheRarest()
        {
            // Treasure rarities: 20% common, 25% uncommon, the rest rare. Uncommon beats common although it is more likely.
            var w = new[] { 0.20, 0.25, 0.55 };
            var rank = new[] { 0, 1, 2 };
            Comparison<int> higher = (a, b) => rank[a].CompareTo(rank[b]);
            double[] none = LuckLogic.Chances(rank, i => w[i], higher, 0), one = LuckLogic.Chances(rank, i => w[i], higher, 1);
            Assert.That(one[0], Is.EqualTo(0.04).Within(1e-9), "common only if both rolls are");
            Assert.That(one[1], Is.EqualTo(0.45 * 0.45 - 0.04).Within(1e-9));
            Assert.That(one[2], Is.GreaterThan(none[2]));
            double[] sim = Simulate(rank, i => w[i], higher, 1);
            for (int i = 0; i < 3; i++) Assert.That(sim[i], Is.EqualTo(one[i]).Within(0.005));
        }

        [Test]
        public void ChecksWithLuck()
        {
            Assert.That(LuckLogic.Check(0.04, 0), Is.EqualTo(0.04).Within(1e-12));
            Assert.That(LuckLogic.Check(0.04, 1), Is.EqualTo(1 - 0.96 * 0.96).Within(1e-12));
            Assert.That(LuckLogic.Check(0.04, -1), Is.EqualTo(0.04 * 0.04).Within(1e-12));
        }

        [Test]
        public void PoiOdds()
        {
            var expected = new Dictionary<string, double>
            {
                ["blood_ritual"] = 0.3, ["laboratory"] = 1, ["lightning_trap"] = 1, ["lizard_nest"] = 1, ["merchant"] = 1,
                ["ascension_merchant"] = 0.3, ["legendary_merchant"] = 0.1, ["soul_urn"] = 0.7, ["wizard_tower"] = 1,
            };
            Assert.That(PoiOddsLogic.Weights.Keys, Is.EquivalentTo(expected.Keys));
            foreach (var kv in expected) Assert.That(PoiOddsLogic.Weight(kv.Key), Is.EqualTo(kv.Value), kv.Key);
            Assert.Throws<ArgumentException>(() => PoiOddsLogic.Weight("nonexistent"));
            Assert.That(PoiOddsLogic.OmenChance * PoiOddsLogic.SectionsPerRun, Is.EqualTo(1.5).Within(0.1), "about 1.5 POIs a run");
        }

        [Test]
        public void WizardSpellWeightsAndLuck()
        {
            var expected = new Dictionary<WizardSpell, double>
            {
                [WizardSpell.Fireball] = 1, [WizardSpell.Lightning] = 1, [WizardSpell.IceSpikes] = 1,
                [WizardSpell.Tornado] = 0.5, [WizardSpell.Necromancy] = 0.25, [WizardSpell.Goldify] = 0.025,
            };
            foreach (var kv in expected) Assert.That(WizardTowerLogic.Weight(kv.Key), Is.EqualTo(kv.Value), kv.Key.ToString());
            Assert.That(WizardTowerLogic.Better(WizardSpell.Goldify, WizardSpell.Fireball), Is.GreaterThan(0), "the rarer is better");
            Assert.That(WizardTowerLogic.Better(WizardSpell.Fireball, WizardSpell.Fireball), Is.EqualTo(0));
            Assert.That(WizardTowerLogic.Better(WizardSpell.Fireball, null), Is.GreaterThan(0));
            // One extra roll: goldify comes up almost twice as often; the three everyday spells tie, so each keeps a third
            // of their share (two of them rolled: the first stays).
            var rng = new Random(3);
            int n = 200000;
            var counts = new Dictionary<WizardSpell, int>();
            for (int i = 0; i < n; i++)
            {
                WizardSpell s = LuckLogic.Best(1, () => WizardTowerLogic.Pick(rng.NextDouble(), _ => true), WizardTowerLogic.Better).Value;
                counts[s] = counts.TryGetValue(s, out int c) ? c + 1 : 1;
            }
            double pg = WizardTowerLogic.Chance(WizardSpell.Goldify);
            Assert.That(counts[WizardSpell.Goldify] / (double)n, Is.EqualTo(1 - (1 - pg) * (1 - pg)).Within(0.003));
            double everyday = 3 * WizardTowerLogic.Chance(WizardSpell.Fireball);
            foreach (WizardSpell s in new[] { WizardSpell.Fireball, WizardSpell.Lightning, WizardSpell.IceSpikes })
                Assert.That(counts[s] / (double)n, Is.EqualTo(everyday * everyday / 3).Within(0.004), s.ToString());
        }
    }
}
