using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TreasureRun.Core;
using TreasureRun.Pois;
using TreasureRun.Treasures;
using TreasureRun.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Blood Ritual (docs/poi-plan.md §10): the 3x3 circle on its section (its nine cells blocked); the rites in order:
    /// mana metered from the bank at the slider's rate during waves only, the gold (refused without enough), a treasure
    /// sacrificed through the window (tabs, ascensions and one-time treasures refused, two clicks), the seal opening; the
    /// pillars lit smallest first; a Ballista built in the centre (the build ghost found past the circle's boxes); kills:
    /// its own killing blows count, fixed POI damage and another Ballista's don't; the last pillar lit; the entombment
    /// (the tower out of play with no refund, its price back down, a frozen statue, spikes); its reach shown on a click;
    /// the Blood Volley's exact fixed hits and their bleed; every other attack firing and hurting a monster (the Crimson
    /// Storm's great strike too); screenshots.
    /// </summary>
    internal sealed class BloodRitualScenario : Scenario
    {
        public override string Name => "poi-blood-ritual";
        public override string Description => "Blood Ritual: the circle, the four rites, kill credit, the entombment, every attack.";
        public override bool Permanent => true;

        private static string F(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        private static void Aim(Vector3 p, float size)
        {
            Vector3 f = Camera.main != null ? Camera.main.transform.forward : Vector3.down;
            if (f.y < -0.1f) p += f * (p.y / -f.y);
            DevConsole.Execute($"zoom {F(size)} {F(p.x)} {F(p.z)}");
        }

        private static readonly HarmonyLib.AccessTools.FieldRef<Enemy, int> bleed = HarmonyLib.AccessTools.FieldRefAccess<Enemy, int>("bleed");

        /// <summary>The open popup's action button label, if it shows one.</summary>
        private static UnityEngine.UI.Text ButtonLabel()
        {
            SimpleUI ui = Object.FindObjectsOfType<SimpleUI>().FirstOrDefault();
            if (ui == null || ui.demolishButton == null || !ui.demolishButton.activeInHierarchy) return null;
            return ui.demolishText ?? ui.demolishButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
        }

        private static string PopupText()
        {
            SimpleUI ui = Object.FindObjectsOfType<SimpleUI>().FirstOrDefault();
            return ui != null && ui.discriptionText != null ? ui.discriptionText.text : "";
        }

        /// <summary>Opens the ritual's popup like a click (a click on an open popup is ignored, so it closes first).</summary>
        private static void ClickRitual(BloodRitual r) => r.DevOpenPopup();

        /// <summary>A point on the path at a distance from the ritual's centre (the waypoint segments, sampled).</summary>
        private static Vector3? PathPoint(Vector3 centre, float min, float max)
        {
            foreach (Waypoint w in Object.FindObjectsOfType<Waypoint>().OrderBy(x => Vector3.Distance(x.transform.position, centre)))
            {
                Waypoint n = w.GetNextWaypoint(false);
                if (n == null || n == w) continue;
                for (int i = 0; i <= 10; i++)
                {
                    Vector3 p = Vector3.Lerp(w.transform.position, n.transform.position, i / 10f);
                    float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(centre.x, centre.z));
                    if (d >= min && d <= max) return p;
                }
            }
            return null;
        }

        /// <summary>Kills every other monster near the ritual, so a test monster is the only target.</summary>
        private static void ClearOthers(BloodRitual r, Enemy keep, float radius = 18f)
        {
            foreach (Enemy e in SpawnManager.instance.currentEnemies.ToArray())
                if (e != null && e != keep && !e.dead && Vector3.Distance(e.transform.position, r.Slot) < radius) e.Die();
        }

        public override IEnumerator Run(ScenarioContext c)
        {
            c.Expect(PoiDirector.Enabled, "Points of Interest are on (Treasure Run)");
            if (!PoiDirector.Enabled) yield break;
            DevConsole.Execute("god");
            DevConsole.Execute("gold 100000");
            if (GameHelpers.Level < 12) DevConsole.Execute("level 12");
            DevConsole.Execute("active UniverseLibCanvas 0");

            // ----- the circle on its section
            var found = new List<BloodRitual>();
            for (int i = 0; i < 3 && found.Count == 0; i++) yield return PoiScenarios.Expand(c, SectionExits.All, PoiRegistry.Get(BloodRitualLogic.Id), found);
            BloodRitual r = found.FirstOrDefault();
            c.Expect(r != null, "a Blood Ritual was placed");
            if (r == null) yield break;
            Time.timeScale = 1f;
            PoiScenarios.CheckSection(c, r);
            Vector2Int g = r.Grid;
            int refused = 0;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    if (c.BuildAt("CrossbowTower", g.x + dx, g.y + dz) == null) refused++;
            c.Expect(refused == 9, $"its nine cells can't be built on before the last rite ({refused} of 9 refused)");
            c.Expect(r.Step == RitualStep.Mana, "it starts at the first rite (mana)");
            Aim(r.Slot + Vector3.up * 0.8f, 3.4f);
            yield return c.Wait(0.3f);
            c.Shot("circle");
            yield return c.Wait(0.3f);

            // ----- 1. mana, metered from the bank at the slider's rate
            ResourceManager rm = ResourceManager.instance;
            rm.maxMana = Mathf.Max(rm.maxMana, 5000);
            rm.mana = 2000;
            r.SetRate(30);
            ClickRitual(r);
            yield return c.Wait(0.2f);
            c.Expect(PopupText().Contains("Infuse") && Object.FindObjectsOfType<SimpleUI>().Any(u => u.GetComponentInChildren<UnityEngine.UI.Slider>(true) != null),
                     "the popup lists the rites and has the mana slider");
            // Between waves: the expansion started one, so end it first.
            DevConsole.Execute("killall");
            // Up to 180 s: a custom wave of many weak monsters streams for up to 150 s.
            for (float t = 0f; t < 180f && SpawnManager.instance.combat; t += 0.2f) { DevConsole.Execute("killall"); yield return c.Wait(0.2f); }
            int idleInfused = r.Mana;
            int idleBank = rm.mana;
            yield return c.Wait(1f);
            c.Expect(!SpawnManager.instance.combat && rm.mana >= idleBank && r.Mana == idleInfused, $"between waves it draws no mana ({r.Mana - idleInfused} infused)");
            yield return PoiScenarios.OpenButtons(c);
            rm.mana = rm.maxMana; // a long wave just now drew the bank down (30/s while it ran)
            rm.SetManaBar();
            DevConsole.Execute("wave");
            yield return c.Wait(0.2f);
            int bankBefore = rm.mana, infusedBefore = r.Mana;
            yield return c.Wait(2f);
            int infused = r.Mana - infusedBefore, drawn = bankBefore - rm.mana;
            c.Expect(infused >= 50 && infused <= 75 && drawn >= infused - 15, $"during a wave, 30/s for 2 s: {infused} mana infused, the bank down {drawn}");
            Aim(r.Slot + Vector3.up * 1f, 3.4f);
            yield return c.Wait(0.2f);
            c.Shot("infusing_popup");
            yield return c.Wait(0.3f);
            r.DevInfuse(BloodRitualLogic.ManaNeeded);
            c.Expect(r.Step == RitualStep.Gold, $"{BloodRitualLogic.ManaNeeded} mana: on to the gold");
            c.Expect(r.PillarLit(0) && !r.PillarLit(3) && BloodRitual.PillarHeight(0) < BloodRitual.PillarHeight(3),
                     $"the first rite lights the smallest pillar ({BloodRitual.PillarHeight(0)} voxels; the last is {BloodRitual.PillarHeight(3)})");
            // The rite's mana only ever leaves the bank by being infused, so the ritual's own count tells: it stays at the
            // goal. (The bank itself may still fall: towers spend mana on their shots during the wave.)
            yield return c.Wait(1f);
            c.Expect(r.Mana == BloodRitualLogic.ManaNeeded, $"it takes no more mana once the rite is done (infused {r.Mana})");

            // ----- 2. gold, refused without enough
            rm.gold = 100;
            r.OfferGold();
            c.Expect(r.Step == RitualStep.Gold && rm.gold == 100, "with 100 gold the offering is refused");
            rm.gold = 5000;
            r.OfferGold();
            c.Expect(r.Step == RitualStep.Sacrifice && rm.gold == 5000 - BloodRitualLogic.GoldNeeded, $"{BloodRitualLogic.GoldNeeded} gold offered");
            yield return c.Wait(0.5f);
            ClickRitual(r);
            yield return c.Wait(0.3f);
            UnityEngine.UI.Text label = ButtonLabel();
            float labelWidth = label != null ? label.preferredWidth * Mathf.Abs(label.transform.lossyScale.x) : 0f;
            var buttonRect = label != null ? label.GetComponentInParent<UnityEngine.UI.Button>()?.transform as RectTransform : null;
            float buttonWidth = buttonRect != null ? buttonRect.rect.width * Mathf.Abs(buttonRect.lossyScale.x) : 0f;
            c.Expect(label != null && label.text.Contains("treasure") && labelWidth > 0f && labelWidth <= buttonWidth * 0.9f,
                     $"the button '{label?.text}' fits its label ({labelWidth:0.00} wide in a button {buttonWidth:0.00} wide, font {label?.fontSize})");
            Aim(r.Slot + Vector3.up * 2.5f, 6f);
            yield return c.Wait(0.2f);
            c.Shot("sacrifice_button");
            UIManager.instance?.SetNewUI(null);
            yield return c.Wait(0.2f);

            // ----- 3. a treasure sacrificed through the window
            TreasureDef gift = TreasureRegistry.All.FirstOrDefault(d => d.Rarity == Rarity.Common && TreasureSale.WhyNot(d) == null && d.OnSell == null);
            TreasureDef fixedOne = TreasureRegistry.All.FirstOrDefault(d => d.NoSale != null);
            if (gift != null) TreasureInventory.Grant(gift);
            if (fixedOne != null && !TreasureInventory.Owns(fixedOne.Id)) TreasureInventory.Grant(fixedOne);
            c.Expect(gift != null, $"a Common treasure to give ({gift?.Name})");
            if (gift == null) yield break;
            int copies = TreasureInventory.CountOf(gift.Id);
            SacrificeUI.Open(r);
            yield return c.Wait(0.3f);
            c.Expect(SacrificeUI.IsOpen && SacrificeUI.Listed().Contains(gift.Id), "the window lists owned treasures");
            SacrificeUI.Tab((int)Rarity.Common);
            c.Expect(SacrificeUI.Listed().All(id => TreasureRegistry.Get(id)?.Rarity == Rarity.Common), "the Common tab lists only Commons");
            SacrificeUI.Tab(-1);
            if (fixedOne != null) c.Expect(!SacrificeUI.Select(fixedOne.Id), $"{fixedOne.Name} can't be given ({fixedOne.NoSale})");
            c.Expect(SacrificeUI.Select(gift.Id), $"{gift.Name} is picked");
            yield return c.Wait(0.2f);
            c.Shot("sacrifice_window");
            yield return c.Wait(0.2f);
            SacrificeUI.Press();
            c.Expect(r.Step == RitualStep.Sacrifice && SacrificeUI.IsOpen, "one click only asks");
            SacrificeUI.Press();
            c.Expect(r.Step == RitualStep.Kills && !SacrificeUI.IsOpen && TreasureInventory.CountOf(gift.Id) == copies - 1,
                     $"the second gives it up ({gift.Name} x{copies} -> x{TreasureInventory.CountOf(gift.Id)})");
            yield return c.Wait(0.5f);
            Aim(r.Slot + Vector3.up * 1f, 3.4f);
            c.Shot("sacrifice");
            yield return c.Wait(1.5f);

            // ----- 4. the centre opens; a Ballista built there through the vanilla build path
            c.Expect(r.CentreOpen, "the seal has sunk: the centre is open");
            BuildButtonUI ballistaButton = Resources.FindObjectsOfTypeAll<BuildButtonUI>()
                .FirstOrDefault(b => b != null && b.gameObject.scene.IsValid() && b.tower != null && b.tower.GetComponent<Tower>()?.towerType == TowerType.Crossbow);
            c.Expect(ballistaButton != null, "the Ballista's build button");
            if (ballistaButton == null) yield break;
            TowerFlyweight fly = ballistaButton.towerFlyweight;
            BuildingManager bm = BuildingManager.instance;
            Camera cam = Camera.main;
            bm.EnterBuildMode(ballistaButton.tower, fly.currentPrice, fly.priceIncrease, ballistaButton.myTowerType);
            int blocked = 0, shown = 0;
            foreach (Vector3 o in new[] { Vector3.zero, new Vector3(0.3f, 0f, 0.3f), new Vector3(-0.3f, 0f, -0.3f), new Vector3(0.3f, 0f, -0.3f), new Vector3(-0.3f, 0f, 0.3f) })
            {
                Ray aim = cam.ScreenPointToRay(cam.WorldToScreenPoint(r.Slot + o));
                bool onCircle = Physics.Raycast(aim, out RaycastHit first, 2000f, bm.buildableMask, QueryTriggerInteraction.Ignore)
                                && first.collider.GetComponentInParent<BloodRitual>() == r;
                if (!onCircle) continue;
                blocked++;
                if (LabPatches.SampleChamber(bm, aim) && bm.currentGhost != null && bm.currentGhost.activeSelf
                    && (bm.currentGhost.transform.position - r.Slot).sqrMagnitude < 0.01f) shown++;
            }
            c.Info($"{blocked} of 5 camera rays to the centre hit the circle's boxes first");
            c.Expect(shown == blocked, $"aimed at the centre past the circle's boxes, the build ghost shows in it ({shown} of {blocked})");
            int copiesBefore = fly.towers.Count;
            bm.DisplayGhost(r.Slot, "");
            bm.Build();
            bm.ExitBuildMode();
            yield return c.Wait(0.3f);
            r.DevScan();
            Tower centre = r.CentreTower;
            c.Expect(centre != null && centre.towerType == TowerType.Crossbow && fly.towers.Count == copiesBefore + 1, "a Ballista stands in the centre, a tower like any other");
            if (centre == null) yield break;
            c.Expect(!r.CentreOpen && c.BuildAt("CrossbowTower", g.x, g.y) == null, "the occupied centre can't be built on");

            // ----- kills: its own killing blows count; fixed POI damage and another Ballista's don't
            yield return PoiScenarios.OpenButtons(c);
            DevConsole.Execute("wave");
            yield return c.Wait(0.3f);
            int k0 = r.Kills;
            Vector3? near = PathPoint(r.Slot, 2f, Mathf.Max(2.5f, centre.range - 1f));
            c.Expect(near.HasValue, "a path point in the Ballista's reach");
            if (!near.HasValue) yield break;
            Enemy byPoi = c.Dummy(near.Value, 50);
            // The wave's own monsters go first (no credit), or the centre Ballista may slay one meanwhile.
            ClearOthers(r, byPoi);
            k0 = r.Kills;
            Combat.FixedHit(byPoi, 100, 10, 10, 10);
            yield return c.Wait(0.1f);
            c.Expect(r.Kills == k0, $"a monster slain by fixed POI damage doesn't count ({r.Kills - k0})");
            Enemy prey = c.Dummy(near.Value, 30);
            ClearOthers(r, prey);
            k0 = r.Kills;
            for (float t = 0f; t < 8f && r.Kills == k0; t += 0.2f) { ClearOthers(r, prey); yield return c.Wait(0.2f); }
            c.Expect(r.Kills == k0 + 1 && !Combat.IsAlive(prey), $"the Ballista's own killing blow counts (+{r.Kills - k0})");
            // Another Ballista far from the centre, a monster in its reach only.
            int k1 = r.Kills;
            Vector3? far = PathPoint(r.Slot, centre.range + 4f, centre.range + 12f);
            Tower other = far.HasValue ? c.BuildNear("CrossbowTower", far.Value, 1f, 3f)?.GetComponent<Tower>() : null;
            if (other != null)
            {
                Enemy theirs = c.Dummy(far.Value, 30);
                // Every other monster is taken out meanwhile (killed without a tower: no credit), so the far Ballista shoots
                // the dummy and the centre one has nothing to kill.
                k1 = r.Kills;
                for (float t = 0f; t < 8f && Combat.IsAlive(theirs); t += 0.2f) { ClearOthers(r, theirs, 1000f); k1 = r.Kills; yield return c.Wait(0.2f); }
                c.Expect(!Combat.IsAlive(theirs) && r.Kills == k1, $"another Ballista's kill doesn't count ({r.Kills - k1})");
            }
            else c.Info("no room for a second Ballista away from the circle: skipped");
            ClickRitual(r);
            yield return c.Wait(0.2f);
            c.Expect(PopupText().Contains($"{r.Kills}/{BloodRitualLogic.KillsNeeded}"), "the popup counts the killing blows");
            Aim(r.Slot + Vector3.up * 1f, 3.4f);
            yield return c.Wait(0.2f);
            c.Shot("kills_popup");
            yield return c.Wait(0.2f);

            // ----- the entombment (between waves: no kill gold muddles the refund check)
            UIManager.instance?.SetNewUI(null);
            yield return PoiScenarios.OpenButtons(c);
            int price = fly.currentPrice, count = fly.towers.Count, gold = rm.gold;
            r.DevKills(BloodRitualLogic.KillsNeeded);
            c.Expect(r.PillarLit(3), "the last killing blow lights the fourth pillar");
            yield return c.Wait(1.1f);
            Aim(r.Slot + Vector3.up * 1f, 3f);
            c.Shot("entombing");
            for (float t = 0f; t < 6f && !r.Complete || r.Entombing; t += 0.2f) yield return c.Wait(0.2f);
            yield return c.Wait(0.8f);
            c.Expect(r.Complete && r.Attack == BloodAttack.Lance && r.Weapon != null, "the Ballista is entombed: the circle is the Blood Volley");
            c.Expect(Enumerable.Range(0, 4).All(r.PillarLit), "all four pillars stay lit");
            c.Expect(centre == null && fly.towers.Count == count - 1 && fly.currentPrice == price - fly.priceIncrease,
                     $"the Ballista left play: it no longer counts for the price ({price}g -> {fly.currentPrice}g)");
            c.Expect(rm.gold == gold, $"and paid nothing back ({rm.gold - gold}g)");
            c.Expect(r.GetComponentsInChildren<Transform>(true).Any(t => t.name == "TR_EntombedTower"), "its frozen statue stands in the spikes");
            c.Expect(c.BuildAt("CrossbowTower", g.x, g.y) == null, "the centre is blocked again");
            Aim(r.Slot + Vector3.up * 1f, 3f);
            yield return c.Wait(0.2f);
            c.Shot("entombed");
            yield return c.Wait(0.2f);
            Aim(r.Slot + Vector3.up * 1f, 1.8f);
            yield return c.Wait(0.2f);
            c.Shot("entombed_close");
            yield return c.Wait(0.2f);

            // ----- the Blood Volley: fixed hits (health only: damage x10; only the monster's own fortify lowers them), on a
            // monster immune to bleed; then its bleed on one that isn't
            Vector3? lanePoint = PathPoint(r.Slot, 2f, 5.5f);
            Enemy target = lanePoint.HasValue ? c.Dummy(lanePoint.Value, 10000000) : null;
            if (target != null) target.bleedImmune = true;
            DevConsole.Execute("wave");
            int wave = Mathf.Max(1, GameHelpers.Level);
            int hit = Waves.CustomWaves.Scaled(BloodRitualLogic.Damage(BloodAttack.Lance, wave), wave) * BloodRitualLogic.Def(BloodAttack.Lance).Health;
            ClearOthers(r, target);
            float hits0 = r.Record.Get("hits");
            for (float t = 0f; t < 6f && r.Record.Get("hits") < hits0 + 2; t += 0.1f) { ClearOthers(r, target); yield return c.Wait(0.1f); }
            int lost = target != null ? 10000000 - target.health : 0;
            int n = Mathf.RoundToInt(r.Record.Get("hits") - hits0);
            c.Expect(target != null && n > 0 && lost <= n * hit && lost >= n * hit * 0.7f && lost % 10 == 0,
                     $"Blood Volley hits are fixed: {lost} lost in {n} hits of {hit} (wave {wave}, fortify aside)");
            if (target != null) Object.Destroy(target.gameObject);
            Enemy bleeder = lanePoint.HasValue ? c.Dummy(lanePoint.Value, 10000000) : null;
            ClearOthers(r, bleeder);
            for (float t = 0f; t < 4f && bleeder != null && bleeder.health == 10000000; t += 0.05f) { ClearOthers(r, bleeder); yield return c.Wait(0.05f); }
            int firstLoss = bleeder != null ? 10000000 - bleeder.health : 0;
            int stacks = bleeder != null ? bleed(bleeder) : 0;
            c.Expect(bleeder != null && firstLoss > 0 && stacks >= BloodRitualLogic.BleedOf(firstLoss) * 0.6f,
                     $"every hit bleeds for half its damage: {stacks} bleed after {firstLoss} damage");
            if (bleeder != null) Object.Destroy(bleeder.gameObject);
            ClickRitual(r);
            yield return c.Wait(0.2f);
            c.Expect(PopupText().Contains("entombed Ballista") && PopupText().Contains(Waves.CustomWaves.Scaled(BloodRitualLogic.Damage(BloodAttack.Lance, wave), wave).ToString()), "the popup names its attack and hit");
            c.Expect(r.GetComponentsInChildren<LineRenderer>(true).Any(l => l.name == "TR_RitualReach" && l.enabled), "clicked, it shows its reach");
            Aim(r.Slot + Vector3.up * 1.2f, 3.4f);
            yield return c.Wait(0.2f);
            c.Shot("tower_popup");
            UIManager.instance?.SetNewUI(null);
            yield return c.Wait(0.3f);
            c.Expect(!r.GetComponentsInChildren<LineRenderer>(true).Any(l => l.name == "TR_RitualReach" && l.enabled), "closed, its reach is hidden again");

            // ----- every attack: it fires and hurts a monster walking past; a screenshot once its effect is in the air
            var shotDelay = new Dictionary<BloodAttack, float>
            {
                [BloodAttack.Lance] = 0.3f, [BloodAttack.Comet] = 1.05f, [BloodAttack.Storm] = 1.02f, [BloodAttack.Hail] = 0.6f, [BloodAttack.Boil] = 0.4f,
                [BloodAttack.Rot] = 1.1f, [BloodAttack.Saws] = 0.6f, [BloodAttack.Thorns] = 0.8f, [BloodAttack.Feast] = 0.35f, [BloodAttack.Boulder] = 0.9f,
                [BloodAttack.Blade] = 0.3f, [BloodAttack.Moon] = 0.04f, [BloodAttack.Ravens] = 0.9f, [BloodAttack.Ray] = 1.2f,
            };
            foreach (BloodAttackDef d in BloodRitualLogic.Defs)
            {
                BloodWeapon w = r.DevWeapon(d.Attack);
                Vector3? at = PathPoint(r.Slot, 2f, Mathf.Min((float)d.Range - 0.5f, 4.5f));
                Enemy e = at.HasValue ? c.Dummy(at.Value, 10000000, 0, 0, 0.6f) : null;
                if (!SpawnManager.instance.combat) DevConsole.Execute("wave");
                ClearOthers(r, e);
                Aim(r.Slot + Vector3.up * 0.8f, 3.8f);
                float h0 = r.Record.Get("hits");
                float firedAt = -1f;
                bool shot = false;
                for (float t = 0f; t < 9f; t += 0.02f)
                {
                    ClearOthers(r, e);
                    yield return null;
                    t += Time.deltaTime - 0.02f;
                    if (firedAt < 0f && w.Attacks > 0) firedAt = t;
                    if (!shot && firedAt >= 0f && t >= firedAt + shotDelay[d.Attack])
                    {
                        c.Shot("attack_" + d.Attack.ToString().ToLowerInvariant());
                        shot = true;
                        yield return c.Wait(0.3f);
                        t += 0.3f;
                    }
                    // A second part: wait for it too (the Crimson Storm's great strike, the Blood Judgement's bolt, the
                    // Blood Moon's mega beam on its fifth shot).
                    float settle = d.Second != null ? 2.5f : 1.2f;
                    bool secondDone = !(w is MoonWeapon moon) || moon.Megas > 0;
                    if (shot && secondDone && e != null && e.health < 10000000 && t > firedAt + settle) break;
                }
                int took = e != null ? 10000000 - e.health : 0;
                c.Expect(w.Attacks > 0 && took > 0, $"{d.Name}: {w.Attacks} attacks, the monster lost {took} ({r.Record.Get("hits") - h0:0} hits)");
                if (d.Second != null)
                {
                    int strike = Waves.CustomWaves.Scaled(BloodRitualLogic.Damage(d.Second, Mathf.Max(1, GameHelpers.Level)), Mathf.Max(1, GameHelpers.Level)) * d.Second.Health;
                    c.Expect(took >= strike * 0.9f && (!(w is MoonWeapon m) || m.Megas > 0),
                             $"{d.Name}: the {d.SecondName ?? "second part"} landed ({took} lost, one is {strike})");
                }
                if (e != null) Object.Destroy(e.gameObject);
                yield return c.Wait(0.3f);
            }
            r.DevWeapon(BloodAttack.Lance);
            DevConsole.Execute("killall");
        }
    }
}
