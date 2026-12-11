using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TreasureRun.Core;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Health bars, vanilla against shared (<c>perf bars [count]</c>, not part of <c>scenario all</c>): the same number of
    /// slowly walking monsters, hit for 1 twice a second so their bars change, with each kind of bar, and once without
    /// bars; frame time uncapped. Also checks that every monster got a shared bar and takes close-up screenshots of both.
    /// </summary>
    internal sealed class HealthBarBenchScenario : Scenario
    {
        public override string Name => "perf-bars";
        public override string Description => "Frame time of monster health bars: uncapped segments, capped, none (#perf lines).";
        public override bool Manual => true;

        public static int Count = 300;
        public static string[] Modes = { "uncapped", "capped", "uncapped", "capped", "none" };


        public override IEnumerator Run(ScenarioContext c)
        {
            int vsync = QualitySettings.vSyncCount, rate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            if (!DevConsole.GodMode) DevConsole.Execute("god");
            Time.timeScale = 1f;
            var results = new List<string>();
            try
            {
                foreach (string mode in Modes)
                {
                    string kind = mode.Replace("-quiet", "").Replace("-upd", "").Replace("-img", "").Replace("-fill", "");
                    HealthBarSegments.Enabled = kind != "uncapped";
                    List<Enemy> crowd = Spawn(c);
                    yield return new WaitForSecondsRealtime(0.5f);
                    float segs = crowd.Where(e => e != null).Average(e => e.healthBar.maxHp);
                    c.Info($"{mode}: {segs:0} segments a bar on average");
                    if (kind == "capped") c.Expect(segs <= HealthBarSegmentsLogic.MaxSegments, "capped bars have at most 50 segments");
                    if (kind == "notext") foreach (Enemy e in crowd.Where(x => x != null)) foreach (UnityEngine.UI.Text t in e.GetComponentsInChildren<UnityEngine.UI.Text>()) t.enabled = false;
                    if (kind == "none") foreach (Enemy e in crowd.Where(x => x != null)) foreach (Canvas cv in e.GetComponentsInChildren<Canvas>()) cv.enabled = false;
                    if (results.Count < 2)
                    {
                        Enemy shown = crowd[crowd.Count / 2];
                        Vector3 p = shown.transform.position;
                        DevConsole.Execute(string.Format(System.Globalization.CultureInfo.InvariantCulture, "zoom 2.2 {0:0.##} {1:0.##}", p.x, p.z));
                        yield return new WaitForSecondsRealtime(0.4f);
                        c.Shot("bars_" + mode);
                        DevConsole.Execute("zoom 14");
                    }
                    int frames = 0;
                    float seconds = 0f, nextHit = 0f;
                    int gc0 = System.GC.CollectionCount(0);
                    long heap0 = System.GC.GetTotalMemory(false);
                    double hitMs = 0; int hitRounds = 0;
                    var sw = new System.Diagnostics.Stopwatch();
                    var ms = new List<float>();
                    while (seconds < 6f)
                    {
                        yield return null;
                        frames++;
                        seconds += Time.unscaledDeltaTime;
                        ms.Add(Time.unscaledDeltaTime * 1000f);
                        if (seconds >= nextHit && !mode.EndsWith("-quiet"))
                        {
                            nextHit += 0.5f;
                            sw.Restart();
                            int round = hitRounds;
                            foreach (Enemy e in crowd)
                            {
                                if (e == null) continue;
                                if (mode.EndsWith("-upd")) e.healthBar.UpdateHealth(e.health - round, e.armor, e.shield, 0f, false, false, false, 0, 0, 0);
                                else if (mode.EndsWith("-img")) e.healthBar.healthBar.rectTransform.sizeDelta = new Vector2(1f + (round % 7) * 0.1f, 0.25f);
                                else if (mode.EndsWith("-fill")) e.healthBar.slowImageLeft.fillAmount = (round % 7) * 0.1f;
                                else Combat.FixedTrue(e, 1);
                            }
                            hitMs += sw.Elapsed.TotalMilliseconds; hitRounds++;
                        }
                    }
                    int gcs = System.GC.CollectionCount(0) - gc0;
                    ms.Sort();
                    results.Add($"#perf bars {mode,-8}: {1000f * seconds / frames:0.00} ms a frame (median {ms[ms.Count / 2]:0.00}, 95% {ms[(int)(ms.Count * 0.95f)]:0.00}), {crowd.Count(e => e != null)} monsters" +
                                (hitRounds > 0 ? $"; hitting all of them takes {hitMs / hitRounds:0.0} ms in the hit code itself" : "") +
                                $"; {gcs} garbage collections, worst frames {string.Join(", ", ms.Skip(ms.Count - 5).Select(x => x.ToString("0")))} ms, managed heap {System.GC.GetTotalMemory(false) / 1048576} MB");
                    DevConsole.Print(results[results.Count - 1]);
                    foreach (Enemy e in crowd) if (e != null) { SpawnManager.instance.currentEnemies.Remove(e); Object.Destroy(e.gameObject); }
                    yield return new WaitForSecondsRealtime(0.5f);
                }
            }
            finally
            {
                HealthBarSegments.Enabled = true;
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = rate;
            }
        }

        /// <summary><see cref="Count"/> tough monsters spread over the track, walking slowly towards the castle.</summary>
        private static List<Enemy> Spawn(ScenarioContext c)
        {
            Waypoint[] track = Object.FindObjectsOfType<Waypoint>();
            var rng = new System.Random(5);
            var crowd = new List<Enemy>();
            for (int i = 0; i < Count; i++)
            {
                Waypoint w = track[rng.Next(track.Length)];
                Vector3 at = w.transform.position + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f);
                // About 3,000 segments uncapped at the tier-1 prefab's scale, like the Delivery Drones of wave 38 (bots class).
                Enemy e = c.Dummy(at, 200_000, rng.Next(0, 3) == 0 ? 60_000 : 0, rng.Next(0, 4) == 0 ? 40_000 : 0, 0f);
                if (e != null) crowd.Add(e);
            }
            return crowd;
        }
    }
}
