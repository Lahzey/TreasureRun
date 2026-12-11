using System;
using System.Collections.Generic;
using UnityEngine;

// Pure spatial index for tower targeting (no Unity engine calls: only Vector3/Mathf), so the offline tests run it.
namespace TreasureRun.Targeting
{
    /// <summary>
    /// The monsters of one physics step in a flat grid, for "who is in my range" queries in time that does not grow with
    /// the number of monsters on the map. Each monster is an axis-aligned box (its collider's bounds) with a layer; a query
    /// is a sphere, like vanilla's Physics.OverlapSphere: a monster counts when its box touches the sphere.
    /// <para>
    /// Cells are <see cref="CellSize"/> wide on x/z and hashed into a fixed table (no allocation per step: the arrays only
    /// grow). Entries are sorted into buckets once per step (counting sort); a query visits the buckets of the cells its
    /// sphere covers, widened by the largest box, and tests the boxes exactly. Hash collisions only cost a few extra tests;
    /// a stamp per entry keeps them from being reported twice.
    /// </para>
    /// </summary>
    public sealed class TargetGrid
    {
        public const float CellSize = 2f;
        private const int Buckets = 1024; // power of two
        private const int BucketMask = Buckets - 1;

        private Vector3[] min = new Vector3[64], max = new Vector3[64];
        private int[] layer = new int[64], bucketOf = new int[64], stamp = new int[64], sorted = new int[64];
        private readonly int[] start = new int[Buckets + 1];
        private int stampNow;
        private float maxHalf;

        /// <summary>Monsters in the grid.</summary>
        public int Count { get; private set; }

        /// <summary>Starts a new step with room for <paramref name="n"/> monsters.</summary>
        public void Begin(int n)
        {
            if (min.Length < n)
            {
                int size = Math.Max(n, min.Length * 2);
                Array.Resize(ref min, size); Array.Resize(ref max, size); Array.Resize(ref layer, size);
                Array.Resize(ref bucketOf, size); Array.Resize(ref stamp, size); Array.Resize(ref sorted, size);
            }
            Count = 0;
            maxHalf = 0f;
        }

        /// <summary>Adds a monster's box (bounds min and max) on a layer (0-31); returns its index.</summary>
        public int Add(Vector3 boxMin, Vector3 boxMax, int layerIndex)
        {
            int i = Count++;
            min[i] = boxMin;
            max[i] = boxMax;
            layer[i] = layerIndex;
            maxHalf = Mathf.Max(maxHalf, Mathf.Max(boxMax.x - boxMin.x, boxMax.z - boxMin.z) * 0.5f);
            return i;
        }

        /// <summary>Sorts the monsters into buckets; call after the last <see cref="Add"/> of a step.</summary>
        public void Build()
        {
            Array.Clear(start, 0, start.Length);
            for (int i = 0; i < Count; i++)
            {
                int b = BucketAt(Cell((min[i].x + max[i].x) * 0.5f), Cell((min[i].z + max[i].z) * 0.5f));
                bucketOf[i] = b;
                start[b + 1]++;
            }
            for (int b = 0; b < Buckets; b++) start[b + 1] += start[b];
            // start[b] is now where bucket b begins; fill with a moving cursor per bucket.
            for (int b = 0; b < Buckets; b++) cursor[b] = start[b];
            for (int i = 0; i < Count; i++) sorted[cursor[bucketOf[i]]++] = i;
        }

        private readonly int[] cursor = new int[Buckets];

        public static int Cell(float v) => Mathf.FloorToInt(v / CellSize);

        private static int BucketAt(int cx, int cz) => unchecked((cx * 73856093) ^ (cz * 19349663)) & BucketMask;

        /// <summary>Squared distance from a point to a monster's box (0 inside).</summary>
        public float SqrDistance(int i, Vector3 p)
        {
            float dx = p.x < min[i].x ? min[i].x - p.x : p.x > max[i].x ? p.x - max[i].x : 0f;
            float dy = p.y < min[i].y ? min[i].y - p.y : p.y > max[i].y ? p.y - max[i].y : 0f;
            float dz = p.z < min[i].z ? min[i].z - p.z : p.z > max[i].z ? p.z - max[i].z : 0f;
            return dx * dx + dy * dy + dz * dz;
        }

        /// <summary>Does monster <paramref name="i"/> touch the sphere, on a layer of the mask?</summary>
        public bool Touches(int i, Vector3 centre, float radius, int layerMask) =>
            i >= 0 && i < Count && (layerMask & (1 << layer[i])) != 0 && SqrDistance(i, centre) <= radius * radius;

        /// <summary>
        /// The monsters whose box touches the sphere (on a layer of the mask), into <paramref name="results"/> (cleared
        /// first); returns their number. Order: by bucket, then by insertion.
        /// </summary>
        public int Query(Vector3 centre, float radius, int layerMask, List<int> results)
        {
            results.Clear();
            if (Count == 0 || radius < 0f) return 0;
            if (++stampNow == int.MaxValue) { Array.Clear(stamp, 0, stamp.Length); stampNow = 1; }
            float reach = radius + maxHalf;
            int x0 = Cell(centre.x - reach), x1 = Cell(centre.x + reach);
            int z0 = Cell(centre.z - reach), z1 = Cell(centre.z + reach);
            float r2 = radius * radius;
            // A huge sphere covers more cells than there are buckets: then every bucket once is enough.
            if ((long)(x1 - x0 + 1) * (z1 - z0 + 1) >= Buckets)
            {
                for (int i = 0; i < Count; i++)
                    if ((layerMask & (1 << layer[i])) != 0 && SqrDistance(i, centre) <= r2) results.Add(i);
                return results.Count;
            }
            for (int cx = x0; cx <= x1; cx++)
                for (int cz = z0; cz <= z1; cz++)
                {
                    int b = BucketAt(cx, cz);
                    for (int k = start[b], end = start[b + 1]; k < end; k++)
                    {
                        int i = sorted[k];
                        if (stamp[i] == stampNow) continue;
                        stamp[i] = stampNow;
                        if ((layerMask & (1 << layer[i])) != 0 && SqrDistance(i, centre) <= r2) results.Add(i);
                    }
                }
            return results.Count;
        }
    }

    /// <summary>When a tower looks for a target (pure rules of the targeting overhaul).</summary>
    public static class TargetingRules
    {
        /// <summary>
        /// A tower that has a target ranks the monsters in its range anew this often (seconds of game time; vanilla re-ranks
        /// every 0.25-1 s at random, 0.625 s on average). Losing the target makes it search at once, whatever this says.
        /// </summary>
        public const float Reselect = 0.5f;

        /// <summary>
        /// Should the tower search its range this physics step? Always without a valid target (lost, dead, out of range:
        /// a monster entering its range is seen the same step); with one, when its next ranking is due.
        /// </summary>
        public static bool Search(bool hasValidTarget, float now, float nextRanking) => !hasValidTarget || now >= nextRanking;

        /// <summary>Spreads the towers' rankings over the interval, so they don't all rank in the same step.</summary>
        public static float Stagger(int towerId) => Reselect * ((towerId & 0x7fffffff) % 97) / 97f;

        /// <summary>Time since the last shot that makes a tower ready to fire at once (at a wave's start).</summary>
        public static float Ready(float secondsPerShot, float since) => Math.Max(since, secondsPerShot + 0.001f);
    }
}
