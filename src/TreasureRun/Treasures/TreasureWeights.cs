using System.Collections.Generic;
using System.Linq;
using TreasureRun.Core;

namespace TreasureRun.Treasures
{
    /// <summary>
    /// Draft weights of treasures. A treasure's own weight is <see cref="TreasureDef.Weight"/>, or
    /// <see cref="TreasureDef.WeightFor"/> when it depends on the run; every owned treasure with
    /// <see cref="TreasureDef.Boosts"/> multiplies the weights of others (once per copy owned), so a treasure can make
    /// specific others likelier. Within a rarity's pool, ascensions then take a fixed share of the weight
    /// (<see cref="TreasureWeightLogic"/>).
    /// </summary>
    public static class TreasureWeights
    {
        /// <summary>A treasure's weight in this run: its own, times the boosts of the treasures owned.</summary>
        public static float Own(TreasureDef t, RunState run)
        {
            if (t == null) return 0f;
            float w = run != null && t.WeightFor != null ? t.WeightFor(run) : t.Weight;
            if (run == null || w <= 0f) return System.Math.Max(0f, w);
            foreach (string id in run.OwnedTreasures)
            {
                TreasureDef owner = TreasureRegistry.Get(id);
                if (owner?.Boosts == null || owner == t) continue;
                w *= System.Math.Max(0f, owner.Boosts(t));
            }
            return w;
        }

        /// <summary>The weights of a rarity's pool for a pick: own weights, with the ascensions holding their share.</summary>
        public static float[] ForPool(IReadOnlyList<TreasureDef> pool, RunState run)
        {
            double[] own = pool.Select(t => (double)Own(t, run)).ToArray();
            bool[] asc = pool.Select(t => Ascensions.AscensionRegistry.ForTreasure(t) != null).ToArray();
            return TreasureWeightLogic.Balance(own, asc).Select(w => (float)w).ToArray();
        }
    }
}
