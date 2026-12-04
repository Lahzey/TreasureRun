using HarmonyLib;
using TreasureRun.Core;
using UnityEngine;

namespace TreasureRun.Treasures.Effects
{
    /// <summary>
    /// First batch of treasures (M2): simple, testable effects across all rarities.
    /// Convention: with restoring == true, only re-attach hooks; vanilla state (stats, gold, HP)
    /// will be restored by the save system.
    /// </summary>
    internal static class StarterTreasures
    {
        public static void Register()
        {
            // ---------- Common ----------
            Add("whetstone", "Whetstone", Rarity.Common,
                "All towers deal +4 damage.",
                (run, restoring) => { if (!restoring) TowerManager.instance.AddBonusBaseDamage(TowerType.Global, 4); },
                "power");

            Add("sturdy_walls", "Sturdy Walls", Rarity.Common,
                "+4 maximum castle health. Also heals 4.",
                (run, restoring) => { if (!restoring) GameManager.instance.IncreaseTowerHealth(4); },
                "defense");

            Add("piggy_bank", "Piggy Bank", Rarity.Common,
                "At the end of each wave, gain 7 × level gold.",
                (run, restoring) => { }, // paid in StarterTreasurePatches.Hook (per copy owned)
                "economy");

            // ---------- Uncommon ----------
            Add("long_sight", "Long Sight", Rarity.Uncommon,
                "All towers gain +1 range.",
                (run, restoring) => { if (!restoring) TowerManager.instance.AddBonusRange(TowerType.Global, 1f); },
                "power");

            Add("bounty_board", "Bounty Board", Rarity.Uncommon,
                "Monsters drop +3 gold.",
                (run, restoring) => { if (!restoring) MonsterManager.instance.extraGoldDrop += 3; },
                "economy");

            Add("keen_eye", "Keen Eye", Rarity.Uncommon,
                "All towers gain +23% crit chance.",
                (run, restoring) => { if (!restoring) TowerManager.instance.AddCritChance(TowerType.Global, 0.23f); },
                "power", "crit");

            // ---------- Rare ----------
            Add("thunderclap", "Thunderclap", Rarity.Rare,
                "All towers attack 25% faster and gain +6% stun chance.",
                (run, restoring) => { if (!restoring) TowerManager.instance.AddStunChance(TowerType.Global, 0.06f); },
                "power", "stun");

            Add("treasure_hoard", "Treasure Hoard", Rarity.Rare,
                "Gain gold worth five tree chops (5 × level²).",
                (run, restoring) =>
                {
                    if (restoring) return;
                    int level = GameHelpers.Level;
                    int gold = 5 * level * level;
                    ResourceManager.instance.AddMoney(gold);
                    GameHelpers.FloatingText(GameHelpers.CastlePosition + Vector3.up * 2f, $"+{gold}g", "Yellow", 1.5f);
                },
                "economy");

            // ---------- Epic ----------
            Add("hivemind", "Hivemind", Rarity.Epic,
                "Every tower deals +1 damage for every 2 towers you own.",
                (run, restoring) => TowerManager.instance.UpdateAllTowers(), // bonus applied in TowerStatPatches
                "power", "many-towers");

            Add("quick_study", "Quick Study", Rarity.Rare,
                $"Level-up card draws happen every wave instead of every {StartingKitLogic.CardEvery}.",
                (run, restoring) =>
                {
                    SpawnManager sm = SpawnManager.instance;
                    if (!restoring && run.GetCounter(QuickStudyBeforeKey) <= 0) run.SetCounter(QuickStudyBeforeKey, sm.cardDrawFrequency);
                    sm.cardDrawFrequency = 1;
                },
                "cards");

            // ---------- Legendary ----------
            Add("second_wind", "Second Wind", Rarity.Legendary,
                "Twice per run, when your castle would be destroyed, it survives with full health instead.",
                (run, restoring) => { },
                "defense");

            // ---------- Mythical ----------
            Add("midas_touch", "Midas Touch", Rarity.Mythical,
                "Gold from monsters, income buildings and trees is doubled.",
                (run, restoring) => { },
                "economy");

            // Selling (Wandering Merchant): undo the vanilla bonuses; one-time gains can't be sold.
            Kit.OnSell("whetstone", () => TowerManager.instance.AddBonusBaseDamage(TowerType.Global, -4));
            Kit.NoSale("sturdy_walls", "Its health is already in your walls.");
            Kit.OnSell("long_sight", () => TowerManager.instance.AddBonusRange(TowerType.Global, -1f));
            Kit.OnSell("bounty_board", () => MonsterManager.instance.extraGoldDrop -= 3);
            Kit.OnSell("keen_eye", () => TowerManager.instance.AddCritChance(TowerType.Global, -0.23f));
            Kit.OnSell("thunderclap", () => TowerManager.instance.AddStunChance(TowerType.Global, -0.06f));
            Kit.NoSale("treasure_hoard", "Its gold was paid out when you took it.");
            Kit.OnSell("quick_study", () =>
            {
                // The last copy gone: back to the draw frequency the run had before it.
                if (TreasureInventory.CountOf("quick_study") > 1) return;
                int before = TreasureRunMode.Run?.GetCounter(QuickStudyBeforeKey) ?? 0;
                if (before > 0) SpawnManager.instance.cardDrawFrequency = before;
            });
        }

        /// <summary>The card draw frequency before Quick Study (restored when it is sold).</summary>
        private const string QuickStudyBeforeKey = "quick_study.before";

        private static void Add(string id, string name, Rarity rarity, string description,
                                System.Action<RunState, bool> onAcquire, params string[] tags)
        {
            TreasureRegistry.Register(new TreasureDef
            {
                Id = id,
                Name = name,
                Rarity = rarity,
                Description = description,
                Tags = tags,
                CreateEffect = () => new LambdaEffect(onAcquire),
            });
        }

        internal static void PiggyBankPayout(int level)
        {
            int gold = 7 * Mathf.Max(1, level);
            ResourceManager.instance.AddMoney(gold);
            GameHelpers.FloatingText(GameHelpers.CastlePosition + Vector3.up * 2f, $"+{gold}g piggy bank", "Yellow");
        }
    }

    /// <summary>Patches backing treasures that need a hook into game logic.</summary>
    [HarmonyPatch]
    internal static class StarterTreasurePatches
    {
        // ----- Second Wind: survive one lethal hit -----
        [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.TakeDamage))]
        private static bool TakeDamagePrefix(GameManager __instance, int damage)
        {
            if (!TreasureRunMode.Active || __instance.gameOver) return true;
            if (!TreasureInventory.Owns("second_wind")) return true;

            RunState run = TreasureRunMode.Run;
            int used = run.GetCounter("second_wind.used");
            if (used >= 2) return true;
            if (__instance.health - 10 * damage > 0) return true;

            run.SetCounter("second_wind.used", used + 1);
            __instance.health = __instance.maxHealth;
            __instance.healthLoss = __instance.health;
            __instance.SetHealthBar();
            GameHelpers.FloatingText(GameHelpers.CastlePosition + Vector3.up * 2f, "SECOND WIND!", "Green", 2f, 2f);
            Plugin.Log.LogInfo("Second Wind triggered.");
            return false;
        }

        // ----- Midas Touch: double "earned" gold (kills, income, trees; not refunds) -----
        internal static void Hook()
        {
            // Piggy Bank: paid once per copy owned (ownership is checked at the wave end, so a sold copy stops paying).
            GameEvents.Resubscribe += () => GameEvents.WaveEnded += level =>
            {
                for (int i = 0; i < TreasureInventory.CountOf("piggy_bank"); i++) StarterTreasures.PiggyBankPayout(level);
            };

            // Thunderclap's attack speed (its stun is a vanilla bonus, set when taken).
            StatLayer.Register("thunderclap", (t, b) =>
            {
                int n = TreasureInventory.CountOf("thunderclap");
                if (n > 0) b.Percent(TowerStat.AttackSpeed, 0.25f * n);
            });

            GoldEconomy.Multipliers.Add(src =>
            {
                int stacks = TreasureInventory.CountOf("midas_touch");
                return stacks > 0 && src != GoldSource.Other ? 1 << Mathf.Min(stacks, 4) : 1f;
            });
        }
    }
}
