using System;

namespace TreasureRun.Cards
{
    /// <summary>
    /// Unlocks in level-ups. Third playtest: tower unlocks too rare, gold piled up with nothing to build (target 50%).
    /// Fourth playtest: still too rare once treasures fill more level-up slots, and the mana buildings came so late that
    /// much of the game stayed locked; so every level-up shows at least one unlock, tower or building alike, while any
    /// are left (<see cref="Target"/> 1): when the random draw has none, a slot is swapped for one, and that slot never
    /// becomes a treasure (<see cref="ProtectedSlot"/>).
    /// </summary>
    public static class UnlockBoostLogic
    {
        /// <summary>Share of level-ups that offer an unlock while any are left: all of them.</summary>
        public const double Target = 1.0;

        /// <summary>The slot whose unlock is kept from becoming a treasure: the first unlock shown (-1: none).</summary>
        public static int ProtectedSlot(bool[] isUnlock)
        {
            for (int i = 0; i < isUnlock.Length; i++) if (isUnlock[i]) return i;
            return -1;
        }

        /// <summary>The chance that a draw of <paramref name="drawn"/> from <paramref name="pool"/> cards holds at least one of <paramref name="unlocks"/>.</summary>
        public static double Natural(int pool, int unlocks, int drawn)
        {
            if (unlocks <= 0 || pool <= 0 || drawn <= 0) return 0;
            if (pool - unlocks < drawn) return 1;
            double none = 1;
            for (int i = 0; i < drawn; i++) none *= (pool - unlocks - i) / (double)(pool - i);
            return 1 - none;
        }

        /// <summary>Chance to swap a slot for an unlock when the draw has none, so that the total is <paramref name="target"/>.</summary>
        public static double SwapChance(int pool, int unlocks, int drawn, double target = Target)
        {
            if (unlocks <= 0) return 0;
            double p0 = Natural(pool, unlocks, drawn);
            return p0 >= 1 ? 0 : Math.Max(0, Math.Min(1, (target - p0) / (1 - p0)));
        }
    }
}
