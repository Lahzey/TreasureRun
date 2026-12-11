using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TreasureRun.Core;
using UnityEngine;

namespace TreasureRun.Targeting
{
    /// <summary>Dictionary keys by reference (no Unity equality operators, no native calls).</summary>
    internal sealed class RefEq<T> : IEqualityComparer<T> where T : class
    {
        public static readonly RefEq<T> Instance = new RefEq<T>();
        public bool Equals(T a, T b) => ReferenceEquals(a, b);
        public int GetHashCode(T o) => RuntimeHelpers.GetHashCode(o);
    }

    /// <summary>
    /// The monsters of the current physics step in a <see cref="TargetGrid"/> (every mode). Built once per step on the
    /// first query, from SpawnManager.currentEnemies and every Enemy that started (dummies, nest creatures and other
    /// monsters spawned outside SpawnManager). A monster counts like a collider for vanilla's OverlapSphere: alive, active,
    /// its collider enabled, its box (collider bounds) on its layer. Each monster's parts are looked up once, and those
    /// flags and its box's offset and size are read four times a second, so a step costs one position read per monster.
    /// </summary>
    internal static class TargetIndex
    {
        internal sealed class Entry
        {
            public Enemy Enemy;
            public GameObject Go;
            public Collider Collider;
            public Pathfinder Path;
            public Transform Transform;
            public Vector3 Offset, Half, Centre;
            public int Layer;
            public float NextShape;
            /// <summary>Collider enabled and object active (nothing switches a monster's off; read with the shape).</summary>
            public bool Usable;
            /// <summary>Its index in the grid, valid when <see cref="Step"/> is the index's current step.</summary>
            public int Slot;
            public int Step = -1;
        }

        public static readonly TargetGrid Grid = new TargetGrid();
        /// <summary>Counts rebuilds; an entry is in the grid when its Step equals this.</summary>
        public static int Step { get; private set; }
        private static Entry[] slots = new Entry[64];
        private static readonly Dictionary<Enemy, Entry> entries = new Dictionary<Enemy, Entry>(RefEq<Enemy>.Instance);
        private static readonly Dictionary<GameObject, Entry> byObject = new Dictionary<GameObject, Entry>(RefEq<GameObject>.Instance);
        private static readonly Dictionary<Collider, Entry> byCollider = new Dictionary<Collider, Entry>(RefEq<Collider>.Instance);
        private static readonly HashSet<Enemy> started = new HashSet<Enemy>(RefEq<Enemy>.Instance);
        private static readonly List<Enemy> gone = new List<Enemy>();
        private static float builtFixedTime = -1f;
        private static int builtFrame = -1;
        private static bool builtInFixed;

        public static Entry At(int slot) => slots[slot];
        public static Collider ColliderAt(int slot) => slots[slot].Collider;
        public static Vector3 CentreAt(int slot) => slots[slot].Centre;

        /// <summary>The monster's entry if it is in this step's grid, else null.</summary>
        public static Entry Of(GameObject go) => go is object && byObject.TryGetValue(go, out Entry e) && e.Step == Step ? e : null;
        public static Entry Of(Collider c) => c is object && byCollider.TryGetValue(c, out Entry e) && e.Step == Step ? e : null;

        /// <summary>Monsters spawned outside SpawnManager register here when they start.</summary>
        public static void Started(Enemy e) { if (e != null) started.Add(e); }

        /// <summary>Builds the grid if this step (or, outside physics, this frame) has none yet.</summary>
        public static void EnsureFresh()
        {
            bool inFixed = Time.inFixedTimeStep;
            if (inFixed ? builtInFixed && builtFixedTime == Time.fixedTime : !builtInFixed && builtFrame == Time.frameCount) return;
            builtInFixed = inFixed;
            builtFixedTime = Time.fixedTime;
            builtFrame = Time.frameCount;
            Rebuild();
        }

        /// <summary>Builds the grid now (benchmarks).</summary>
        public static void RebuildNow() => Rebuild();

        private static void Rebuild()
        {
            Step++;
            HashSet<Enemy> current = SpawnManager.instance != null ? SpawnManager.instance.currentEnemies : null;
            int capacity = (current?.Count ?? 0) + started.Count;
            if (slots.Length < capacity) System.Array.Resize(ref slots, Mathf.Max(capacity, slots.Length * 2));
            Grid.Begin(capacity);
            float now = Time.time;
            if (current != null) foreach (Enemy e in current) Add(e, now);
            gone.Clear();
            foreach (Enemy e in started)
                if (e == null) gone.Add(e);
                else Add(e, now);
            foreach (Enemy e in gone) started.Remove(e);
            Grid.Build();
            if (entries.Count > 2 * Grid.Count + 64) Forget();
        }

        /// <summary>Drops the entries of monsters that are gone (keeps the tables from growing over a run).</summary>
        private static void Forget()
        {
            var old = new List<Entry>();
            foreach (Entry x in entries.Values) if (x.Step != Step && (x.Enemy == null || x.Enemy.dead)) old.Add(x);
            foreach (Entry x in old)
            {
                entries.Remove(x.Enemy);
                if (x.Go is object) byObject.Remove(x.Go);
                if (x.Collider is object) byCollider.Remove(x.Collider);
            }
        }

        private static void Add(Enemy e, float now)
        {
            if (e == null || e.dead) return; // destroyed (Unity null: a field check for live objects) or killed
            if (!entries.TryGetValue(e, out Entry x))
            {
                if (e == null) return; // destroyed
                x = new Entry { Enemy = e, Go = e.gameObject, Collider = e.GetComponent<Collider>(), Path = e.GetComponent<Pathfinder>(), Transform = e.transform };
                entries[e] = x;
                byObject[x.Go] = x;
                if (x.Collider != null) byCollider[x.Collider] = x;
            }
            if (x.Step == Step) return; // listed twice (SpawnManager and started)
            Vector3 p = x.Transform.position;
            if (now >= x.NextShape)
            {
                // Whether it can be targeted, and the collider's box relative to the monster (bearers resize theirs after
                // spawning), four times a second: the rest of the step is one position read per monster.
                Collider c = x.Collider;
                x.Usable = c != null && c.enabled && x.Go.activeInHierarchy;
                if (x.Usable)
                {
                    Bounds b = c.bounds;
                    x.Offset = b.center - p;
                    x.Half = b.extents;
                    x.Layer = x.Go.layer;
                }
                x.NextShape = now + 0.25f;
            }
            if (!x.Usable) return;
            Vector3 centre = p + x.Offset;
            x.Centre = centre;
            x.Slot = Grid.Add(centre - x.Half, centre + x.Half, x.Layer);
            x.Step = Step;
            slots[x.Slot] = x;
        }
    }

    /// <summary>
    /// Responsive tower targeting (setting <c>ResponsiveTargeting</c>, every mode). Vanilla towers query the physics scene
    /// for monsters in range every 0.25-1 s at random, so a monster could cross a range for up to a second before a tower
    /// noticed it (a wave-1 monster on another lane could walk past unharmed), and a target that died or left the range
    /// was kept until the next query. Here each tower, every physics step:
    /// <list type="bullet">
    /// <item>keeps its target while it is alive and in range (a test against the step's grid, no physics query)</item>
    /// <item>without one, searches its range at once: a monster entering it is targeted that step and shot that frame</item>
    /// <item>ranks the monsters in range anew by its priorities every <see cref="TargetingRules.Reselect"/> s</item>
    /// </list>
    /// Searches go through the shared <see cref="TargetIndex"/> grid and hand vanilla's SelectEnemy (and its overrides and
    /// patches) the same colliders OverlapSphere would; minimum ranges are filtered first. The base SelectEnemy scores with
    /// the grid's cached parts instead of GetComponent per candidate. Every tower starts a wave ready to fire.
    /// </summary>
    [HarmonyPatch]
    internal static class TowerTargeting
    {
        public static bool Enabled => ModConfig.ResponsiveTargeting == null || ModConfig.ResponsiveTargeting.Value;

        private sealed class State
        {
            public Transform Transform;
            public Vector3 Position;
            public bool Moves;
            public float NextRanking, MinRange, MinRangeChecked = -1f;
            public GameObject TargetObject;
            public TargetIndex.Entry Target;
        }

        private static readonly Dictionary<Tower, State> states = new Dictionary<Tower, State>(RefEq<Tower>.Instance);
        private static readonly List<int> found = new List<int>();
        private static readonly Dictionary<int, Collider[]> arrays = new Dictionary<int, Collider[]>();
        private static readonly Dictionary<System.Type, bool> ownRanking = new Dictionary<System.Type, bool>();

        /// <summary>Does this tower type rank with its own SelectEnemy (an override, e.g. the Lookout)?</summary>
        private static bool OwnRanking(Tower t)
        {
            System.Type type = t.GetType();
            if (!ownRanking.TryGetValue(type, out bool own))
            {
                System.Reflection.MethodInfo m = type.GetMethod("SelectEnemy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                                                                 null, new[] { typeof(Collider[]) }, null);
                ownRanking[type] = own = m != null && m.DeclaringType != typeof(Tower);
            }
            return own;
        }

        /// <summary>Searches that ranked candidates (SelectEnemy) since the launch (scenarios, the profiler).</summary>
        public static long Searches;

        private static State StateOf(Tower t)
        {
            if (!states.TryGetValue(t, out State s))
            {
                if (states.Count > 512) Prune();
                Transform tr = t.transform;
                // Towers on a War Blimp's deck fly with it: their position is read every step.
                s = new State { Transform = tr, Position = tr.position, Moves = tr.parent != null, NextRanking = Time.time + TargetingRules.Stagger(t.GetInstanceID()) };
                states[t] = s;
            }
            return s;
        }

        private static void Prune()
        {
            var dead = new List<Tower>();
            foreach (Tower t in states.Keys) if (t == null) dead.Add(t);
            foreach (Tower t in dead) states.Remove(t);
        }

        /// <summary>The tower's minimum range (an ascension component), looked up again once a second.</summary>
        private static float MinRangeOf(Tower t, State s)
        {
            if (s.MinRangeChecked < 0f || Time.time - s.MinRangeChecked >= 1f)
            {
                s.MinRange = Ascensions.Phase2.MinRangeRules.Of(t);
                s.MinRangeChecked = Time.time;
            }
            return s.MinRange;
        }

        private static bool TooClose(State s, Vector3 centre)
        {
            if (s.MinRange <= 0f) return false;
            float dx = centre.x - s.Position.x, dz = centre.z - s.Position.z;
            return dx * dx + dz * dz < s.MinRange * s.MinRange;
        }

        /// <summary>Is the tower's current target still a monster of this step's grid, in its range and outside its minimum range?</summary>
        private static bool Valid(Tower t, State s)
        {
            GameObject current = t.currentTarget;
            if (!ReferenceEquals(current, s.TargetObject))
            {
                // Set elsewhere (a search, an ascension): look it up once.
                s.TargetObject = current;
                s.Target = current is object ? TargetIndex.Of(current) : null;
            }
            TargetIndex.Entry e = s.Target;
            if (e == null || e.Step != TargetIndex.Step) return false;
            return TargetIndex.Grid.Touches(e.Slot, s.Position, t.range, t.enemyLayerMask.value) && !TooClose(s, e.Centre);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Tower), "FixedUpdate")]
        private static bool FixedUpdatePrefix(Tower __instance)
        {
            if (!Enabled) return true;
            TargetIndex.EnsureFresh();
            State s = StateOf(__instance);
            if (s.Moves) s.Position = s.Transform.position;
            bool valid = Valid(__instance, s);
            float now = Time.time;
            if (!TargetingRules.Search(valid, now, s.NextRanking)) return false;
            if (!valid && TargetIndex.Grid.Query(s.Position, __instance.range, __instance.enemyLayerMask.value, found) == 0)
            {
                // Nothing in range (the common case for an idle tower): no ranking needed.
                if (__instance.currentTarget is object) __instance.currentTarget = null;
                s.TargetObject = null;
                s.Target = null;
                return false;
            }
            __instance.DetectEnemies();
            s.NextRanking = now + TargetingRules.Reselect;
            return false;
        }

        /// <summary>Every caller of DetectEnemies (the tower itself, ascensions, scenarios) searches the grid.</summary>
        [HarmonyPrefix, HarmonyPatch(typeof(Tower), "DetectEnemies")]
        private static bool DetectEnemiesPrefix(Tower __instance)
        {
            if (!Enabled) return true;
            TargetIndex.EnsureFresh();
            State s = StateOf(__instance);
            if (s.Moves) s.Position = s.Transform.position;
            MinRangeOf(__instance, s);
            int n = TargetIndex.Grid.Query(s.Position, __instance.range, __instance.enemyLayerMask.value, found);
            if (n > 0 && s.MinRange > 0f)
            {
                // Minimum range (flat, centres) filtered here, so SelectEnemy and its patches see only allowed monsters.
                int kept = 0;
                for (int k = 0; k < n; k++) if (!TooClose(s, TargetIndex.CentreAt(found[k]))) found[kept++] = found[k];
                found.RemoveRange(kept, n - kept);
                n = kept;
            }
            if (n == 0) __instance.currentTarget = null;
            else if (s.MinRange <= 0f && !OwnRanking(__instance))
            {
                // The base ranking, straight from the grid (no collider array, no lookups per candidate).
                Searches++;
                __instance.currentTarget = Rank(__instance, n);
            }
            else
            {
                Searches++;
                // SelectEnemy keeps nothing of the array: one array per length, reused (no garbage per search).
                if (!arrays.TryGetValue(n, out Collider[] candidates)) arrays[n] = candidates = new Collider[n];
                for (int k = 0; k < n; k++) candidates[k] = TargetIndex.ColliderAt(found[k]);
                __instance.currentTarget = __instance.SelectEnemy(candidates);
            }
            __instance.lastTargetUpdate = 1f; // if the setting is switched off, vanilla takes over from here
            return false;
        }

        /// <summary>
        /// The base SelectEnemy with the parts from the grid instead of GetComponent per candidate (same scoring as vanilla).
        /// Runs after other prefixes; falls back to vanilla for colliders the grid doesn't know and for towers with a
        /// minimum range (its own patch filters there).
        /// </summary>
        [HarmonyPrefix, HarmonyPatch(typeof(Tower), nameof(Tower.SelectEnemy)), HarmonyPriority(Priority.Low)]
        private static bool SelectEnemyPrefix(Tower __instance, Collider[] possibleTargets, ref GameObject __result)
        {
            if (!Enabled || possibleTargets == null) return true;
            if (states.TryGetValue(__instance, out State st) && st.MinRange > 0f) return true;
            for (int k = 0; k < possibleTargets.Length; k++)
                if (TargetIndex.Of(possibleTargets[k]) == null) return true;
            Tower.Priority[] pr = __instance.priorities;
            GameObject best = null;
            float bestScore = -1f;
            for (int k = 0; k < possibleTargets.Length; k++)
            {
                TargetIndex.Entry x = TargetIndex.Of(possibleTargets[k]);
                float score = 1f;
                for (int slot = 0; slot < pr.Length; slot++)
                {
                    Tower.Priority q = pr[slot];
                    if (FirstSlot(pr, q) != slot) continue; // vanilla applies each priority once, at its first (highest) slot
                    score = Apply(score, q, Mathf.Clamp(3 - slot, 1, 3), x.Enemy, x.Path);
                }
                if (score > bestScore) { best = x.Go; bestScore = score; }
            }
            __result = best;
            return false;
        }

        private static readonly Tower.Priority[] rankBy = new Tower.Priority[3];
        private static readonly int[] rankPower = new int[3];

        /// <summary>Vanilla's base SelectEnemy over this search's candidates (in <see cref="found"/>), scored from the grid.</summary>
        private static GameObject Rank(Tower t, int n)
        {
            Tower.Priority[] pr = t.priorities;
            int used = 0;
            for (int slot = 0; slot < pr.Length && used < rankBy.Length; slot++)
                if (FirstSlot(pr, pr[slot]) == slot) { rankBy[used] = pr[slot]; rankPower[used] = Mathf.Clamp(3 - slot, 1, 3); used++; }
            GameObject best = null;
            float bestScore = -1f;
            for (int k = 0; k < n; k++)
            {
                TargetIndex.Entry x = TargetIndex.At(found[k]);
                float score = 1f;
                for (int u = 0; u < used; u++) score = Apply(score, rankBy[u], rankPower[u], x.Enemy, x.Path);
                if (score > bestScore) { best = x.Go; bestScore = score; }
            }
            return best;
        }

        /// <summary>One tower's per-step check without any search (benchmark): true if its target is still valid.</summary>
        internal static bool CheckForBenchmark(Tower t)
        {
            State s = StateOf(t);
            if (s.Moves) s.Position = s.Transform.position;
            return Valid(t, s);
        }

        private static int FirstSlot(Tower.Priority[] pr, Tower.Priority q)
        {
            for (int i = 0; i < pr.Length; i++) if (pr[i] == q) return i;
            return -1;
        }

        /// <summary>One priority's factor, exactly as Tower.SelectEnemy computes it.</summary>
        private static float Apply(float score, Tower.Priority q, int power, Enemy e, Pathfinder p)
        {
            switch (q)
            {
                case Tower.Priority.Progress: return score / Mathf.Pow(Mathf.Max(0.001f, p != null ? p.distanceFromEnd : 0f), power);
                case Tower.Priority.NearDeath: return score / Mathf.Pow(Mathf.Max(0.001f, e.CurrentHealth()), power);
                case Tower.Priority.MostHealth: return score * Mathf.Pow(Mathf.Max(1, e.health) / 1000f, power);
                case Tower.Priority.MostArmor: return score * Mathf.Pow(Mathf.Max(1, e.armor) / 1000f, power);
                case Tower.Priority.MostShield: return score * Mathf.Pow(Mathf.Max(1, e.shield) / 1000f, power);
                case Tower.Priority.LeastHealth: return score / Mathf.Pow(Mathf.Max(1, e.health), power);
                case Tower.Priority.LeastArmor: return score / Mathf.Pow(Mathf.Max(1, e.armor), power);
                case Tower.Priority.LeastShield: return score / Mathf.Pow(Mathf.Max(1, e.shield), power);
                case Tower.Priority.Fastest: return score * Mathf.Pow(Mathf.Max(0.001f, p != null ? p.speed : 0f), power);
                case Tower.Priority.Slowest: return score / Mathf.Pow(Mathf.Max(0.001f, p != null ? p.speed : 0f), power);
                case Tower.Priority.Marked:
                    float m = 1f;
                    if (e.mark != null) m = e.mark.damage * (e.mark.healthDamage + e.mark.armorDamage + e.mark.shieldDamage) * (1f + e.mark.critChance);
                    return score * Mathf.Pow(m, power);
                default: return score;
            }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Enemy), "Start")]
        private static void EnemyStartPostfix(Enemy __instance) => TargetIndex.Started(__instance);

        /// <summary>A wave starts: every tower is ready to fire at its first target.</summary>
        [HarmonyPostfix, HarmonyPatch(typeof(SpawnManager), nameof(SpawnManager.StartNextWave))]
        private static void StartNextWavePostfix()
        {
            if (!Enabled) return;
            foreach (Tower t in Object.FindObjectsOfType<Tower>())
                t.timeSinceLastShot = TargetingRules.Ready(t is RadarTower ? Mathf.Max(t.rps, 3f) : t.rps, t.timeSinceLastShot);
        }
    }
}
