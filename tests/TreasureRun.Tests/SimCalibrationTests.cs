using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using TreasureRun.Balance;
using TreasureRun.Tests.Sim;
using UnityEngine;

namespace TreasureRun.Tests
{
    /// <summary>
    /// Calibration of the balance simulation (B4, docs/custom-waves-plan.md §14): replays the in-game recording of the
    /// scenario sim-calibrate (copied from console/sim-calibration.txt to Data/sim-calibration.txt) in the arena, with
    /// the real routes, the towers' real stats and every spawn's real stats and time, and compares kills, leaks,
    /// castle damage, length and damage by tower type. Writes tests/out/sim-calibration.md.
    /// </summary>
    public class SimCalibrationTests
    {
        private static string Dir(params string[] parts) =>
            Path.Combine(new[] { TestContext.CurrentContext.TestDirectory, "..", "..", ".." }.Concat(parts).ToArray());

        public sealed class Recorded
        {
            public int Wave;
            public double Factor;
            public readonly List<SimPath> Routes = new List<SimPath>();
            public readonly List<ArenaTower> Towers = new List<ArenaTower>();
            public readonly List<ArenaSpawn> Spawns = new List<ArenaSpawn>();
            public int Kills, Leaks, Castle;
            public float Seconds;
            public readonly Dictionary<string, long> Damage = new Dictionary<string, long>();
        }

        public static List<Recorded> Load(string path)
        {
            var ci = CultureInfo.InvariantCulture;
            float Fl(string s) => float.Parse(s, ci);
            var list = new List<Recorded>();
            Recorded cur = null;
            foreach (string raw in File.ReadAllLines(path))
            {
                string[] p = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;
                switch (p[0])
                {
                    case "wave": cur = new Recorded { Wave = int.Parse(p[1]), Factor = double.Parse(p[3], ci) }; list.Add(cur); break;
                    case "route":
                        cur.Routes.Add(new SimPath(p.Skip(1).Select(xz => { var c = xz.Split(','); return new Vector3(Fl(c[0]), 0f, Fl(c[1])); }).ToArray()));
                        break;
                    case "tower":
                    {
                        Enum.TryParse(p[1], out TowerKind kind);
                        TowerInfo info = TowerData.Get(kind);
                        float range = Fl(p[9]);
                        cur.Towers.Add(new ArenaTower
                        {
                            Kind = kind, Shape = info.Shape, Position = new Vector3(Fl(p[2]), 0f, Fl(p[3])),
                            Base = int.Parse(p[4]), HealthMult = int.Parse(p[5]), ArmorMult = int.Parse(p[6]), ShieldMult = int.Parse(p[7]),
                            Interval = Fl(p[8]), Range = range, Crit = Fl(p[10]), Stun = Fl(p[11]), Slow = Fl(p[12]),
                            Bleed = Fl(p[13]), Burn = Fl(p[14]), Poison = Fl(p[15]),
                            Area = info.Shape == AttackShape.Blast ? Fl(p[16]) : (float)info.Area,
                            Accuracy = (float)info.Accuracy,
                        });
                        break;
                    }
                    case "spawn":
                        cur.Spawns.Add(new ArenaSpawn
                        {
                            Time = Fl(p[1]), Monster = p[2].Replace('_', ' '), Route = int.Parse(p[3]),
                            Health = int.Parse(p[4]), Armor = int.Parse(p[5]), ShieldHp = int.Parse(p[6]),
                            Speed = Fl(p[7]), Haste = Fl(p[8]), Castle = int.Parse(p[9]), IsBoss = p[10] == "1",
                        });
                        break;
                    case "result": cur.Kills = int.Parse(p[1]); cur.Leaks = int.Parse(p[2]); cur.Castle = int.Parse(p[3]); cur.Seconds = Fl(p[4]); break;
                    case "damage": cur.Damage[p[1]] = long.Parse(p[2]); break;
                }
            }
            return list;
        }

        public static SimArena Replay(Recorded r, int seed)
        {
            var map = new SimMap(r.Routes);
            var a = new SimArena(map, seed) { StatFactor = r.Factor, MaxMana = 1e9f, Mana = 1e9f };
            foreach (ArenaTower t in r.Towers)
            {
                var c = new ArenaTower
                {
                    Kind = t.Kind, Shape = t.Shape, Position = t.Position, Base = t.Base, HealthMult = t.HealthMult, ArmorMult = t.ArmorMult,
                    ShieldMult = t.ShieldMult, Interval = t.Interval, Range = t.Range, Crit = t.Crit, Stun = t.Stun, Slow = t.Slow,
                    Bleed = t.Bleed, Burn = t.Burn, Poison = t.Poison, Area = t.Area, Accuracy = t.Accuracy,
                };
                a.Towers.Add(c);
            }
            a.Add(r.Spawns);
            a.Run();
            return a;
        }

        [Test]
        public void ReplaysTheGame()
        {
            string path = Dir("Data", "sim-calibration.txt");
            if (!File.Exists(path)) Assert.Ignore("no recording yet: run the scenario sim-calibrate and copy console/sim-calibration.txt to tests/TreasureRun.Tests/Data");
            var rec = Load(path);
            var sb = new StringBuilder();
            sb.AppendLine("# Simulation calibration");
            sb.AppendLine();
            sb.AppendLine("The in-game recording of `scenario sim-calibrate` (vanilla castle, 1 lane, 4 Ballistas and 2 Mortars along a 90-cell route, god mode) replayed in the arena with the real routes, tower stats and spawns; the simulation's average of 5 seeds. Damage by tower type is health + armor + shield taken. The test asserts leaks within 30% (or 3) and each tower type's damage within 35%.");
            sb.AppendLine();
            sb.AppendLine("| Wave | Spawns | Kills game / sim | Leaks game / sim | Castle damage game / sim | Seconds game / sim | Damage by tower, game / sim |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            var misses = new List<string>();
            foreach (Recorded r in rec)
            {
                var runs = Enumerable.Range(1, 5).Select(s => Replay(r, s)).ToList();
                // Tolerances: leaks within 30% or 3 monsters; each tower type's damage within 35% (where it dealt over 1000).
                double simLeaks = runs.Average(x => x.Leaks);
                if (Math.Abs(simLeaks - r.Leaks) > Math.Max(3, 0.3 * Math.Max(r.Leaks, simLeaks))) misses.Add($"wave {r.Wave}: leaks {r.Leaks} in game, {simLeaks:0.#} simulated");
                foreach (var kv in r.Damage.Where(d => d.Value > 1000 && d.Key != "DOT"))
                {
                    double sim = runs.Average(x => x.Towers.Where(t => t.Kind.ToString() == kv.Key).Sum(t => t.Damage));
                    if (Math.Abs(sim / kv.Value - 1) > 0.35) misses.Add($"wave {r.Wave}: {kv.Key} damage {kv.Value} in game, {sim:0} simulated");
                }
                double kills = runs.Average(x => x.Kills), leaks = runs.Average(x => x.Leaks), castle = runs.Average(x => x.CastleDamage), secs = runs.Average(x => x.Time);
                var dmg = r.Damage.Keys.Union(runs.SelectMany(x => x.Towers.Select(t => t.Kind.ToString()))).Distinct().OrderBy(k => k)
                    .Select(k => $"{k} {(r.Damage.TryGetValue(k, out long g) ? g : 0)} / {runs.Average(x => x.Towers.Where(t => t.Kind.ToString() == k).Sum(t => t.Damage)):0}");
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| {0} | {1} | {2} / {3:0.#} | {4} / {5:0.#} | {6} / {7:0.#} | {8:0} / {9:0} | {10} |",
                    r.Wave, r.Spawns.Count, r.Kills, kills, r.Leaks, leaks, r.Castle, castle, r.Seconds, secs, string.Join("; ", dmg)));
            }
            Directory.CreateDirectory(Dir("..", "out"));
            File.WriteAllText(Dir("..", "out", "sim-calibration.md"), sb.ToString());
            TestContext.WriteLine(sb.ToString());
            Assert.That(misses, Is.Empty, string.Join(Environment.NewLine, misses));
        }
    }
}
