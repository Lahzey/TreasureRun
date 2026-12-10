using System;
using System.Collections.Generic;

namespace TreasureRun.Castles
{
    /// <summary>
    /// The Druid Grove's numbers and rules (pure, offline-tested). Trees grow far more often than in vanilla but pay
    /// only <see cref="TreeGold"/> of the vanilla chop gold, and towers next to a tree or the grove attack
    /// <see cref="HasteBonus"/> faster, so every chop trades gold and health for a tower's speed.
    /// The growth rates are set so a grove's trees pay about 20% less than before this design (wild trees 1.5x as
    /// often at 67% gold, grown trees 1 + level/15 a wave at 50%): wild 2.4 × 33% = 0.79 of vanilla's tree gold,
    /// grown (1.2 + 0.08 × level) × 33% = 0.8 × (1 + level/15) × 50%.
    /// </summary>
    public static class DruidGroveLogic
    {
        /// <summary>Share of the vanilla chop gold (level²) that any tree in the grove pays.</summary>
        public const float TreeGold = 0.33f;
        /// <summary>Attack speed bonus of a tower next to a tree or the grove (does not stack).</summary>
        public const float HasteBonus = 0.2f;
        /// <summary>How much more often wild trees grow on new tiles (each tree slot's chance, capped at 100%).</summary>
        public const float TreeChanceMultiplier = 2.4f;
        /// <summary>Trees the grove grows after every wave: base + per level (the fraction is rolled).</summary>
        public const float RegrowthBase = 1.2f, RegrowthPerLevel = 0.08f;
        /// <summary>Distance (cells) at which a free cell is half as likely to get a tree as one beside the grove.</summary>
        public const float GrowthFalloff = 6f;

        /// <summary>Attack speed factor of a tower (1 or 1 + <see cref="HasteBonus"/>).</summary>
        public static float HasteFactor(bool nextToTreeOrGrove) => nextToTreeOrGrove ? 1f + HasteBonus : 1f;

        /// <summary>Trees the grove grows on average after a wave (<paramref name="extra"/>: Sapling Seeds).</summary>
        public static float Regrowth(int level, int extra) => RegrowthBase + RegrowthPerLevel * Math.Max(0, level) + Math.Max(0, extra);

        /// <summary>A rate as a whole count: the fraction becomes one more tree with that chance.</summary>
        public static int Count(float rate, double roll)
        {
            if (rate <= 0f) return 0;
            int whole = (int)Math.Floor(rate);
            return whole + (roll < rate - whole ? 1 : 0);
        }

        /// <summary>Weight of a free cell when the grove picks where a tree grows: 1 beside the grove, ½ at <see cref="GrowthFalloff"/>.</summary>
        public static float GrowthWeight(float distance)
        {
            float d = Math.Max(0f, distance) / GrowthFalloff;
            return 1f / (1f + d * d);
        }

        /// <summary>
        /// Picks up to <paramref name="count"/> different indices, each with probability proportional to its weight
        /// (without replacement). <paramref name="roll"/> returns uniform numbers in [0, 1).
        /// </summary>
        public static List<int> PickWeighted(IReadOnlyList<float> weights, int count, Func<double> roll)
        {
            var picked = new List<int>();
            var left = new List<int>();
            for (int i = 0; i < weights.Count; i++) if (weights[i] > 0f) left.Add(i);
            while (picked.Count < count && left.Count > 0)
            {
                double total = 0;
                foreach (int i in left) total += weights[i];
                double r = roll() * total;
                int chosen = left.Count - 1;
                for (int k = 0; k < left.Count; k++)
                {
                    r -= weights[left[k]];
                    if (r < 0) { chosen = k; break; }
                }
                picked.Add(left[chosen]);
                left.RemoveAt(chosen);
            }
            return picked;
        }

        /// <summary>Two cells share an edge.</summary>
        public static bool NextTo(int dx, int dz) => Math.Abs(dx) + Math.Abs(dz) == 1;

        /// <summary>A cell shares an edge with the grove's 3x3 footprint (offsets from its centre), like a house.</summary>
        public static bool NextToGrove(int dx, int dz)
        {
            int x = Math.Abs(dx), z = Math.Abs(dz);
            return (x == 2 && z <= 1) || (z == 2 && x <= 1);
        }
    }
}
