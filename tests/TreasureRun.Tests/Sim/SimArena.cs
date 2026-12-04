using System;
using System.Collections.Generic;
using System.Linq;
using TreasureRun.Balance;
using TreasureRun.Core;
using UnityEngine;

namespace TreasureRun.Tests.Sim
{
    /// <summary>A monster in the arena: the vanilla damage state plus its route, castle damage and battle cries.</summary>
    public sealed class ArenaEnemy
    {
        public SimEnemy E;
        public Monster M;
        public SimPath Path;
        public int Route;
        public float Distance;
        public Vector3 Position;
        public int CastleDamage;
        /// <summary>Haste (0..0.6), decaying 0.05 a second (vanilla Enemy.AddHaste / SpeedUpdate).</summary>
        public float Haste;
        public float NextPeriodic;
        public bool ArmorBroken, ShieldBroken, NearEndDone, Handled, Leaked, IsBoss;
        public float Remaining => Path.Length - Distance;
        public float Speed => E.FreezeTime > 0f ? 0f : E.BaseSpeed * Mathf.Max(0f, 1f - E.Slow + Haste); // vanilla: (base + bonus) × (1 − slow + haste)
    }

    /// <summary>One spawn of a wave: when, which monster, its stat multiplier, extra castle damage, lane rule and extras.</summary>
    public sealed class ArenaSpawn
    {
        public float Time;
        public string Monster;
        public double Mult = 1;
        public int ExtraCastle;
        /// <summary>Route index, or −1: next in turn (vanilla's round robin over the spawn points).</summary>
        public int Route = -1;
        public bool Hasted, Fortified, IsBoss;
        public double Regen, Shield;
        /// <summary>Recorded stats (the in-game calibration) in place of the roster's × multiplier × stat factor; −1: unset.</summary>
        public int Health = -1, Armor = -1, ShieldHp = -1, Castle = -1;
        public float Speed = -1, Haste;
    }

    /// <summary>A tower in the arena, from the balance framework's effective stats (Evaluator.StatsOf).</summary>
    public sealed class ArenaTower
    {
        public TowerKind Kind;
        public AttackShape Shape;
        public Vector3 Position;
        public float Range, Interval, Area, Accuracy, Timer;
        public int Base, HealthMult, ArmorMult, ShieldMult;
        public float Crit, Stun, Bleed, Burn, Poison, Slow;
        /// <summary>Mana per shot (vanilla (int)(damage × manaConsumption)), and per second (Frost Keep).</summary>
        public int ManaPerShot;
        public float ManaPerSecond;
        public long Damage;
        public int Shots;
        public readonly List<Vector3> Mines = new List<Vector3>();
        /// <summary>Path samples within reach (droppers and mines pick from them).</summary>
        public List<Vector3> Reach;

        public SimHit Hit(int baseDamage) => new SimHit(Kind.ToString(), baseDamage, HealthMult, ArmorMult, ShieldMult)
        {
            Crit = Crit, Stun = Stun, Bleed = Bleed, Burn = Burn, Poison = Poison, Slow = Slow,
        };

        public static ArenaTower From(Evaluator.Stats s, Vector3 at)
        {
            TowerInfo i = s.I;
            int baseDmg = Mathf.Max(1, Mathf.RoundToInt((float)(s.Base * s.DamageFactor)));
            return new ArenaTower
            {
                Kind = s.G.Kind, Shape = i.Shape, Position = at,
                Range = (float)s.Range, Interval = s.Rate > 0 ? (float)(1 / s.Rate) : float.PositiveInfinity,
                Area = (float)s.Area, Accuracy = (float)s.Accuracy,
                Base = baseDmg,
                HealthMult = Mathf.Max(0, Mathf.RoundToInt((float)s.Mult[0])),
                ArmorMult = Mathf.Max(0, Mathf.RoundToInt((float)s.Mult[1])),
                ShieldMult = Mathf.Max(0, Mathf.RoundToInt((float)s.Mult[2])),
                Crit = (float)s.Crit, Stun = (float)s.Stun,
                Bleed = (float)s.Dot[0], Burn = (float)s.Dot[1], Poison = (float)s.Dot[2], Slow = (float)s.Slow,
                ManaPerShot = s.ManaRate > 0 ? Mathf.Max(1, (int)(baseDmg * s.ManaRate * s.ManaCost)) : 0,
                ManaPerSecond = (float)(i.ManaPerSecond * s.ManaCost),
            };
        }
    }

    /// <summary>
    /// The balance simulation's battlefield (B4, docs/custom-waves-plan.md §14): a map's routes, a placed board and a
    /// wave, stepped at a fixed time step through the vanilla damage formula (<see cref="SimDamage"/>). Counts leaks and
    /// the castle damage they deal.
    /// Simplifications (to calibrate in game): hits land instantly (projectile travel is in the accuracy); lines and
    /// pierces are straight segments half a cell wide; a saw hits everything in reach once per attack with falling
    /// damage; a sword stabs its target once a second with falling damage; no tower XP during a wave.
    /// </summary>
    public sealed class SimArena
    {
        public const float Step = 0.05f;
        /// <summary>Seconds the arena runs past the last spawn before it calls the wave lost (monsters still walking).</summary>
        public const float Overtime = 240f;
        /// <summary>
        /// Effective share of a blast's radius (fitted to the in-game recording, docs/sim-calibration.md): the shell flies
        /// for a while and lands where the crowd has moved on, which the instant blast doesn't model.
        /// </summary>
        public static float BlastFactor = 0.85f;

        public readonly SimMap Map;
        public readonly IRng Rng;
        public readonly SimMonsterMods Mods = new SimMonsterMods();
        public readonly SimDamageLog Log = new SimDamageLog();
        public readonly List<ArenaTower> Towers = new List<ArenaTower>();
        public readonly List<ArenaEnemy> Enemies = new List<ArenaEnemy>();
        public double StatFactor = 1;
        public float Mana, MaxMana, ManaPerSecond, ManaRegen;
        public int CastleDamage, Leaks, Kills, Spawned;
        public float Time;

        private readonly List<ArenaSpawn> pending = new List<ArenaSpawn>();
        private readonly List<(float T, ArenaEnemy E, SimHit H, ArenaTower Src)> scheduled = new List<(float, ArenaEnemy, SimHit, ArenaTower)>();
        private int roundRobin;

        public SimArena(SimMap map, int seed = 1)
        {
            Map = map;
            Rng = new SystemRng(seed);
        }

        public void Add(IEnumerable<ArenaSpawn> spawns) => pending.AddRange(spawns);

        /// <summary>Runs until every monster is dead or leaked (or the overtime runs out); returns the castle damage.</summary>
        public int Run()
        {
            pending.Sort((a, b) => a.Time.CompareTo(b.Time));
            // Vanilla's shot timer keeps counting between waves: every tower starts the wave ready to fire.
            foreach (ArenaTower t in Towers) t.Timer = Math.Min(t.Interval, 1e6f);
            float end = (pending.Count > 0 ? pending[pending.Count - 1].Time : 0f) + Overtime;
            while (Time < end && (pending.Count > 0 || Enemies.Any(e => !e.Handled)))
                Tick();
            foreach (ArenaEnemy e in Enemies.Where(e => !e.Handled)) Leak(e); // still walking at the end: counted as leaked
            return CastleDamage;
        }

        private void Tick()
        {
            Time += Step;
            while (pending.Count > 0 && pending[0].Time <= Time) { Spawn(pending[0]); pending.RemoveAt(0); }

            // Mana: income, regeneration and the Frost Keeps' upkeep.
            Mana = Mathf.Min(MaxMana, Mana + (ManaPerSecond + ManaRegen * MaxMana) * Step);

            // Monsters: damage over time, regeneration, cries, walking, leaks.
            for (int i = 0; i < Enemies.Count; i++)
            {
                ArenaEnemy a = Enemies[i];
                if (a.Handled) continue;
                SimDamage.Update(a.E, Step, Rng, Mods, Log);
                if (a.E.Dead) { Died(a); continue; }
                a.Haste = Mathf.Max(0f, a.Haste - 0.05f * Step);
                Cries(a);
                a.Distance += a.Speed * Step;
                a.Position = a.Path.PointAt(a.Distance);
                if (a.Distance >= a.Path.Length) Leak(a);
            }

            // Towers.
            List<ArenaEnemy> alive = Enemies.Where(e => !e.Handled).ToList();
            foreach (ArenaTower t in Towers)
            {
                if (t.ManaPerSecond > 0)
                {
                    float need = t.ManaPerSecond * Step;
                    if (Mana < need) continue;
                    Mana -= need;
                }
                t.Timer += Step;
                if (t.Shape == AttackShape.Mines) TriggerMines(t, alive);
                if (t.Shape == AttackShape.Mark) { Mark(t, alive); continue; }
                while (t.Timer >= t.Interval)
                {
                    if (!Fire(t, alive)) break;
                    t.Timer -= t.Interval;
                }
                if (t.Timer > t.Interval) t.Timer = t.Interval; // waiting for a target doesn't bank shots (one shot stays ready)
            }

            // Delayed hits (sword stabs).
            for (int i = scheduled.Count - 1; i >= 0; i--)
            {
                if (scheduled[i].T > Time) continue;
                var s = scheduled[i];
                scheduled.RemoveAt(i);
                if (!s.E.Handled) Deal(s.Src, s.E, s.H);
            }

            foreach (ArenaEnemy a in Enemies.ToList()) if (!a.Handled && a.E.Dead) Died(a);
        }

        // ------------------------------------------------------------------ monsters

        private void Spawn(ArenaSpawn s)
        {
            int route = s.Route >= 0 ? s.Route % Map.Routes.Count : roundRobin++ % Map.Routes.Count;
            Monster m = MonsterRoster.Get(s.Monster) ?? throw new ArgumentException("No monster " + s.Monster);
            ArenaEnemy a = Create(m, s.Mult, route, 0f);
            a.CastleDamage += s.ExtraCastle;
            a.IsBoss = s.IsBoss;
            if (s.Health >= 0)
            {
                a.E.Health = a.E.BaseHealth = s.Health;
                a.E.Armor = a.E.BaseArmor = s.Armor;
                a.E.Shield = a.E.BaseShield = s.ShieldHp;
                a.ArmorBroken = s.Armor <= 0; a.ShieldBroken = s.ShieldHp <= 0;
            }
            if (s.Speed >= 0) a.E.BaseSpeed = s.Speed;
            if (s.Castle >= 0) a.CastleDamage = s.Castle;
            if (s.Haste > 0) a.Haste = s.Haste;
            if (s.Shield > 0)
            {
                int add = Mathf.RoundToInt((float)(s.Shield * (a.E.Health + a.E.Armor + a.E.Shield)));
                a.E.Shield += add; a.E.BaseShield += add;
            }
            if (s.Regen > 0) a.E.HealthRegen += Mathf.RoundToInt((float)(s.Regen * StatFactor));
            if (s.Hasted) a.Haste = 0.6f;
            if (s.Fortified) a.E.FortifiedTime = 6f;
            SpawnCries(a);
        }

        private ArenaEnemy Create(Monster m, double mult, int route, float distance)
        {
            double k = mult * StatFactor;
            int Scale(int v) => v <= 0 ? 0 : (int)Math.Max(1, Math.Min(int.MaxValue / 4, Math.Round(v * k)));
            int Reg(int v) => (int)Math.Min(int.MaxValue / 4, Math.Round(v * StatFactor));
            var e = SimEnemy.Create(Scale(m.Health), Scale(m.Armor), Scale(m.Shield), m.Speed, m.Name);
            e.HealthRegen = Reg(m.HealthRegen); e.ArmorRegen = Reg(m.ArmorRegen); e.ShieldRegen = Reg(m.ShieldRegen);
            e.BleedImmune = (m.Immune & Immunity.Bleed) != 0;
            e.BurnImmune = (m.Immune & Immunity.Burn) != 0;
            e.PoisonImmune = (m.Immune & Immunity.Poison) != 0;
            e.SlowImmune = (m.Immune & Immunity.Slow) != 0;
            SimPath path = Map.Routes[route];
            var a = new ArenaEnemy
            {
                E = e, M = m, Path = path, Route = route, Distance = distance, Position = path.PointAt(distance),
                CastleDamage = m.CastleDamage, NextPeriodic = Time + 2f + (float)Rng.Value() * 10f,
                ArmorBroken = e.Armor <= 0, ShieldBroken = e.Shield <= 0,
            };
            Enemies.Add(a);
            Spawned++;
            return a;
        }

        private void Children(ArenaEnemy parent, IEnumerable<string> names)
        {
            foreach (string n in names)
            {
                Monster c = MonsterRoster.Get(n);
                if (c == null) continue;
                ArenaEnemy child = Create(c, 1, parent.Route, Mathf.Max(0f, parent.Distance - 0.2f * (float)Rng.Value()));
                SpawnCries(child);
            }
        }

        private void SpawnCries(ArenaEnemy a)
        {
            foreach (Cry c in a.M.Cries) if (c.Trigger == CryTrigger.Spawn) Shout(a, c);
        }

        private void Cries(ArenaEnemy a)
        {
            if (!a.ArmorBroken && a.E.Armor <= 0) { a.ArmorBroken = true; Break(a, CryTrigger.ArmorBreak); }
            if (!a.ShieldBroken && a.E.Shield <= 0) { a.ShieldBroken = true; Break(a, CryTrigger.ShieldBreak); }
            if (!a.NearEndDone && a.Remaining < 6f) { a.NearEndDone = true; Break(a, CryTrigger.NearEnd); }
            if (Time >= a.NextPeriodic)
            {
                a.NextPeriodic = Time + 2f + (float)Rng.Value() * 10f;
                Break(a, CryTrigger.Periodic);
            }
        }

        private void Break(ArenaEnemy a, CryTrigger trigger)
        {
            foreach (Cry c in a.M.Cries)
                if (c.Trigger == trigger) { Shout(a, c); Children(a, c.Spawns); }
        }

        /// <summary>A cry's haste, fortify and heal on the monster and its neighbours within the cry's radius.</summary>
        private void Shout(ArenaEnemy a, Cry c)
        {
            if (c.Haste <= 0 && c.Fortify <= 0 && c.HealHealth + c.HealArmor + c.HealShield <= 0) return;
            float r2 = c.Radius * c.Radius;
            foreach (ArenaEnemy n in Enemies)
            {
                if (n.Handled || (n != a && (n.Position - a.Position).sqrMagnitude > r2)) continue;
                if (c.Haste > 0) n.Haste = Mathf.Min(0.6f, n.Haste + c.Haste);
                if (c.Fortify > 0) n.E.FortifiedTime = Mathf.Max(n.E.FortifiedTime, c.Fortify);
                if (c.HealHealth > 0 && n.E.Health > 0) n.E.Health = Mathf.Min(n.E.BaseHealth, n.E.Health + c.HealHealth);
                if (c.HealArmor > 0 && n.E.Armor > 0) n.E.Armor = Mathf.Min(n.E.BaseArmor, n.E.Armor + c.HealArmor);
                if (c.HealShield > 0 && n.E.Shield > 0) n.E.Shield = Mathf.Min(n.E.BaseShield, n.E.Shield + c.HealShield);
            }
        }

        private void Died(ArenaEnemy a)
        {
            if (a.Handled) return;
            a.Handled = true;
            Kills++;
            if (a.M.DeathSpawn != null) Children(a, new[] { a.M.DeathSpawn });
            foreach (Cry c in a.M.Cries)
                if (c.Trigger == CryTrigger.Death) { Shout(a, c); Children(a, c.Spawns); }
        }

        private void Leak(ArenaEnemy a)
        {
            if (a.Handled) return;
            a.Handled = true;
            a.Leaked = true;
            Leaks++;
            CastleDamage += a.CastleDamage;
        }

        // ------------------------------------------------------------------ towers

        private static float Dist2(Vector3 a, Vector3 b) { float dx = a.x - b.x, dz = a.z - b.z; return dx * dx + dz * dz; }

        private bool Pay(ArenaTower t)
        {
            if (t.ManaPerShot <= 0) return true;
            if (Mana < t.ManaPerShot) return false;
            Mana -= t.ManaPerShot;
            return true;
        }

        private void Deal(ArenaTower t, ArenaEnemy e, SimHit h)
        {
            if (e.Handled) return;
            int before = e.E.TotalHp;
            SimDamage.TakeDamage(e.E, h, Rng, Mods, Log);
            t.Damage += Math.Max(0, before - e.E.TotalHp);
        }

        private ArenaEnemy Target(ArenaTower t, List<ArenaEnemy> alive, float range)
        {
            ArenaEnemy best = null;
            float r2 = range * range;
            foreach (ArenaEnemy e in alive)
                if (!e.Handled && Dist2(e.Position, t.Position) <= r2 && (best == null || e.Remaining < best.Remaining)) best = e;
            return best;
        }

        /// <summary>One attack; false when there was nothing to attack (or no mana).</summary>
        private bool Fire(ArenaTower t, List<ArenaEnemy> alive)
        {
            switch (t.Shape)
            {
                case AttackShape.Dropper:
                case AttackShape.Mines:
                {
                    if (t.Reach == null || t.Reach.Count == 0 || !Pay(t)) return false;
                    Vector3 at = t.Reach[(int)(Rng.Value() * t.Reach.Count) % t.Reach.Count];
                    if (t.Shape == AttackShape.Mines) { if (t.Mines.Count >= 6) return false; t.Mines.Add(at); }
                    else Blast(t, alive, at, 1.4f, t.Base);
                    t.Shots++;
                    return true;
                }
            }
            ArenaEnemy target = Target(t, alive, t.Shape == AttackShape.Plane ? 1e6f : t.Range);
            if (target == null || !Pay(t)) return false;
            t.Shots++;
            switch (t.Shape)
            {
                case AttackShape.Single:
                case AttackShape.Plane:
                    if (Rng.Value() < t.Accuracy) Deal(t, target, t.Hit(t.Base));
                    break;
                case AttackShape.Blast:
                {
                    Vector3 at = target.Position;
                    if (Rng.Value() >= t.Accuracy) at += new Vector3((float)Rng.Value() * 2 - 1, 0f, (float)Rng.Value() * 2 - 1);
                    Blast(t, alive, at, t.Area * BlastFactor, t.Base);
                    break;
                }
                case AttackShape.Pulse:
                    foreach (ArenaEnemy e in alive.Where(e => Dist2(e.Position, t.Position) <= t.Range * t.Range).ToList()) Deal(t, e, t.Hit(t.Base));
                    break;
                case AttackShape.Line:
                case AttackShape.Pierce:
                {
                    if (t.Shape == AttackShape.Pierce && Rng.Value() >= t.Accuracy) break;
                    Vector3 dir = (target.Position - t.Position); dir.y = 0; dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.right;
                    float len = t.Shape == AttackShape.Pierce ? t.Area * t.Range : t.Range;
                    Vector3 end = t.Position + dir * len;
                    foreach (ArenaEnemy e in alive.Where(e => !e.Handled && SimMap.DistanceToSegment(e.Position, t.Position, end) <= 0.5f).ToList())
                        Deal(t, e, t.Hit(t.Base));
                    break;
                }
                case AttackShape.Saw:
                {
                    int i = 0;
                    foreach (ArenaEnemy e in alive.Where(e => !e.Handled && Dist2(e.Position, t.Position) <= t.Range * t.Range)
                                 .OrderBy(e => e.Remaining).ToList())
                    {
                        if (i >= t.Base) break;
                        Deal(t, e, t.Hit(Mathf.Max(1, t.Base - i)));
                        i++;
                    }
                    break;
                }
                case AttackShape.Sword:
                    for (int j = 0; j < t.Base; j++) scheduled.Add((Time + j, target, t.Hit(Mathf.Max(1, t.Base - j)), t));
                    break;
            }
            return true;
        }

        private void Blast(ArenaTower t, List<ArenaEnemy> alive, Vector3 at, float radius, int baseDamage)
        {
            float r2 = radius * radius;
            foreach (ArenaEnemy e in alive)
                if (!e.Handled && Dist2(e.Position, at) <= r2) Deal(t, e, t.Hit(baseDamage));
        }

        private void TriggerMines(ArenaTower t, List<ArenaEnemy> alive)
        {
            for (int i = t.Mines.Count - 1; i >= 0; i--)
            {
                Vector3 m = t.Mines[i];
                if (!alive.Any(e => !e.Handled && Dist2(e.Position, m) <= 0.16f)) continue;
                t.Mines.RemoveAt(i);
                Blast(t, alive, m, t.Area, t.Base);
            }
        }

        /// <summary>A Lookout marks the monster furthest along in its reach: every hit on it adds the Lookout's damage.</summary>
        private void Mark(ArenaTower t, List<ArenaEnemy> alive)
        {
            ArenaEnemy target = Target(t, alive, t.Range);
            if (target == null || target.E.Mark != null) return;
            target.E.Mark = new SimMark { Damage = t.Base, HealthDamage = t.HealthMult, ArmorDamage = t.ArmorMult, ShieldDamage = t.ShieldMult, CritChance = t.Crit };
        }
    }
}
