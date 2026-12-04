using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using TreasureRun.Core;
using TreasureRun.UI;
using TreasureRun.Waves;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Calibration data for the balance simulation (B4, docs/custom-waves-plan.md §14): a small fixed layout (Ballistas,
    /// Mortars, a Tesla Coil near the castle) plays a few book waves on the real map with god mode and endless mana.
    /// For each wave it writes the real routes, the towers' actual stats, every spawn with its stats and time, and the
    /// result (kills, leaks, castle damage, seconds, damage by tower type) to console/sim-calibration.txt. The offline
    /// test SimCalibrationTests replays exactly that in the simulation and compares.
    /// </summary>
    internal sealed class SimCalibrationScenario : Scenario
    {
        public override string Name => "sim-calibrate";
        public override string Description => "Balance simulation calibration: a fixed layout plays book waves; writes console/sim-calibration.txt.";

        private static readonly int[] Played = { 4, 8, 11, 13, 16, 18, 20 };
        /// <summary>Tiles placed before the layout is built, so the path is long enough to measure on.</summary>
        private const int GrowTiles = 10;
        /// <summary>Towers by distance along the route from its spawn point (a share of the route's length).</summary>
        private static readonly (string Prefab, float Along)[] Layout =
        {
            ("CrossbowTower", 0.35f), ("CrossbowTower", 0.5f), ("CrossbowTower", 0.65f), ("CrossbowTower", 0.8f),
            ("Morter", 0.45f), ("Morter", 0.7f), ("TeslaCoil", 0.6f),
        };

        /// <summary>Leaks seen at Enemy.AtEnd while recording (god mode skips the castle damage).</summary>
        private static int leaksSeen;
        private static bool recording;
        private static readonly HashSet<Enemy> leaked = new HashSet<Enemy>();

        private static void OnReached(Enemy e)
        {
            if (!recording || e == null || !leaked.Add(e)) return;
            leaksSeen++;
            castleSeen += e.damageToTower + MonsterManager.instance.extraTowerDamage;
        }

        private static int castleSeen;

        public override IEnumerator Run(ScenarioContext c)
        {
            c.Expect(CustomWaves.Active, "custom waves are on (Treasure Run, Waves.Custom)");
            if (!CustomWaves.Active) yield break;
            yield return PoiScenarios.OpenButtons(c);
            if (!DevConsole.GodMode) DevConsole.Execute("god");
            SpawnManager sm = SpawnManager.instance;
            ResourceManager rm = ResourceManager.instance;
            int startLevel = sm.level;
            float oldScale = Time.timeScale;

            // A longer path: place tiles (each starts a wave, ended at once).
            for (int i = 0; i < GrowTiles; i++)
            {
                for (float t = 0f; sm.combat && t < 60f; t += Time.unscaledDeltaTime) { DevConsole.Execute("killall"); yield return null; }
                DevConsole.Execute("wave");
                yield return c.Wait(0.3f);
            }
            for (float t = 0f; sm.combat && t < 60f; t += Time.unscaledDeltaTime) { DevConsole.Execute("killall"); yield return null; }

            // Only our layout fights: along the longest route, at set shares of its length.
            var off = new List<GameObject>();
            foreach (Tower t in UnityEngine.Object.FindObjectsOfType<Tower>())
                if (t != null && t.gameObject.activeSelf) { t.gameObject.SetActive(false); off.Add(t.gameObject); }
            List<Vector3> longest = sm.spawnPoints.Where(p => p != null).Select(Route).OrderByDescending(Length).FirstOrDefault() ?? new List<Vector3>();
            var mine = new List<Tower>();
            foreach (var (prefab, along) in Layout)
            {
                if (longest.Count < 2) break;
                GameObject go = c.BuildNear(prefab, PointAlong(longest, along * Length(longest)), 1f, 2.5f);
                Tower t = go != null ? go.GetComponent<Tower>() : null;
                if (t != null) mine.Add(t);
            }
            c.Info($"route length {Length(longest):0.#}, {sm.spawnPoints.Count} spawn points");
            c.Expect(mine.Count >= 5, $"layout built ({mine.Count} of {Layout.Length} towers)");

            var sb = new StringBuilder();
            var ci = CultureInfo.InvariantCulture;
            string F(float v) => v.ToString("0.###", ci);
            try
            {
                foreach (int w in Played)
                {
                    for (float t = 0f; sm.combat && t < 240f; t += Time.unscaledDeltaTime) yield return null;
                    rm.maxMana = Mathf.Max(rm.maxMana, 100000);
                    rm.mana = rm.maxMana;
                    sm.level = w - 1;

                    // The routes (no tile is placed, so the map stays as it is).
                    List<Waypoint> points = sm.spawnPoints.Where(p => p != null).ToList();
                    var routes = points.Select(Route).ToList();
                    sb.AppendLine($"wave {w} factor {F((float)CustomWaves.StatFactor(w))}");
                    foreach (var r in routes) sb.AppendLine("route " + string.Join(" ", r.Select(p => F(p.x) + "," + F(p.z))));
                    foreach (Tower t in mine.Where(t => t != null))
                    {
                        float blast = t.blastRadius;
                        Vector3 p = t.transform.position;
                        sb.AppendLine($"tower {t.towerType} {F(p.x)} {F(p.z)} {t.damage} {t.healthDamage} {t.armorDamage} {t.shieldDamage} {F(60f / Mathf.Max(0.001f, t.rpm))} " +
                                      $"{F(t.range)} {F(t.critChance)} {F(t.stunChance)} {F(t.slowPercent)} {F(t.bleedPercent)} {F(t.burnPercent)} {F(t.poisonPercent)} {F(blast)}");
                    }

                    // Every top-level spawn with its stats at spawn time (children come from the monsters' own cries).
                    var spawnLines = new List<string>();
                    var recorded = new HashSet<Enemy>();
                    var damage = new Dictionary<string, long>();
                    int kills = 0;
                    leaksSeen = 0; castleSeen = 0; leaked.Clear(); recording = true;
                    Castles.CastlePatches.EnemyReachedCastle -= OnReached;
                    Castles.CastlePatches.EnemyReachedCastle += OnReached;
                    float t0 = Time.time;
                    void Record(Enemy e, bool boss)
                    {
                        if (e == null || !recorded.Add(e)) return;
                        spawnLines.Add($"spawn {F(Time.time - t0)} {e.gameObject.name.Replace("(Clone)", "").Trim().Replace(' ', '_')} {Nearest(points, e.transform.position)} " +
                                       $"{e.health} {e.armor} {e.shield} {F(e.baseSpeed)} {F(e.hastePercentage)} {e.damageToTower} {(boss ? 1 : 0)}");
                    }
                    void OnSpawned(Enemy e, ResolvedGroup g) => Record(e, false);
                    var killLines = new List<string>();
                    void OnKill(KillInfo k)
                    {
                        if (k.Enemy != null && leaked.Contains(k.Enemy)) return;
                        kills++;
                        float toCastle = Vector3.Distance(new Vector3(k.Position.x, 0f, k.Position.z), new Vector3(GameHelpers.CastlePosition.x, 0f, GameHelpers.CastlePosition.z));
                        killLines.Add($"kill {F(Time.time - t0)} {k.Killer} {F(toCastle)} {k.MaxHp} {k.Overkill}");
                    }
                    void OnHit(HitResult h)
                    {
                        string k = h.Source.ToString();
                        damage[k] = (damage.TryGetValue(k, out long v) ? v : 0) + Math.Max(0, h.DamageDealt);
                    }
                    WaveSpawner.Spawned += OnSpawned;
                    Combat.EnemyKilled += OnKill;
                    Combat.EnemyDamaged += OnHit;
                    Time.timeScale = 4f;
                    t0 = Time.time;
                    sm.StartNextWave();
                    foreach (Enemy e in sm.currentEnemies.ToList()) if (e != null && Combat.IsBoss(e)) Record(e, true);
                    yield return null;
                    foreach (Enemy e in sm.currentEnemies.ToList()) if (e != null && Combat.IsBoss(e)) Record(e, true);

                    float limit = 300f;
                    while (Time.time - t0 < 2f || (sm.combat && Time.time - t0 < limit)) yield return null;
                    float seconds = Time.time - t0;
                    WaveSpawner.Spawned -= OnSpawned;
                    recording = false;
                    Castles.CastlePatches.EnemyReachedCastle -= OnReached;
                    int leaks = leaksSeen, castle = castleSeen;
                    Combat.EnemyKilled -= OnKill;
                    Combat.EnemyDamaged -= OnHit;
                    Time.timeScale = oldScale;
                    foreach (string line in spawnLines) sb.AppendLine(line);
                    foreach (string line in killLines) sb.AppendLine(line);
                    sb.AppendLine($"result {kills} {leaks} {castle} {F(seconds)}");
                    foreach (var kv in damage) sb.AppendLine($"damage {kv.Key} {kv.Value}");
                    sb.AppendLine("end");
                    c.Info($"wave {w}: {spawnLines.Count} spawns, {kills} kills, {leaks} leaks ({castle} castle damage), {seconds:0.#} s");
                }
            }
            finally
            {
                Time.timeScale = oldScale;
                foreach (GameObject go in off) if (go != null) go.SetActive(true);
                recording = false;
                if (sm != null) sm.level = startLevel;
            }
            string path = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".", "console", "sim-calibration.txt");
            File.WriteAllText(path, sb.ToString());
            c.Expect(File.Exists(path), "calibration written to console/sim-calibration.txt");
            yield return PoiScenarios.OpenButtons(c);
        }

        private static float Length(List<Vector3> pts)
        {
            float l = 0;
            for (int i = 1; i < pts.Count; i++) l += Vector3.Distance(pts[i - 1], pts[i]);
            return l;
        }

        private static Vector3 PointAlong(List<Vector3> pts, float d)
        {
            for (int i = 1; i < pts.Count; i++)
            {
                float seg = Vector3.Distance(pts[i - 1], pts[i]);
                if (d <= seg) return Vector3.Lerp(pts[i - 1], pts[i], seg > 0 ? d / seg : 0f);
                d -= seg;
            }
            return pts[pts.Count - 1];
        }

        /// <summary>A spawn point's route to the castle along the waypoints.</summary>
        private static List<Vector3> Route(Waypoint start)
        {
            var pts = new List<Vector3>();
            var seen = new HashSet<Waypoint>();
            for (Waypoint w = start; w != null && seen.Add(w); w = w.GetNextWaypoint(false)) pts.Add(w.transform.position);
            pts.Add(GameHelpers.CastlePosition);
            return pts;
        }

        /// <summary>The spawn point nearest to a position (a monster's spawn point at the moment it spawns).</summary>
        private static int Nearest(List<Waypoint> points, Vector3 at)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i] == null) continue;
                float d = (points[i].transform.position - at).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }
    }
}
