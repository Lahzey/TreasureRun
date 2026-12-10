using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TreasureRun.Balance;
using TreasureRun.Core;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// The bot's spending (fifth playtest feedback, docs/custom-waves-plan.md §19): one purchase a tick, in order:
    ///  1. a merchant's treasure worth its price (between waves);
    ///  2. mana when its towers (and a Lightning Trap) need more than it makes: a Mana Siphon on a free crystal side, else
    ///     a Mana Bank on a cell no tower wants;
    ///  3. a Haunted House by graves when it pays for itself soon;
    ///  4. a tower beside a house nobody defends (the cheapest kind, or the wanted kind if the spot suits it);
    ///  5. cheap shield (armor) levels when the next wave needs a layer no tower on the board is good at;
    ///  6. the tower kind worth most per gold for the coming waves (layers, area share, crowds, mana), on the cell whose
    ///     real range (height included) covers the most track per monster.
    /// </summary>
    internal sealed partial class AutoPlayer
    {
        // ------------------------------------------------------------------ the map

        private BotMap map;
        private int mapLevel = -1, mapRoutes = -1, mapTowers = -1;

        private BotMap Map()
        {
            SpawnManager sm = SpawnManager.instance;
            int routes = sm.spawnPoints.Count(p => p != null), frost = FindObjectsOfType<Tower>().Count(t => t != null); // every tower changes the weights
            if (map == null || sm.level != mapLevel || routes != mapRoutes || frost != mapTowers)
            {
                map = BotMap.Build();
                mapLevel = sm.level; mapRoutes = routes; mapTowers = frost;
            }
            return map;
        }

        // ------------------------------------------------------------------ what it can build

        private sealed class Kind
        {
            public GameObject Prefab;
            public TowerFlyweight Fly;
            public TowerType Type;
            public TowerInfo Info; // null for a kind the balance data doesn't know
            public int Price => Fly != null ? Fly.currentPrice : int.MaxValue;
            public bool Area => Info != null && Info.Shape != AttackShape.Single && Info.Shape != AttackShape.Mark && Info.Shape != AttackShape.Plane;
            public bool UsesMana => Prefab.GetComponent<Tower>().manaConsumptionRate > 0f;
        }

        private enum BuildingKind { None, Siphon, Bank, Haunted }

        private sealed class Building { public GameObject Prefab; public TowerFlyweight Fly; public BuildingKind What; public int Price => Fly != null ? Fly.currentPrice : int.MaxValue; }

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

        private static List<Kind> UnlockedTowers()
        {
            var list = new List<Kind>();
            foreach (BuildButtonUI b in Buttons())
            {
                Tower t = b.tower.GetComponent<Tower>();
                if (t == null) continue;
                TowerInfo info = Enum.TryParse(t.towerType.ToString(), out TowerKind k) ? TowerData.Get(k) : null;
                list.Add(new Kind { Prefab = b.tower, Fly = b.towerFlyweight, Type = t.towerType, Info = info });
            }
            return list;
        }

        private static List<Building> UnlockedBuildings()
        {
            var list = new List<Building>();
            foreach (BuildButtonUI b in Buttons())
            {
                BuildingKind what = b.tower.GetComponent<ManaSiphon>() != null ? BuildingKind.Siphon
                    : b.tower.GetComponent<ManaBank>() != null ? BuildingKind.Bank
                    : b.tower.GetComponent<HauntedHouse>() != null ? BuildingKind.Haunted : BuildingKind.None;
                if (what != BuildingKind.None) list.Add(new Building { Prefab = b.tower, Fly = b.towerFlyweight, What = what });
            }
            return list;
        }

        // ------------------------------------------------------------------ the coming waves

        /// <summary>Health, armor and shield shares of the next two waves' toughness (vanilla mix when not a book wave).</summary>
        private static (double H, double A, double S, bool Crowd) Coming()
        {
            SpawnManager sm = SpawnManager.instance;
            double h = 0, a = 0, s = 0;
            bool crowd = false;
            for (int n = sm.level + 1; n <= sm.level + 2; n++)
            {
                Waves.ResolvedWave r = Waves.CustomWaves.Resolve(n);
                if (r?.Stats == null) continue;
                h += r.Stats.Health; a += r.Stats.Armor; s += r.Stats.Shield;
                if (n == sm.level + 1 && (r.Def.Favours.Contains(BoardVariant.Area) || r.Count >= 60)) crowd = true;
            }
            double total = h + a + s;
            return total <= 0 ? (1, 0, 0, crowd) : (h / total, a / total, s / total, crowd);
        }

        // ------------------------------------------------------------------ mana

        private static readonly AccessTools.FieldRef<ResourceManager, int> GatherRate = AccessTools.FieldRefAccess<ResourceManager, int>("manaGatherRate");
        private static readonly AccessTools.FieldRef<ResourceManager, int> ManaGen = AccessTools.FieldRefAccess<ResourceManager, int>("manaGen");
        private static readonly AccessTools.FieldRef<Tower, float> Rps = AccessTools.FieldRefAccess<Tower, float>("rps");
        private static readonly AccessTools.FieldRef<Tower, float> FinalManaUse = AccessTools.FieldRefAccess<Tower, float>("finalManaConsumption");

        /// <summary>Mana a second during waves: siphons and banks, the kit's generation, percent regeneration.</summary>
        private static double ManaSupply()
        {
            ResourceManager rm = ResourceManager.instance;
            return GatherRate(rm) + ManaGen(rm) + rm.manaMaxRegenPercent * rm.maxMana;
        }

        private static readonly AccessTools.FieldRef<Dropper, int> DropperMana = AccessTools.FieldRefAccess<Dropper, int>("manaPerSecond");

        /// <summary>
        /// Mana a second its towers would spend firing all the time: damage × consumption per shot, or a Frost Keep's
        /// (vanilla Dropper) mana per second.
        /// </summary>
        private static double ManaDemand(IEnumerable<Tower> towers) => towers.Where(t => t != null).Sum(t =>
            t is Dropper d && DropperMana(d) > 0 ? DropperMana(d) : t.consumesMana ? t.damage * FinalManaUse(t) / Math.Max(0.1f, Rps(t)) : 0);

        private static double KindManaUse(Kind k)
        {
            if (!k.UsesMana || k.Info == null) return 0;
            if (k.Info.ManaPerSecond > 0) return k.Info.ManaPerSecond;
            return k.Info.Damage * k.Prefab.GetComponent<Tower>().manaConsumptionRate / Math.Max(0.2, k.Info.Interval);
        }

        private static List<Pois.LightningTrap> Traps() => FindObjectsOfType<Pois.LightningTrap>().Where(t => t != null).ToList();

        /// <summary>The traps get what the towers leave over (rounded down), at most their maximum.</summary>
        private static void FeedTraps(Tower[] towers)
        {
            List<Pois.LightningTrap> traps = Traps();
            if (traps.Count == 0) return;
            double spare = Math.Max(0, ManaSupply() - ManaDemand(towers));
            int each = Mathf.Clamp((int)Math.Floor(spare / traps.Count), 0, Pois.LightningTrapLogic.MaxManaPerSecond);
            foreach (Pois.LightningTrap t in traps) if (t.Rate != each) t.SetRate(each);
        }

        /// <summary>
        /// Mana when its towers need more than comes in (then it saves up for it: <paramref name="saving"/>), or, with gold
        /// to spare, for Lightning Traps. A siphon beside a free crystal side first, else a bank.
        /// </summary>
        private bool TryMana(Tower[] towers, ResourceManager rm, int cheapestPrice, double planned, out bool saving)
        {
            saving = false;
            List<Building> mana = UnlockedBuildings().Where(b => b.What == BuildingKind.Siphon || b.What == BuildingKind.Bank).ToList();
            if (mana.Count == 0) return false;
            // The mana tower it wants next counts too: mana first, then the tower.
            double supply = ManaSupply(), demand = ManaDemand(towers) + planned;
            // Mana towers' demand grows with their levels, so "short of mana" never ends: cover three quarters of it,
            // and no more mana buildings than one and a half per mana tower (a run once built 50 for 10 towers, 10,000
            // gold while monsters got 90% of the way in). Traps get mana only from gold that is truly spare.
            int manaTowers = towers.Count(t => t != null && (t.consumesMana || t is Dropper)) + (planned > 0 ? 1 : 0);
            int manaBuildings = FindObjectsOfType<ManaSiphon>().Length + FindObjectsOfType<ManaBank>().Length;
            if (manaBuildings >= 1.5 * manaTowers + 1) return false;
            bool starving = demand * 0.75 > supply;
            bool forTraps = Traps().Count > 0 && !NeedsMore(SpawnManager.instance, out _) && rm.gold > 3 * cheapestPrice
                            && demand + Traps().Count * Pois.LightningTrapLogic.MaxManaPerSecond > supply;
            if (!starving && !forTraps) return false;
            BotMap m = Map();
            Building siphon = mana.FirstOrDefault(b => b.What == BuildingKind.Siphon);
            Building bank = mana.FirstOrDefault(b => b.What == BuildingKind.Bank);
            // A siphon gathers only beside a crystal at its height.
            Vector2Int? crystalSide = siphon == null ? null : FindObjectsOfType<ManaCrystal>()
                .SelectMany(cr => m.FreeSides(cr.transform.position)).Cast<Vector2Int?>().FirstOrDefault();
            Building use = crystalSide != null ? siphon : bank;
            if (use == null) return false;
            int reserve = starving ? 0 : cheapestPrice;
            // It saves up for mana only for the mana tower it is about to build.
            if (rm.gold < use.Price + reserve) { saving = starving && planned > 0; return false; }
            if (use == siphon) return Place(siphon.Prefab, crystalSide.Value, siphon.Price, m, "siphon by a crystal");
            // A bank works anywhere: on a cell no tower wants (little track in reach, no house beside it).
            // In Castle Town a bank beside the castle also pays the town's income.
            Vector2Int? spot = m.CellsNear(6f).Where(c => m.Height(c) != null && !HouseSide(c, m))
                .OrderBy(c => TownSide(c) ? 0 : 1).ThenBy(c => m.Coverage(new Vector3(c.x, m.Height(c).Value, c.y), 5f)).Cast<Vector2Int?>().FirstOrDefault();
            return spot != null && Place(bank.Prefab, spot.Value, bank.Price, m, "bank on a poor cell");
        }

        // ------------------------------------------------------------------ haunted houses

        private bool TryHaunted(ResourceManager rm)
        {
            Building haunted = UnlockedBuildings().FirstOrDefault(b => b.What == BuildingKind.Haunted);
            if (haunted == null || rm.gold < haunted.Price) return false;
            GameManager gm = GameManager.instance;
            List<Vector3> graves = FindObjectsOfType<Grave>().Select(g => g.transform.position).ToList();
            if (graves.Count == 0) return false;
            BotMap m = Map();
            var best = graves.SelectMany(g => m.FreeSides(g)).Distinct()
                .Select(c => (c, n: BotMap.GravesBeside(c, m.Height(c).Value, graves))).OrderByDescending(x => x.n).FirstOrDefault();
            if (best.n <= 0) return false;
            // Income per wave: max health / 10 × the tax rate, per grave. Worth it if it pays back within 8 waves.
            double income = Math.Floor(gm.maxHealth / 10f * gm.hauntedHouseTaxRate) * best.n;
            if (income * 8 < haunted.Price) return false;
            return Place(haunted.Prefab, best.c, haunted.Price, m, "haunted house by graves");
        }

        // ------------------------------------------------------------------ houses

        /// <summary>Castle Town: the 12 cells sharing an edge with the castle pay like a house side (CastleTownBehaviour).</summary>
        private static bool TownSide(Vector2Int c)
        {
            if (!(Castles.CastleRuntime.Behaviour is Castles.CastleTownBehaviour)) return false;
            Vector3 castle = Core.GameHelpers.CastlePosition;
            int dx = Math.Abs(c.x - Mathf.RoundToInt(castle.x)), dz = Math.Abs(c.y - Mathf.RoundToInt(castle.z));
            return (dx == 2 && dz <= 1) || (dz == 2 && dx <= 1);
        }

        private bool HouseSide(Vector2Int c, BotMap m) =>
            SpawnManager.instance.houses.Any(h => h != null && m.FreeSides(h.transform.position).Contains(c));

        /// <summary>
        /// Like the playtester: every house gets a defender (its gift is the level + 1 per defender each wave), with the
        /// cheapest tower unless the wanted kind covers as much track there as at its own best spot.
        /// </summary>
        private bool TryHouse(List<Kind> kinds, Kind wanted, ResourceManager rm)
        {
            BotMap m = Map();
            // A house pays (wave + 1) a wave per defender: worth a tower only if that pays it back within 8 waves, or
            // the spot is good anyway. A mana tower never guards a house (the cheapest kind can be a Tesla Coil once
            // Ballistas got dear: one stood by a house far from the track).
            Kind cheap = kinds.Where(k => !k.UsesMana).OrderBy(k => k.Price).FirstOrDefault() ?? kinds.OrderBy(k => k.Price).First();
            int wave = SpawnManager.instance.level;
            foreach (House h in SpawnManager.instance.houses.Where(h => h != null && BotMap.DefendersOf(h) == 0))
            {
                List<Vector2Int> sides = m.FreeSides(h.transform.position).ToList();
                if (sides.Count == 0) continue;
                if (wanted != null && rm.gold >= wanted.Price)
                {
                    var (cell, score) = BestCell(wanted, m, sides);
                    var (_, top) = BestCell(wanted, m, null);
                    if (score >= 0.8 * top && Place(wanted.Prefab, cell, wanted.Price, m, "house (wanted kind)", score)) { target = null; return true; }
                }
                if (rm.gold < cheap.Price) return false;
                var (c, s) = BestCell(cheap, m, sides);
                bool paysBack = cheap.Price <= 8 * (wave + 1);
                bool goodSpot = placedScores.TryGetValue(cheap.Type, out List<double> seen) && seen.Count > 0 && s >= 0.5 * seen.Average();
                if (!paysBack && !goodSpot) continue;
                if (Place(cheap.Prefab, c, cheap.Price, m, paysBack ? "house (cheapest)" : "house (cheapest, good spot)", s)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ levels

        private enum Layer { None, Shield, Armor }

        private int levelsBought;

        private static int LevelCost(Tower t, Layer layer)
        {
            float xp = layer == Layer.Shield ? t.shieldXP : layer == Layer.Armor ? t.armorXP : t.healthXP;
            return (10 * t.level - (int)xp) * t.upgradeCostMultiplier;
        }

        /// <summary>
        /// Like the playtester: towers level by themselves, so levels are bought only for a specialist that is missing:
        /// when the coming waves are at least a quarter shield (armor) and fewer than three towers hit that layer harder
        /// than health, cheap shield (armor) levels on its front (middle) specialists and its area towers.
        /// </summary>
        /// <summary>Logs every purchase (BepInEx log, '#autobuy').</summary>
        public static bool Verbose = true;

        private bool TryLevel(Tower[] towers, ResourceManager rm, int cheapestPrice)
        {
            var w = Coming();
            Layer need = w.S >= 0.25 && towers.Count(t => t.shieldDamage > t.healthDamage) < 3 ? Layer.Shield
                       : w.A >= 0.25 && towers.Count(t => t.armorDamage > t.healthDamage) < 3 ? Layer.Armor : Layer.None;
            if (need == Layer.None) return TryCheapLevel(towers, rm, cheapestPrice);
            Role role = need == Layer.Shield ? Role.Shield : Role.Armor;
            Tower spec = towers.Where(t => roles.TryGetValue(t, out Role r) && (r == role || r == Role.Area))
                .OrderBy(t => LevelCost(t, need)).FirstOrDefault();
            if (spec == null) return false;
            int cost = LevelCost(spec, need);
            if (cost > cheapestPrice / 2 || rm.gold < cost) return false;
            int before = spec.level, gold0 = rm.gold;
            if (need == Layer.Shield) spec.BuyShieldLevel(); else spec.BuyArmorLevel();
            if (Verbose) Plugin.Log.LogInfo($"#autobuy {need} level on {spec.towerType}: cost {cost}, gold {gold0} -> {rm.gold}, level {before} -> {spec.level}");
            if (spec.level <= before) return false;
            levelsBought++;
            return true;
        }

        /// <summary>
        /// A level a fighting tower has nearly earned is almost free (its experience pays most of the price: the agent's
        /// run found 20-80 gold against 700-1,200 for a new tower). While the defence needs more, the cheapest such level
        /// in the tower's own layer (shield at the front, armor in the middle, health elsewhere) under a tenth of the
        /// cheapest tower's price.
        /// </summary>
        private bool TryCheapLevel(Tower[] towers, ResourceManager rm, int cheapestPrice)
        {
            Layer LayerOf(Tower t) => roles.TryGetValue(t, out Role r) ? (r == Role.Shield ? Layer.Shield : r == Role.Armor ? Layer.Armor : Layer.None) : Layer.None;
            Tower best = towers.OrderBy(t => LevelCost(t, LayerOf(t))).FirstOrDefault();
            if (best == null) return false;
            Layer layer = LayerOf(best);
            int cost = LevelCost(best, layer);
            if (cost > cheapestPrice / 10 || rm.gold < cost) return false;
            int before = best.level;
            if (layer == Layer.Shield) best.BuyShieldLevel(); else if (layer == Layer.Armor) best.BuyArmorLevel(); else best.BuyHealthLevel();
            if (best.level <= before) return false;
            levelsBought++;
            return true;
        }

        // ------------------------------------------------------------------ towers

        /// <summary>Monsters hit per attack, roughly, by attack shape.</summary>
        private static double Hits(TowerInfo i)
        {
            switch (i.Shape)
            {
                case AttackShape.Single: return 1;
                case AttackShape.Plane: return 1.2;
                case AttackShape.Mark: return 0.3;
                case AttackShape.Pierce: return 2.5;
                case AttackShape.Dropper: case AttackShape.Mines: case AttackShape.Saw: case AttackShape.Sword: return 2;
                default: return 3;
            }
        }

        /// <summary>
        /// How much a new tower of this kind is worth per gold for the coming waves: damage a second × monsters hit ×
        /// its fit to their health/armor/shield mix × reach, over its current price; then the board's needs: area
        /// towers while they are under 30% (or before a crowd), layer specialists while fewer than three, mana towers
        /// only when the mana is there (or can be built).
        /// </summary>
        private double KindValue(Kind k, Tower[] towers, (double H, double A, double S, bool Crowd) w, double spareMana, bool manaBuildable)
        {
            TowerInfo i = k.Info;
            if (i == null) return 0.1 / Math.Max(1, k.Price);
            double fit = (i.HealthMult * w.H + i.ArmorMult * w.A + i.ShieldMult * w.S) / 10.0;
            double reach = Math.Pow(Math.Min(12, i.Range), 1.2);
            double v = i.Damage / Math.Max(0.1, i.Interval) * Hits(i) * i.Accuracy * fit * reach / Math.Max(1, k.Price);
            int n = Math.Max(1, towers.Length);
            // Castle Town's 1.5x monsters call for far more area damage.
            bool town = Castles.CastleRuntime.Behaviour is Castles.CastleTownBehaviour;
            if (k.Area && towers.Count(t => IsArea(t.towerType)) < (town ? 0.55 : 0.3) * n) v *= 1.8;
            if (k.Area && town) v *= 1.5;
            if (k.Area && w.Crowd) v *= 2;
            if (w.S >= 0.25 && i.ShieldMult > i.HealthMult && towers.Count(t => t.shieldDamage > t.healthDamage) < 3) v *= 2.5;
            if (w.A >= 0.25 && i.ArmorMult > i.HealthMult && towers.Count(t => t.armorDamage > t.healthDamage) < 3) v *= 2;
            // Crowd control multiplies the whole defence (more time to deal with a wave): Frost Keeps are worth much more
            // than their damage while there are few of them.
            if (k.Type == TowerType.Frost && towers.Count(t => t.towerType == TowerType.Frost) < Math.Max(2, n / 8)) v *= 4;
            if (k.UsesMana && KindManaUse(k) > spareMana) v *= manaBuildable ? 0.85 : 0.15;
            if (k.Type == TowerType.Lookout) v *= 0.4;
            // Diminishing returns past six of a kind (the agent's run: a wall of ever dearer Mortars at one spot).
            int own = towers.Count(t => t.towerType == k.Type);
            if (own > 6) v *= Math.Pow(0.9, own - 6);
            return v;
        }

        /// <summary>The cell where a tower of this kind covers the most track per monster (its real range at that height).</summary>
        private (Vector2Int Cell, double Score) BestCell(Kind k, BotMap m, IEnumerable<Vector2Int> among)
        {
            float far = BotMap.RangeAt(k.Prefab, 2f);
            IEnumerable<Vector2Int> cells = among ?? m.CellsNear(far);
            Vector2Int best = default;
            double top = -1;
            foreach (Vector2Int c in cells)
            {
                float? h = m.Height(c);
                if (h == null) continue;
                double s = m.Score(new Vector3(c.x, h.Value, c.y), BotMap.RangeAt(k.Prefab, h.Value));
                if (s > top) { top = s; best = c; }
            }
            return (best, top);
        }

        /// <summary>
        /// The best cells, best first (a cell beside an undefended house counts a third more; in the Druid Grove a cell
        /// next to a tree or the grove counts its haste; in the Necropolis track covered near the castle, where kills
        /// rise as minions, counts up to 60% more).
        /// </summary>
        private List<(Vector2Int Cell, double Score)> RankCells(Kind k, BotMap m)
        {
            bool grove = Castles.CastleRuntime.Behaviour is Castles.DruidGroveBehaviour;
            bool necropolis = Castles.CastleRuntime.Behaviour is Castles.NecropolisBehaviour;
            Vector3 castle = Core.GameHelpers.CastlePosition;
            float far = BotMap.RangeAt(k.Prefab, 2f);
            var houseSides = new HashSet<Vector2Int>(SpawnManager.instance.houses.Where(h => h != null && BotMap.DefendersOf(h) < 2)
                .SelectMany(h => m.FreeSides(h.transform.position)));
            var list = new List<(Vector2Int, double)>();
            foreach (Vector2Int c in m.CellsNear(far))
            {
                float? h = m.Height(c);
                if (h == null) continue;
                double s = m.Score(new Vector3(c.x, h.Value, c.y), BotMap.RangeAt(k.Prefab, h.Value));
                if (houseSides.Contains(c) || TownSide(c)) s *= 1.33;
                Vector3 at = new Vector3(c.x, h.Value, c.y);
                if (grove && Castles.DruidGroveBehaviour.Hasted(at)) s *= Castles.DruidGroveLogic.HasteFactor(true);
                if (necropolis && s > 0)
                {
                    float range = BotMap.RangeAt(k.Prefab, h.Value);
                    double all = m.Coverage(at, range);
                    if (all > 0) s *= 1 + 0.6 * m.CoverageWithin(at, range, castle, Castles.NecropolisBehaviour.RiseRadius) / all;
                }
                if (s > 0) list.Add((c, s));
            }
            return list.OrderByDescending(x => x.Item2).ToList();
        }

        /// <summary>
        /// Before wave 1 (the playtester's opening): two of the cheapest towers on the castle tile's edge right beside the
        /// track where it leaves the tile. The first tile always attaches there, so those spots stay good wherever the
        /// track goes; nothing else is built before the track exists (wave 1 is one goblin; one Ballista beats it).
        /// </summary>
        private bool Opening(List<Kind> kinds, ResourceManager rm)
        {
            Tower[] towers = FindObjectsOfType<Tower>().Where(t => t != null).ToArray();
            if (towers.Length >= 2) return false;
            Waypoint exit = SpawnManager.instance.spawnPoints.FirstOrDefault(p => p != null);
            if (exit == null) return false;
            Kind cheap = kinds.OrderBy(k => k.Price).First();
            if (rm.gold < cheap.Price) return false;
            BotMap m = Map();
            Vector3 e = exit.transform.position;
            Vector2Int? cell = m.CellsNear(2f).Where(c => m.Height(c) != null)
                .OrderBy(c => (c.x - e.x) * (c.x - e.x) + (c.y - e.z) * (c.y - e.z)).Cast<Vector2Int?>().FirstOrDefault();
            return cell != null && Place(cheap.Prefab, cell.Value, cheap.Price, m, "opening");
        }

        // ------------------------------------------------------------------ is the defence adequate?

        /// <summary>Spend when the predicted depth of the next wave reaches this (1 = the castle): a safety margin.</summary>
        public const double SpendAtDepth = 0.45;
        /// <summary>The same, stricter, before growing the map onto a Lizard Nest (it brings lizards into its wave).</summary>
        public const double NestDepth = 0.3;

        /// <summary>How deep the next wave should get: the last wave's depth (WaveWatch) times how much tougher the next one is.</summary>
        private static double PredictedDepth(SpawnManager sm)
        {
            WaveWatch.Outcome last = WaveWatch.Last;
            Waves.ResolvedWave cur = Waves.CustomWaves.Resolve(sm.level), next = Waves.CustomWaves.Resolve(sm.level + 1);
            double growth = cur != null && next != null && cur.Toughness > 0 ? next.Toughness / cur.Toughness : 1.15;
            double depth = last != null && last.Wave == sm.level ? last.Depth : 0.5;
            return depth * Math.Max(1, growth);
        }

        /// <summary>
        /// The playtester's rule for gold: spend only when the defence isn't adequate for what comes. It looks at how deep
        /// the last wave's deepest monster got along the shortest lane (WaveWatch; a leak counts as all the way), scales it
        /// by how much tougher the next wave is, and spends when that reaches <see cref="SpendAtDepth"/>
        /// (<see cref="NestDepth"/> if it means to grow onto a Lizard Nest); also when the next wave hits a weak spot
        /// (shields, armor or a crowd it has too little for), during a wave only while monsters get that deep, and while
        /// it has fewer than three towers. Not before the first tile is down: the track isn't there yet (fourth playtest:
        /// towers built round the castle's stub of track ended up beside it once the first tile went elsewhere).
        /// </summary>
        private bool NeedsMore(SpawnManager sm, out string why)
        {
            why = "";
            if (sm.level == 0 && !sm.combat) { why = "no track yet"; return false; }
            Tower[] towers = FindObjectsOfType<Tower>().Where(t => t != null).ToArray();
            if (towers.Length < 3) { why = "fewer than 3 towers"; return true; }
            if (sm.combat)
            {
                WaveWatch.Outcome now = WaveWatch.Current;
                why = "deep monsters now";
                return now != null && (now.Leaks > 0 || now.Depth >= 0.75f);
            }
            double predicted = PredictedDepth(sm);
            double limit = PlannedSpot().Nest ? NestDepth : SpendAtDepth;
            if (predicted >= limit)
            {
                // Only as much as it takes: monsters get about as deep as the defence is short, so the defence grows
                // by predicted / limit (from its power when the wave ended), not by all the gold.
                if (powerLevel != sm.level) { powerLevel = sm.level; basePower = BoardPower(); addedPower = 0; }
                double target = basePower * predicted / limit * 1.15; // a 15% margin
                why = $"predicted depth {predicted:0.00} >= {limit}: power {basePower + addedPower:0} of {target:0}";
                if (basePower + addedPower < target) return true;
            }
            string weak = WeakAgainst(towers);
            if (weak != null) { why = weak; return true; }
            return false;
        }

        private int powerLevel = -1;
        private double basePower, addedPower;

        /// <summary>A tower's rough strength: damage a second × monsters hit per attack × the track it covers per monster.</summary>
        private static double TowerPower(TowerInfo i, double damage, double interval, double score) =>
            i == null ? 0 : damage / Math.Max(0.1, interval) * Hits(i) * i.Accuracy * score;

        private double BoardPower()
        {
            BotMap m = Map();
            double sum = 0;
            foreach (Tower t in FindObjectsOfType<Tower>())
            {
                if (t == null || t.range <= 0f) continue;
                TowerInfo i = Enum.TryParse(t.towerType.ToString(), out TowerKind k) ? TowerData.Get(k) : null;
                sum += TowerPower(i, t.damage, Rps(t), m.Score(t.transform.position, t.range));
            }
            return sum;
        }

        /// <summary>A weak spot of the board against the next wave: shields, armor or a crowd it has too few towers for.</summary>
        private static string WeakAgainst(Tower[] towers)
        {
            var w = Coming();
            int n = Math.Max(1, towers.Length);
            if (w.S >= 0.3 && towers.Count(t => t.shieldDamage > t.healthDamage) < 0.15 * n) return "weak against shields";
            if (w.A >= 0.35 && towers.Count(t => t.armorDamage > t.healthDamage) < 0.15 * n) return "weak against armor";
            if (w.Crowd && towers.Count(t => IsArea(t.towerType)) < 0.25 * n) return "too little area damage for a crowd";
            return null;
        }

        /// <summary>Scores of the spots it built each kind on (to tell an unusually good spot).</summary>
        private readonly Dictionary<TowerType, List<double>> placedScores = new Dictionary<TowerType, List<double>>();

        /// <summary>
        /// Like the playtester, it keeps gold back: only what it has to spend (it lost health last wave, or is losing it
        /// now) or a spot better than where it usually builds that kind; the rest waits, so that the gold is there when
        /// the growing track opens a spot reaching several sections. Between waves it keeps half of what it had when the
        /// wave ended (a quarter from wave 20); during a wave it builds only while losing health.
        /// </summary>
        private bool BuildTower(Kind k, BotMap m, SpawnManager sm, ResourceManager rm)
        {
            List<(Vector2Int Cell, double Score)> ranked = randomPlacement
                ? m.CellsNear(3f).Where(c => m.Height(c) != null).OrderBy(_ => rng.Next()).Select(c => (c, 0.0)).ToList()
                : RankCells(k, m);
            if (ranked.Count == 0) return false;
            bool exceptional = placedScores.TryGetValue(k.Type, out List<double> seen) && seen.Count >= 2 && ranked[0].Score >= 1.25 * seen.Average();
            if (!randomPlacement && !exceptional && !NeedsMore(sm, out _)) return false;
            for (int i = 0; i < 8 && i < ranked.Count; i++)
                if (Place(k.Prefab, ranked[i].Cell, k.Price, m, (randomPlacement ? "random" : exceptional ? "exceptional spot" : "needed") + $" (rank {i + 1})", ranked[i].Score))
                {
                    if (k.Info != null) addedPower += TowerPower(k.Info, k.Info.Damage, k.Info.Interval, ranked[i].Score);
                    if (!placedScores.TryGetValue(k.Type, out seen)) placedScores[k.Type] = seen = new List<double>();
                    seen.Add(ranked[i].Score);
                    return true;
                }
            return false;
        }

        /// <summary>Builds and pays; a tower gets its role (and target priorities) at once.</summary>
        /// <summary>Why and when each tower was built, and its spot's score then (for the placement report).</summary>
        private readonly Dictionary<Tower, (int Wave, double Score, string Why)> placedWhy = new Dictionary<Tower, (int, double, string)>();

        private bool Place(GameObject prefab, Vector2Int c, int price, BotMap m, string why = "?", double score = double.NaN)
        {
            int gold0 = ResourceManager.instance.gold;
            GameObject go = DevConsole.BuildAt(prefab.name, c.x, c.y, true, out _);
            m.Taken(c);
            if (go == null) return false;
            if (Verbose) Plugin.Log.LogInfo($"#autobuy {prefab.name} at {c.x},{c.y}: price {price}, gold {gold0} -> {ResourceManager.instance.gold}");
            Tower t = go.GetComponent<Tower>();
            if (t != null)
            {
                placedWhy[t] = (SpawnManager.instance.level, double.IsNaN(score) ? m.Score(t.transform.position, t.range) : score, why);
                DamageTracker.instance?.AddCost(t.towerType, price);
                roles[t] = RoleFor(t.towerType, m.ProgressAt(c));
            }
            return true;
        }

        /// <summary>
        /// The placement report at a run's end (playtester: check every tower against the map). For each tower: where
        /// (cell, height), its range, how much track it reaches now (track cells in range, the coverage the bot scores, the
        /// spread from early to late in the walk), when and why it was built, and its spot's score then. Towers reaching
        /// under a third of their kind's median, or no track at all, are flagged. Written to console/bot_placement.txt
        /// (one block per run) and printed as #autoplace lines.
        /// </summary>
        public void PlacementReport()
        {
            BotMap m = BotMap.Build();
            var rows = new List<(Tower T, int Cells, double Cover, float Spread)>();
            foreach (Tower t in FindObjectsOfType<Tower>())
            {
                if (t == null || t.range <= 0f) continue;
                Vector3 p = t.transform.position;
                float r2 = t.range * t.range, lo = 1f, hi = 0f;
                int cells = 0;
                foreach (BotMap.Sample s in m.Samples)
                {
                    Vector3 d = s.P - p;
                    if (d.sqrMagnitude > r2) continue;
                    cells++;
                    lo = Mathf.Min(lo, s.Progress);
                    hi = Mathf.Max(hi, s.Progress);
                }
                rows.Add((t, cells, m.Coverage(p, t.range), cells > 0 ? hi - lo : 0f));
            }
            var median = rows.GroupBy(r => r.T.towerType).ToDictionary(g => g.Key, g =>
            {
                var v = g.Select(r => r.Cover).OrderBy(x => x).ToList();
                return v[v.Count / 2];
            });
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"== run {runIndex} (seed {seed}) wave {SpawnManager.instance.level}: {rows.Count} towers, track samples {m.Samples.Count}, routes {m.Routes}");
            sb.AppendLine("type          cell     y     range cells cover  med   spread built why (score then)");
            int flagged = 0;
            foreach (var r in rows.OrderBy(r => r.T.towerType.ToString()).ThenBy(r => r.Cover))
            {
                Vector3 p = r.T.transform.position;
                bool low = r.Cells == 0 || r.Cover < median[r.T.towerType] / 3;
                if (low) flagged++;
                string built = placedWhy.TryGetValue(r.T, out var w) ? $"w{w.Wave,-3} {w.Why} ({w.Score:0.0})" : "(not by the bot)";
                sb.AppendLine($"{r.T.towerType,-13} {Mathf.RoundToInt(p.x),3},{Mathf.RoundToInt(p.z),-4} {p.y,4:0.00} {r.T.range,5:0.0} {r.Cells,5} {r.Cover,6:0.0} {median[r.T.towerType],5:0.0} {r.Spread,5:0.00}  {built}{(low ? "  <-- LOW" : "")}");
            }
            sb.AppendLine($"flagged {flagged} of {rows.Count}");
            string text = sb.ToString();
            foreach (string l in text.Split('\n')) if (l.Trim().Length > 0) Plugin.Log.LogInfo("#autoplace " + l.TrimEnd());
            DevConsole.Print($"#autoplace run {runIndex}: {flagged} of {rows.Count} towers reach under a third of their kind's median coverage (console/bot_placement.txt)");
            System.IO.File.AppendAllText(System.IO.Path.Combine(DevConsole.ConsoleDir, "bot_placement.txt"), text);
        }

        // ------------------------------------------------------------------ merchants

        private bool TryMerchant(ResourceManager rm, int cheapestPrice)
        {
            foreach (Pois.Merchant mer in FindObjectsOfType<Pois.Merchant>().Where(x => x != null && !x.Closed))
            {
                List<Treasures.TreasureDef> stock = mer.Stock;
                int best = -1;
                double bestValue = 0;
                for (int i = 0; i < stock.Count; i++)
                {
                    if (stock[i] == null || mer.Bought(i) || mer.Blocked(i) != null) continue;
                    int price = mer.PriceOf(i);
                    if (rm.gold < price + cheapestPrice) continue;
                    double v = ValueOf(stock[i]) * Fit(stock[i]);
                    if (v >= 8 && v > bestValue) { bestValue = v; best = i; }
                }
                if (best >= 0 && mer.Buy(best)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ one purchase

        private bool Spend(SpawnManager sm)
        {
            ResourceManager rm = ResourceManager.instance;
            List<Kind> kinds = UnlockedTowers();
            if (kinds.Count == 0) return false;
            BotMap.ForgetRanges();
            Tower[] towers = FindObjectsOfType<Tower>().Where(t => t != null).ToArray();
            int cheapestPrice = kinds.Min(k => k.Price);
            if (!sm.combat)
            {
                FeedTraps(towers);
                if (TryMerchant(rm, cheapestPrice)) return true;
            }
            var w = Coming();
            double spare = ManaSupply() - ManaDemand(towers);
            bool manaBuildable = UnlockedBuildings().Any(b => b.What == BuildingKind.Siphon || b.What == BuildingKind.Bank);
            // The kind it wants, kept for a wave so it can save up for a dear one.
            Kind wanted = target != null ? kinds.FirstOrDefault(k => k.Prefab == target) : null;
            if (wanted == null || sm.level > targetSince + 1)
            {
                var ranked = kinds.OrderByDescending(k => KindValue(k, towers, w, spare, manaBuildable)).ToList();
                wanted = ranked.Count > 1 && rng.NextDouble() < 0.25 ? ranked[1] : ranked[0];
                target = wanted.Prefab;
                targetSince = sm.level;
            }
            // Gold goes out only while the defence needs more (houses aside): the mana for the tower it wants counts only
            // when it is about to build it, and levels only then too (before: up to 27 siphons and 76 levels a run).
            bool needs = NeedsMore(sm, out _);
            // While the defence is short, mana only for a mana tower it is about to build: towers first.
            bool manaFirst = !needs || wanted.UsesMana;
            bool savingForMana = false;
            if (manaFirst && TryMana(towers, rm, cheapestPrice, needs ? KindManaUse(wanted) : 0, out savingForMana)) return true;
            if (savingForMana) return false;
            if (TryHaunted(rm)) return true;
            if (sm.level == 0) return Opening(kinds, rm);
            if (TryHouse(kinds, wanted, rm)) return true;
            if (needs && TryLevel(towers, rm, cheapestPrice)) return true;

            Kind build = wanted;
            // It saves up for the kind it wants for a wave; after that, the best kind it can afford.
            if (rm.gold < build.Price)
            {
                if (sm.level <= targetSince) return false;
                Kind alt = kinds.Where(k => k.Price <= rm.gold).OrderByDescending(k => KindValue(k, towers, w, spare, manaBuildable)).FirstOrDefault();
                if (alt == null) return false;
                build = alt;
            }
            if (!BuildTower(build, Map(), sm, rm)) return false;
            if (build == wanted) target = null;
            return true;
        }
    }
}
