using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace TreasureRun.Waves
{
    /// <summary>
    /// Spawns the custom waves (docs/custom-waves-plan.md) in place of vanilla's random budget:
    ///  - SpawnManager.Spawn (the wave's coroutine) is swapped for <see cref="Run"/> while a book wave exists (1-45);
    ///    endless waves stay vanilla;
    ///  - the vanilla boss still comes from StartNextWave; the vanilla mini-boss call there is held back, and the wave's
    ///    mini-boss group calls it at its time instead (same monster, name, size, castle damage and chest);
    ///  - groups spawn on their schedule and lanes, with their stat multiplier and modifiers; counts follow the castle's
    ///    multiplier (Castle Town 1.5, a Colosseum champion wave 0);
    ///  - kill gold: each monster's vanilla gold (level + bonus) is scaled by its group's factor, so the wave pays its
    ///    target; monsters spawned by a battle cry (children, missiles) inherit their parent's factor;
    ///  - every monster of a Treasure Run wave, whoever spawns it (groups, boss, mini-boss, children, Lizard Nest
    ///    creatures, Colosseum champions; endless waves too), gets the wave's stat factor once, in Enemy.SetStats.
    /// </summary>
    [HarmonyPatch]
    internal static class WaveSpawner
    {
        /// <summary>A monster of a group spawned (for scenarios and the panel).</summary>
        public static event Action<Enemy, ResolvedGroup> Spawned;
        /// <summary>The wave being spawned, and whether its coroutine is still running.</summary>
        public static ResolvedWave Current { get; private set; }
        public static bool Spawning { get; private set; }

        private static readonly Dictionary<Enemy, float> goldFactor = new Dictionary<Enemy, float>();
        private static bool allowMiniBoss;
        private static float childFactor = -1f;
        private static Enemy lastSpawned;

        [HarmonyPrefix, HarmonyPatch(typeof(SpawnManager), nameof(SpawnManager.Spawn)), HarmonyPriority(Priority.Low)]
        private static bool SpawnPrefix(SpawnManager __instance, ref IEnumerator __result)
        {
            ResolvedWave r = CustomWaves.Resolve(__instance.level);
            if (r == null) return true;
            __result = Run(__instance, r);
            return false;
        }

        /// <summary>StartNextWave calls the vanilla mini-boss before the spawn; a book wave brings its own.</summary>
        [HarmonyPrefix, HarmonyPatch(typeof(SpawnManager), nameof(SpawnManager.SpawnMiniBoss))]
        private static bool SpawnMiniBossPrefix(SpawnManager __instance) =>
            allowMiniBoss || CustomWaves.Resolve(__instance.level) == null;

        [HarmonyPostfix, HarmonyPatch(typeof(SpawnManager), nameof(SpawnManager.SpawnEnemy))]
        private static void SpawnEnemyPostfix(Enemy __result) => lastSpawned = __result;

        /// <summary>
        /// Vanilla ends a wave only when its enemy list is empty, so a monster destroyed without being taken off it (by
        /// any code) would hold the wave forever. Treasure Run drops such entries every frame.
        /// </summary>
        [HarmonyPrefix, HarmonyPatch(typeof(SpawnManager), "Update")]
        private static void UpdatePrefix(SpawnManager __instance)
        {
            if (Core.TreasureRunMode.Active && __instance.combat) __instance.currentEnemies.RemoveWhere(e => e == null);
        }

        // ---- children inherit their parent's gold factor (BattleCry.Cry instantiates them and calls SetStats())

        [HarmonyPrefix, HarmonyPatch(typeof(BattleCry), "Cry")]
        private static void CryPrefix(BattleCry __instance)
        {
            Enemy parent = __instance.GetComponent<Enemy>();
            childFactor = parent != null && goldFactor.TryGetValue(parent, out float k) ? k : -1f;
        }

        [HarmonyFinalizer, HarmonyPatch(typeof(BattleCry), "Cry")]
        private static void CryFinalizer() => childFactor = -1f;

        [HarmonyPostfix, HarmonyPatch(typeof(Enemy), nameof(Enemy.SetStats), new[] { typeof(int) })]
        private static void SetStatsPostfix(Enemy __instance, int multiplier)
        {
            if (childFactor >= 0f && !goldFactor.ContainsKey(__instance)) SetGold(__instance, childFactor);
            if (!scaling && CustomWaves.Active && __instance.gameObject.name != DummyName && scaled.Add(__instance))
                Scale(__instance, multiplier, CustomWaves.StatFactorNow);
        }

        // ---- the stat factor: every monster of the wave (children too) tougher by WaveCurve.StatFactor for the run's lanes, endless by EndlessFactorFor

        private static readonly HashSet<Enemy> scaled = new HashSet<Enemy>();
        /// <summary>Scenario dummies (Debugging/Scenarios.Dummy) keep the stats they are given.</summary>
        public const string DummyName = "TR_Dummy";
        private static bool scaling;

        [HarmonyPrefix, HarmonyPatch(typeof(SpawnManager), nameof(SpawnManager.StartNextWave))]
        private static void StartNextWavePrefix() => scaled.Clear();

        /// <summary>Whether a monster got this wave's stat factor (scenarios).</summary>
        public static bool IsScaled(Enemy e) => scaled.Contains(e);

        private static void Scale(Enemy e, int multiplier, double f)
        {
            if (Math.Abs(f - 1) < 1e-3) return;
            e.baseHealth = Clamp(e.baseHealth * f);
            e.baseArmor = Clamp(e.baseArmor * f);
            e.baseShield = Clamp(e.baseShield * f);
            e.healthRegen = Clamp(e.healthRegen * f);
            e.armorRegen = Clamp(e.armorRegen * f);
            e.shieldRegen = Clamp(e.shieldRegen * f);
            scaling = true;
            try { e.SetStats(multiplier); }
            finally { scaling = false; }
        }

        // ---- the spawn coroutine

        private static IEnumerator Run(SpawnManager sm, ResolvedWave r)
        {
            sm.enemiesLeftToSpawn = true;
            Spawning = true;
            Current = r;
            goldFactor.Clear();
            float m = CustomWaves.CountMultiplier(r.Def.Number);
            var events = new List<(double T, int G, int I, int N)>();
            for (int gi = 0; gi < r.Groups.Count; gi++)
            {
                ResolvedGroup g = r.Groups[gi];
                int n = CustomWaves.CountOf(g, m);
                // The group keeps its length when the castle changes its count.
                double gap = n > 0 && g.Count > 0 ? g.Gap * g.Count / n : g.Gap;
                for (int i = 0; i < n; i++) events.Add((g.Start + gap * i, gi, i, n));
            }
            events.Sort((a, b) => a.T != b.T ? a.T.CompareTo(b.T) : a.G.CompareTo(b.G));
            Plugin.Log.LogInfo($"Custom wave {r.Def.Number} ({r.Def.Kind}{(r.Def.Name != null ? " " + r.Def.Name : "")}), classes {r.Classes}: " +
                               $"{events.Count} spawns over {r.Length:0.#} s, toughness {r.Toughness:0}, gold {r.Gold:0}.");

            var one = new Dictionary<int, Waypoint>();
            int round = 0;
            // Horde waves: the spread monsters' place in the whole wave picks their lane, in blocks.
            int blockTotal = r.Def.LaneBlocks ? events.Count(ev => !r.Groups[ev.G].Def.Chest && r.Groups[ev.G].Def.Route == LaneRoute.All) : 0;
            int blockIndex = 0;
            double t = 0;
            foreach (var e in events)
            {
                // Released by the wave's game time, frame by frame: waiting once per monster would lose up to a frame
                // each time and stretch a rush at high game speed.
                while (t < e.T) { yield return null; t += Time.deltaTime; }
                if (GameManager.instance == null || GameManager.instance.gameOver || sm == null) break;
                ResolvedGroup g = r.Groups[e.G];
                try
                {
                    if (g.Def.Chest) SpawnMiniBoss(sm, g);
                    else
                    {
                        Waypoint at = blockTotal > 0 && g.Def.Route == LaneRoute.All
                            ? Point(sm, LaneRoute.Rotate, e.G, blockIndex++, blockTotal, one, ref round)
                            : Point(sm, g.Def.Route, e.G, e.I, e.N, one, ref round);
                        if (at != null) SpawnOne(sm, g, at);
                    }
                }
                catch (Exception ex) { Plugin.Log.LogError($"Custom wave {r.Def.Number}: spawning {g.Monster} failed: {ex}"); }
            }
            Spawning = false;
            if (sm != null) sm.enemiesLeftToSpawn = false;
        }

        /// <summary>The spawn point for a group's i-th monster (of n) along its route.</summary>
        private static Waypoint Point(SpawnManager sm, LaneRoute route, int group, int i, int n, Dictionary<int, Waypoint> one, ref int round)
        {
            List<Waypoint> pts = sm.spawnPoints.Where(p => p != null)
                .OrderBy(p => p.transform.position.x).ThenBy(p => p.transform.position.z).ToList();
            if (pts.Count == 0) return null;
            // A new tile's waypoints learn their distance to the castle in their Start, a frame after the wave began.
            if (route == LaneRoute.Furthest || route == LaneRoute.Nearest)
                foreach (Waypoint p in pts) if (!p.trueDistance) p.UpdateDistance();
            switch (route)
            {
                case LaneRoute.Furthest: return pts.OrderByDescending(p => p.distanceFromEnd).First();
                case LaneRoute.Nearest: return pts.OrderBy(p => p.distanceFromEnd).First();
                case LaneRoute.One:
                    if (!one.TryGetValue(group, out Waypoint w) || w == null) one[group] = w = pts[UnityEngine.Random.Range(0, pts.Count)];
                    return w;
                case LaneRoute.Rotate: return pts[Mathf.Min(pts.Count - 1, i * pts.Count / Mathf.Max(1, n))];
                default: return pts[round++ % pts.Count]; // spread like vanilla, monster by monster over the points
            }
        }

        private static void SpawnMiniBoss(SpawnManager sm, ResolvedGroup g)
        {
            lastSpawned = null;
            allowMiniBoss = true;
            try { sm.SpawnMiniBoss(sm.level - 1); }
            finally { allowMiniBoss = false; }
            if (lastSpawned == null) return;
            SetGold(lastSpawned, (float)g.GoldFactor);
            Spawned?.Invoke(lastSpawned, g);
        }

        private static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();

        private static GameObject Prefab(SpawnManager sm, string monster)
        {
            if (prefabs.TryGetValue(monster, out GameObject p) && p != null) return p;
            foreach (GameObject[] list in new[] { sm.tier1, sm.tier2, sm.tier3, sm.tier4 })
                if (list != null)
                    foreach (GameObject go in list)
                        if (go != null && go.name == monster) return prefabs[monster] = go;
            throw new InvalidOperationException($"no prefab named {monster} in this run's tier lists");
        }

        private static void SpawnOne(SpawnManager sm, ResolvedGroup g, Waypoint at)
        {
            // SpawnEnemy calls SetStats, which already applies the wave's stat factor (base stats and regeneration).
            BearerLogic.Def bearer = BearerLogic.ByName(g.Monster);
            Enemy e = sm.SpawnEnemy(bearer != null ? BearerCreature.HostPrefab(sm) : Prefab(sm, g.Monster), at, 1);
            if (bearer != null) BearerCreature.Become(e, bearer, CustomWaves.StatFactorNow);
            Group d = g.Def;
            if (Math.Abs(g.Mult - 1) > 1e-3 || d.Shield > 0 || d.Armor > 0)
            {
                double own = (e.baseHealth + e.baseArmor + e.baseShield) * g.Mult;
                e.baseHealth = Clamp(e.baseHealth * g.Mult);
                e.baseArmor = Clamp(e.baseArmor * g.Mult);
                e.baseShield = Clamp(e.baseShield * g.Mult + own * d.Shield);
                if (d.Armor > 0)
                {
                    // Armored: that share of health and armor is armor, the same toughness.
                    int both = e.baseHealth + e.baseArmor;
                    int armor = Clamp(both * d.Armor);
                    if (armor > e.baseArmor) { e.baseArmor = armor; e.baseHealth = Math.Max(1, both - armor); }
                }
                e.SetStats(1);
            }
            if (d.Elite)
            {
                e.transform.localScale *= 1.5f;
                e.damageToTower += d.ExtraCastle;
                e.SetName("Elite " + CustomWaves.DisplayName(g.Monster));
            }
            if (d.Bearer)
            {
                // A chest bearer: a mini-boss that always drops a chest.
                e.SetName(CustomWaves.BearerName(g.Monster));
                if (bearer == null) e.deathObjectSpawn = sm.treasureChest; // ours carry their drop
                Core.Combat.MarkBoss(e, mini: true);
            }
            if (d.Regen > 0) e.healthRegen += Clamp(d.Regen * Current.StatFactor);
            if (d.Hasted) e.AddHaste(0.6f);
            if (d.Fortified) e.Fortify(6f);
            SetGold(e, (float)g.GoldFactor);
            Spawned?.Invoke(e, g);
        }

        private static int Clamp(double v) => (int)Math.Max(0, Math.Min(int.MaxValue / 4, Math.Round(v)));

        /// <summary>
        /// Scales the monster's vanilla kill gold (level + its own bonus) by <paramref name="factor"/>, rounding at random
        /// so the average is exact. On top, unscaled: the tower-type part, card bonuses and the skill tree's (the starting
        /// kit's) gold a kill, which vanilla's Enemy.Start adds a frame later.
        /// </summary>
        private static void SetGold(Enemy e, float factor)
        {
            if (e == null) return;
            goldFactor[e] = factor;
            double g = Math.Max(0, e.level + e.bonusGoldDrop) * factor * CustomWaves.DevGold;
            int whole = (int)Math.Floor(g);
            if (UnityEngine.Random.value < g - whole) whole++;
            e.bonusGoldDrop = whole - e.level;
        }
    }
}
