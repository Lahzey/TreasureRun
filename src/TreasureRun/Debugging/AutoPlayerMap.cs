using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TreasureRun.Recording;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// What the bot (<see cref="AutoPlayer"/>) knows of the map: the track as weighted samples, free cells with their
    /// height, real tower ranges (vanilla Tower.SetStats: height adds range) and the path each cell covers, houses,
    /// mana crystals and graves. Rebuilt when the track changes.
    /// </summary>
    internal sealed class BotMap
    {
        /// <summary>
        /// A point on the track every half cell. <see cref="W"/>: share of the wave's monsters passing it (a trunk shared
        /// by every lane counts 1, a branch its lanes' share), times the time they spend there: inside a Frost Keep's range
        /// monsters are held at vanilla's slow cap (60%: 2.5 times as long), so damage goes where the crowd control is.
        /// </summary>
        public struct Sample { public Vector3 P; public float W; public float Progress; }

        public readonly List<Sample> Samples = new List<Sample>();
        public int Routes;
        private readonly Dictionary<Vector2Int, float?> heights = new Dictionary<Vector2Int, float?>();

        public static BotMap Build()
        {
            var map = new BotMap();
            List<List<Vector3>> routes = SpawnManager.instance.spawnPoints.Where(p => p != null).Select(RunRecorder.Route).ToList();
            map.Routes = routes.Count;
            float w = 1f / Math.Max(1, routes.Count);
            var merged = new Dictionary<Vector2Int, Sample>();
            foreach (List<Vector3> r in routes)
            {
                float length = 0;
                for (int k = 0; k + 1 < r.Count; k++) length += (r[k + 1] - r[k]).magnitude;
                float done = 0;
                for (int k = 0; k + 1 < r.Count; k++)
                {
                    float seg = (r[k + 1] - r[k]).magnitude;
                    int steps = Mathf.CeilToInt(seg * 2);
                    for (int s = 0; s < steps; s++)
                    {
                        Vector3 p = Vector3.Lerp(r[k], r[k + 1], s / (float)steps);
                        float progress = length > 0 ? (done + seg * s / steps) / length : 0;
                        var key = new Vector2Int(Mathf.RoundToInt(p.x * 2), Mathf.RoundToInt(p.z * 2));
                        if (merged.TryGetValue(key, out Sample old)) { old.W += w; old.Progress = Mathf.Max(old.Progress, progress); merged[key] = old; }
                        else merged[key] = new Sample { P = p, W = w, Progress = progress };
                    }
                    done += seg;
                }
            }
            List<Tower> frost = UnityEngine.Object.FindObjectsOfType<Tower>().Where(t => t != null && t.towerType == TowerType.Frost).ToList();
            float slowed = SlowedTime;
            List<Tower> all = UnityEngine.Object.FindObjectsOfType<Tower>().Where(t => t != null && t.range > 0f).ToList();
            foreach (Sample s in merged.Values)
            {
                Sample x = s;
                if (frost.Any(f => (f.transform.position - s.P).sqrMagnitude <= f.range * f.range)) x.W *= slowed;
                // Track many towers already reach counts a little less, so later towers also cover new track (a second
                // kill zone) instead of only piling onto one corner.
                int covering = all.Count(t => (t.transform.position - s.P).sqrMagnitude <= t.range * t.range);
                x.W /= 1f + 0.08f * covering;
                map.Samples.Add(x);
            }
            return map;
        }

        /// <summary>How much longer a monster held at the slow cap takes (vanilla Enemy.AddSlow: 60% + card modifiers).</summary>
        public static float SlowedTime
        {
            get
            {
                float cap = Mathf.Clamp(0.6f + (MonsterManager.instance != null ? MonsterManager.instance.slowCapModifier : 0f), 0f, 0.9f);
                return 1f / (1f - cap);
            }
        }

        /// <summary>Ground height of a free grass cell (null: blocked, track, water or built on). Like DevConsole.BuildAt.</summary>
        public static float? FreeCell(int x, int z)
        {
            if (!Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out RaycastHit hit, 80f, BuildingManager.instance.buildableMask, QueryTriggerInteraction.Ignore)) return null;
            if (hit.collider.gameObject.layer != LayerMask.NameToLayer("Grass")) return null;
            return Mathf.Round(3f * hit.point.y) / 3f;
        }

        /// <summary>A cell's height, cached while it stays free (checked again before building).</summary>
        public float? Height(Vector2Int c)
        {
            if (heights.TryGetValue(c, out float? h)) return h;
            return heights[c] = FreeCell(c.x, c.y);
        }

        public void Taken(Vector2Int c) => heights[c] = null;

        /// <summary>Cells within <paramref name="range"/> (ground distance) of the track.</summary>
        public HashSet<Vector2Int> CellsNear(float range)
        {
            var cells = new HashSet<Vector2Int>();
            int r = Mathf.CeilToInt(range);
            var seen = new HashSet<Vector2Int>();
            foreach (Sample s in Samples)
            {
                var c0 = new Vector2Int(Mathf.RoundToInt(s.P.x), Mathf.RoundToInt(s.P.z));
                if (!seen.Add(c0)) continue;
                for (int dx = -r; dx <= r; dx++)
                    for (int dz = -r; dz <= r; dz++)
                        if (dx * dx + dz * dz <= (range + 0.7f) * (range + 0.7f)) cells.Add(new Vector2Int(c0.x + dx, c0.y + dz));
            }
            return cells;
        }

        /// <summary>
        /// Monsters' path in range of a tower standing at <paramref name="at"/>: vanilla finds targets with a sphere of
        /// the range round the tower (Tower.FindTarget), so the distance is 3D and height counts both ways.
        /// </summary>
        public double Coverage(Vector3 at, float range) => Score(at, range, 0);

        /// <summary>Coverage of the track that lies within <paramref name="radius"/> (ground distance) of <paramref name="center"/>.</summary>
        public double CoverageWithin(Vector3 at, float range, Vector3 center, float radius)
        {
            double sum = 0;
            float r2 = range * range, c2 = radius * radius;
            foreach (Sample s in Samples)
            {
                float dx = s.P.x - at.x, dy = s.P.y - at.y, dz = s.P.z - at.z;
                if (dx * dx + dy * dy + dz * dz > r2) continue;
                float cx = s.P.x - center.x, cz = s.P.z - center.z;
                if (cx * cx + cz * cz <= c2) sum += s.W;
            }
            return sum;
        }

        /// <summary>
        /// Coverage with an uptime bonus (playtester): a spot that reaches track far apart along the way (early and late in
        /// the monsters' walk) shoots for more of the wave; up to <paramref name="spreadBonus"/> more for the full spread.
        /// </summary>
        public double Score(Vector3 at, float range, double spreadBonus = 0.5)
        {
            double sum = 0;
            float r2 = range * range, lo = 1, hi = 0;
            foreach (Sample s in Samples)
            {
                float dx = s.P.x - at.x, dy = s.P.y - at.y, dz = s.P.z - at.z;
                if (dx * dx + dy * dy + dz * dz > r2) continue;
                sum += s.W;
                if (s.Progress < lo) lo = s.Progress;
                if (s.Progress > hi) hi = s.Progress;
            }
            return sum <= 0 ? 0 : sum * (1 + spreadBonus * Math.Max(0, hi - lo));
        }

        public float ProgressAt(Vector2Int c)
        {
            float best = float.MaxValue, progress = 0.5f;
            foreach (Sample s in Samples)
            {
                float d = (s.P.x - c.x) * (s.P.x - c.x) + (s.P.z - c.y) * (s.P.z - c.y);
                if (d < best) { best = d; progress = s.Progress; }
            }
            return progress;
        }

        // ------------------------------------------------------------------ ranges

        private static readonly AccessTools.FieldRef<Tower, float> BaseRange = AccessTools.FieldRefAccess<Tower, float>("baseRange");

        private static int HeightBonus(float y) => Mathf.RoundToInt(y * 3f - 1f);

        /// <summary>
        /// The range a tower of this kind would have standing at height <paramref name="y"/> (vanilla: base range + height
        /// bonus / 2 × the height multiplier + card bonuses). Taken from a built tower of the kind when there is one, so
        /// cards and treasures count.
        /// </summary>
        public static float RangeAt(GameObject prefab, float y)
        {
            var key = (prefab, HeightBonus(y));
            if (ranges.TryGetValue(key, out float r)) return r;
            return ranges[key] = ComputeRangeAt(prefab, y);
        }

        private static readonly Dictionary<(GameObject, int), float> ranges = new Dictionary<(GameObject, int), float>();

        /// <summary>Ranges change with cards and treasures: forgotten every purchase.</summary>
        public static void ForgetRanges() => ranges.Clear();

        private static float ComputeRangeAt(GameObject prefab, float y)
        {
            Tower p = prefab.GetComponent<Tower>();
            if (p == null) return 0f;
            TowerManager tm = TowerManager.instance;
            float m = 1f + (tm != null ? tm.GetHeightRangeBonusMultiplier(p.towerType) : 0f);
            Tower same = UnityEngine.Object.FindObjectsOfType<Tower>().FirstOrDefault(t => t != null && t.towerType == p.towerType && t.range > 0f);
            if (same != null) return same.range + (HeightBonus(y) - HeightBonus(same.transform.position.y)) / 2f * m;
            return BaseRange(p) + HeightBonus(y) / 2f * m + (tm != null ? tm.GetBonusRange(p.towerType) : 0f);
        }

        // ------------------------------------------------------------------ houses, crystals, graves

        private static readonly AccessTools.FieldRef<House, List<Tower>> Defenders = AccessTools.FieldRefAccess<House, List<Tower>>("defenders");

        public static int DefendersOf(House h) => Defenders(h)?.Count(t => t != null) ?? 0;

        private static readonly Vector2Int[] Sides = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

        /// <summary>Free cells beside an object at its own height (houses, crystals, graves: vanilla checks |Δy| ≤ 0.001).</summary>
        public IEnumerable<Vector2Int> FreeSides(Vector3 pos)
        {
            var c = new Vector2Int(Mathf.RoundToInt(pos.x), Mathf.RoundToInt(pos.z));
            foreach (Vector2Int d in Sides)
            {
                Vector2Int n = c + d;
                float? h = Height(n);
                if (h != null && Mathf.Abs(h.Value - pos.y) <= 0.01f) yield return n;
            }
        }

        /// <summary>Graves beside a cell at its height (a Haunted House there earns from each).</summary>
        public static int GravesBeside(Vector2Int c, float y, List<Vector3> graves) =>
            graves.Count(g => Mathf.Abs(Mathf.Round(g.x) - c.x) + Mathf.Abs(Mathf.Round(g.z) - c.y) == 1 && Mathf.Abs(g.y - y) <= 0.01f);
    }
}
