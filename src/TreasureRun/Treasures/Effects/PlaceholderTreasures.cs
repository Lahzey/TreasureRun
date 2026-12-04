using System;
using TreasureRun.Core;
using UnityEngine;
using static TreasureRun.Treasures.Effects.Kit;

namespace TreasureRun.Treasures.Effects
{
    /// <summary>
    /// Placeholder treasures for the first recorded runs: simple, fully working stat effects that fill the rarity pools
    /// (a 4-lane run takes about 23 treasures) and that the balance framework rates cleanly. Each sits on its rarity's
    /// budget (ContentSpecs). Stat effects go through the stat layer, so selling one undoes it by itself.
    /// </summary>
    internal static class PlaceholderTreasures
    {
        public const string ManaWell = "mana_well";
        public const int ManaWellMax = 60;
        public const float ManaWellPerSecond = 6f;

        public static void Register()
        {
            // ----- Common -----
            Stat("sharpened_bolts", "Sharpened Bolts", Rarity.Common, "Ballistas deal 40% more damage.",
                (t, b) => { if (t.towerType == TowerType.Crossbow) b.Percent(TowerStat.Damage, 0.4f); }, "ballista", "damage");
            Stat("oiled_gears", "Oiled Gears", Rarity.Common, "All towers attack 18% faster.",
                (t, b) => b.Percent(TowerStat.AttackSpeed, 0.18f), "attack-speed");
            Stat("spyglass", "Spyglass", Rarity.Common, "All towers gain +0.75 range.",
                (t, b) => b.Flat(TowerStat.Range, 0.75f), "range");
            Stat("armor_piercers", "Armor Piercers", Rarity.Common, "All towers deal +7 damage multiplier against armor.",
                (t, b) => b.Flat(TowerStat.ArmorMult, 7f), "armor");
            Stat("shieldbreaker", "Shieldbreaker", Rarity.Common, "All towers deal +7 damage multiplier against shields.",
                (t, b) => b.Flat(TowerStat.ShieldMult, 7f), "shield");
            Add("field_rations", "Field Rations", Rarity.Common, "At the end of every wave, the castle heals 1 health.",
                tags: new[] { "defense" });
            Add(ManaWell, "Mana Well", Rarity.Common,
                $"+{ManaWellMax} maximum mana, and +{ManaWellPerSecond:0} mana per second during waves.",
                (run, restoring) => { if (!restoring) ResourceManager.instance.AddMaxMana(ManaWellMax); },
                new[] { "mana" });
            OnSell(ManaWell, () => ResourceManager.instance.AddMaxMana(-ManaWellMax));
            Add("war_chest", "War Chest", Rarity.Common, "Gain 300 + 20 × level gold now.",
                (run, restoring) => { if (!restoring) Gold(300 + 20 * Level, CastleTop, "war chest"); },
                new[] { "economy" });
            NoSale("war_chest", "Its gold was paid out when you took it.");

            // ----- Uncommon -----
            Stat("quickdraw", "Quickdraw", Rarity.Uncommon, "All towers attack 25% faster.",
                (t, b) => b.Percent(TowerStat.AttackSpeed, 0.25f), "attack-speed");
            Stat("bloodletter", "Bloodletter", Rarity.Uncommon, "All towers deal +5 damage multiplier against health.",
                (t, b) => b.Flat(TowerStat.HealthMult, 5f), "health");
            Stat("tempered_steel", "Tempered Steel", Rarity.Uncommon, "All towers deal 18% more damage.",
                (t, b) => b.Percent(TowerStat.Damage, 0.18f), "damage");
            Add("iron_gate", "Iron Gate", Rarity.Uncommon, "+6 maximum castle health. Also heals 6.",
                (run, restoring) => { if (!restoring) GameManager.instance.IncreaseTowerHealth(6); },
                new[] { "defense" });
            NoSale("iron_gate", "Its health is already in your walls.");

            // ----- Rare -----
            Stat("arsenal", "Arsenal", Rarity.Rare, "All towers deal 25% more damage.",
                (t, b) => b.Percent(TowerStat.Damage, 0.25f), "damage");
            Stat("eagle_eye", "Eagle Eye", Rarity.Rare, "All towers gain +1.75 range.",
                (t, b) => b.Flat(TowerStat.Range, 1.75f), "range");

            // ----- Epic -----
            Stat("warlords_banner", "Warlord's Banner", Rarity.Epic, "All towers deal 15% more damage and gain +1 range.",
                (t, b) => { b.Percent(TowerStat.Damage, 0.15f); b.Flat(TowerStat.Range, 1f); }, "damage", "range");
        }

        /// <summary>A treasure whose whole effect is a stat change on every tower (per copy owned).</summary>
        private static void Stat(string id, string name, Rarity rarity, string description, Action<Tower, TowerStatBuilder> apply, params string[] tags)
        {
            Add(id, name, rarity, description, tags: tags);
            StatLayer.Register(id, (t, b) =>
            {
                if (!TreasureRunMode.Active) return;
                for (int i = 0; i < Count(id); i++) apply(t, b);
            });
        }

        public static void Hook()
        {
            GameEvents.Resubscribe += () => GameEvents.WaveEnded += level =>
            {
                if (Has("field_rations") && GameManager.instance != null)
                    GameManager.instance.RepairTower(10 * Count("field_rations")); // 10 internal units = 1 health
            };
        }

        private static float manaCarry;

        /// <summary>Called every 0.1 s by TreasureTicker: the Mana Well's income during waves.</summary>
        internal static void Tick(float dt)
        {
            if (!Has(ManaWell) || SpawnManager.instance == null || !SpawnManager.instance.combat || ResourceManager.instance == null) return;
            manaCarry += ManaWellPerSecond * Count(ManaWell) * dt;
            int whole = Mathf.FloorToInt(manaCarry);
            if (whole <= 0) return;
            manaCarry -= whole;
            ResourceManager.instance.AddMana(whole);
        }
    }
}
