using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TreasureRun.Core;
using TreasureRun.Pois;
using TreasureRun.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Dev console (<c>poi ritual solo</c>): how an entombed Blood Ritual holds waves on its own. Every other tower is
    /// switched off, then for each attack and each wave the level is set back and the wave played out (god mode on, sped
    /// up): monsters that reached the castle, the castle damage they did, the monsters the ritual slew. The towers come
    /// back at the end. Output ends with <c>#solo finished</c>.
    /// </summary>
    internal static class BloodSolo
    {
        /// <summary>The nearest path point's distance from the centre and the length of path within reaches 6, 7 and 8.</summary>
        public static string PathReport(Vector3 centre)
        {
            float nearest = float.MaxValue;
            float[] reaches = { 6f, 7f, 8f };
            var within = new float[reaches.Length];
            foreach (Waypoint w in Object.FindObjectsOfType<Waypoint>())
            {
                Waypoint n = w.GetNextWaypoint(false);
                if (n == null || n == w) continue;
                Vector3 a = w.transform.position, b = n.transform.position;
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.1f));
                float step = Vector3.Distance(a, b) / steps;
                for (int i = 0; i < steps; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (i + 0.5f) / steps);
                    float d = new Vector2(p.x - centre.x, p.z - centre.z).magnitude;
                    nearest = Mathf.Min(nearest, d);
                    for (int k = 0; k < reaches.Length; k++) if (d <= reaches[k]) within[k] += step;
                }
            }
            return $"path {nearest:0.0} cells from the centre at the nearest; path in reach 6: {within[0]:0.0}, 7: {within[1]:0.0}, 8: {within[2]:0.0} cells";
        }

        public static bool Running { get; private set; }

        public static IEnumerator Run(BloodRitual r, List<BloodAttack> attacks, int[] waves, float speed)
        {
            if (Running) { DevConsole.Print("A solo run is already going."); yield break; }
            Running = true;
            if (!DevConsole.GodMode) DevConsole.Execute("god");
            float oldScale = Time.timeScale;
            int leaks = 0, leakDamage = 0, kills = 0;
            Action<int> onLeak = d => { leaks++; leakDamage += d; };
            Action<KillInfo> onKill = k => kills++;
            GameEvents.CastleDamaged += onLeak;
            Combat.EnemyKilled += onKill;
            var off = new List<GameObject>();
            foreach (Tower t in Object.FindObjectsOfType<Tower>())
                if (t != null && t.gameObject.activeSelf && !BloodRitual.IsCentreTower(t)) { t.gameObject.SetActive(false); off.Add(t.gameObject); }
            DevConsole.Print($"Blood Ritual solo: {attacks.Count} attacks x waves {string.Join(", ", waves)}, {off.Count} other towers off, x{speed} speed.");
            DevConsole.Print($"  placement: {PathReport(r.Slot)}");
            var summary = new List<string>();
            try
            {
                foreach (BloodAttack a in attacks)
                {
                    if (r == null) break;
                    r.DevWeapon(a);
                    var line = new System.Text.StringBuilder($"{BloodRitualLogic.Def(a).Name,-16}");
                    foreach (int w in waves)
                    {
                        // Wait out any wave in progress, then play this one.
                        for (float t = 0f; SpawnManager.instance.combat && t < 240f; t += Time.unscaledDeltaTime) yield return null;
                        SpawnManager.instance.level = w - 1;
                        leaks = 0; leakDamage = 0; kills = 0;
                        float slain0 = r.Record.Get("slain");
                        Time.timeScale = speed;
                        SpawnManager.instance.StartNextWave();
                        yield return null;
                        float seconds = 0f;
                        while (SpawnManager.instance.combat && seconds < 400f)
                        {
                            seconds += Time.deltaTime;
                            yield return null;
                        }
                        Time.timeScale = 1f;
                        int slain = Mathf.RoundToInt(r.Record.Get("slain") - slain0);
                        DevConsole.Print($"  {BloodRitualLogic.Def(a).Name} wave {w}: {leaks} leaked ({leakDamage} damage), the ritual slew {slain} of {kills + leaks} ({seconds:0} s)");
                        line.Append($" | w{w}: {leaks} leaked/{kills + leaks}");
                    }
                    summary.Add(line.ToString());
                }
            }
            finally
            {
                Time.timeScale = oldScale;
                GameEvents.CastleDamaged -= onLeak;
                Combat.EnemyKilled -= onKill;
                foreach (GameObject go in off) if (go != null) go.SetActive(true);
                Running = false;
            }
            foreach (string s in summary) DevConsole.Print(s);
            DevConsole.Print("#solo finished");
        }
    }
}
