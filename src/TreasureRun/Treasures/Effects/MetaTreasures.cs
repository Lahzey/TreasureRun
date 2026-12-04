using TreasureRun.Core;
using TreasureRun.Patches;
using UnityEngine;
using static TreasureRun.Treasures.Effects.Kit;

namespace TreasureRun.Treasures.Effects
{
    /// <summary>Luck, treasure-offer manipulation and Mythical treasures (M4).</summary>
    internal static class MetaTreasures
    {
        public const string PrismId = "prism_of_ascendance";

        public static void Register()
        {
            Add("lucky_coin", "Lucky Coin", Rarity.Common,
                "All towers gain +10% crit chance, and treasure rarity is rolled one extra time, keeping the best result.",
                (run, restoring) =>
                {
                    if (restoring) return;
                    Luck.AddExtraRolls(LuckCategory.TreasureRarity, 1);
                    TowerManager.instance.AddCritChance(TowerType.Global, 0.1f);
                },
                new[] { "luck", "treasures", "crit" });

            Add("four_leaf_clover", "Four-Leaf Clover", Rarity.Legendary,
                "Every luck roll is made one extra time, keeping the best result: crits, stuns, treasure slots and rarities, chests and more.",
                (run, restoring) => { if (!restoring) Luck.AddExtraRolls("All", 1); },
                new[] { "luck" });

            Add(PrismId, "Prism of Ascendance", Rarity.Legendary,
                "Every treasure offered by chests and level-ups is one rarity higher, so no more Commons (the merchant still sells them). Legendaries become Mythical.",
                tags: new[] { "treasures" });

            // ----- Mythical (only via Prism of Ascendance or debug) -----
            Add("infinity_engine", "Infinity Engine", Rarity.Mythical,
                "All towers attack 40% faster and use half as much mana.", tags: new[] { "attack-speed", "mana" });

            Add("time_dilation", "Time Dilation", Rarity.Mythical,
                "All enemies move 50% slower.", tags: new[] { "slow" });

            OnSell("lucky_coin", () =>
            {
                Luck.AddExtraRolls(LuckCategory.TreasureRarity, -1);
                TowerManager.instance.AddCritChance(TowerType.Global, -0.1f);
            });
            OnSell("four_leaf_clover", () => Luck.AddExtraRolls("All", -1));
        }

        public static void Hook()
        {
            StatLayer.Register("infinity_engine", (t, b) =>
            {
                if (!Has("infinity_engine")) return;
                b.Multiply(TowerStat.AttackSpeed, 1.4f);
                b.Multiply(TowerStat.ManaCost, 0.5f);
            });

            // Time Dilation (50% slower per copy) is the only treasure that slows every monster (fourth playtest: it stacked
            // with Moat's 20% to 60%). Other slows go through vanilla's capped slow.
            CombatPatches.EnemySpeedMultiplier = () => Has("time_dilation") ? Mathf.Pow(0.5f, Count("time_dilation")) : 1f;
        }
    }

    /// <summary>Per-frame treasure effects (hosted on the plugin's persistent object).</summary>
    internal sealed class TreasureTicker : MonoBehaviour
    {
        private float timer;

        private void Update()
        {
            if (!TreasureRunMode.Active) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 0.1f;
            PlaceholderTreasures.Tick(0.1f);
        }
    }
}
