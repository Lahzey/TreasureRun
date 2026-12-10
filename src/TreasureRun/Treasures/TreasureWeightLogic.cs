using System;
using System.Collections.Generic;

namespace TreasureRun.Treasures
{
    /// <summary>
    /// How a rarity's pool is weighted between normal treasures and ascensions (pure, offline-tested). Ascensions are
    /// rare and equally rare at every rarity: whatever the counts in a pool, the ascensions in it together get
    /// <see cref="AscensionShare"/> of its weight (each by its own weight among them), the normal treasures the rest.
    /// </summary>
    public static class TreasureWeightLogic
    {
        /// <summary>
        /// Chance that a treasure shown in an offer is an ascension (when the rolled rarity has one available). Bot runs
        /// (big balance test, 46 runs to wave 23 on average): 8.2 chest offers of 3 treasures, about 25 treasures shown a
        /// run, so 0.08 shows about 2 ascensions a run from chests (merchants and level-up slots come on top).
        /// </summary>
        public const double AscensionShare = 0.08;

        /// <summary>Treasures shown in an average run's chest offers (bot runs, see <see cref="AscensionShare"/>).</summary>
        public const double ShownPerRun = 24.6;

        /// <summary>
        /// The factor for every ascension's weight in a pool, so that the ascensions together hold
        /// <paramref name="share"/> of it: share / (1 − share) × normal weight / ascension weight. 1 when the pool has only
        /// one kind (nothing to balance).
        /// </summary>
        public static double AscensionFactor(double normalTotal, double ascensionTotal, double share = AscensionShare)
        {
            if (normalTotal <= 0 || ascensionTotal <= 0) return 1;
            share = Math.Max(0.0001, Math.Min(0.9999, share));
            return share / (1 - share) * normalTotal / ascensionTotal;
        }

        /// <summary>The weights of a pool with the ascensions scaled by <see cref="AscensionFactor"/>.</summary>
        public static double[] Balance(IReadOnlyList<double> weights, IReadOnlyList<bool> isAscension, double share = AscensionShare)
        {
            double normal = 0, asc = 0;
            for (int i = 0; i < weights.Count; i++)
                if (isAscension[i]) asc += weights[i]; else normal += weights[i];
            double f = AscensionFactor(normal, asc, share);
            var result = new double[weights.Count];
            for (int i = 0; i < weights.Count; i++) result[i] = isAscension[i] ? weights[i] * f : weights[i];
            return result;
        }
    }
}
