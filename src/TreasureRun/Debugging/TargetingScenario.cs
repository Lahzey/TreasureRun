using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TreasureRun.Core;
using TreasureRun.Targeting;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Responsive targeting (Targeting/TowerTargeting) against vanilla: how long a tower takes to target a monster that
    /// walks into its range (vanilla, then responsive), retargeting the moment a target dies, the same choice as vanilla's
    /// SelectEnemy for many priority settings, and every tower ready to fire when a wave starts.
    /// </summary>
    internal sealed class TargetingScenario : Scenario
    {
        public override string Name => "targeting";
        public override string Description => "Towers target a monster entering their range at once, retarget at once, choose like vanilla.";

        private static void SetResponsive(bool on) => ModConfig.ResponsiveTargeting.Value = on;

        public override IEnumerator Run(ScenarioContext c)
        {
            bool was = TowerTargeting.Enabled;
            try
            {
                Vector3? spot = c.TrackPoint(4f);
                c.Expect(spot != null, "a track point");
                if (spot == null) yield break;
                GameObject go = c.BuildNear("CrossbowTower", spot.Value, 1f, 2.5f);
                Tower t = go != null ? go.GetComponent<Tower>() : null;
                c.Expect(t != null, "a Ballista by the track");
                if (t == null) yield break;
                yield return null;

                // ---- Reaction: a monster walks into range; time until the tower targets it.
                // The monster starts outside the range and walks straight at the waypoint nearest the tower (a Pathfinder
                // heads for its current waypoint in a line), so it enters the range whatever the map looks like.
                Waypoint goal = Object.FindObjectsOfType<Waypoint>().OrderBy(w => (w.transform.position - t.transform.position).sqrMagnitude).First();
                Vector3 away = t.transform.position - goal.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                Vector3 outside = goal.transform.position - away.normalized * (t.range + 3f);
                var delays = new Dictionary<bool, List<float>> { [false] = new List<float>(), [true] = new List<float>() };
                foreach (bool responsive in new[] { false, true, false, true, false, true, false, true })
                {
                    SetResponsive(responsive);
                    t.currentTarget = null;
                    Enemy e = c.Dummy(outside, 50_000_000, 0, 0, 1.2f);
                    e.SetFirstSpawnPoint(goal);
                    Collider col = e.GetComponent<Collider>();
                    float entered = -1f, targeted = -1f, start = Time.time;
                    while (Time.time - start < 25f && targeted < 0f)
                    {
                        yield return new WaitForFixedUpdate();
                        if (e == null) break;
                        if (entered < 0f && Physics.OverlapSphere(t.transform.position, t.range, t.enemyLayerMask, QueryTriggerInteraction.Collide).Contains(col))
                            entered = Time.time;
                        if (entered >= 0f && t.currentTarget == e.gameObject) targeted = Time.time;
                    }
                    if (entered >= 0f && targeted >= 0f) delays[responsive].Add(targeted - entered);
                    if (e != null) { SpawnManager.instance.currentEnemies.Remove(e); Object.Destroy(e.gameObject); }
                    yield return c.Wait(0.3f);
                }
                string Fmt(List<float> l) => l.Count == 0 ? "none" : $"mean {l.Average():0.00} s, worst {l.Max():0.00} s ({l.Count} monsters)";
                c.Info($"vanilla targeting: {Fmt(delays[false])}; responsive: {Fmt(delays[true])}");
                c.Expect(delays[true].Count == 4 && delays[true].Max() <= 0.061f,
                         $"responsive: targeted within 3 physics steps of entering the range ({Fmt(delays[true])})");

                // ---- Retarget: two monsters in range, the target dies, the other is targeted next step.
                SetResponsive(true);
                Vector3 near = t.transform.position;
                Waypoint inRange = Object.FindObjectsOfType<Waypoint>().OrderBy(w => (w.transform.position - near).sqrMagnitude).First();
                Enemy a = c.Dummy(inRange.transform.position, 1000), b = c.Dummy(inRange.transform.position + Vector3.right * 0.1f, 1000);
                float until = Time.time + 2f;
                while (Time.time < until && t.currentTarget == null) yield return new WaitForFixedUpdate();
                Enemy first = t.currentTarget == a.gameObject ? a : t.currentTarget == b.gameObject ? b : null;
                c.Expect(first != null, "one of two monsters in range is targeted");
                if (first != null)
                {
                    Enemy other = first == a ? b : a;
                    Combat.FixedTrue(first, 1_000_000);
                    int steps = 0;
                    while (steps < 10 && t.currentTarget != other.gameObject) { yield return new WaitForFixedUpdate(); steps++; }
                    c.Expect(t.currentTarget == other.gameObject && steps <= 2, $"the other monster is targeted {steps} physics step(s) after the first died");
                }

                // ---- Same choice as vanilla's SelectEnemy for many priority settings.
                var group = new List<Enemy>();
                var rng = new System.Random(3);
                for (int i = 0; i < 9; i++)
                {
                    Enemy d = c.Dummy(inRange.transform.position + new Vector3((i % 3 - 1) * 0.3f, 0f, (i / 3 - 1) * 0.3f), rng.Next(10, 5000), rng.Next(0, 300), rng.Next(0, 300));
                    d.GetComponent<Pathfinder>().distanceFromEnd = rng.Next(5, 80);
                    // Damaged by different amounts: "near death" (health left as a share of the maximum) differs too, or
                    // undamaged dummies would all tie and the pick would only show the order of the candidates.
                    d.health = rng.Next(1, d.health);
                    d.GetComponent<Pathfinder>().speed = 0.3f + (float)rng.NextDouble();
                    group.Add(d);
                }
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Collider[] candidates = group.Select(d => d.GetComponent<Collider>()).ToArray();
                Tower.Priority[] saved = t.priorities.ToArray();
                int same = 0, tried = 0;
                for (int k = 0; k < 60; k++)
                {
                    for (int s = 0; s < 3; s++) t.priorities[s] = (Tower.Priority)rng.Next(0, 11);
                    if (t.priorities.All(p => p == Tower.Priority.Marked)) continue; // unmarked monsters all tie: any pick is right
                    SetResponsive(true);
                    TargetIndex.EnsureFresh();
                    GameObject fast = t.SelectEnemy(candidates);
                    SetResponsive(false);
                    GameObject vanilla = t.SelectEnemy(candidates);
                    tried++;
                    if (fast == vanilla) same++;
                    else c.Info($"differs for {string.Join("/", t.priorities)}: {fast?.name} vs {vanilla?.name}");
                    // A whole search: the grid's own ranking against OverlapSphere and vanilla's SelectEnemy.
                    Collider[] all = Physics.OverlapSphere(t.transform.position, t.range, t.enemyLayerMask, QueryTriggerInteraction.Collide);
                    GameObject vanillaSearch = all.Length > 0 ? t.SelectEnemy(all) : null;
                    SetResponsive(true);
                    t.DetectEnemies();
                    tried++;
                    if (t.currentTarget == vanillaSearch) same++;
                    else c.Info($"search differs for {string.Join("/", t.priorities)}: {t.currentTarget?.name} vs {vanillaSearch?.name}");
                }
                for (int s = 0; s < 3; s++) t.priorities[s] = saved[s];
                SetResponsive(true);
                c.Expect(same == tried, $"the same target as vanilla for {same} of {tried} rankings and searches (random priority settings)");

                // ---- A wave starts: towers are ready to fire.
                t.timeSinceLastShot = 0f;
                AccessTools.Method(typeof(TowerTargeting), "StartNextWavePostfix").Invoke(null, null);
                c.Expect(t.timeSinceLastShot > t.rps, $"ready to fire at a wave's start ({t.timeSinceLastShot:0.00} s since the last shot, {t.rps:0.00} s a shot)");
            }
            finally
            {
                SetResponsive(was);
            }
        }
    }
}
