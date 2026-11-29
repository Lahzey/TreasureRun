using System;
using System.Collections.Generic;

namespace TreasureRun.Core
{
    /// <summary>
    /// The arithmetic of luck (<see cref="Luck"/>), pure so it is tested offline. Luck is extra rolls: with +n a check is
    /// rolled n+1 times and the best result kept, with -n the worst. What "best" means is the caller's
    /// (<see cref="Comparison{T}"/>, &gt; 0 when the first is better): for a treasure's rarity the higher rarity, however
    /// likely it is; for a weighted pick where the rarer outcome is the better one, <see cref="Rarer{T}"/>. On a tie the
    /// earlier roll stays, so equally good outcomes keep their own odds among themselves.
    /// </summary>
    public static class LuckLogic
    {
        /// <summary>Best (extra &gt; 0) or worst (extra &lt; 0) of 1 + |extra| rolls; ties keep the earlier roll.</summary>
        public static T Best<T>(int extra, Func<T> roll, Comparison<T> better)
        {
            T result = roll();
            for (int i = 0; i < Math.Abs(extra); i++)
            {
                T next = roll();
                int c = better(next, result);
                if (extra > 0 ? c > 0 : c < 0) result = next;
            }
            return result;
        }

        /// <summary>An item by weight from a roll in [0, 1); null (default) when no item weighs anything.</summary>
        public static T Weighted<T>(IReadOnlyList<T> items, Func<T, double> weight, double roll01)
        {
            double total = 0;
            foreach (T item in items) total += Math.Max(0, weight(item));
            if (total <= 0) return default;
            double r = Math.Max(0, Math.Min(0.999999, roll01)) * total;
            T last = default;
            foreach (T item in items)
            {
                double w = Math.Max(0, weight(item));
                if (w <= 0) continue;
                last = item;
                r -= w;
                if (r < 0) return item;
            }
            return last;
        }

        /// <summary>"Better" for picks where the rarer outcome is the better one: the lower weight wins, equal weights tie.</summary>
        public static Comparison<T> Rarer<T>(Func<T, double> weight) => (a, b) => weight(b).CompareTo(weight(a));

        /// <summary>The chance that a check of <paramref name="chance"/> succeeds with <paramref name="extra"/> rolls.</summary>
        public static double Check(double chance, int extra)
        {
            chance = Math.Max(0, Math.Min(1, chance));
            return extra >= 0 ? 1 - Math.Pow(1 - chance, extra + 1) : Math.Pow(chance, 1 - extra);
        }

        /// <summary>
        /// The exact chance of each item of a weighted pick with <paramref name="extra"/> rolls, when
        /// <paramref name="better"/> decides which roll is kept (as <see cref="Best{T}"/> with <see cref="Weighted{T}"/>).
        /// Items that tie share their group's chance by weight.
        /// </summary>
        public static double[] Chances<T>(IReadOnlyList<T> items, Func<T, double> weight, Comparison<T> better, int extra)
        {
            int n = items.Count;
            double total = 0;
            foreach (T item in items) total += Math.Max(0, weight(item));
            var p = new double[n];
            if (total <= 0) return p;
            int rolls = 1 + Math.Abs(extra);
            for (int i = 0; i < n; i++)
            {
                double own = Math.Max(0, weight(items[i])) / total;
                if (own <= 0) continue;
                // Single-roll probability of an outcome worse than, as good as (the tie group), and better than item i.
                double worse = 0, same = 0;
                for (int j = 0; j < n; j++)
                {
                    double q = Math.Max(0, weight(items[j])) / total;
                    int c = better(items[j], items[i]);
                    if (c < 0) worse += q; else if (c == 0) same += q;
                }
                double group = extra >= 0
                    ? Math.Pow(worse + same, rolls) - Math.Pow(worse, rolls)               // the best roll lands in the group
                    : Math.Pow(1 - worse, rolls) - Math.Pow(1 - worse - same, rolls);     // the worst roll lands in the group
                p[i] = group * own / same;
            }
            return p;
        }
    }
}
