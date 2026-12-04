using System;
using System.Collections.Generic;
using TreasureRun.Pois;

namespace TreasureRun.Balance
{
    /// <summary>
    /// The Treasure Run power curve P(w) (docs/custom-waves-plan.md §3.1, §12): the points an average Treasure Run has
    /// gained over a vanilla run by the start of wave <c>w</c>, counted from the real reward sources. The custom waves
    /// multiply their toughness by e^(P/100), so a Treasure Run board meets them as a vanilla board meets vanilla's.
    ///
    /// What Treasure Run adds over vanilla (the same in both modes, castles and meta upgrades, is left out):
    ///  - level-up draws (every 3 waves, 3 slots): each slot may be a treasure; the player takes the best treasure, or a
    ///    whitelisted card, where vanilla gives a vanilla card;
    ///  - boss chests (waves 15/25/35), chest bearers (waves 5/10/20/30) and mini-boss chests (odd waves from 17, 50%):
    ///    one 1-of-3 treasure offer per chest where vanilla offers cards;
    ///  - Points of Interest (about 1.5 a run, spread over the run).
    /// Not counted: tree chests (need a tree card first), luck and Treasure Sense (part of their items' points).
    ///
    /// All constants are uncalibrated estimates; B4 (the simulation) checks them.
    /// </summary>
    public static class RunPower
    {
        /// <summary>
        /// Share of an item's points a random run realises: points are taken at a good moment (the 80th percentile of
        /// the value curve), a pick at a random wave gets about b_t^0.7 of that (treasures: mean b_t 0.78 → 0.84).
        /// </summary>
        public const double HeldShare = 0.85;

        /// <summary>
        /// Independent axes along which items multiply (damage, attack speed, reach, control, economy, survival); within
        /// an axis they add up. Points are log-additive only across axes: ten +20% damage items give ×3, not ×6.
        /// </summary>
        public const double Axes = 6;

        /// <summary>
        /// Waves over which a new item reaches its full worth (a third, two thirds, all): gold becomes towers, levels
        /// grow, and the player builds around it. It also keeps a boss's 3–4 chests from doubling the curve in one wave.
        /// </summary>
        public const int RampWaves = 3;

        /// <summary>Share of its worth an item acquired at the end of wave <paramref name="acquired"/> gives in wave <paramref name="wave"/>.</summary>
        public static double Ramp(int acquired, int wave) => Math.Max(0, Math.Min(1, (wave - acquired) / (double)RampWaves));

        /// <summary>Points of the vanilla card a vanilla draw gives instead (mostly flat tower stats; report median 0–1).</summary>
        public const double VanillaCardPick = 1.5;
        /// <summary>
        /// Level-ups every 3 waves, vanilla's pace without the skill tree. A Treasure Run levels up every 2 (the starting kit,
        /// Core/StartingKitLogic): the extra level-ups stand in for the skill tree and are deliberately not counted.
        /// </summary>
        public const int CardDrawEvery = 3, CardSlots = 3;
        public const double MiniBossChestChance = 0.5;
        public static readonly int[] ChestBosses = { 15, 25, 35 };

        /// <summary>
        /// Treasure offers of a boss chest: one in a Treasure Run (Patches/CardAndChestPatches.OffersPerChest), whatever
        /// vanilla's Random.Range(1, 3 + lanes) rolled; the chest bearers (Waves/WaveBookLogic) make up for it.
        /// </summary>
        public static double BossDrops(int lanes) => 1;

        /// <summary>The wave a chest bearer's treasure is counted at: the next chest boss (or its own wave after the last).</summary>
        public static int CountedAt(int bearerWave)
        {
            foreach (int b in ChestBosses) if (b >= bearerWave) return b;
            return bearerWave;
        }

        /// <summary>Pick bonus of choosing the best of <paramref name="n"/> treasures (Pools.TreasurePick has 3: ×1.15).</summary>
        public static double PickFactor(int n) => n <= 1 ? 1 : n == 2 ? 1.075 : 1.15;

        /// <summary>Points of the best of <paramref name="n"/> treasures offered at a wave.</summary>
        public static double Treasure(int wave, int n) => Pools.TreasurePick(wave) / PickFactor(3) * PickFactor(n);

        /// <summary>One expected gain: where it comes from, the wave it is acquired at, how often, and its points over vanilla.</summary>
        public struct Gain
        {
            public string Source;
            public int Wave;
            public double Count, Points, Treasures;
        }

        /// <summary>Every expected gain of a run in this lane mode (acquired at the end of its wave).</summary>
        public static IEnumerable<Gain> Gains(int lanes)
        {
            double perWavePoi = PoiOddsLogic.SectionsPerRun * PoiOddsLogic.OmenChance / WaveModel.LastWave;
            for (int a = 1; a <= WaveModel.LastWave; a++)
            {
                if (a % CardDrawEvery == 0)
                {
                    double c = LevelUpChance(a);
                    for (int j = 0; j <= CardSlots; j++)
                    {
                        double p = Binomial(CardSlots, j, c);
                        if (j == 0) yield return new Gain { Source = "cards", Wave = a, Count = p, Points = Pools.CardPick - VanillaCardPick };
                        else yield return new Gain { Source = "level-up", Wave = a, Count = p, Points = Treasure(a, j) - VanillaCardPick, Treasures = 1 };
                    }
                }
                if (Array.IndexOf(ChestBosses, a) >= 0)
                    yield return new Gain { Source = "boss chests", Wave = a, Count = BossDrops(lanes), Points = Treasure(a, 3) - VanillaCardPick, Treasures = 1 };
                // A chest bearer's treasure counts at the next boss: the bearers make up for the boss chests' lost offers,
                // and the playtest found the early waves right as they were (counted at its own wave, wave 15 at 1 lane
                // came out a third tougher and the bot lost there in every run).
                foreach (int b in Waves.WaveBookLogic.ChestBearerWaves)
                    if (CountedAt(b) == a)
                        yield return new Gain { Source = "chest bearers", Wave = a, Count = 1, Points = Treasure(a, 3) - VanillaCardPick, Treasures = 1 };
                if (a > 16 && a % 2 == 1)
                    yield return new Gain { Source = "mini-boss chests", Wave = a, Count = MiniBossChestChance, Points = Treasure(a, 3) - VanillaCardPick, Treasures = 1 };
                yield return new Gain { Source = "points of interest", Wave = a, Count = perWavePoi, Points = Pools.PoiBudget };
            }
        }

        /// <summary>Per-slot treasure chance of a level-up draw (UI/LevelUpTreasureSlots: 3% + 0.6% per wave).</summary>
        public static double LevelUpChance(int wave) => 0.03 + 0.006 * wave;

        /// <summary>
        /// P(w): points over vanilla in wave <paramref name="wave"/> (gains of the waves before it, ramped in), stacked over
        /// <see cref="Axes"/>: 100·K·ln(1 + Σ count·(e^(p/100) − 1) / K).
        /// </summary>
        public static double Points(int wave, int lanes = 4)
        {
            double sum = 0;
            foreach (Gain g in Gains(lanes))
                if (g.Wave < wave) sum += g.Count * (Math.Exp(g.Points * HeldShare * Ramp(g.Wave, wave) / 100) - 1);
            return 100 * Axes * Math.Log(1 + sum / Axes);
        }

        /// <summary>The same gains simply added (fully log-additive), and per source, for the report.</summary>
        public static double LinearPoints(int wave, int lanes = 4, string source = null)
        {
            double sum = 0;
            foreach (Gain g in Gains(lanes))
                if (g.Wave < wave && (source == null || g.Source == source)) sum += g.Count * g.Points * HeldShare * Ramp(g.Wave, wave);
            return sum;
        }

        /// <summary>Expected treasures taken before wave <paramref name="wave"/>.</summary>
        public static double Treasures(int wave, int lanes = 4)
        {
            double sum = 0;
            foreach (Gain g in Gains(lanes)) if (g.Wave < wave) sum += g.Count * g.Treasures;
            return sum;
        }

        public static readonly string[] Sources = { "level-up", "cards", "boss chests", "chest bearers", "mini-boss chests", "points of interest" };

        private static double Binomial(int n, int k, double p)
        {
            double c = 1;
            for (int i = 0; i < k; i++) c = c * (n - i) / (i + 1);
            return c * Math.Pow(p, k) * Math.Pow(1 - p, n - k);
        }
    }
}
