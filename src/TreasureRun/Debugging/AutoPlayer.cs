using System;
using System.Collections.Generic;
using System.Linq;
using TreasureRun.Core;
using TreasureRun.Recording;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>The bot's handicap: its towers deal (1 + handicap × wave) times their damage, in every mode.</summary>
    [HarmonyLib.HarmonyPatch]
    internal static class AutoPlayerPatches
    {
        [HarmonyLib.HarmonyPostfix, HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Low), HarmonyLib.HarmonyPatch(typeof(Tower), nameof(Tower.SetStats))]
        private static void TowerSetStatsPostfix(Tower __instance)
        {
            if (!AutoPlayer.Running || AutoPlayer.Handicap <= 0f || SpawnManager.instance == null) return;
            __instance.damage = Mathf.RoundToInt(__instance.damage * (1f + AutoPlayer.Handicap * SpawnManager.instance.level));
        }
    }

    /// <summary>
    /// A bot that plays whole runs (console <c>autoplay</c>, docs/custom-waves-plan.md §17-19), to check that a run is
    /// beatable without a human, the castle mortal (no god mode). It plays like the playtester:
    ///  - spending (AutoPlayerBuild.cs): merchants, mana for its mana towers and Lightning Traps, Haunted Houses by
    ///    graves, a defender for every house, specialist levels only when a damage layer is missing, else the tower kind
    ///    worth most per gold for the coming waves on the cell whose real range covers the most track per monster
    ///    (AutoPlayerMap.cs); <c>random</c> places anywhere near the track (a poor player);
    ///  - target priorities for every tower it builds: shield specialists at the front, armor in the middle, health
    ///    near the castle, area towers into the crowd;
    ///  - picks: unlocks valued by what the board lacks (shield damage, area, a mana source, mana towers once there is
    ///    mana, Haunted Houses with graves about), cards and treasures by the balance framework's value at this wave,
    ///    treasures for a tower kind by how much of the board it is; <c>randompicks</c> picks at random;
    ///  - the map grown down one long branch at 1 lane, so the lanes differ in length and the monsters arrive staggered
    ///    (with more lanes, every lane first gets some length);
    ///  - an optional handicap (<c>h=0.02</c>): its towers deal that much more damage per wave; off by default.
    /// Each wave's outcome is printed (and goes to console/out.txt); runs it plays are flagged as automated.
    /// </summary>
    internal sealed partial class AutoPlayer : MonoBehaviour
    {
        private static AutoPlayer instance;

        private System.Random rng;
        private float speed = 3f;
        private int runsLeft, seed, runIndex;
        private float nextAct, nextSpend;
        private bool wasCombat, finished;
        private int lastLevel, healthAtStart, lastWaveLoss, goldAtWaveEnd;
        private readonly List<string> results = new List<string>();
        private GameManager ended; // the game that just ended: wait for the restart's new one
        private GameObject target; // the tower kind it saves up for
        private int targetSince;   // the wave it chose it
        private bool randomPlacement, randomPicks;
        /// <summary>Extra damage per wave for the bot's towers (0: none).</summary>
        public static float Handicap { get; private set; }

        public static bool Running => instance != null;

        public static void Begin(int seed, float speed, int runs, bool randomPlacement = false, bool randomPicks = false, float handicap = 0f)
        {
            if (instance == null)
            {
                var go = new GameObject("TR_AutoPlayer");
                DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                instance = go.AddComponent<AutoPlayer>();
            }
            instance.seed = seed;
            instance.rng = new System.Random(seed);
            instance.speed = speed;
            instance.runsLeft = Math.Max(1, runs);
            instance.randomPlacement = randomPlacement;
            instance.randomPicks = randomPicks;
            Handicap = handicap;
            instance.runIndex = 1;
            instance.results.Clear();
            instance.ResetRun();
            DevConsole.Print($"#autoplay started: seed {seed}, speed {speed}, {runs} run(s), {(randomPlacement ? "random" : "coverage")} placement, " +
                             $"{(randomPicks ? "random" : "rated")} picks, handicap {handicap:0.###} a wave.");
        }

        public static void Stop(string why)
        {
            if (instance == null) return;
            Time.timeScale = 1f;
            Handicap = 0f;
            DevConsole.Print($"#autoplay stopped ({why}). " + string.Join(" | ", instance.results));
            Destroy(instance.gameObject);
            instance = null;
        }

        /// <summary>The placement report of the running bot's board now (see PlacementReport).</summary>
        public static string Placement()
        {
            if (instance == null) return "autoplay is off.";
            instance.PlacementReport();
            return "written to console/bot_placement.txt and the log (#autoplace)";
        }

        public static string Status() => instance == null ? "autoplay is off." :
            $"autoplay: run {instance.runIndex}, wave {(SpawnManager.instance != null ? SpawnManager.instance.level : 0)}, {instance.runsLeft} run(s) left. " + string.Join(" | ", instance.results);

        private void ResetRun()
        {
            wasCombat = false;
            finished = false;
            roles.Clear();
            placedScores.Clear();
            placedWhy.Clear();
            powerLevel = -1;
            levelsBought = 0;
            lastWaveLoss = goldAtWaveEnd = 0;
            lastLevel = -1;
            nextAct = nextSpend = 0;
            map = null;
            target = null;
        }

        private void Update()
        {
            GameManager gm = GameManager.instance;
            SpawnManager sm = SpawnManager.instance;
            if (gm == null || sm == null || ResourceManager.instance == null || CardManager.instance == null || gm == ended) return;
            if (finished) return;
            if (Time.timeScale > 0 && Math.Abs(Time.timeScale - speed) > 0.01f) Time.timeScale = speed;
            if (lastLevel < 0) { lastLevel = sm.level; healthAtStart = gm.health; RunRecorder.MarkAutomated("autoplay"); }

            if (gm.gameOver) { EndRun(gm, sm, $"defeat at wave {sm.level}"); return; }
            if (sm.level >= Waves.WaveBookLogic.LastWave && !sm.combat && !sm.enemiesLeftToSpawn && sm.currentEnemies.Count == 0)
            {
                EndRun(gm, sm, $"victory, castle {gm.health / 10}/{gm.maxHealth / 10}");
                return;
            }

            // A wave just ended: its line.
            if (wasCombat && !sm.combat)
            {
                lastWaveLoss = healthAtStart - gm.health;
                goldAtWaveEnd = ResourceManager.instance.gold;
                DevConsole.Print($"#auto wave {sm.level}: castle {gm.health / 10}/{gm.maxHealth / 10} (lost {(healthAtStart - gm.health) / 10}), " +
                                 $"gold {ResourceManager.instance.gold}, {Board()}");
            }
            if (!wasCombat && sm.combat)
            {
                healthAtStart = gm.health;
                if (Handicap > 0f && TowerManager.instance != null) TowerManager.instance.UpdateAllTowers(); // the handicap grows with the wave
            }
            wasCombat = sm.combat;

            if (Time.unscaledTime < nextAct) return;
            nextAct = Time.unscaledTime + 0.15f;
            ApplyRoles();

            if (TreasureRunMode.Active && TreasureOfferUI.IsShowing)
            {
                var offer = TreasureOfferUI.CurrentOffer;
                if (offer.Count > 0) CardManager.instance.ActivateCard(randomPicks ? rng.Next(offer.Count) : Best(offer.Count, i => ValueOf(offer[i]) * Fit(offer[i])));
                return;
            }
            if (CardManager.instance.drawingCards)
            {
                PickCard();
                return;
            }
            if (OpenChest()) return;
            if (ChopTree()) return;

            // One purchase a tick (a new tower counts from its next frame on); the next wave once nothing is left to buy.
            if (Time.unscaledTime < nextSpend) return;
            bool bought = Spend(sm);
            nextSpend = Time.unscaledTime + (sm.combat ? 1f : 0.05f);
            if (!bought && !sm.combat && !sm.enemiesLeftToSpawn && sm.currentEnemies.Count(e => e != null) == 0 && sm.level < Waves.WaveBookLogic.LastWave)
                NextWave(sm);
        }

        private void EndRun(GameManager gm, SpawnManager sm, string result)
        {
            finished = true;
            ended = gm;
            string line = $"run {runIndex} (seed {seed}{(Handicap > 0 ? $", handicap {Handicap:0.###}" : "")}): {result}, {Board()}, {levelsBought} levels bought";
            results.Add(line);
            DevConsole.Print("#autoplay " + line);
            try { PlacementReport(); } catch (Exception e) { Plugin.Log.LogError("placement report: " + e); }
            runsLeft--;
            if (runsLeft <= 0) { Stop("done"); return; }
            runIndex++;
            Time.timeScale = 1f;
            ResetRun();
            DevConsole.Execute("restart");
        }

        private static string Board()
        {
            Tower[] towers = FindObjectsOfType<Tower>();
            string kinds = string.Join(" ", towers.GroupBy(t => t.towerType).OrderByDescending(g => g.Count())
                .Select(g => $"{g.Count()} {g.Key} (lv {g.Average(t => t.level):0.#})"));
            int treasures = TreasureRunMode.Active ? Treasures.TreasureInventory.TotalOwned : 0;
            int siphons = FindObjectsOfType<ManaSiphon>().Length, banks = FindObjectsOfType<ManaBank>().Length, haunted = FindObjectsOfType<HauntedHouse>().Length;
            int defended = SpawnManager.instance.houses.Count(h => h != null && BotMap.DefendersOf(h) > 0), houses = SpawnManager.instance.houses.Count(h => h != null);
            return $"{towers.Length} towers: {kinds}; {treasures} treasures; mana {ManaSupply():0.#}/s ({siphons} siphons, {banks} banks); " +
                   $"{haunted} haunted; houses {defended}/{houses} defended";
        }

        // ------------------------------------------------------------------ picks

        private void PickCard()
        {
            CardManager cm = CardManager.instance;
            int n = cm.cardHolders.Count(h => h != null && h.activeSelf);
            if (n <= 0) return;
            int pick = randomPicks ? rng.Next(n)
                : Best(n, i => LevelUpTreasureSlots.Get(i) is Treasures.TreasureDef t ? ValueOf(t) * Fit(t) : ValueOf(cm.cards[i]));
            cm.ActivateCard(pick);
        }

        /// <summary>The index with the highest value (ties: the first).</summary>
        private static int Best(int n, Func<int, double> value)
        {
            int best = 0;
            double v = double.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                double x = value(i);
                if (x > v) { v = x; best = i; }
            }
            return best;
        }

        /// <summary>The balance framework's value of an item taken now: its value curve at this wave, times its breadth.</summary>
        private static double ValueNow(Balance.Rating r)
        {
            if (r == null || r.Unrated) return 0;
            if (r.Curve == null || r.Curve.Length == 0) return r.Points;
            int wave = SpawnManager.instance != null ? SpawnManager.instance.level + 1 : 1;
            int i = Mathf.Clamp(wave - r.OfferFrom, 0, r.Curve.Length - 1);
            return r.Curve[i] * r.Factor;
        }

        /// <summary>
        /// The framework's value with crowd control counted double (playtester: slows and freezes buy the whole defence
        /// time, more than the framework's points say).
        /// </summary>
        private static double WithControl(Balance.Rating r)
        {
            double v = ValueNow(r);
            return r == null || r.Split == null || r.Split.Length < 2 ? v : v * (1 + r.Split[1] / 100.0);
        }

        private static double ValueOf(Treasures.TreasureDef t)
        {
            try { return t == null ? 0 : WithControl(Balance.Game.BalanceGame.Rate(Balance.Game.BalanceGame.Treasure(t))); }
            catch (Exception e) { Plugin.Log.LogWarning($"autoplay: rating {t?.Id} failed: {e.Message}"); return 0; }
        }

        /// <summary>A mana income beyond the kit's: a siphon or bank built or unlocked, or Sorcery (percent regeneration).</summary>
        private static bool HasManaSource(bool countingSorcery = true) =>
            UnlockedBuildings().Any(b => b.What == BuildingKind.Siphon || b.What == BuildingKind.Bank) ||
            (countingSorcery && ResourceManager.instance != null && ResourceManager.instance.manaMaxRegenPercent > 0f);

        private static readonly Dictionary<string, TowerType> TowerTags = new Dictionary<string, TowerType>
        {
            ["ballista"] = TowerType.Crossbow, ["mortar"] = TowerType.Morter, ["tesla"] = TowerType.TeslaCoil, ["radar"] = TowerType.Radar,
            ["frost"] = TowerType.Frost, ["flame"] = TowerType.FlameThrower, ["poison"] = TowerType.PoisonSprayer, ["shredder"] = TowerType.Shredder,
            ["cannon"] = TowerType.Cannon, ["obelisk"] = TowerType.Obelisk, ["encampment"] = TowerType.Encampment, ["monument"] = TowerType.Monument,
            ["lookout"] = TowerType.Lookout, ["vampire"] = TowerType.VampireLair, ["particle"] = TowerType.ParticleCannon,
        };

        /// <summary>
        /// How well a treasure fits the board: one for a tower kind (by tag, or an ascension's tower) counts by that kind's
        /// share of the towers (nothing much without one); others count fully.
        /// </summary>
        private static double Fit(Treasures.TreasureDef t)
        {
            if (t == null) return 0;
            TowerType? kind = null;
            Ascensions.AscensionDef asc = Ascensions.AscensionRegistry.ForTreasure(t);
            if (asc != null) kind = Ascensions.AscensionTargets.TowerTypeOf(asc.Target);
            else foreach (string tag in t.Tags) if (TowerTags.TryGetValue(tag, out TowerType k)) { kind = k; break; }
            if (asc != null && kind == null) return 0.3; // a building's ascension: it builds few buildings
            if (kind == null) return 1;
            Tower[] towers = FindObjectsOfType<Tower>();
            int own = towers.Count(x => x != null && x.towerType == kind.Value);
            if (own == 0) return 0.15;
            return Math.Min(2, 0.5 + 2.0 * own / Math.Max(1, towers.Length));
        }

        /// <summary>
        /// A card's value. Unlocks by what the board lacks: new tower kinds while it has few, shield damage before shield
        /// waves, area while it has none, a mana source (more with mana towers or a Lightning Trap about), mana towers once
        /// mana comes in, a Haunted House with graves about. Vanilla cards by the framework; custom cards a middling card's.
        /// </summary>
        private double ValueOf(UpgradeCard c)
        {
            if (c == null) return 0;
            string title = Cards.CardPool.TitleOf(c);
            if (title.StartsWith("Tower - ") || title.StartsWith("Building - ")) return UnlockValue(c, title);
            if (c is Cards.CustomCard) return 3;
            // Mana: Sorcery is a source while there is none (not a scalable one); cards that spend mana are worth little without one.
            if (title.StartsWith("Sorcery") && !HasManaSource()) return 30;
            double v;
            try { v = WithControl(Balance.Game.BalanceGame.Rate(Balance.Game.BalanceGame.Vanilla(c, true))); }
            catch (Exception e) { Plugin.Log.LogWarning($"autoplay: rating {c.title} failed: {e.Message}"); return 0; }
            if (title.StartsWith("Mana ") && !title.StartsWith("Mana Cycling") && !HasManaSource()) v *= 0.3;
            return v;
        }

        private double UnlockValue(UpgradeCard c, string title)
        {
            List<Kind> kinds = UnlockedTowers();
            Tower[] towers = FindObjectsOfType<Tower>().Where(t => t != null).ToArray();
            bool manaSource = HasManaSource(), building = HasManaSource(false);
            bool trap = Traps().Count > 0;
            if (title.StartsWith("Building - "))
            {
                // Siphons and banks scale (Sorcery doesn't): worth a lot until it has one of them.
                if (title.Contains("Siphon") || title.Contains("Bank"))
                    return building ? 5 : 30 + (kinds.Any(k => k.UsesMana) ? 15 : 0) + (trap ? 20 : 0);
                if (title.Contains("Haunted")) return FindObjectsOfType<Grave>().Length >= 3 ? 25 : 3;
                return 2; // University, Mine: not used by the bot
            }
            string name = title.Substring("Tower - ".Length).Trim();
            Balance.TowerInfo info = Balance.TowerData.All.FirstOrDefault(i => i.Name == name);
            // A treasure from a level-up is usually better than one more kind once it has a few (the playtester).
            double v = kinds.Count < 4 ? 25 : kinds.Count < 7 ? 12 : 5;
            if (info == null) return v;
            var w = Coming();
            bool shieldCovered = kinds.Any(k => k.Info != null && k.Info.ShieldMult > k.Info.HealthMult);
            if (info.ShieldMult > info.HealthMult && !shieldCovered) v += 20 + 30 * w.S;
            if (info.ArmorMult > info.HealthMult && !kinds.Any(k => k.Info != null && k.Info.ArmorMult > k.Info.HealthMult)) v += 10;
            bool area = info.Shape != Balance.AttackShape.Single && info.Shape != Balance.AttackShape.Mark && info.Shape != Balance.AttackShape.Plane;
            double areaShare = Castles.CastleRuntime.Behaviour is Castles.CastleTownBehaviour ? 0.5 : 0.25; // Castle Town: 1.5x monsters
            if (area && towers.Count(t => IsArea(t.towerType)) < areaShare * Math.Max(1, towers.Length)) v += 8;
            if (info.ManaRate > 0 || info.ManaPerSecond > 0) v += manaSource ? 10 : -12;
            // Crowd control: the first Frost Keeps are worth a lot even before mana comes (it hopes for a source later).
            if (info.Kind == Balance.TowerKind.Frost) v += 25;
            if (info.Kind == Balance.TowerKind.Lookout) v -= 10;
            return v;
        }

        private bool OpenChest()
        {
            if (!TreasureRunMode.Active) return false;
            // A blueprint (wave 5's Goblin Architect) opens a card choice of unlocks: picked like a level-up.
            Waves.BlueprintPickup blueprint = Waves.BlueprintPickup.All.FirstOrDefault(b => b != null);
            if (blueprint != null && !CardManager.instance.drawingCards && !TreasureOfferUI.IsShowing)
            {
                blueprint.SpawnUI();
                return true;
            }
            TreasureChest chest = FindObjectsOfType<TreasureChest>().FirstOrDefault();
            if (chest == null) return false;
            for (int i = 0; i < Patches.CardAndChestPatches.OffersPerChest; i++) TreasureOfferUI.RequestOffer();
            Destroy(chest.gameObject);
            return true;
        }

        /// <summary>Trees are chopped (vanilla: level² gold) from this wave on, when they pay well.</summary>
        public const int ChopFromWave = 15;

        /// <summary>
        /// Like the playtester: trees are left standing until they pay well (level² gold, from wave
        /// <see cref="ChopFromWave"/>), except in the Druid Grove, where a chop heals the castle: there it chops whenever
        /// the castle is missing at least a chop's healing. In the grove a tree also hastes the towers beside it, so it
        /// only chops spare trees (<see cref="SpareTree"/>).
        /// </summary>
        private bool ChopTree()
        {
            GameManager gm = GameManager.instance;
            bool grove = Castles.CastleRuntime.Behaviour is Castles.DruidGroveBehaviour;
            bool hurt = grove && gm.health + 10 * Castles.DruidGroveBehaviour.HealPerChop <= gm.maxHealth;
            if (!hurt && SpawnManager.instance.level < ChopFromWave) return false;
            IEnumerable<TreeSpawn> trees = FindObjectsOfType<TreeSpawn>().Where(t => t != null && t.gameObject.activeInHierarchy);
            if (grove)
            {
                var towerCells = new HashSet<Vector2Int>(FindObjectsOfType<Tower>().Where(t => t != null).Select(t => Cell(t.transform.position)));
                trees = trees.Where(t => SpareTree(t, towerCells));
            }
            TreeSpawn tree = trees.FirstOrDefault();
            if (tree == null) return false;
            tree.SpawnUI();
            TreeUI ui = FindObjectsOfType<TreeUI>().FirstOrDefault();
            if (ui == null) return false;
            ui.Chop();
            return true;
        }

        private static Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));

        private int greatSpotLevel = -1;
        private double greatSpotScore;
        private float greatSpotRange;

        /// <summary>
        /// Druid Grove: a tree worth chopping has no tower beside it (it would lose its haste) and no great tower spot
        /// beside it (a free cell scoring at least 70% of the map's best, for the board's median range; worked out once a
        /// wave), where a tower would want the haste later.
        /// </summary>
        private bool SpareTree(TreeSpawn tree, HashSet<Vector2Int> towerCells)
        {
            Vector2Int c = Cell(tree.transform.position);
            var sides = new[] { c + Vector2Int.right, c + Vector2Int.left, c + Vector2Int.up, c + Vector2Int.down };
            if (sides.Any(towerCells.Contains)) return false;
            BotMap m = Map();
            if (greatSpotLevel != SpawnManager.instance.level)
            {
                greatSpotLevel = SpawnManager.instance.level;
                List<float> ranges = FindObjectsOfType<Tower>().Where(t => t != null && t.range > 0f).Select(t => t.range).OrderBy(r => r).ToList();
                greatSpotRange = ranges.Count > 0 ? ranges[ranges.Count / 2] : 5f;
                greatSpotScore = 0;
                foreach (Vector2Int cell in m.CellsNear(greatSpotRange))
                {
                    float? ch = m.Height(cell);
                    if (ch != null) greatSpotScore = Math.Max(greatSpotScore, m.Score(new Vector3(cell.x, ch.Value, cell.y), greatSpotRange));
                }
            }
            foreach (Vector2Int side in sides)
            {
                float? h = m.Height(side);
                if (h != null && m.Score(new Vector3(side.x, h.Value, side.y), greatSpotRange) >= 0.7 * greatSpotScore) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ roles and target priorities

        private enum Role { Shield, Armor, Health, Area }

        private readonly Dictionary<Tower, Role> roles = new Dictionary<Tower, Role>();

        /// <summary>Targeting per role: specialists skip what they can't hurt; area towers aim into the crowd, not at its front.</summary>
        private static Tower.Priority[] PrioritiesOf(Role role)
        {
            switch (role)
            {
                case Role.Shield: return new[] { Tower.Priority.MostShield, Tower.Priority.LeastArmor, Tower.Priority.Progress };
                case Role.Armor: return new[] { Tower.Priority.LeastShield, Tower.Priority.MostArmor, Tower.Priority.Progress };
                case Role.Area: return new[] { Tower.Priority.MostHealth, Tower.Priority.Slowest, Tower.Priority.MostArmor };
                default: return new[] { Tower.Priority.LeastShield, Tower.Priority.LeastArmor, Tower.Priority.Progress };
            }
        }

        /// <summary>Vanilla resets priorities in Tower.Start, so they are set (again) every tick for every tower.</summary>
        private void ApplyRoles()
        {
            foreach (Tower t in FindObjectsOfType<Tower>())
                if (t != null && !roles.ContainsKey(t)) roles[t] = RoleFor(t.towerType, 0.5f); // towers it didn't place itself
            foreach (var kv in roles.ToList())
            {
                if (kv.Key == null) { roles.Remove(kv.Key); continue; }
                Tower.Priority[] want = PrioritiesOf(kv.Value);
                for (int i = 0; i < 3 && i < kv.Key.priorities.Length; i++) kv.Key.priorities[i] = want[i];
            }
        }

        private static bool IsArea(TowerType type) =>
            type == TowerType.Morter || type == TowerType.TeslaCoil || type == TowerType.FlameThrower || type == TowerType.Cannon ||
            type == TowerType.PoisonSprayer || type == TowerType.Frost || type == TowerType.Shredder || type == TowerType.VampireLair;

        /// <summary>
        /// Area towers aim into crowds; a kind that hits shields (armor) harder than health is a shield (armor) specialist
        /// wherever it stands; other single-target towers specialise by where they stand on the track.
        /// </summary>
        private static Role RoleFor(TowerType type, float progress)
        {
            if (IsArea(type)) return Role.Area;
            Balance.TowerInfo i = Enum.TryParse(type.ToString(), out Balance.TowerKind k) ? Balance.TowerData.Get(k) : null;
            if (i != null && i.ShieldMult > i.HealthMult) return Role.Shield;
            if (i != null && i.ArmorMult > i.HealthMult) return Role.Armor;
            return progress < 0.35f ? Role.Shield : progress < 0.7f ? Role.Armor : Role.Health;
        }

        // ------------------------------------------------------------------ growing the map

        /// <summary>
        /// The playtester's rules: at 1 lane the map grows down one long branch, so the lanes a fork leaves behind stay
        /// short and monsters from different entrances arrive at different times (lanes of the same length make them
        /// arrive together and crowd the defence). When entrances are within <see cref="StaggerGap"/> of each other in
        /// length (a fresh fork, two forks side by side), the one heading back towards the defences grows, which makes it
        /// the long lane, winding back past the towers; otherwise the longest grows. With more lanes, the shortest grows
        /// first until every lane is 30 long (monsters shouldn't spawn by the castle).
        /// </summary>
        private void NextWave(SpawnManager sm)
        {
            if (TreasureOfferUI.IsShowing || CardManager.instance.drawingCards) return;
            TileSpawnLocation[] spots = FindObjectsOfType<TileSpawnLocation>().Where(s => s != null && s.gameObject.activeInHierarchy).ToArray();
            if (spots.Length == 0) { sm.StartNextWave(); return; }
            TileSpawnLocation pick = randomPlacement ? spots[rng.Next(spots.Length)] : PlannedSpot().Spot;
            if (Verbose) Plugin.Log.LogInfo($"#autobuy expand at {pick.transform.position}{(IsNest(pick) ? " (Lizard Nest)" : "")}; last {WaveWatch.Last}");
            pick.SpawnTile();
        }

        private static bool IsNest(TileSpawnLocation s)
        {
            var omen = Pois.PoiDirector.OmenAt(s.posX, s.posY);
            return omen != null && omen.Id == Pois.LizardNestLogic.Id;
        }

        /// <summary>
        /// Where it means to grow the map next (see <see cref="NextWave"/>). A Lizard Nest omen is taken only when the
        /// defence looks adequate even by the stricter NestDepth; otherwise another button if there is one.
        /// </summary>
        private (TileSpawnLocation Spot, bool Nest) PlannedSpot()
        {
            TileSpawnLocation[] spots = FindObjectsOfType<TileSpawnLocation>().Where(s => s != null && s.gameObject.activeInHierarchy).ToArray();
            if (spots.Length == 0) return (null, false);
            var byLength = spots.Select(s => (s, len: RouteLengthAt(s.transform.position), toward: ToDefences(s.transform.position), nest: IsNest(s)))
                .OrderBy(x => x.len).ToList();
            if (byLength.Count > 1 && byLength.Any(x => x.nest) && !NestSafe()) byLength = byLength.Where(x => !x.nest).ToList();
            bool multiLane = GameManager.instance.gameMode > 1;
            // Entrances whose lanes are about as long as another's arrive together: grow one of them (the one heading
            // back towards the defences) to keep them staggered.
            var close = byLength.Where(x => byLength.Any(y => y.s != x.s && Math.Abs(y.len - x.len) < StaggerGap)).ToList();
            var pick = multiLane && byLength[0].len < 30f ? byLength[0]
                     : close.Count > 0 ? close.OrderBy(x => x.toward).First()
                     : byLength[byLength.Count - 1]; // the dedicated long lane
            return (pick.s, pick.nest);
        }

        /// <summary>Whether the last wave left room for a Lizard Nest's extra monsters (predicted depth under NestDepth, no weak spot).</summary>
        private static bool NestSafe() =>
            PredictedDepth(SpawnManager.instance) < NestDepth && WeakAgainst(FindObjectsOfType<Tower>().Where(t => t != null).ToArray()) == null;

        /// <summary>Lanes closer than this in length count as arriving together.</summary>
        private const float StaggerGap = 8f;

        /// <summary>How far an Expand button is from its defences (the centre of its towers; the castle before any).</summary>
        private static float ToDefences(Vector3 at)
        {
            Tower[] towers = FindObjectsOfType<Tower>().Where(t => t != null).ToArray();
            Vector3 c = towers.Length == 0 ? Vector3.zero : towers.Aggregate(Vector3.zero, (s, t) => s + t.transform.position) / towers.Length;
            return new Vector2(at.x - c.x, at.z - c.z).magnitude;
        }

        /// <summary>Length of the route that starts at the spawn point nearest to <paramref name="at"/>.</summary>
        private static float RouteLengthAt(Vector3 at)
        {
            Waypoint w = SpawnManager.instance.spawnPoints.Where(p => p != null)
                .OrderBy(p => (p.transform.position - at).sqrMagnitude).FirstOrDefault();
            if (w == null) return float.MaxValue;
            List<Vector3> r = RunRecorder.Route(w);
            float length = 0;
            for (int k = 0; k + 1 < r.Count; k++) length += (r[k + 1] - r[k]).magnitude;
            return length;
        }
    }
}
