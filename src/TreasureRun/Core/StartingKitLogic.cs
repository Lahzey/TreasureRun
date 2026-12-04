using System;
using System.Collections.Generic;

namespace TreasureRun.Core
{
    /// <summary>
    /// The Treasure Run's starting kit (docs/custom-waves-plan.md §17): a Treasure Run ignores the skill tree
    /// (<c>MetaKeys</c>), and without it the early game is much harder than the vanilla a player knows. So the run
    /// gets part of the skill tree's general upgrades back, through the same keys: vanilla's own code applies them.
    /// Nothing tower-specific; a level-up every 2 waves (third playtest), still 3 cards. Mortar is unlocked from the start,
    /// so The Horde (wave 11) never meets a board without area damage. Start gold stays vanilla's 1,000: the waves pay
    /// more early instead (Waves.WaveCurve.GoldBoost).
    /// </summary>
    public static class StartingKitLogic
    {
        /// <summary>Skill-tree key → the value a Treasure Run reads (each is a 0/1 node in vanilla).</summary>
        public static IReadOnlyDictionary<string, int> Keys => keys ?? (keys = Build());
        private static Dictionary<string, int> keys;

        /// <summary>What the keys add up to (vanilla's formulas in GameManager, ResourceManager and SpawnManager.Start).</summary>
        public const int StartGold = 1000 + 100 * StartGoldNodes;
        public const int StartGoldNodes = 0;
        /// <summary>Castle health in displayed points (vanilla: 10 + 1 per TowerHealth node).</summary>
        public const int CastleHealth = 10 + CastleHealthNodes;
        public const int CastleHealthNodes = 10;
        /// <summary>Extra gold per kill (GoldDrop nodes): none, the early waves' gold is boosted instead.</summary>
        public const int GoldPerKill = 0;
        /// <summary>Level-ups: every 3 waves minus the CardFreq nodes (vanilla SpawnManager.Start).</summary>
        public const int CardEvery = 3 - CardFreqNodes;
        public const int CardFreqNodes = 1;
        /// <summary>Chance per wave to repair a point of castle health, times the share missing (34% a TowerRepair node).</summary>
        public const int RepairNodes = 2;
        /// <summary>Mana a second during waves (ManaGen nodes) and extra maximum mana (20 a MaxMana node).</summary>
        public const int ManaPerSecond = 2, MaxManaNodes = 3;

        /// <summary>
        /// +1 damage against health, armor and shield for every tower (the skill tree's per-tower "P" nodes, all of them,
        /// so nothing tower-specific): vanilla's TowerManager bonuses, set in GameManager.Start.
        /// </summary>
        public const int TowerBonus = 1;
        public static readonly string[] TowerPrefixes =
        {
            "Balista", "Mortar", "Tesla", "Frost", "Flame", "Poison", "Shredder", "Encampment", "Lookout", "VampireLair",
            "Cannon", "Monument", "Radar", "Obelisk", "ParticleCannon",
        };

        /// <summary>
        /// Treasure offers before the first wave: none of the first four recorded runs had a treasure by wave 10 (level-up
        /// slots are rare early, chests come from wave 15). Not counted in the run's power curve (RunPower): it is part of
        /// the kit that stands in for the skill tree, not power the waves answer.
        /// </summary>
        public const int StartingOffers = 1;

        /// <summary>Cards granted at the start of every Treasure Run (unless the castle bans them).</summary>
        public static readonly string[] StartingCards = { "Tower - Mortar" };

        private static Dictionary<string, int> Build()
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            void Nodes(string prefix, int n) { for (int i = 1; i <= n; i++) d[prefix + i] = 1; }
            Nodes("StartGold", StartGoldNodes);
            Nodes("TowerHealth", CastleHealthNodes);
            Nodes("CardFreq", CardFreqNodes);
            Nodes("GoldDrop", GoldPerKill);
            Nodes("TowerRepair", RepairNodes);
            Nodes("ManaGen", ManaPerSecond);
            Nodes("MaxMana", MaxManaNodes);
            foreach (string t in TowerPrefixes)
                foreach (string layer in new[] { "PHealth", "PArmor", "PShield" })
                    d[t + layer] = TowerBonus;
            return d;
        }

        /// <summary>The value a Treasure Run reads for a skill-tree key: the kit's, or 0 (not unlocked).</summary>
        public static int Value(string key) => key != null && Keys.TryGetValue(key, out int v) ? v : 0;
    }
}
