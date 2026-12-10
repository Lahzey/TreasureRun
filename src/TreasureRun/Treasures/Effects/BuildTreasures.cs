using System.Collections.Generic;
using HarmonyLib;
using TreasureRun.Core;
using UnityEngine;
using static TreasureRun.Treasures.Effects.Kit;

namespace TreasureRun.Treasures.Effects
{
    /// <summary>Build philosophy, tower-specific and castle treasures (M4).</summary>
    internal static class BuildTreasures
    {
        private const string BulwarkLeftKey = "bulwark.left";

        /// <summary>Ricochet Bolts: share of the hit each bounce deals (fourth playtest: 75% made Ballistas carry late games).</summary>
        public const float RicochetShare = 0.5f;

        /// <summary>Legion: attack speed per other tower within 3 range; damage per tower owned, up to a cap.</summary>
        public const float LegionSpeed = 0.08f, LegionDamagePerTower = 0.005f, LegionDamageCap = 0.25f;

        /// <summary>Moat: monsters this close to the castle (ground distance) take this much more damage.</summary>
        public const float MoatRange = 6f, MoatBonus = 0.5f;
        /// <summary>Prodigy: the level new towers start at (was 10; bot runs found it strong for a Common, balance-todo).</summary>
        public const int ProdigyLevel = 8;

        /// <summary>Whether a monster is inside the Moat's ring round the castle.</summary>
        internal static bool InMoat(Enemy e)
        {
            Vector3 d = e.transform.position - GameHelpers.CastlePosition;
            return d.x * d.x + d.z * d.z <= MoatRange * MoatRange;
        }

        public static void Register()
        {
            // ----- Uncommon -----
            Add("prodigy", "Prodigy", Rarity.Common,
                $"Newly built towers start at level {ProdigyLevel}.", tags: new[] { "levels" });
            Add("high_ground", "High Ground", Rarity.Rare,
                "Elevation bonuses to damage and range are doubled.", tags: new[] { "placement" });
            Add("hoarder", "Hoarder", Rarity.Uncommon,
                "Towers deal 2% more damage for every treasure you own.", tags: new[] { "damage", "treasures" });
            Add("seeker_rounds", "Seeker Rounds", Rarity.Common,
                "Ballista bolts and biplane bullets home in on their target.", tags: new[] { "projectile", "ballista" });
            Add("moat", "Moat", Rarity.Uncommon,
                $"Enemies within {MoatRange:0} range of your castle take {MoatBonus:0%} more damage.", tags: new[] { "castle", "damage" });
            Add("bulwark", "Bulwark", Rarity.Rare,
                "Each wave, your castle ignores the first 2 damage it would take.", tags: new[] { "castle" });

            // ----- Rare -----
            Add("veteran_training", "Veteran Training", Rarity.Rare,
                "Whenever a tower gains a level, it gains another one.", tags: new[] { "levels" });
            Add("lightning_rod", "Lightning Rod", Rarity.Rare,
                "Towers within 2.5 range of a Tesla Coil attack 100% faster.", tags: new[] { "tesla", "placement" },
                available: Requires(TowerType.TeslaCoil));
            Add("supercapacitor", "Supercapacitor", Rarity.Rare,
                "Tesla Coils attack 15% slower but deal 5x damage.", tags: new[] { "tesla" },
                available: Requires(TowerType.TeslaCoil));
            Add("bigger_bombs", "Bigger Bombs", Rarity.Uncommon,
                "Mortars gain +50% blast radius and deal 200% more damage.", tags: new[] { "mortar" },
                available: Requires(TowerType.Morter));
            Add("ricochet_bolts", "Ricochet Bolts", Rarity.Rare,
                $"Ballista hits bounce to the 2 nearest other enemies within 3 range for {RicochetShare:0%} damage.", tags: new[] { "projectile", "ballista", "chain" });

            // ----- Epic -----
            Add("fragmentation", "Fragmentation", Rarity.Rare,
                "Mortar shells burst into 3 extra blasts around the impact, each as large and as strong as the shell's own.", tags: new[] { "mortar", "projectile" },
                available: Requires(TowerType.Morter));
            Add("wingman", "Wingman", Rarity.Rare,
                "Each Radar tower launches a second biplane, and Radars attack 75% faster.", tags: new[] { "radar", "plane" },
                available: Requires(TowerType.Radar));
            Add("retribution", "Retribution", Rarity.Epic,
                "Whenever your castle takes damage, all enemies within 6 range of it take 10% of their maximum health.",
                tags: new[] { "castle" });

            // ----- Legendary: one big army or one big tower (mutually exclusive) -----
            Add("monolith", "Monolith", Rarity.Legendary,
                "Towers deal 12% more damage and attack 2.5% faster for every tower fewer than 10 you own.",
                tags: new[] { "few-towers" }, exclusionGroup: "army-size");
            // Fourth playtest: Legion used to remove the price increases of additional towers, which with the Ballista's low
            // base price meant an endless army for nothing; it now rewards a big army with damage instead.
            Add("legion", "Legion", Rarity.Legendary,
                $"Towers attack {LegionSpeed:0%} faster for every other tower within 3 range, and deal {LegionDamagePerTower:0.#%} more damage for every tower you own (up to {LegionDamageCap:0%}).",
                tags: new[] { "many-towers" }, exclusionGroup: "army-size");
        }

        public static void Hook()
        {
            StatLayer.Register("build_treasures", ApplyStats);
            TreasureRunMode.RunStarted += _ => ResetWingmen();

            GameEvents.Resubscribe += () =>
            {
                GameEvents.TowerBuilt += OnTowerBuilt;
                GameEvents.TowerLeveled += OnTowerLeveled;
                GameEvents.CastleDamaged += OnCastleDamaged;
                GameEvents.WaveStarted += _ => TreasureRunMode.Run?.SetCounter(BulwarkLeftKey, 2 * Count("bulwark"));
            };

            Combat.EnemyDamaged += r =>
            {
                if (!TreasureRunMode.Active || r.Source != TowerType.Crossbow || !r.CanProc || !Has("ricochet_bolts")) return;
                foreach (Enemy next in Combat.NearestEnemies(r.Enemy.transform.position, 3f, 2, r.Enemy))
                {
                    Zap(r.Enemy.transform.position, next.transform.position, new Color(0.9f, 0.85f, 0.6f), 0.1f);
                    Combat.SecondaryHit(next, r.Source, Mathf.RoundToInt(r.BaseDamage * RicochetShare), r.HealthMult, r.ArmorMult, r.ShieldMult);
                }
            };
        }

        private static void ApplyStats(Tower t, TowerStatBuilder b)
        {
            if (!TreasureRunMode.Active) return;

            int height = Castles.CrowsNestBehaviour.EffectiveHeightBonus(t);
            if (Has("high_ground") && height > 0)
            {
                b.Flat(TowerStat.Damage, height);
                b.Flat(TowerStat.Range, height / 2f);
            }

            if (Has("hoarder")) b.Percent(TowerStat.Damage, 0.02f * TreasureInventory.TotalOwned);

            if (Has("monolith"))
            {
                int missing = Mathf.Max(0, 10 - GameEvents.TowerCount);
                b.Percent(TowerStat.Damage, 0.12f * missing);
                b.Percent(TowerStat.AttackSpeed, 0.025f * missing);
            }

            if (Has("legion"))
            {
                int neighbours = 0;
                foreach (Tower other in GameEvents.Towers)
                    if (other != null && other != t && (other.transform.position - t.transform.position).sqrMagnitude <= 9f) neighbours++;
                b.Percent(TowerStat.AttackSpeed, LegionSpeed * neighbours);
                b.Percent(TowerStat.Damage, Mathf.Min(LegionDamageCap, LegionDamagePerTower * GameEvents.TowerCount));
            }

            if (Has("lightning_rod") && t.towerType != TowerType.TeslaCoil)
            {
                foreach (Tower other in GameEvents.Towers)
                    if (other != null && other.towerType == TowerType.TeslaCoil
                        && (other.transform.position - t.transform.position).sqrMagnitude <= 6.25f)
                    {
                        b.Percent(TowerStat.AttackSpeed, 1f);
                        break;
                    }
            }

            if (Has("supercapacitor") && t.towerType == TowerType.TeslaCoil)
            {
                b.Multiply(TowerStat.Damage, 5f);
                b.Multiply(TowerStat.AttackSpeed, 0.85f);
            }

            if (Has("bigger_bombs") && t.towerType == TowerType.Morter)
            {
                b.Percent(TowerStat.BlastRadius, 0.5f);
                b.Percent(TowerStat.Damage, 2f);
            }

            if (Has("wingman") && t.towerType == TowerType.Radar) b.Percent(TowerStat.AttackSpeed, 0.75f);
        }

        private static void OnTowerBuilt(Tower t)
        {
            if (!Has("prodigy") || t == null) return;
            for (int i = 0; i < ProdigyLevel - 1; i++) GrantLevel(t, i);
            t.SetStats();
        }

        private static bool doubling;

        private static void OnTowerLeveled(Tower t)
        {
            if (!Has("veteran_training") || t == null || doubling) return;
            doubling = true; // the extra level doesn't double again
            try
            {
                GrantLevel(t, t.level);
                t.SetStats();
                t.LevelUpText();
            }
            finally { doubling = false; }
        }

        /// <summary>Same bookkeeping as a vanilla level-up; the damage type rotates health → armor → shield.</summary>
        private static void GrantLevel(Tower t, int rotation)
        {
            t.level++;
            t.damageUpgrade++;
            switch (rotation % 3)
            {
                case 0: t.healthDamageUpgrade++; break;
                case 1: t.armorDamageUpgrade++; break;
                default: t.shieldDamageUpgrade++; break;
            }
        }

        private static void OnCastleDamaged(int damage)
        {
            if (!Has("retribution")) return;
            Vector3 castle = GameHelpers.CastlePosition;
            Boom(castle + Vector3.up, 1.5f);
            foreach (Enemy e in Combat.EnemiesInRadius(castle, 6f))
                Combat.TrueDamage(e, Mathf.Max(1, Mathf.RoundToInt(Combat.MaxHp(e) * 0.1f)));
        }

        /// <summary>Bulwark: called from the GameManager.TakeDamage prefix; returns the damage that gets through.</summary>
        internal static int AbsorbCastleDamage(int damage)
        {
            RunState run = TreasureRunMode.Run;
            if (run == null || damage <= 0) return damage;
            int left = run.GetCounter(BulwarkLeftKey);
            if (left <= 0) return damage;
            int absorbed = Mathf.Min(left, damage);
            run.SetCounter(BulwarkLeftKey, left - absorbed);
            GameHelpers.FloatingText(CastleTop, $"BLOCKED {absorbed}", "Grey");
            return damage - absorbed;
        }

        // ----- Wingman: second biplane per Radar tower -----
        private static readonly Dictionary<RadarTower, BiPlane> wingmen = new Dictionary<RadarTower, BiPlane>();

        internal static void SyncWingman(RadarTower radar)
        {
            if (!Has("wingman") || radar.myPlane == null) return;
            if (!wingmen.TryGetValue(radar, out BiPlane wing) || wing == null)
            {
                wing = Object.Instantiate(radar.biPlanePrefab, radar.transform.position + new Vector3(50f, 5f, 0f), Quaternion.identity).GetComponent<BiPlane>();
                wingmen[radar] = wing;
            }
            BiPlane lead = radar.myPlane;
            wing.damage = lead.damage; wing.healthDamage = lead.healthDamage; wing.armorDamage = lead.armorDamage; wing.shieldDamage = lead.shieldDamage;
            wing.rps = lead.rps; wing.slowPercent = lead.slowPercent; wing.bleedPercent = lead.bleedPercent;
            wing.burnPercent = lead.burnPercent; wing.poisonPercent = lead.poisonPercent;
            wing.critChance = lead.critChance; wing.stunChance = lead.stunChance;
        }

        internal static void WingmanTarget(RadarTower radar)
        {
            if (wingmen.TryGetValue(radar, out BiPlane wing) && wing != null && wing.target == null && radar.currentTarget != null)
                wing.target = radar.currentTarget;
        }

        internal static void RemoveWingman(RadarTower radar)
        {
            if (wingmen.TryGetValue(radar, out BiPlane wing))
            {
                if (wing != null) Object.Destroy(wing.gameObject);
                wingmen.Remove(radar);
            }
        }

        internal static void ResetWingmen() => wingmen.Clear();

        /// <summary>The Radar tower whose wingman this plane is (null if it is no wingman).</summary>
        internal static RadarTower WingmanOwner(BiPlane plane)
        {
            foreach (var kv in wingmen)
                if (kv.Value == plane) return kv.Key;
            return null;
        }

        /// <summary>The wingman of a Radar tower (null if none).</summary>
        internal static BiPlane WingmanOf(RadarTower radar) => wingmen.TryGetValue(radar, out BiPlane wing) ? wing : null;

        // ----- Fragmentation -----
        internal static void Fragment(MorterShell shell)
        {
            if (!Has("fragmentation")) return;
            Vector3 center = shell.transform.position;
            float radius = Mathf.Max(0.5f, shell.blastRadius);
            for (int i = 0; i < 3; i++)
            {
                float angle = i * 120f + Random.Range(-20f, 20f);
                Vector3 pos = center + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
                Boom(pos, 0.7f);
                foreach (Collider c in Physics.OverlapSphere(pos, radius, shell.layersAffectedByBlast, QueryTriggerInteraction.Collide))
                {
                    Enemy e = c.GetComponent<Enemy>();
                    if (e != null)
                        Combat.SecondaryHit(e, shell.shotBy, shell.damage, shell.healthDamage, shell.armorDamage, shell.shieldDamage,
                                            shell.slowPercent, shell.bleedPercent, shell.burnPercent, shell.poisonPercent);
                }
            }
        }
    }

    /// <summary>Game hooks for build/tower/castle treasures.</summary>
    [HarmonyPatch]
    internal static class BuildTreasurePatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.TakeDamage)), HarmonyPriority(Priority.First)]
        private static void CastleTakeDamagePrefix(ref int damage)
        {
            if (TreasureRunMode.Active && TreasureInventory.Owns("bulwark")) damage = BuildTreasures.AbsorbCastleDamage(damage);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(RadarTower), nameof(RadarTower.SetStats))]
        private static void RadarSetStatsPostfix(RadarTower __instance)
        {
            if (TreasureRunMode.Active) BuildTreasures.SyncWingman(__instance);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(RadarTower), nameof(RadarTower.Update))]
        private static void RadarUpdatePostfix(RadarTower __instance)
        {
            if (TreasureRunMode.Active) BuildTreasures.WingmanTarget(__instance);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(RadarTower), nameof(RadarTower.Demolish))]
        private static void RadarDemolishPrefix(RadarTower __instance) => BuildTreasures.RemoveWingman(__instance);

        [HarmonyPrefix, HarmonyPatch(typeof(MorterShell), nameof(MorterShell.OnHit))]
        private static void MorterShellOnHitPrefix(MorterShell __instance)
        {
            if (TreasureRunMode.Active) BuildTreasures.Fragment(__instance);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Projectile), nameof(Projectile.SetStats))]
        private static void ProjectileSetStatsPostfix(Projectile __instance, TowerType whoShotMe)
        {
            if (!TreasureRunMode.Active || !TreasureInventory.Owns("seeker_rounds")) return;
            if (__instance.GetType() == typeof(Projectile) && (whoShotMe == TowerType.Crossbow || whoShotMe == TowerType.Radar))
                __instance.homing = true;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(TreeUI), nameof(TreeUI.Chop))]
        private static void ChopPostfix(TreeUI __instance)
        {
            if (TreasureRunMode.Active) EconomyTreasures.OnTreeChopped(__instance);
        }
    }
}
