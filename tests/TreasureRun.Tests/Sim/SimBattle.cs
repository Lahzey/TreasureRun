using System;
using System.Collections.Generic;
using System.Linq;
using TreasureRun.Balance;
using TreasureRun.Waves;
using UnityEngine;

namespace TreasureRun.Tests.Sim
{
    /// <summary>
    /// The balance simulation's experiments (B4, docs/custom-waves-plan.md §14): a reference board placed on a generated
    /// map, a wave turned into spawns, and the toughness headroom found by bisection.
    /// </summary>
    public static class SimBattle
    {
        /// <summary>A wave counts as held when it costs the castle at most this much health (vanilla: 10 at the start).</summary>
        public const int AllowedLeak = 1;
        /// <summary>Random free cells tried per tower; the best covering one is taken (a good, not perfect, player).</summary>
        public const int PlacementTries = 4;

        // ------------------------------------------------------------------ the board

        /// <summary>Whole towers of a reference board (fractional counts rounded, the remainders carried over).</summary>
        public static List<TowerGroup> Whole(Board b)
        {
            var list = new List<TowerGroup>();
            double carry = 0;
            foreach (TowerGroup g in b.Groups)
            {
                double n = g.Count + carry;
                int whole = (int)Math.Floor(n + 1e-9);
                carry = n - whole;
                for (int i = 0; i < whole; i++) list.Add(g);
            }
            return list;
        }

        /// <summary>
        /// Places a board's towers on a map: groups take turns, each tower takes the best of a few random free cells. A
        /// cell's worth is the path it covers on each route, with diminishing returns per route (√ of the route's covered
        /// length): a player covers every lane before stacking one, and a cell near the merge serves them all.
        /// </summary>
        public static List<ArenaTower> Place(Board b, SimMap map, int seed, int tries = PlacementTries)
        {
            var rng = new System.Random(seed);
            var free = new List<Vector3>(map.FreeCells);
            var byGroup = Whole(b).GroupBy(g => g).Select(x => new Queue<TowerGroup>(x)).ToList();
            var order = new List<TowerGroup>();
            while (byGroup.Any(q => q.Count > 0))
                foreach (var q in byGroup) if (q.Count > 0) order.Add(q.Dequeue());

            // Route samples (every route walks its own copy of the shared trunk).
            var routePts = map.Routes.Select(r =>
            {
                var pts = new List<Vector3>();
                for (float d = 0; d <= r.Length; d += SimMap.SampleStep) pts.Add(r.PointAt(d));
                return pts;
            }).ToList();
            var covered = new double[map.Routes.Count];
            double[] Cover(Vector3 at, float reach)
            {
                var c = new double[routePts.Count];
                float r2 = reach * reach;
                for (int i = 0; i < routePts.Count; i++)
                    foreach (Vector3 p in routePts[i])
                    {
                        float dx = p.x - at.x, dz = p.z - at.z;
                        if (dx * dx + dz * dz <= r2) c[i] += SimMap.SampleStep;
                    }
                return c;
            }

            var towers = new List<ArenaTower>();
            foreach (TowerGroup g in order)
            {
                if (free.Count == 0) break;
                Evaluator.Stats s = Evaluator.StatsOf(b, g);
                bool everywhere = s.I.Shape == AttackShape.Plane;
                float reach = (float)s.Range;
                int bestIdx = -1;
                double best = double.NegativeInfinity;
                double[] bestCover = null;
                for (int i = 0; i < tries; i++)
                {
                    int idx = rng.Next(free.Count);
                    double[] c = everywhere ? new double[covered.Length] : Cover(free[idx], reach);
                    double gain = 0;
                    for (int r = 0; r < c.Length; r++) gain += Math.Sqrt(covered[r] + c[r]) - Math.Sqrt(covered[r]);
                    if (gain > best) { best = gain; bestIdx = idx; bestCover = c; }
                }
                for (int r = 0; r < covered.Length; r++) covered[r] += bestCover[r];
                ArenaTower t = ArenaTower.From(s, free[bestIdx]);
                if (t.Shape == AttackShape.Dropper || t.Shape == AttackShape.Mines)
                    t.Reach = map.Samples.Where(p => (p.At - t.Position).sqrMagnitude <= t.Range * t.Range).Select(p => p.At).ToList();
                towers.Add(t);
                free.RemoveAt(bestIdx);
            }
            return towers;
        }

        // ------------------------------------------------------------------ waves

        /// <summary>A vanilla wave as spawns: the stream at two monsters a second per spawn point, in turn; boss and mini-boss first.</summary>
        public static List<ArenaSpawn> Vanilla(int wave, TierClasses classes, int seed, SimMap map)
        {
            WaveModel.Drawn d = WaveModel.Draw(wave, classes.C2, classes.C3, classes.C4, new System.Random(seed));
            var list = new List<ArenaSpawn>();
            if (d.Boss != null) list.Add(new ArenaSpawn { Time = 0f, Monster = d.Boss, Route = Furthest(map), IsBoss = true });
            if (d.MiniBoss != null) list.Add(new ArenaSpawn { Time = 0f, Monster = d.MiniBoss, Mult = d.MiniBossMult, ExtraCastle = 4 });
            // SpawnManager.Spawn: one monster per spawn point in turn, 0.5 / spawn points seconds apart (2 a second per point).
            float gap = 0.5f / map.Routes.Count;
            for (int i = 0; i < d.Stream.Count; i++) list.Add(new ArenaSpawn { Time = i * gap, Monster = d.Stream[i], Route = i % map.Routes.Count });
            return list;
        }

        /// <summary>A custom wave as spawns, with its groups' timing, lanes and modifiers (as WaveSpawner does in game).</summary>
        public static List<ArenaSpawn> Custom(ResolvedWave r, SimMap map, int seed)
        {
            var rng = new System.Random(seed);
            var list = new List<ArenaSpawn>();
            if (r.Boss != null) list.Add(new ArenaSpawn { Time = 0f, Monster = r.Boss, Route = Furthest(map), IsBoss = true });
            foreach (ResolvedGroup g in r.Groups)
            {
                int one = rng.Next(map.Routes.Count);
                for (int i = 0; i < g.Count; i++)
                {
                    int route;
                    switch (g.Def.Route)
                    {
                        case LaneRoute.Furthest: route = Furthest(map); break;
                        case LaneRoute.Nearest: route = Nearest(map); break;
                        case LaneRoute.One: route = one; break;
                        case LaneRoute.Rotate: route = Math.Min(map.Routes.Count - 1, i * map.Routes.Count / Math.Max(1, g.Count)); break;
                        default: route = -1; break;
                    }
                    list.Add(new ArenaSpawn
                    {
                        Time = (float)(g.Start + g.Gap * i), Monster = g.Monster, Mult = g.Mult, ExtraCastle = g.Def.ExtraCastle, Route = route,
                        Hasted = g.Def.Hasted, Fortified = g.Def.Fortified, Regen = g.Def.Regen, Shield = g.Def.Shield,
                    });
                }
            }
            return list;
        }

        private static int Furthest(SimMap m) => Enumerable.Range(0, m.Routes.Count).OrderByDescending(i => m.Routes[i].Length).First();
        private static int Nearest(SimMap m) => Enumerable.Range(0, m.Routes.Count).OrderBy(i => m.Routes[i].Length).First();

        // ------------------------------------------------------------------ playing and headroom

        /// <summary>Plays a wave against a placed board with every monster's stats times <paramref name="k"/>.</summary>
        public static SimArena Play(Board b, SimMap map, List<ArenaTower> towers, List<ArenaSpawn> spawns, double k, int seed)
        {
            var a = new SimArena(map, seed) { StatFactor = k };
            foreach (ArenaTower t in towers) a.Towers.Add(Copy(t));
            a.MaxMana = (float)b.Mods.MaxMana;
            a.Mana = 0.3f * a.MaxMana; // carried over from the last wave (the evaluator's assumption)
            a.ManaPerSecond = (float)b.Mods.ManaPerSecond;
            a.ManaRegen = (float)b.Mods.ManaRegen;
            a.Add(spawns.Select(s => s));
            a.Run();
            return a;
        }

        private static ArenaTower Copy(ArenaTower t)
        {
            var c = (ArenaTower)typeof(ArenaTower).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(t, null);
            c.Timer = 0; c.Damage = 0; c.Shots = 0;
            typeof(ArenaTower).GetField(nameof(ArenaTower.Mines)).SetValue(c, new List<Vector3>());
            return c;
        }

        /// <summary>
        /// Toughness headroom: the largest stat factor k at which the board holds the wave (castle damage at most
        /// <see cref="AllowedLeak"/>), by doubling then bisecting in log space to about 3%.
        /// </summary>
        public static double Headroom(Board b, SimMap map, List<ArenaTower> towers, List<ArenaSpawn> spawns, int seed, double start = 1)
        {
            bool Holds(double k) => Play(b, map, towers, spawns, k, seed).CastleDamage <= AllowedLeak;
            double lo, hi;
            if (Holds(start))
            {
                lo = start; hi = start * 2;
                while (Holds(hi) && hi < 1e4) { lo = hi; hi *= 2; }
                if (hi >= 1e4) return hi;
            }
            else
            {
                hi = start; lo = start / 2;
                while (!Holds(lo) && lo > 1e-4) { hi = lo; lo /= 2; }
                if (lo <= 1e-4) return lo;
            }
            for (int i = 0; i < 5; i++)
            {
                double mid = Math.Sqrt(lo * hi);
                if (Holds(mid)) lo = mid; else hi = mid;
            }
            return Math.Sqrt(lo * hi);
        }
    }
}
