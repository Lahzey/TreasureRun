using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TreasureRun.Ascensions;
using TreasureRun.Treasures;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Measures every tower ascension against its plain tower (docs/balance-todo.md): one level-1 tower beside the track,
    /// tough monsters walking past it (nothing dies, so the damage is pure throughput), once spaced out ("single": one
    /// monster every 3 s) and once in clumps ("crowd": 6 together every 6 s), with mana kept full. Prints a
    /// <c>#bench</c> line per tower and ascension with the damage per second and the factor against the plain tower.
    /// Ascensions that need more than one tower (Mega Mortar, Ritual of the Sun, the Particle Accelerator, ...) are measured
    /// as a single tower anyway; read their lines with that in mind. <see cref="Only"/> narrows it to some ids or towers.
    /// </summary>
    internal sealed class AscensionBenchScenario : Scenario
    {
        public override string Name => "ascension-bench";
        public override string Description => "Ascensions against their plain tower: damage per second on spaced and clumped walking monsters.";
        public override bool Permanent => true;
        public override bool Manual => true;

        /// <summary>Ids or tower names to measure (empty: all); set by <c>bench &lt;ids&gt;</c>.</summary>
        public static readonly List<string> Only = new List<string>();

        public const float Window = 40f;
        private const int Toughness = 200_000_000;
        private const float WalkSpeed = 1f;

        public override IEnumerator Run(ScenarioContext c)
        {
            DevConsole.Execute("god");
            Time.timeScale = 10f;
            for (int i = 0; i < 2; i++)
            {
                yield return PoiScenarios.OpenButtons(c);
                TileSpawnLocation far = PoiScenarios.FarMarker();
                if (far == null) break;
                far.SpawnTile();
                yield return c.Wait(0.5f);
            }
            yield return PoiScenarios.OpenButtons(c);
            Vector3? spot = c.TrackPoint(9f);
            Vector3? entry = c.TrackPoint(19f);
            c.Expect(spot != null && entry != null, "a track to measure on");
            if (spot == null || entry == null) yield break;
            Waypoint from = Object.FindObjectsOfType<Waypoint>().OrderBy(w => (w.transform.position - entry.Value).sqrMagnitude).First();

            var prefabs = DevConsole.BuildPrefabs();
            foreach (var group in AscensionRegistry.All.Where(d => AscensionTargets.TowerTypeOf(d.Target) != null).GroupBy(d => d.Target))
            {
                TowerType type = AscensionTargets.TowerTypeOf(group.Key).Value;
                List<AscensionDef> defs = group.Where(d => Only.Count == 0 || Only.Any(o => o == d.Id || o.Equals(type.ToString(), System.StringComparison.OrdinalIgnoreCase))).ToList();
                if (defs.Count == 0) continue;
                string prefab = prefabs.Where(p => p.Value.Key.GetComponent<Tower>()?.towerType == type).Select(p => p.Key).FirstOrDefault();
                if (prefab == null) { c.Info($"no build prefab for {type}"); continue; }
                foreach (AscensionDef owned in AscensionRegistry.All.Where(d => d.Target == group.Key && TreasureInventory.Owns(d.Id)).ToList())
                    AscensionRegistry.Revoke(owned);

                float[] plain = new float[2];
                for (int crowd = 0; crowd < 2; crowd++)
                {
                    var r = new float[1];
                    yield return Measure(c, prefab, spot.Value, from, crowd == 1, null, r);
                    plain[crowd] = r[0];
                }
                DevConsole.Print($"#bench {type} plain: single {plain[0]:0.#}/s, crowd {plain[1]:0.#}/s");
                foreach (AscensionDef d in defs)
                {
                    float[] asc = new float[2];
                    for (int crowd = 0; crowd < 2; crowd++)
                    {
                        var r = new float[1];
                        yield return Measure(c, prefab, spot.Value, from, crowd == 1, d, r);
                        asc[crowd] = r[0];
                    }
                    DevConsole.Print($"#bench {type} {d.Id} ({d.Rarity}): single {asc[0]:0.#}/s ({Ratio(asc[0], plain[0])}), " +
                                     $"crowd {asc[1]:0.#}/s ({Ratio(asc[1], plain[1])})");
                }
            }
        }

        private static string Ratio(float a, float b) => b > 0.5f ? $"x{a / b:0.00}" : "plain deals none";

        /// <summary>One measurement: a fresh tower (ascended or not), monsters walking past for <see cref="Window"/> s.</summary>
        private static IEnumerator Measure(ScenarioContext c, string prefab, Vector3 spot, Waypoint from, bool crowd, AscensionDef def, float[] result)
        {
            if (def != null) c.Ascend(def.Id);
            GameObject go = c.BuildNear(prefab, spot, 1.5f, 3f);
            if (go == null) { result[0] = 0; yield break; }
            yield return null;
            Phase1Scenarios.FillMana();
            var walkers = new List<Enemy>();
            DamageMeter m = c.Meter();
            float start = Time.time, next = start;
            bool wasCombat = SpawnManager.instance.combat;
            while (Time.time - start < Window)
            {
                // A wave "running" (some ascensions only act in combat), once the first monster is out.
                if (walkers.Count > 0) SpawnManager.instance.combat = true;
                if (Time.time >= next)
                {
                    int n = crowd ? 6 : 1;
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 at = from.transform.position + new Vector3(Random.Range(-0.15f, 0.15f), 0f, Random.Range(-0.15f, 0.15f));
                        Enemy e = c.Dummy(at, Toughness, 0, 0, WalkSpeed);
                        if (e != null) walkers.Add(e);
                    }
                    next += crowd ? 6f : 3f;
                }
                Phase1Scenarios.FillMana();
                yield return c.Wait(0.25f);
            }
            result[0] = m.Total / Mathf.Max(0.001f, Time.time - start);
            c.Info($"{(def != null ? def.Id : prefab)} {(crowd ? "crowd" : "single")}: {m.Hits} hits, {m.Total / Mathf.Max(1, m.Hits)} a hit");
            m.Dispose();
            SpawnManager.instance.combat = wasCombat;
            foreach (Enemy e in walkers)
                if (e != null) { SpawnManager.instance.currentEnemies.Remove(e); Object.Destroy(e.gameObject); }
            if (def != null) AscensionRegistry.Revoke(def);
            if (go != null)
            {
                go.GetComponent<IBuildable>()?.Demolish();
                if (go != null) Object.Destroy(go);
            }
            yield return c.Wait(0.5f);
        }
    }
}
