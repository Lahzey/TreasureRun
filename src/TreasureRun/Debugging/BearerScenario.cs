using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TreasureRun.Cards;
using TreasureRun.Core;
using TreasureRun.UI;
using TreasureRun.Waves;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// The bearer waves' unique monsters (docs/custom-waves-plan.md §20): each spawned on the track with its stats for the
    /// wave, our model in place of the host's art, the real chest (its mesh, the prefab's size) or the blueprint carried;
    /// the turtle's shell (hits lose 6 base damage, damage over time doesn't), the thief's stun when his shield breaks, the
    /// troll's regeneration; on death the drop falls off and becomes the real treasure chest (or the blueprint pickup, whose
    /// choice is unlocks only, with no treasure slots; with none left it says so). Screenshots of each walking, falling, landed.
    /// </summary>
    internal sealed class BearerScenario : Scenario
    {
        public override string Name => "bearers";
        public override string Description => "Bearer monsters: models, carried chest/blueprint, shell, stun, regen, the drop falling and landing, the blueprint's unlock choice.";
        public override bool Permanent => true;

        private static string F(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        private static void Aim(Vector3 p, float size)
        {
            Vector3 f = Camera.main != null ? Camera.main.transform.forward : Vector3.down;
            if (f.y < -0.1f) p += f * (p.y / -f.y);
            DevConsole.Execute($"zoom {F(size)} {F(p.x)} {F(p.z)}");
        }

        private static IEnumerator Slow(ScenarioContext c, string shot)
        {
            float before = Time.timeScale;
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(0.25f);
            c.Shot(shot);
            yield return new WaitForSecondsRealtime(0.1f);
            Time.timeScale = before;
        }

        private static int Hp(Enemy e) => Mathf.Max(0, e.health) + e.armor + e.shield;

        public override IEnumerator Run(ScenarioContext c)
        {
            DevConsole.Execute("god");
            DevConsole.Execute("active UniverseLibCanvas 0");
            Time.timeScale = 1f;
            // A track to walk on: a few tiles away from the castle.
            for (int i = 0; i < 3; i++)
            {
                yield return PoiScenarios.OpenButtons(c);
                TileSpawnLocation far = PoiScenarios.FarMarker();
                if (far == null) break;
                far.SpawnTile();
                yield return c.Wait(0.5f);
            }
            yield return PoiScenarios.OpenButtons(c);
            Waypoint start = SpawnManager.instance.spawnPoints.Where(p => p != null).OrderByDescending(p => p.distanceFromEnd).FirstOrDefault();
            c.Expect(start != null, "a spawn point to start from");
            if (start == null) yield break;
            // Leftover drops from earlier scenarios would be mistaken for these.
            foreach (BlueprintPickup old in BlueprintPickup.All.ToList()) if (old != null) Object.Destroy(old.gameObject);
            foreach (TreasureChest old in Object.FindObjectsOfType<TreasureChest>()) Object.Destroy(old.gameObject);
            yield return null;
            GameObject chestPrefab = SpawnManager.instance.treasureChest;
            Mesh chestMesh = chestPrefab.GetComponentInChildren<MeshFilter>(true)?.sharedMesh;

            foreach (BearerLogic.Def d in BearerLogic.All)
            {
                string k = d.Kind.ToString();
                Enemy e = BearerCreature.Spawn(d, start);
                c.Expect(e != null, $"{d.Name}: spawned");
                if (e == null) continue;
                c.Track(e.gameObject);
                BearerCreature b = e.GetComponent<BearerCreature>();
                double f = CustomWaves.StatFactorNow;
                c.ExpectNear(Hp(e), (float)(d.Total * f), (float)(d.Total * f * 0.02 + 3),
                    $"{d.Name}: {e.health} health, {e.armor} armor, {e.shield} shield (×{f:0.##} of {d.Health}/{d.Armor}/{d.Shield})");
                c.Expect(Mathf.Abs(e.baseSpeed - d.Speed) < 0.01f && Combat.IsMiniBoss(e) && e.deathObjectSpawn == null,
                         $"{d.Name}: speed {F(e.baseSpeed)}, a mini-boss, no vanilla death object (its drop falls off the model)");
                c.Expect(b != null && b.Rig != null && b.Drop != null, $"{d.Name}: our model with its {(d.Drop == BearerDrop.Blueprint ? "blueprint" : "chest")}");
                if (b == null || b.Drop == null) continue;
                if (d.Drop == BearerDrop.Chest)
                {
                    Transform copy = b.Drop.childCount > 0 ? b.Drop.GetChild(0) : null;
                    Mesh carried = copy != null ? copy.GetComponentInChildren<MeshFilter>(true)?.sharedMesh : null;
                    c.Expect(carried != null && carried == chestMesh, $"{d.Name}: it carries the real chest's mesh");
                    if (copy != null)
                        c.ExpectNear(copy.lossyScale.x, chestPrefab.transform.localScale.x, 0.001f, $"{d.Name}: at the chest prefab's own size ({F(copy.lossyScale.x)})");
                    c.Expect(copy != null && copy.GetComponentsInChildren<Collider>(true).Length == 0 && copy.GetComponentInChildren<TreasureChest>(true) == null,
                             $"{d.Name}: the carried chest is only a look (no collider, nothing to click)");
                }
                // Walking: let it go a little, then a close-up.
                yield return c.Wait(1.2f);
                Aim(e.transform.position + Vector3.up * 0.4f, d.Kind == BearerKind.Architect ? 1.6f : 2.4f);
                yield return Slow(c, $"{k}_walk");

                switch (d.Kind)
                {
                    case BearerKind.TreasureTurtle:
                    {
                        int before = e.armor;
                        e.TakeDamage(TowerType.Crossbow, 20, 1, 1, 1, 0f, 0f, 0f, 0f, 0f, 0f);
                        c.Expect(before - e.armor == 20 - BearerLogic.TurtleShell, $"the shell takes {BearerLogic.TurtleShell} off a hit of 20: {before - e.armor} armor lost");
                        before = e.armor;
                        e.TakeDamage(TowerType.Crossbow, 3, 1, 1, 1, 0f, 0f, 0f, 0f, 0f, 0f);
                        c.Expect(before - e.armor == 1, $"a hit of 3 still does 1 ({before - e.armor})");
                        before = e.armor;
                        e.TakeDamage(TowerType.DOT, -999, 5, 5, 5, 0f, 0f, 0f, 0f, 0f, 0f);
                        c.Expect(before - e.armor == 5, $"damage over time goes through the shell untouched ({before - e.armor} of 5)");
                        break;
                    }
                    case BearerKind.ArcaneThief:
                    {
                        c.Expect(!b.StunUsed && e.shield > 0, "the thief starts shielded, not stunned");
                        Combat.FixedTrue(e, e.shield);
                        c.Expect(e.shield == 0 && b.StunUsed && e.freezeTime > BearerLogic.ThiefStunSeconds - 0.3f,
                                 $"his shield breaks: stunned for {F(e.freezeTime)} s");
                        Vector3 p = e.transform.position;
                        yield return c.Wait(1f);
                        c.Expect(Vector3.Distance(p, e.transform.position) < 0.05f, "he stands still while stunned");
                        Aim(e.transform.position + Vector3.up * 0.5f, 2.4f);
                        yield return Slow(c, "ArcaneThief_stunned");
                        yield return c.Wait(BearerLogic.ThiefStunSeconds);
                        p = e.transform.position;
                        yield return c.Wait(0.5f);
                        c.Expect(Vector3.Distance(p, e.transform.position) > 0.3f, "then runs on (fast)");
                        break;
                    }
                    case BearerKind.TreasureTroll:
                    {
                        Combat.FixedTrue(e, e.health / 3);
                        int hurt = e.health;
                        yield return c.Wait(2.1f);
                        c.Expect(e.health > hurt, $"it regenerates ({hurt} → {e.health}, {e.healthRegen}/s)");
                        break;
                    }
                }

                // Death: the drop falls off and lands.
                Vector3 at = e.transform.position;
                Aim(at + Vector3.up * 0.3f, 2.6f);
                yield return null;
                Combat.FixedTrue(e, Hp(e) + 10);
                yield return c.Wait(0.25f);
                c.Expect(FallingDrop.Active.Count == 1, $"{d.Name}: its drop is falling");
                yield return Slow(c, $"{k}_falling");
                yield return c.Wait(1.2f);
                c.Expect(FallingDrop.Active.Count == 0 && Object.FindObjectsOfType<Transform>().All(t => t.name != "TR_CarriedChest"), $"{d.Name}: the drop landed (no copy left)");
                if (d.Drop == BearerDrop.Chest)
                {
                    TreasureChest chest = Object.FindObjectsOfType<TreasureChest>().OrderBy(t => Vector3.Distance(t.transform.position, at)).FirstOrDefault();
                    c.Expect(chest != null && Vector3.Distance(chest.transform.position, at) < 1.5f, $"{d.Name}: a real treasure chest where it fell");
                    if (chest != null)
                    {
                        c.ExpectNear(chest.transform.localScale.x, chestPrefab.transform.localScale.x, 0.001f, "at the chest's own size");
                        c.ExpectNear(chest.transform.position.y, at.y, 0.02f, "standing on the ground");
                        Aim(chest.transform.position + Vector3.up * 0.3f, 2f);
                        yield return Slow(c, $"{k}_landed");
                        Object.Destroy(chest.gameObject);
                    }
                }
                else yield return Blueprint(c, at);
            }
            Time.timeScale = 1f;
        }

        private static IEnumerator Blueprint(ScenarioContext c, Vector3 at)
        {
            BlueprintPickup bp = BlueprintPickup.All.FirstOrDefault(x => x != null);
            c.Expect(bp != null && Vector3.Distance(bp.transform.position, at) < 1.2f, "the blueprint lies where the architect fell");
            if (bp == null) yield break;
            c.Expect(bp.GetComponent<Collider>() != null && bp.gameObject.layer == SpawnManager.instance.treasureChest.layer, "clickable like a chest");
            Aim(bp.transform.position + Vector3.up * 0.2f, 1.6f);
            yield return Slow(c, "Architect_landed");
            CardManager cm = CardManager.instance;
            int unlocks = BlueprintOffer.Unlocks(cm).Count;
            c.Info($"{unlocks} unlocks to choose from");
            c.Expect(bp.transform.Find("TR_BlueprintSparkles") != null, "it sparkles like a chest");
            bp.SpawnUI();
            yield return c.Wait(0.2f);
            TreasureUI popup = Object.FindObjectsOfType<TreasureUI>().FirstOrDefault(u => u.myChest == bp.gameObject);
            c.Expect(popup != null && popup.GetComponentsInChildren<UnityEngine.UI.Text>(true).Any(t => t.text == BlueprintPickup.Title),
                     "a click shows the chest's popup, titled for the blueprint");
            if (popup != null) popup.Open(); else bp.Use();
            yield return c.Wait(0.3f);
            int shown = Mathf.Min(Mathf.Max(1, cm.baseCardDraw), unlocks);
            c.Expect(cm.drawingCards, "it opens a card choice");
            bool allUnlocks = true, noTreasures = true;
            for (int i = 0; i < shown; i++)
            {
                allUnlocks &= CardRules.IsUnlock(cm.cards[i]);
                noTreasures &= LevelUpTreasureSlots.Get(i) == null;
            }
            c.Expect(allUnlocks, $"all {shown} cards are tower or building unlocks: " + string.Join(", ", Enumerable.Range(0, shown).Select(i => CardPool.TitleOf(cm.cards[i]))));
            c.Expect(noTreasures, "no slot became a treasure");
            c.Shot("Architect_choice");
            yield return c.Wait(0.2f);
            UpgradeCard picked = cm.cards[0];
            cm.ActivateCard(0);
            yield return c.Wait(0.3f);
            c.Expect(!cm.drawingCards && !cm.availableCards.Contains(picked), $"picked {CardPool.TitleOf(picked)}");
            c.Expect(BlueprintPickup.All.Count(x => x != null) == 0, "the blueprint is used up");

            // With nothing left to unlock: it says so and is used up.
            List<UpgradeCard> pool = cm.availableCards;
            cm.availableCards = pool.Where(x => !CardRules.IsUnlock(x)).ToList();
            bool used = BlueprintOffer.Open(at);
            c.Expect(used && !cm.drawingCards, "with every tower unlocked: a message, no choice, used up");
            cm.availableCards = pool;
        }
    }
}
