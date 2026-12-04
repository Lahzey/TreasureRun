using System;
using System.Collections;
using System.Linq;
using TreasureRun.Core;
using TreasureRun.Treasures;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// The treasure pass (balance-todo "Treasure pass"): the placeholder treasures and the reworked ones do what their text
    /// says in game. Each is granted on a fresh Ballista, its effect read off the tower (or the castle, mana, gold, monster
    /// speed), and removed again. Also the pool sizes per rarity.
    /// </summary>
    internal sealed class TreasurePassScenario : Scenario
    {
        public override string Name => "treasures";
        public override string Description => "Treasure pass: placeholder and reworked treasures change stats, mana, gold, health and speed as described.";

        private struct Snap
        {
            public int Damage, H, A, S;
            public float Rps, Range, Slow;
        }

        private static Snap Of(Tower t) => new Snap
        {
            Damage = t.damage, H = t.healthDamage, A = t.armorDamage, S = t.shieldDamage, Rps = t.rps, Range = t.range, Slow = t.slowPercent,
        };

        public override IEnumerator Run(ScenarioContext c)
        {
            c.Expect(TreasureRunMode.Active, "Treasure Run is on");
            if (!TreasureRunMode.Active) yield break;
            yield return PoiScenarios.OpenButtons(c);
            if (!DevConsole.GodMode) DevConsole.Execute("god");

            // Pool sizes: enough per rarity for a 4-lane run (about 23 treasures, half of them Common or Uncommon).
            int Pool(Rarity r) => TreasureRegistry.All.Count(d => d.Rarity == r && d.Castle == null && Ascensions.AscensionRegistry.ForTreasure(d) == null);
            c.Expect(Pool(Rarity.Common) >= 18 && Pool(Rarity.Uncommon) >= 12 && Pool(Rarity.Rare) >= 15,
                $"pools: {Pool(Rarity.Common)} Common, {Pool(Rarity.Uncommon)} Uncommon, {Pool(Rarity.Rare)} Rare, {Pool(Rarity.Epic)} Epic, {Pool(Rarity.Legendary)} Legendary");
            c.Expect(TreasureRegistry.Get("four_leaf_clover").Rarity == Rarity.Legendary && TreasureRegistry.Get("prism_of_ascendance").Rarity == Rarity.Legendary,
                "Four-Leaf Clover and Prism of Ascendance are Legendary");

            Vector3? at = c.TrackPoint(6f);
            GameObject go = at != null ? c.BuildNear("CrossbowTower", at.Value, 1f, 3f) : null;
            Tower t = go != null ? go.GetComponent<Tower>() : null;
            c.Expect(t != null, "a Ballista to measure on");
            if (t == null) yield break;

            IEnumerator Check(string id, Func<Snap, Snap, bool> ok, string what)
            {
                TreasureDef def = TreasureRegistry.Get(id);
                if (def == null) { c.Expect(false, $"{id} exists"); yield break; }
                t.SetStats();
                Snap before = Of(t);
                TreasureInventory.Grant(def);
                yield return null;
                t.SetStats();
                Snap after = Of(t);
                c.Expect(ok(before, after), $"{def.Name}: {what} (damage {before.Damage}→{after.Damage}, x{before.H}/{before.A}/{before.S}→x{after.H}/{after.A}/{after.S}, " +
                                            $"{before.Rps:0.###}→{after.Rps:0.###} s/shot, range {before.Range:0.##}→{after.Range:0.##}, slow {before.Slow:0.###}→{after.Slow:0.###})");
                TreasureInventory.Revoke(id);
                def.OnSell?.Invoke();
                StatLayer.Refresh();
                yield return null;
                t.SetStats();
                Snap back = Of(t);
                c.Expect(back.Damage == before.Damage && Mathf.Abs(back.Rps - before.Rps) < 1e-3f && Mathf.Abs(back.Range - before.Range) < 1e-3f
                         && back.H == before.H && back.A == before.A && back.S == before.S,
                    $"{def.Name}: removed again, the tower is back to its stats");
            }

            bool Near(float a, float b, float tol) => Mathf.Abs(a - b) <= tol;
            yield return Check("sharpened_bolts", (b, a) => Near(a.Damage, b.Damage * 1.4f, 1f), "Ballistas deal 40% more damage");
            yield return Check("oiled_gears", (b, a) => Near(a.Rps, b.Rps / 1.18f, 0.01f), "18% faster");
            yield return Check("quickdraw", (b, a) => Near(a.Rps, b.Rps / 1.25f, 0.01f), "25% faster");
            yield return Check("thunderclap", (b, a) => Near(a.Rps, b.Rps / 1.25f, 0.01f), "25% faster");
            yield return Check("spyglass", (b, a) => Near(a.Range, b.Range + 0.75f, 0.01f), "+0.75 range");
            yield return Check("eagle_eye", (b, a) => Near(a.Range, b.Range + 1.75f, 0.01f), "+1.75 range");
            yield return Check("armor_piercers", (b, a) => a.A == b.A + 7, "+7 against armor");
            yield return Check("shieldbreaker", (b, a) => a.S == b.S + 7, "+7 against shields");
            yield return Check("bloodletter", (b, a) => a.H == b.H + 5, "+5 against health");
            yield return Check("tempered_steel", (b, a) => Near(a.Damage, b.Damage * 1.18f, 1f), "18% more damage");
            yield return Check("arsenal", (b, a) => Near(a.Damage, b.Damage * 1.25f, 1f), "25% more damage");
            yield return Check("warlords_banner", (b, a) => Near(a.Damage, b.Damage * 1.15f, 1f) && Near(a.Range, b.Range + 1f, 0.01f), "15% more damage, +1 range");
            yield return Check("overkill", (b, a) => Near(a.Damage, b.Damage * 1.12f, 1f), "12% more damage");
            yield return Check("permafrost", (b, a) => Near(a.Slow, b.Slow + 0.03f, 0.001f), "every hit chills (+0.03 slow)");
            yield return Check("frost_nova", (b, a) => Near(a.Slow, b.Slow + 0.065f, 0.001f), "every hit chills (+0.065 slow)");
            yield return Check("whetstone", (b, a) => a.Damage == b.Damage + 4, "+4 damage");
            yield return Check("keen_eye", (b, a) => true, "taken and removed");

            // Moat: no slow (Time Dilation is the only global slow); more damage near the castle instead.
            TreasureInventory.Grant(TreasureRegistry.Get("moat"));
            c.ExpectNear(Patches.CombatPatches.EnemySpeedMultiplier(), 1f, 0.001f, "Moat: monsters keep their speed");
            {
                Enemy near = c.Dummy(GameHelpers.CastlePosition + new Vector3(2f, 0f, 0f), 100000, 0, 0);
                Enemy far = c.Dummy(GameHelpers.CastlePosition + new Vector3(15f, 0f, 0f), 100000, 0, 0);
                yield return null;
                int n0 = near.health, f0 = far.health;
                near.TakeDamage(TowerType.Crossbow, 100, 1, 1, 1, 0, 0, 0, 0, 0, 0);
                far.TakeDamage(TowerType.Crossbow, 100, 1, 1, 1, 0, 0, 0, 0, 0, 0);
                int dn = n0 - near.health, df = f0 - far.health;
                c.ExpectNear(dn, df * 1.5f, 2f, $"Moat: a monster 2 from the castle takes 50% more ({dn} vs {df} 15 away)");
                UnityEngine.Object.Destroy(near.gameObject); UnityEngine.Object.Destroy(far.gameObject);
            }
            TreasureInventory.Revoke("moat");

            // Prism of Ascendance: every slot of an offer one rarity higher, so no Commons (fourth playtest).
            {
                RunState run = TreasureRunMode.Run;
                int pity0 = run.OffersSinceEpicOrBetter;
                TreasureInventory.Grant(TreasureRegistry.Get(Treasures.Effects.MetaTreasures.PrismId));
                int commons = 0, slots = 0;
                for (int i = 0; i < 20; i++)
                    foreach (TreasureDef d in TreasureDraft.RollOffer(3, GameHelpers.Level)) { slots++; if (d.Rarity == Rarity.Common) commons++; }
                c.Expect(slots == 60 && commons == 0, $"Prism: 20 offers of 3, every slot upgraded: {commons} Commons in {slots} slots");
                TreasureInventory.Revoke(Treasures.Effects.MetaTreasures.PrismId);
                run.OffersSinceEpicOrBetter = pity0;
            }

            // War Chest: 300 + 20 × level gold.
            int gold0 = GameHelpers.Gold, level = GameHelpers.Level;
            TreasureInventory.Grant(TreasureRegistry.Get("war_chest"));
            c.Expect(GameHelpers.Gold - gold0 == 300 + 20 * level, $"War Chest: +{GameHelpers.Gold - gold0} gold (300 + 20 x {level})");
            TreasureInventory.Revoke("war_chest");

            // Iron Gate: +6 maximum health and a heal of 6 (internal units: x10).
            GameManager gm = GameManager.instance;
            int max0 = gm.maxHealth;
            TreasureInventory.Grant(TreasureRegistry.Get("iron_gate"));
            c.Expect(gm.maxHealth == max0 + 60, $"Iron Gate: maximum health {max0 / 10} → {gm.maxHealth / 10}");
            TreasureInventory.Revoke("iron_gate");

            // Mana Well: +60 maximum mana and 6 mana a second during waves.
            ResourceManager rm = ResourceManager.instance;
            int maxMana0 = rm.maxMana;
            TreasureInventory.Grant(TreasureRegistry.Get(Treasures.Effects.PlaceholderTreasures.ManaWell));
            c.Expect(rm.maxMana == maxMana0 + 60, $"Mana Well: maximum mana {maxMana0} → {rm.maxMana}");

            // Field Rations heals 1 at the end of every wave; the Mana Well pays during them.
            float repair0 = SpawnManager.instance.baseRepairChance;
            SpawnManager.instance.baseRepairChance = 0; // the starting kit's castle repair would heal too
            gm.health = Mathf.Max(10, gm.maxHealth - 30);
            gm.SetHealthBar();
            int health0 = gm.health;
            TreasureInventory.Grant(TreasureRegistry.Get("field_rations"));
            int manaGained = 0;
            for (int i = 0; i < 2; i++)
            {
                DevConsole.Execute("wave");
                rm.mana = 0;
                float t0 = Time.time;
                while (Time.time - t0 < 1.5f) yield return null;
                manaGained = Mathf.Max(manaGained, rm.mana);
                yield return PoiScenarios.OpenButtons(c);
            }
            c.Expect(manaGained >= 6, $"Mana Well: {manaGained} mana in 1.5 s of a wave (6 a second)");
            c.Expect(gm.health == health0 + 20, $"Field Rations: healed {(gm.health - health0) / 10.0:0.#} over two waves");
            SpawnManager.instance.baseRepairChance = repair0;
            TreasureInventory.Revoke("field_rations");
            TreasureInventory.Revoke(Treasures.Effects.PlaceholderTreasures.ManaWell);
            TreasureRegistry.Get(Treasures.Effects.PlaceholderTreasures.ManaWell).OnSell?.Invoke();
            c.Expect(rm.maxMana == maxMana0, "Mana Well sold: maximum mana back");
        }
    }
}
