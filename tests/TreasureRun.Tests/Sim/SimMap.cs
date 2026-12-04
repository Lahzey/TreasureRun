using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TreasureRun.Tests.Sim
{
    /// <summary>
    /// A generated Rogue Tower map for the balance simulation (B4, docs/custom-waves-plan.md §14): 7×7 tiles grown from
    /// the castle's start tile one per wave, as vanilla's TileManager.SpawnNewTile does (left / straight / right turns
    /// weighted 8 / 16 / 8, splits 2 each when allowed, a dead end where nothing fits or the open ends would outlast the
    /// waves). Every open end and dead end is a spawn point; each has its route to the castle.
    /// Simplifications: the player expands the shortest open lane (ties at random); the path runs along the tile's
    /// centre lines.
    /// </summary>
    public sealed class SimMap
    {
        public const float TileSize = 7f;
        public const int LastWave = 45;

        /// <summary>Directions: 0 +x, 1 +z, 2 −x, 3 −z.</summary>
        private static readonly Vector2Int[] Step = { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(0, -1) };

        private sealed class Tile
        {
            public Vector2Int At;
            public Tile Parent;
            /// <summary>Direction from the parent into this tile (−1 for the start tile).</summary>
            public int Entry = -1;
            public readonly List<int> Exits = new List<int>();
            public readonly HashSet<int> Open = new HashSet<int>();
            public int Depth;
        }

        private readonly Dictionary<Vector2Int, Tile> tiles = new Dictionary<Vector2Int, Tile>();
        private readonly Tile start;
        private readonly Vector3 castle;

        public readonly int Lanes, Wave;
        public readonly List<SimPath> Routes = new List<SimPath>();
        public Vector3 Castle => start != null ? Centre(start.At) : castle;
        public int TileCount => tiles.Count;

        /// <summary>Flow-weighted path samples: position and the share of the monsters that walk past it (0..1).</summary>
        public readonly List<(Vector3 At, float Flow)> Samples = new List<(Vector3, float)>();
        /// <summary>Cells (1×1, by their centre) a tower can stand on: inside a tile, off the path, away from the castle.</summary>
        public readonly List<Vector3> FreeCells = new List<Vector3>();
        public const float SampleStep = 0.5f;

        /// <summary>A map from recorded routes (the in-game calibration): no tiles, no free cells.</summary>
        public SimMap(IEnumerable<SimPath> routes)
        {
            Routes.AddRange(routes);
            Lanes = Routes.Count;
            castle = Routes[0].Points[Routes[0].Points.Length - 1];
            BuildSamples();
        }

        /// <summary>The map as it is when wave <paramref name="wave"/> starts: <paramref name="wave"/> tiles beyond the start tile.</summary>
        public SimMap(int lanes, int wave, int seed)
        {
            Lanes = Mathf.Clamp(lanes, 1, 4);
            Wave = wave;
            var rng = new System.Random(seed);
            start = new Tile { At = Vector2Int.zero };
            int[] exits = Lanes == 1 ? new[] { 0 } : Lanes == 2 ? new[] { 0, 2 } : Lanes == 3 ? new[] { 0, 1, 2 } : new[] { 0, 1, 2, 3 };
            foreach (int d in exits) { start.Exits.Add(d); start.Open.Add(d); }
            tiles[start.At] = start;
            for (int level = 1; level <= wave; level++) Grow(level, rng);
            BuildRoutes();
            BuildSamples();
            BuildCells();
        }

        private IEnumerable<(Tile T, int Dir)> OpenEnds() => tiles.Values.SelectMany(t => t.Open.Select(d => (t, d)));

        private bool Free(Vector2Int p) => !tiles.ContainsKey(p);

        private void Grow(int level, System.Random rng)
        {
            var ends = OpenEnds().Where(e => Free(e.T.At + Step[e.Dir])).ToList();
            // Ends whose next cell got taken are closed for good (vanilla offers no button there).
            foreach (var e in OpenEnds().ToList()) if (!Free(e.T.At + Step[e.Dir])) e.T.Open.Remove(e.Dir);
            if (ends.Count == 0) return;
            // The player extends the shortest lane first (the most dangerous one), ties at random.
            int shortest = ends.Min(e => e.T.Depth);
            ends = ends.Where(e => e.T.Depth == shortest).ToList();
            var (from, dir) = ends[rng.Next(ends.Count)];
            from.Open.Remove(dir);
            var tile = new Tile { At = from.At + Step[dir], Parent = from, Entry = dir, Depth = from.Depth + 1 };
            tiles[tile.At] = tile;

            int left = (dir + 1) % 4, right = (dir + 3) % 4;
            bool l = Free(tile.At + Step[left]), s = Free(tile.At + Step[dir]), r = Free(tile.At + Step[right]);
            int wavesLeft = LastWave - level;
            int openCount = OpenEnds().Count();
            bool singlesOnly = openCount + 3 >= wavesLeft || level < Lanes * 3;
            bool deadEnd = openCount > wavesLeft || !(l || s || r);
            if (deadEnd) return;

            var options = new List<(int[] Dirs, int Weight)>();
            if (l) options.Add((new[] { left }, 8));
            if (s) options.Add((new[] { dir }, 16));
            if (r) options.Add((new[] { right }, 8));
            if (!singlesOnly)
            {
                if (l && s) options.Add((new[] { left, dir }, 2));
                if (l && r) options.Add((new[] { left, right }, 2));
                if (s && r) options.Add((new[] { dir, right }, 2));
                if (l && s && r) options.Add((new[] { left, dir, right }, 2));
            }
            int total = options.Sum(o => o.Weight), pick = rng.Next(total);
            foreach (var o in options)
            {
                if ((pick -= o.Weight) >= 0) continue;
                foreach (int d in o.Dirs) { tile.Exits.Add(d); tile.Open.Add(d); }
                break;
            }
        }

        private static Vector3 Centre(Vector2Int t) => new Vector3((t.x + 0.5f) * TileSize, 0f, (t.y + 0.5f) * TileSize);
        private static Vector3 Edge(Vector2Int t, int dir) => Centre(t) + new Vector3(Step[dir].x, 0f, Step[dir].y) * (TileSize / 2);

        private void BuildRoutes()
        {
            foreach (Tile t in tiles.Values)
            {
                bool deadEnd = t != start && t.Exits.Count == 0;
                IEnumerable<Vector3> heads = deadEnd ? new[] { Centre(t.At) } : t.Open.Select(d => Edge(t.At, d));
                foreach (Vector3 head in heads)
                {
                    var pts = new List<Vector3> { head };
                    if (!deadEnd) pts.Add(Centre(t.At));
                    for (Tile c = t; c.Parent != null; c = c.Parent)
                    {
                        pts.Add(Edge(c.Parent.At, c.Entry));
                        pts.Add(Centre(c.Parent.At));
                    }
                    Routes.Add(new SimPath(pts.ToArray()));
                }
            }
            // Ends closed by a neighbour (no button, no tile) still spawn: vanilla keeps the spawn point at the tile's edge.
            if (Routes.Count == 0) Routes.Add(new SimPath(Edge(start.At, 0), Centre(start.At)));
        }

        private void BuildSamples()
        {
            var flow = new Dictionary<Vector2Int, (Vector3 At, float W)>();
            float share = 1f / Routes.Count;
            foreach (SimPath r in Routes)
            {
                var seen = new HashSet<Vector2Int>();
                for (float d = 0; d <= r.Length; d += SampleStep)
                {
                    Vector3 p = r.PointAt(d);
                    var key = new Vector2Int(Mathf.RoundToInt(p.x / SampleStep), Mathf.RoundToInt(p.z / SampleStep));
                    if (!seen.Add(key)) continue;
                    flow[key] = flow.TryGetValue(key, out var v) ? (v.At, v.W + share) : (p, share);
                }
            }
            foreach (var v in flow.Values) Samples.Add((v.At, Mathf.Min(1f, v.W)));
        }

        private void BuildCells()
        {
            Vector3 castle = Castle;
            foreach (Tile t in tiles.Values)
                for (int x = 0; x < (int)TileSize; x++)
                    for (int z = 0; z < (int)TileSize; z++)
                    {
                        var c = new Vector3(t.At.x * TileSize + x + 0.5f, 0f, t.At.y * TileSize + z + 0.5f);
                        if (Mathf.Abs(c.x - castle.x) <= 1.5f && Mathf.Abs(c.z - castle.z) <= 1.5f) continue; // the castle
                        if (OnPath(t, c)) continue;
                        FreeCells.Add(c);
                    }
        }

        /// <summary>Whether a cell's centre lies on the tile's path (within half a cell of its centre lines).</summary>
        private bool OnPath(Tile t, Vector3 c)
        {
            Vector3 centre = Centre(t.At);
            var legs = new List<int>(t.Exits);
            if (t.Entry >= 0) legs.Add((t.Entry + 2) % 4);
            bool deadEnd = t != start && t.Exits.Count == 0;
            foreach (int d in legs)
            {
                Vector3 edge = Edge(t.At, d);
                if (DistanceToSegment(c, centre, edge) < 0.75f) return true;
            }
            return deadEnd && (c - centre).magnitude < 0.75f;
        }

        public static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 p2 = new Vector2(p.x, p.z), a2 = new Vector2(a.x, a.z), b2 = new Vector2(b.x, b.z);
            Vector2 ab = b2 - a2;
            float t = ab.sqrMagnitude > 1e-9f ? Mathf.Clamp01(Vector2.Dot(p2 - a2, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p2, a2 + ab * t);
        }

        /// <summary>Flow-weighted path length within <paramref name="range"/> of a point (the placement's measure).</summary>
        public float Coverage(Vector3 at, float range)
        {
            float sum = 0, r2 = range * range;
            foreach (var s in Samples)
            {
                float dx = s.At.x - at.x, dz = s.At.z - at.z;
                if (dx * dx + dz * dz <= r2) sum += s.Flow;
            }
            return sum * SampleStep;
        }

        /// <summary>Total path length (every route's cells once), comparable with Balance.PathStats.PathLength.</summary>
        public float PathLength => Samples.Count * SampleStep;
    }
}
