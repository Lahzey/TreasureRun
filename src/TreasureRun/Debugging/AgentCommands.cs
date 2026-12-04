using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HarmonyLib;
using TreasureRun.Core;
using TreasureRun.Recording;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Commands for an AI player (docs/agent-guide.md): everything a run needs between waves, as plain text through the
    /// dev console (console/in.txt → out.txt; tools/agent/game.py wraps it). <c>agent look</c> shows the whole state,
    /// <c>agent map</c> the board, <c>agent spots</c> the best cells for a tower; the actions pay like a player does.
    /// </summary>
    internal static class AgentCommands
    {
        private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        public static void Register()
        {
            DevConsole.Add("agent", "agent look | status | map [pad] | spots <tower> [n] | expand <i> (or game.py play <i>) | build <name> <x> <z> | level <x> <z> <health|armor|shield> | " +
                                    "priority <x> <z> <p1> <p2> <p3> | pick <slot> | chests | trap <0-15> | buy <slot> | speed <x>",
                "Commands for an AI player (docs/agent-guide.md).", true, Run);
        }

        private static void Run(string[] a)
        {
            string sub = a.Length > 0 ? a[0].ToLowerInvariant() : "look";
            string Arg(int i, string d = "") => a.Length > i ? a[i] : d;
            switch (sub)
            {
                case "look": DevConsole.Print(Look()); break;
                case "status": DevConsole.Print(Status()); break;
                case "map": DevConsole.Print(MapText(int.Parse(Arg(1, "3")))); break;
                case "spots": DevConsole.Print(Spots(Arg(1), int.Parse(Arg(2, "8")))); break;
                case "build": DevConsole.Print(Build(Arg(1), int.Parse(Arg(2, "0")), int.Parse(Arg(3, "0")))); break;
                case "level": DevConsole.Print(Level(int.Parse(Arg(1, "0")), int.Parse(Arg(2, "0")), Arg(3, "health"))); break;
                case "priority": DevConsole.Print(Priority(int.Parse(Arg(1, "0")), int.Parse(Arg(2, "0")), a.Skip(3).ToArray())); break;
                case "pick": DevConsole.Print(Pick(int.Parse(Arg(1, "0")))); break;
                case "chests": DevConsole.Print(Chests()); break;
                case "expand": DevConsole.Print(Expand(int.Parse(Arg(1, "0")))); break;
                case "trap": DevConsole.Print(Trap(int.Parse(Arg(1, "0")))); break;
                case "buy": DevConsole.Print(Buy(int.Parse(Arg(1, "0")))); break;
                case "speed": Time.timeScale = float.Parse(Arg(1, "1"), Ci); DevConsole.Print($"speed {Time.timeScale}"); break;
                default: DevConsole.Print("unknown agent command: " + sub); break;
            }
        }

        // ------------------------------------------------------------------ reading the game

        public static string Status()
        {
            GameManager gm = GameManager.instance;
            SpawnManager sm = SpawnManager.instance;
            int enemies = sm.currentEnemies.Count(e => e != null);
            bool busy = sm.combat || sm.enemiesLeftToSpawn || enemies > 0;
            string ui = CardManager.instance.drawingCards ? "card draw" : TreasureOfferUI.IsShowing ? "treasure offer" : "none";
            WaveWatch.Outcome o = busy ? WaveWatch.Current : WaveWatch.Last;
            return $"status: wave {sm.level}, {(busy ? "FIGHTING" : "BETWEEN WAVES")}, enemies {enemies}, castle {gm.health / 10}/{gm.maxHealth / 10}, " +
                   $"gold {ResourceManager.instance.gold}, gameover {gm.gameOver}, open ui {ui}, chests {UnityEngine.Object.FindObjectsOfType<TreasureChest>().Length}, blueprints {Waves.BlueprintPickup.All.Count(b => b != null)}" +
                   (o != null ? $", deepest monster {o.Depth:P0}, leaks {o.Leaks}" : "");
        }

        private static string Look()
        {
            var sb = new StringBuilder();
            GameManager gm = GameManager.instance;
            SpawnManager sm = SpawnManager.instance;
            ResourceManager rm = ResourceManager.instance;
            sb.AppendLine(Status());
            if (WaveWatch.Last != null) sb.AppendLine("last " + WaveWatch.Last);
            Waves.ResolvedWave cur = Waves.CustomWaves.Resolve(sm.level), nxt = Waves.CustomWaves.Resolve(sm.level + 1);
            if (cur != null && nxt != null && cur.Toughness > 0)
                sb.AppendLine($"the next wave is {nxt.Toughness / cur.Toughness:0.00}x as tough as the last (all its monsters' health, armor and shield)");
            sb.AppendLine($"mana {ManaNow(rm)}/{rm.maxMana}, income {ManaSupply(rm):0.#}/s during waves, towers' demand {ManaDemand():0.#}/s");
            if (TreasureRunMode.Active) sb.AppendLine("treasures: " + string.Join(", ", TreasureRunMode.Run.OwnedTreasures.Select(Treasures.TreasureRegistry.Get).Where(d => d != null).Select(d => d.Name)));

            // The wave to come (or running).
            Waves.ResolvedWave r = Waves.CustomWaves.Resolve(sm.combat ? sm.level : sm.level + 1);
            if (r != null) sb.AppendLine("== " + Waves.CustomWaves.Describe(r, next: !sm.combat, rich: false).Trim().Replace("\n", "\n   "));

            // Open choices.
            CardManager cm = CardManager.instance;
            if (TreasureOfferUI.IsShowing)
            {
                sb.AppendLine("== TREASURE OFFER (agent pick <slot>):");
                var offer = TreasureOfferUI.CurrentOffer;
                for (int i = 0; i < offer.Count; i++) sb.AppendLine($"   {i}: {TreasureLine(offer[i])}");
            }
            else if (cm.drawingCards)
            {
                sb.AppendLine("== LEVEL-UP (agent pick <slot>):");
                int n = cm.cardHolders.Count(h => h != null && h.activeSelf);
                for (int i = 0; i < n; i++)
                {
                    Treasures.TreasureDef t = LevelUpTreasureSlots.Get(i);
                    sb.AppendLine(t != null ? $"   {i}: TREASURE {TreasureLine(t)}" : $"   {i}: CARD {cm.cards[i]?.title} - {Clean(cm.cards[i]?.description)}");
                }
            }

            // What can be built.
            sb.AppendLine("== BUILDABLE: " + string.Join(", ", Buttons().Select(b => $"{Name(b.tower)} {b.towerFlyweight.currentPrice}g")));

            // Towers.
            Tower[] towers = UnityEngine.Object.FindObjectsOfType<Tower>().Where(t => t != null).OrderBy(t => t.towerType.ToString()).ToArray();
            sb.AppendLine($"== TOWERS ({towers.Length}):");
            foreach (Tower t in towers)
            {
                Vector3 p = t.transform.position;
                Ascensions.AscendedTower at = t.GetComponent<Ascensions.AscendedTower>();
                string asc = at != null && at.Def != null ? " ascended: " + at.Def.Name : "";
                sb.AppendLine($"   {Name(t.gameObject)} @{Mathf.RoundToInt(p.x)},{Mathf.RoundToInt(p.z)} h{HeightOf(p.y)} lv{t.level} dmg {t.damage} x{t.healthDamage}/{t.armorDamage}/{t.shieldDamage} " +
                              $"range {t.range:0.#} priorities {string.Join(">", t.priorities.Take(3))}{asc}");
            }
            // Buildings and map objects.
            var buildings = new List<string>();
            foreach (ManaSiphon s in UnityEngine.Object.FindObjectsOfType<ManaSiphon>()) buildings.Add("Mana Siphon " + At(s.transform.position));
            foreach (ManaBank s in UnityEngine.Object.FindObjectsOfType<ManaBank>()) buildings.Add("Mana Bank " + At(s.transform.position));
            foreach (HauntedHouse s in UnityEngine.Object.FindObjectsOfType<HauntedHouse>()) buildings.Add("Haunted House " + At(s.transform.position));
            if (buildings.Count > 0) sb.AppendLine("== BUILDINGS: " + string.Join(", ", buildings));
            BotMap map = BotMap.Build();
            sb.AppendLine("== HOUSES (a tower on a free side at the same height defends it; gift each wave = (wave+1) x defenders): " +
                          string.Join(", ", sm.houses.Where(h => h != null).Select(h => $"{At(h.transform.position)} defenders {BotMap.DefendersOf(h)} free sides {Cells(map.FreeSides(h.transform.position))}")));
            var crystals = UnityEngine.Object.FindObjectsOfType<ManaCrystal>().Select(c => $"{At(c.transform.position)} free sides {Cells(map.FreeSides(c.transform.position))}").ToList();
            if (crystals.Count > 0) sb.AppendLine("== MANA CRYSTALS (a Mana Siphon on a free side gathers 1 mana/s): " + string.Join(", ", crystals));
            int graves = UnityEngine.Object.FindObjectsOfType<Grave>().Length;
            if (graves > 0) sb.AppendLine($"== GRAVES: {graves} (a Haunted House beside graves earns from each)");

            // Points of interest.
            foreach (Pois.PoiSite site in UnityEngine.Object.FindObjectsOfType<Pois.PoiSite>())
                sb.AppendLine($"== POI {site.Def?.Name} {At(site.Center)}: {Clean(site.Status)}");
            foreach (Pois.Merchant m in UnityEngine.Object.FindObjectsOfType<Pois.Merchant>().Where(m => !m.Closed))
                for (int i = 0; i < m.Stock.Count; i++)
                    if (m.Stock[i] != null)
                        sb.AppendLine($"   merchant slot {i}: {TreasureLine(m.Stock[i])} {m.PriceOf(i)}g{(m.Bought(i) ? " SOLD" : m.Blocked(i) != null ? " (" + m.Blocked(i) + ")" : "")}");

            // Where the map can grow.
            sb.AppendLine("== EXPAND BUTTONS (agent expand <i> places a tile there and starts the next wave):");
            var spots = ExpandSpots();
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                var omen = Pois.PoiDirector.OmenAt(s.posX, s.posY);
                sb.AppendLine($"   {i}: {At(s.transform.position)} lane length {RouteLength(s.transform.position):0} {(omen != null ? "omen: " + omen.Id + (omen.Id == Pois.LizardNestLogic.Id ? " (DANGER: lizards join that wave and keep hatching)" : "") : "")}");
            }
            sb.AppendLine("lanes (entrance -> castle, length): " + string.Join(", ", sm.spawnPoints.Where(p => p != null).Select(p => $"{At(p.transform.position)} {RouteLength(p.transform.position):0}")));
            return sb.ToString().TrimEnd();
        }

        private static string TreasureLine(Treasures.TreasureDef t)
        {
            Ascensions.AscensionDef asc = Ascensions.AscensionRegistry.ForTreasure(t);
            return $"{t.Name} [{t.Rarity}{(asc != null ? ", ascension of " + asc.Target : "")}] - {Clean(t.Description)}";
        }

        private static string Clean(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "").Replace("\n", " ").Trim();

        private static string At(Vector3 p) => $"@{Mathf.RoundToInt(p.x)},{Mathf.RoundToInt(p.z)}";

        private static string Cells(IEnumerable<Vector2Int> cs)
        {
            var l = cs.ToList();
            return l.Count == 0 ? "none" : string.Join(" ", l.Select(c => $"{c.x},{c.y}"));
        }

        private static int HeightOf(float y) => Mathf.RoundToInt(y * 3f);

        private static string Name(GameObject prefab)
        {
            Tower t = prefab.GetComponent<Tower>();
            if (t != null) return t.towerType == TowerType.Crossbow ? "Ballista" : t.towerType == TowerType.Morter ? "Mortar" : t.towerType.ToString();
            if (prefab.GetComponent<ManaSiphon>() != null) return "ManaSiphon";
            if (prefab.GetComponent<ManaBank>() != null) return "ManaBank";
            if (prefab.GetComponent<HauntedHouse>() != null) return "HauntedHouse";
            return prefab.name.Replace("(Clone)", "").Trim();
        }

        private static IEnumerable<BuildButtonUI> Buttons()
        {
            TowerUnlockManager um = TowerUnlockManager.instance;
            if (um == null) yield break;
            // Vanilla keeps building unlocks (siphons, banks, haunted houses, ...) in a list of their own.
            foreach (GameObject ui in um.unlockedTowers.Concat(um.unlockedBuildings))
            {
                BuildButtonUI b = ui != null ? ui.GetComponentInChildren<BuildButtonUI>(true) : null;
                if (b != null && b.tower != null && b.towerFlyweight != null) yield return b;
            }
        }

        private static BuildButtonUI Button(string name) =>
            Buttons().FirstOrDefault(b => string.Equals(Name(b.tower), name, StringComparison.OrdinalIgnoreCase))
            ?? Buttons().FirstOrDefault(b => Name(b.tower).IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);

        private static List<TileSpawnLocation> ExpandSpots() =>
            UnityEngine.Object.FindObjectsOfType<TileSpawnLocation>().Where(s => s != null && s.gameObject.activeInHierarchy)
                .OrderBy(s => s.transform.position.x).ThenBy(s => s.transform.position.z).ToList();

        private static float RouteLength(Vector3 at)
        {
            Waypoint w = SpawnManager.instance.spawnPoints.Where(p => p != null).OrderBy(p => (p.transform.position - at).sqrMagnitude).FirstOrDefault();
            if (w == null) return 0;
            List<Vector3> r = RunRecorder.Route(w);
            float length = 0;
            for (int k = 0; k + 1 < r.Count; k++) length += (r[k + 1] - r[k]).magnitude;
            return length;
        }

        private static readonly AccessTools.FieldRef<ResourceManager, int> Mana = AccessTools.FieldRefAccess<ResourceManager, int>("mana");
        private static readonly AccessTools.FieldRef<ResourceManager, int> GatherRate = AccessTools.FieldRefAccess<ResourceManager, int>("manaGatherRate");
        private static readonly AccessTools.FieldRef<ResourceManager, int> ManaGen = AccessTools.FieldRefAccess<ResourceManager, int>("manaGen");
        private static int ManaNow(ResourceManager rm) => Mana(rm);
        private static double ManaSupply(ResourceManager rm) => GatherRate(rm) + ManaGen(rm) + rm.manaMaxRegenPercent * rm.maxMana;
        private static readonly AccessTools.FieldRef<Dropper, int> DropperMana = AccessTools.FieldRefAccess<Dropper, int>("manaPerSecond");
        private static readonly AccessTools.FieldRef<Tower, float> Rps = AccessTools.FieldRefAccess<Tower, float>("rps");
        private static readonly AccessTools.FieldRef<Tower, float> FinalManaUse = AccessTools.FieldRefAccess<Tower, float>("finalManaConsumption");
        private static double ManaDemand() => UnityEngine.Object.FindObjectsOfType<Tower>().Where(t => t != null).Sum(t =>
            t is Dropper d && DropperMana(d) > 0 ? DropperMana(d) : t.consumesMana ? t.damage * FinalManaUse(t) / Math.Max(0.1f, Rps(t)) : 0);

        // ------------------------------------------------------------------ the board

        /// <summary>
        /// The board as text, north (+z) up. Track '.', free grass its height (1-9: each step up adds range and damage),
        /// '#' blocked ground (trees, rocks, water), towers by letter, castle '@', houses 'h', crystals 'c', graves 'g',
        /// Expand buttons by index.
        /// </summary>
        private static string MapText(int pad)
        {
            BotMap map = BotMap.Build();
            if (map.Samples.Count == 0) return "no track";
            int x0 = Mathf.FloorToInt(map.Samples.Min(s => s.P.x)) - pad, x1 = Mathf.CeilToInt(map.Samples.Max(s => s.P.x)) + pad;
            int z0 = Mathf.FloorToInt(map.Samples.Min(s => s.P.z)) - pad, z1 = Mathf.CeilToInt(map.Samples.Max(s => s.P.z)) + pad;
            var marks = new Dictionary<Vector2Int, char>();
            Vector2Int C(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            foreach (Tower t in UnityEngine.Object.FindObjectsOfType<Tower>()) if (t != null) marks[C(t.transform.position)] = Letter(t.towerType);
            foreach (ManaSiphon s in UnityEngine.Object.FindObjectsOfType<ManaSiphon>()) marks[C(s.transform.position)] = 's';
            foreach (ManaBank s in UnityEngine.Object.FindObjectsOfType<ManaBank>()) marks[C(s.transform.position)] = 'b';
            foreach (HauntedHouse s in UnityEngine.Object.FindObjectsOfType<HauntedHouse>()) marks[C(s.transform.position)] = 'u';
            foreach (House h in SpawnManager.instance.houses) if (h != null) marks[C(h.transform.position)] = 'h';
            foreach (ManaCrystal c in UnityEngine.Object.FindObjectsOfType<ManaCrystal>()) marks[C(c.transform.position)] = 'c';
            foreach (Grave g in UnityEngine.Object.FindObjectsOfType<Grave>()) marks[C(g.transform.position)] = 'g';
            var spots = ExpandSpots();
            for (int i = 0; i < spots.Count && i < 10; i++) marks[C(spots[i].transform.position)] = (char)('0' + i);
            marks[new Vector2Int(0, 0)] = '@';
            int grass = LayerMask.NameToLayer("Grass"), path = LayerMask.NameToLayer("Path");
            var sb = new StringBuilder();
            sb.AppendLine("legend: . track, 1-9 free grass at that height, # blocked, @ castle, h house, c crystal, g grave, s siphon, b bank, u haunted house, digits in place of a cell = Expand button index");
            sb.AppendLine("towers: B Ballista, M Mortar, T Tesla, F Frost Keep, O Obelisk, L Flame Thrower, P Poison Sprayer, R Radar, A Particle Cannon, S Shredder, E Encampment, K Lookout, V Vampire Lair, C Cannon, N Monument");
            sb.Append("     ");
            for (int x = x0; x <= x1; x++) sb.Append(x % 5 == 0 ? '|' : ' ');
            sb.AppendLine($"   (x from {x0} to {x1}, '|' every 5)");
            for (int z = z1; z >= z0; z--)
            {
                sb.Append($"{z,4} ");
                for (int x = x0; x <= x1; x++)
                {
                    if (marks.TryGetValue(new Vector2Int(x, z), out char m)) { sb.Append(m); continue; }
                    if (!Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore)) { sb.Append(' '); continue; }
                    int layer = hit.collider.gameObject.layer;
                    if (layer == path) sb.Append('.');
                    else if (layer == grass) sb.Append((char)('0' + Mathf.Clamp(Mathf.RoundToInt(hit.point.y * 3f), 0, 9)));
                    else sb.Append('#');
                }
                sb.AppendLine();
            }
            return sb.ToString().TrimEnd();
        }

        private static char Letter(TowerType t)
        {
            switch (t)
            {
                case TowerType.Crossbow: return 'B';
                case TowerType.Morter: return 'M';
                case TowerType.TeslaCoil: return 'T';
                case TowerType.Frost: return 'F';
                case TowerType.Obelisk: return 'O';
                case TowerType.FlameThrower: return 'L';
                case TowerType.PoisonSprayer: return 'P';
                case TowerType.Radar: return 'R';
                case TowerType.ParticleCannon: return 'A';
                case TowerType.Shredder: return 'S';
                case TowerType.Encampment: return 'E';
                case TowerType.Lookout: return 'K';
                case TowerType.VampireLair: return 'V';
                case TowerType.Cannon: return 'C';
                case TowerType.Monument: return 'N';
                default: return '?';
            }
        }

        /// <summary>
        /// The best free cells for a tower: track it reaches from there per monster (its real range at that height; a
        /// shared trunk counts fully, a branch its lanes' share, slowed track 2.5x), with an uptime bonus for reaching
        /// track early and late in the walk. The same score the bot uses.
        /// </summary>
        private static string Spots(string name, int n)
        {
            BuildButtonUI b = Button(name);
            if (b == null || b.tower.GetComponent<Tower>() == null) return $"no unlocked tower named '{name}'";
            BotMap map = BotMap.Build();
            BotMap.ForgetRanges();
            float far = BotMap.RangeAt(b.tower, 2f);
            var houseSides = new HashSet<Vector2Int>(SpawnManager.instance.houses.Where(h => h != null).SelectMany(h => map.FreeSides(h.transform.position)));
            var list = new List<(Vector2Int c, double s, float h, float r)>();
            foreach (Vector2Int c in map.CellsNear(far))
            {
                float? h = map.Height(c);
                if (h == null) continue;
                float r = BotMap.RangeAt(b.tower, h.Value);
                double s = map.Score(new Vector3(c.x, h.Value, c.y), r);
                if (s > 0) list.Add((c, s, h.Value, r));
            }
            var sb = new StringBuilder($"best cells for {Name(b.tower)} ({b.towerFlyweight.currentPrice}g):\n");
            foreach (var x in list.OrderByDescending(x => x.s).Take(n))
                sb.AppendLine($"   {x.c.x},{x.c.y} score {x.s:0.0} height {HeightOf(x.h)} range {x.r:0.#}{(houseSides.Contains(x.c) ? " (beside a house)" : "")}");
            return sb.ToString().TrimEnd();
        }

        // ------------------------------------------------------------------ actions

        private static string Build(string name, int x, int z)
        {
            BuildButtonUI b = Button(name);
            if (b == null) return $"nothing unlocked named '{name}'. Buildable: " + string.Join(", ", Buttons().Select(x2 => Name(x2.tower)));
            int price = b.towerFlyweight.currentPrice;
            if (ResourceManager.instance.gold < price) return $"not enough gold: {Name(b.tower)} costs {price}, you have {ResourceManager.instance.gold}";
            GameObject go = DevConsole.BuildAt(b.tower.name, x, z, true, out string message);
            if (go == null) return "can't build there: " + message;
            Tower t = go.GetComponent<Tower>();
            if (t != null) DamageTracker.instance?.AddCost(t.towerType, price);
            return $"built {Name(b.tower)} at {x},{z} for {price}g (gold left {ResourceManager.instance.gold}). Set its priorities once it runs (next command).";
        }

        private static Tower TowerAt(int x, int z) =>
            UnityEngine.Object.FindObjectsOfType<Tower>().FirstOrDefault(t => t != null && Mathf.RoundToInt(t.transform.position.x) == x && Mathf.RoundToInt(t.transform.position.z) == z);

        private static string Level(int x, int z, string layer)
        {
            Tower t = TowerAt(x, z);
            if (t == null) return $"no tower at {x},{z}";
            int before = t.level, gold = ResourceManager.instance.gold;
            switch (layer.ToLowerInvariant())
            {
                case "armor": t.BuyArmorLevel(); break;
                case "shield": t.BuyShieldLevel(); break;
                default: t.BuyHealthLevel(); break;
            }
            return t.level > before ? $"{layer} level bought for {gold - ResourceManager.instance.gold}g: level {t.level}, x{t.healthDamage}/{t.armorDamage}/{t.shieldDamage}"
                                    : $"not bought (not enough gold?): gold {gold}";
        }

        private static string Priority(int x, int z, string[] names)
        {
            Tower t = TowerAt(x, z);
            if (t == null) return $"no tower at {x},{z}";
            for (int i = 0; i < names.Length && i < t.priorities.Length; i++)
            {
                if (!Enum.TryParse(names[i], true, out Tower.Priority p))
                    return $"unknown priority '{names[i]}': " + string.Join(", ", Enum.GetNames(typeof(Tower.Priority)));
                t.priorities[i] = p;
            }
            return $"priorities of {Name(t.gameObject)} at {x},{z}: {string.Join(" > ", t.priorities.Take(3))}";
        }

        private static string Pick(int slot)
        {
            if (!TreasureOfferUI.IsShowing && !CardManager.instance.drawingCards) return "nothing to pick";
            CardManager.instance.ActivateCard(slot);
            return $"picked slot {slot}";
        }

        private static string Chests()
        {
            // A blueprint (a card choice of unlocks) first; one choice at a time, so pick it, then open the rest.
            Waves.BlueprintPickup blueprint = Waves.BlueprintPickup.All.FirstOrDefault(b => b != null);
            if (blueprint != null)
            {
                if (CardManager.instance.drawingCards || TreasureOfferUI.IsShowing) return "pick the open choice first";
                blueprint.SpawnUI();
                return "opened a blueprint: a choice of tower unlocks (see 'agent look'); run 'agent chests' again for the rest";
            }
            TreasureChest[] chests = UnityEngine.Object.FindObjectsOfType<TreasureChest>();
            foreach (TreasureChest c in chests)
            {
                TreasureUI ui = c.GetComponentInChildren<TreasureUI>(true);
                if (TreasureRunMode.Active)
                {
                    for (int i = 0; i < Patches.CardAndChestPatches.OffersPerChest; i++) TreasureOfferUI.RequestOffer();
                    UnityEngine.Object.Destroy(c.gameObject);
                }
                else if (ui != null) ui.Open();
            }
            return chests.Length == 0 ? "no chests" : $"opened {chests.Length} chest(s): see 'agent look' for the offer";
        }

        private static string Expand(int i)
        {
            SpawnManager sm = SpawnManager.instance;
            if (sm.combat || sm.enemiesLeftToSpawn) return "a wave is running";
            if (CardManager.instance.drawingCards || TreasureOfferUI.IsShowing) return "pick the open cards or treasures first";
            if (UnityEngine.Object.FindObjectsOfType<Tower>().Length == 0 && sm.level > 0) return "you have no towers: build some first";
            var spots = ExpandSpots();
            if (spots.Count == 0) { sm.StartNextWave(); return $"no Expand button: wave {sm.level} started"; }
            if (i < 0 || i >= spots.Count) return $"expand index 0..{spots.Count - 1}";
            spots[i].SpawnTile();
            return $"tile placed at {At(spots[i].transform.position)}: wave {sm.level} started";
        }

        private static string Trap(int rate)
        {
            var traps = UnityEngine.Object.FindObjectsOfType<Pois.LightningTrap>();
            foreach (var t in traps) t.SetRate(rate);
            return traps.Length == 0 ? "no Lightning Trap" : $"{traps.Length} trap(s) set to {rate} mana/s";
        }

        private static string Buy(int slot)
        {
            Pois.Merchant m = UnityEngine.Object.FindObjectsOfType<Pois.Merchant>().FirstOrDefault(x => !x.Closed);
            if (m == null) return "no open merchant";
            return m.Buy(slot) ? $"bought slot {slot}, gold left {ResourceManager.instance.gold}" : "can't buy that (gold? sold? blocked?)";
        }
    }
}
