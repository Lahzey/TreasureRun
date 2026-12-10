using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TreasureRun.Balance;

namespace TreasureRun.Waves
{
    // The custom Treasure Run waves (docs/custom-waves-plan.md): the data model, its resolution against the run's tier
    // classes, and the checks. Pure, offline-tested; the waves themselves are in WaveBookLogic.cs.

    /// <summary>What a wave is for (the rhythm of docs/custom-waves-plan.md §4.4).</summary>
    public enum WaveKind
    {
        /// <summary>Builds along the curve (pressure 1).</summary>
        Regular,
        /// <summary>A named check of one property, above the curve, with a warning a wave ahead.</summary>
        Key,
        /// <summary>The wave after a key round, below the curve.</summary>
        Breather,
        /// <summary>A new tier's first wave: a few of its monsters lead it.</summary>
        Intro,
        /// <summary>A vanilla boss with an escort.</summary>
        Boss,
    }

    /// <summary>Which spawn points a group uses.</summary>
    public enum LaneRoute
    {
        /// <summary>Spread over every spawn point, like vanilla.</summary>
        All,
        /// <summary>The spawn point furthest from the castle.</summary>
        Furthest,
        /// <summary>The spawn point nearest the castle: the least time in range.</summary>
        Nearest,
        /// <summary>One random spawn point, the same for the whole group.</summary>
        One,
        /// <summary>Spawn point by spawn point, in turn.</summary>
        Rotate,
    }

    /// <summary>A monster chosen by what it does, resolved for the run's class.</summary>
    public enum Role { None, Fastest, MostArmor, MostShield, Regen, Splitter, Healer, Immune, Toughest, Weakest }

    /// <summary>The run's tier classes (1-3 for tiers 2, 3 and 4; vanilla picks one per tier when the run starts).</summary>
    public struct TierClasses
    {
        public int C2, C3, C4;
        public TierClasses(int c2, int c3, int c4) { C2 = c2; C3 = c3; C4 = c4; }
        public int Of(int tier) => tier == 2 ? C2 : tier == 3 ? C3 : tier == 4 ? C4 : 1;

        /// <summary>All 27 combinations.</summary>
        public static IEnumerable<TierClasses> All()
        {
            for (int a = 1; a <= 3; a++) for (int b = 1; b <= 3; b++) for (int c = 1; c <= 3; c++) yield return new TierClasses(a, b, c);
        }

        public override string ToString() => $"{C2}{C3}{C4}";
    }

    /// <summary>
    /// Who spawns: a tier-1 monster by name, or a monster of a tier's class by its position in the class (1-5, the
    /// vanilla spawn list's order) or by <see cref="Role"/>. Only monsters whose level the wave has reached are
    /// candidates, as in vanilla.
    /// </summary>
    public sealed class Pick
    {
        public readonly int Tier, Index;
        public readonly string Name;
        public readonly Role Role;

        private Pick(int tier, int index, string name, Role role) { Tier = tier; Index = index; Name = name; Role = role; }

        public static Pick Named(string name)
        {
            if (MonsterRoster.Get(name) == null) throw new ArgumentException("No monster " + name);
            int tier = 0;
            foreach (var l in MonsterRoster.Lists) if (Array.IndexOf(l.Monsters, name) >= 0) { tier = l.Tier; break; }
            if (tier != 1) throw new ArgumentException($"{name}: pick tiers 2-4 by position or role, their class is random");
            return new Pick(1, 0, name, Role.None);
        }

        /// <summary>A bearer wave's unique monster (Waves/BearerLogic), whatever the run's classes.</summary>
        public static Pick Bearer(BearerKind kind) => new Pick(1, 0, BearerLogic.Get(kind).Name, Role.None);

        public static Pick At(int tier, int index) => new Pick(tier, index, null, Role.None);
        public static Pick As(int tier, Role role) => new Pick(tier, 0, null, role);

        public static string[] List(int tier, int cls)
        {
            string key = tier == 1 ? "1" : tier + "." + cls;
            foreach (var l in MonsterRoster.Lists) if (l.Key == key) return l.Monsters;
            throw new ArgumentException("No monster list " + key);
        }

        /// <summary>The monster for these classes at this wave, or null if none qualifies.</summary>
        public string Resolve(TierClasses c, int wave)
        {
            if (Name != null) return MonsterRoster.Get(Name).Level <= wave ? Name : null;
            List<Monster> pool = List(Tier, c.Of(Tier)).Select(MonsterRoster.Get).Where(m => m.Level <= wave).ToList();
            if (pool.Count == 0) return null;
            if (Role == Role.None) return Index >= 1 && Index <= pool.Count ? pool[Index - 1].Name : null;
            return ByRole(pool, Role).Name;
        }

        private static Monster ByRole(List<Monster> pool, Role role)
        {
            Monster Max(Func<Monster, double> f) => pool.OrderByDescending(f).ThenByDescending(m => m.Level).First();
            double Share(int layer, Monster m) => (double)layer / Math.Max(1, m.Total);
            int Heal(Monster m) => m.Cries.Sum(x => x.HealHealth + x.HealArmor + x.HealShield);
            int Regen(Monster m) => m.HealthRegen + m.ArmorRegen + m.ShieldRegen;
            switch (role)
            {
                case Role.Fastest: return Max(m => m.Speed);
                case Role.MostArmor: return Max(m => Share(m.Armor, m));
                case Role.MostShield: return Max(m => Share(m.Shield, m));
                case Role.Regen: return Max(m => Regen(m) + Heal(m) / 7.0);
                case Role.Splitter: return pool.Any(m => m.Children().Any()) ? Max(m => m.Children().Count()) : Max(m => m.Total);
                case Role.Healer: return pool.Any(m => Heal(m) > 0) ? Max(m => Heal(m)) : ByRole(pool, Role.Regen);
                case Role.Immune:
                    return pool.Any(m => m.Immune != Immunity.None)
                        ? Max(m => Count(m.Immune) + m.Total / 1e6)
                        : ByRole(pool, Role.Healer);
                case Role.Toughest: return Max(m => m.Total);
                case Role.Weakest: return pool.OrderBy(m => m.Total).First();
                default: throw new ArgumentException("No role");
            }
        }

        private static int Count(Immunity i) { int n = 0; for (int v = (int)i; v != 0; v &= v - 1) n++; return n; }

        public override string ToString() => Name ?? (Role != Role.None ? $"T{Tier} {Role}" : $"T{Tier}#{Index}");
    }

    /// <summary>
    /// A group of one monster in a wave. Its size comes in one of three ways:
    ///  - a share of the wave's toughness budget: the count is solved (most groups);
    ///  - a count and a share: the stat multiplier is solved (a few elites carrying a set share);
    ///  - a count alone: fixed, taken off the budget before the shares are filled (introductions, mini-bosses).
    /// </summary>
    public sealed class Group
    {
        public Pick Who;
        public double Share = double.NaN;
        public int Count;
        /// <summary>Stat multiplier (vanilla Enemy.SetStats; mini-bosses use their tier).</summary>
        public double Mult = 1;
        /// <summary>Seconds after the wave starts; seconds between two monsters (NaN: the vanilla pace, see <see cref="Wave.Resolve"/>).</summary>
        public double Start, Gap = double.NaN;
        public LaneRoute Route = LaneRoute.All;
        /// <summary>
        /// Mini-boss treatment: scale 1.5, extra castle damage; <see cref="Chest"/>: the vanilla mini-boss with its 50% chest
        /// chance; <see cref="Bearer"/>: a chest bearer, an elite that always drops a chest (WaveBookLogic.ChestBearers).
        /// </summary>
        public bool Elite, Chest, Bearer;
        public int ExtraCastle;
        public bool Hasted, Fortified;
        /// <summary>Extra health regeneration per second; shield added as a share of the monster's own toughness.</summary>
        public double Regen, Shield;
        /// <summary>
        /// Share of the monster's health and armor that is armor (0: as the prefab). Its toughness stays the same; the
        /// balance model counts it as the prefab (an approximation: it understates the armor).
        /// </summary>
        public double Armor;
        /// <summary>Weight of its kills in the wave's gold (1: by vanilla kill gold).</summary>
        public double Bounty = 1;

        public bool SolvesCount => !double.IsNaN(Share) && Count == 0;
        public bool SolvesMult => !double.IsNaN(Share) && Count > 0;
        public bool Fixed => double.IsNaN(Share);

        public Group At(double seconds) { Start = seconds; return this; }
        public Group Every(double seconds) { Gap = seconds; return this; }
        public Group Via(LaneRoute route) { Route = route; return this; }
        public Group AsElite(double mult = 1) { Elite = true; Mult = mult; ExtraCastle = 4; return this; }
        public Group Haste() { Hasted = true; return this; }
        public Group Fortify() { Fortified = true; return this; }
        public Group WithRegen(double perSecond) { Regen = perSecond; return this; }
        public Group Shielded(double share) { Shield = share; return this; }
        public Group Armored(double share) { Armor = share; return this; }
        public Group WithBounty(double weight) { Bounty = weight; return this; }
    }

    /// <summary>One wave of the book.</summary>
    public sealed class Wave
    {
        public int Number;
        public WaveKind Kind;
        /// <summary>Name and warning of a key round (shown a wave ahead).</summary>
        public string Name, Warning;
        /// <summary>Toughness against the curve (1 = on it).</summary>
        public double Pressure = 1;
        /// <summary>The vanilla boss of the wave (15/25/35/45) spawns on top of the groups.</summary>
        public bool VanillaBoss;
        public readonly List<Group> Groups = new List<Group>();
        /// <summary>
        /// The board variants a key round should favour and punish (the variant checks, <see cref="WaveFit"/>): what it
        /// tests the defence for.
        /// </summary>
        public BoardVariant[] Favours = new BoardVariant[0], Punishes = new BoardVariant[0];
        /// <summary>
        /// Horde waves: the monsters spread over the spawn points go lane by lane in blocks (AABBCCDD at 4 lanes: the first
        /// quarter of the wave from one point, then the next) instead of in turn (ABCDABCD), so each lane meets a full
        /// horde for a while. Only for groups on <see cref="LaneRoute.All"/>; the same at 1 lane.
        /// </summary>
        public bool LaneBlocks;

        public Wave Add(Group g) { Groups.Add(g); return this; }
        public Wave Favouring(params BoardVariant[] v) { Favours = v; return this; }
        public Wave Punishing(params BoardVariant[] v) { Punishes = v; return this; }
        public Wave InLaneBlocks() { LaneBlocks = true; return this; }
        public Wave Add(IEnumerable<Group> gs) { Groups.AddRange(gs); return this; }

        /// <summary>The groups' monsters, sizes, timing and gold for a run's classes (the same in every lane mode).</summary>
        public ResolvedWave Resolve(TierClasses classes, int lanes = WaveCurve.Lanes) => WaveResolver.Resolve(this, classes, lanes);
    }

    /// <summary>Builders for the book (WaveBookLogic).</summary>
    public static class W
    {
        public static Pick T1(string name) => Pick.Named(name);
        public static Pick T(int tier, int index) => Pick.At(tier, index);
        public static Pick T(int tier, Role role) => Pick.As(tier, role);

        public static Group Share(Pick who, double share) => new Group { Who = who, Share = share };
        public static Group Count(Pick who, int count) => new Group { Who = who, Count = count };
        /// <summary>A few monsters carrying a share of the budget: their stat multiplier is solved.</summary>
        public static Group Elites(Pick who, int count, double share) => new Group { Who = who, Count = count, Share = share, Elite = true, ExtraCastle = 4 };

        /// <summary>Groups that interleave at the vanilla pace, each with its share of the budget.</summary>
        public static IEnumerable<Group> Mix(params (Pick Who, double Share)[] parts) => parts.Select(p => Share(p.Who, p.Share));

        public static Wave Regular(params (Pick Who, double Share)[] parts) => new Wave { Kind = WaveKind.Regular }.Add(Mix(parts));
        public static Wave Breather(double pressure, params (Pick Who, double Share)[] parts) =>
            new Wave { Kind = WaveKind.Breather, Pressure = pressure }.Add(Mix(parts));
        public static Wave Key(string name, string warning, double pressure) => new Wave { Kind = WaveKind.Key, Name = name, Warning = warning, Pressure = pressure };
        public static Wave Intro(Pick newcomer, int count, double pressure, params (Pick Who, double Share)[] escort) =>
            new Wave { Kind = WaveKind.Intro, Pressure = pressure }.Add(Count(newcomer, count)).Add(Mix(escort));
        public static Wave Boss(params (Pick Who, double Share)[] escort) =>
            new Wave { Kind = WaveKind.Boss, VanillaBoss = true }.Add(Mix(escort));
    }

    /// <summary>
    /// The target curve (docs/custom-waves-plan.md §3): each wave's shape budget, stat factor and gold.
    ///  - The **shape** (counts, elites, timing) is authored at vanilla scale: the vanilla wave's expected stream
    ///    (WaveModel: the budget of wave², its mini-boss included) times the wave's own pressure, so the monster counts
    ///    stay vanilla-like and readable.
    ///  - Every monster of the wave (boss, mini-boss, children, Lizard Nest creatures and Colosseum champions included)
    ///    then gets health, armor, shield and regeneration times the **stat factor** F(w) = Power(w) × Pressure(w):
    ///    Treasure Run's power over vanilla (Balance/RunPower) and the pressure on top for 4 lanes.
    ///  - Gold stays vanilla's (decided in W2): Treasure Run's economy items are part of its power, so income per
    ///    toughness falls behind by F on its own, as BTD's late income does.
    /// Like vanilla's, the waves are the same in every lane mode, split over the spawn points; the curve is tuned for 4 lanes.
    /// </summary>
    public static class WaveCurve
    {
        /// <summary>The lane mode the curve is tuned for (decided: 4 lanes very hard, 1 lane easier by nature), and the default.</summary>
        public const int Lanes = 4;

        private static readonly double[,] power = new double[5, WaveModel.LastWave + 2];

        /// <summary>
        /// Treasure Run power over vanilla at a wave, as a toughness multiplier: e^(P(w)/100) (Balance/RunPower), for the
        /// run's lane mode: fewer lanes drop fewer boss chests, so their monsters follow their own, smaller power (first
        /// playtest, custom-waves-plan.md §16).
        /// </summary>
        public static double Power(int wave, int lanes = Lanes)
        {
            int w = Math.Max(1, Math.Min(WaveModel.LastWave, wave));
            int l = Math.Max(1, Math.Min(4, lanes));
            lock (power)
            {
                if (power[l, w] <= 0) power[l, w] = Math.Exp(RunPower.Points(w, l) / 100);
                return power[l, w];
            }
        }

        /// <summary>Pressure at 4 lanes, by which the waves exceed average power (§3.2).</summary>
        public const double PressureStart = 1.0, PressureEnd = 1.25;
        /// <summary>The waves the pressure rises between (average power holds the early game, falls short from about 25).</summary>
        public const int PressureFrom = 10, PressureTo = 45;

        /// <summary>
        /// S(w): the early ease (below), then 1 up to wave 10, rising smoothly to 1.25 at 45 (1.10 at 25, 1.20 at 35). A hand
        /// curve: it stands for what a skilled player recovers by building around situational items and synergies (balance
        /// framework §1.3, §8).
        /// </summary>
        public static double Pressure(int wave)
        {
            double t = Smooth(wave, PressureFrom, PressureTo);
            return Ease(wave) * (PressureStart + (PressureEnd - PressureStart) * t);
        }

        /// <summary>The early ease: <see cref="EaseStart"/> up to wave <see cref="EaseUntil"/>, smoothly to 1 at <see cref="EaseTo"/>.</summary>
        public const double EaseStart = 0.7;
        public const int EaseUntil = 12, EaseTo = 25;

        /// <summary>
        /// The early ease (first playtest, custom-waves-plan.md §16): a run starts without treasures and without the skill
        /// tree, and the simulation finds the early book waves up to a quarter harder than vanilla's at 1 lane (their monsters
        /// come bigger and closer together), and a board without the skill tree stalls at 10-15 towers. So every monster is
        /// weaker until the treasures come in (the first boss chest is at 15): the waves reach the curve by wave 25.
        /// </summary>
        public static double Ease(int wave) => EaseStart + (1 - EaseStart) * Smooth(wave, EaseUntil, EaseTo);

        /// <summary>Key rounds' extra pressure phases in between these waves (none at wave 8, all of it from 25).</summary>
        public const int KeyRampFrom = 8, KeyRampTo = 25;

        /// <summary>
        /// A wave's own pressure as it is played: what a key round asks above the curve phases in over the early game (a
        /// run without treasures has no counters yet); breathers and introductions keep theirs.
        /// </summary>
        public static double WavePressure(int wave, double authored) =>
            authored <= 1 ? authored : 1 + (authored - 1) * Smooth(wave, KeyRampFrom, KeyRampTo);

        /// <summary>0 up to <paramref name="from"/>, 1 from <paramref name="to"/>, smoothstep between.</summary>
        private static double Smooth(int wave, int from, int to)
        {
            double t = Math.Max(0, Math.Min(1, (wave - from) / (double)(to - from)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>F(w): what every monster's health, armor, shield and regeneration are multiplied by in a book wave.</summary>
        public static double StatFactor(int wave, int lanes = Lanes) => Power(wave, lanes) * Pressure(wave);

        /// <summary>Shape budget of a wave on the curve (vanilla scale, before the wave's own pressure).</summary>
        public static double Shape(int wave) => WaveModel.Get(wave).Total;

        /// <summary>Toughness of a wave on the curve (before its own pressure): the shape times the stat factor.</summary>
        public static double Toughness(int wave) => Shape(wave) * StatFactor(wave);

        /// <summary>Gold of a wave's kills: vanilla's expected kill gold (decided, see the class summary), boosted early.</summary>
        public static double Gold(int wave) => WaveModel.Get(wave).KillGold * GoldBoost(wave);

        /// <summary>The early gold boost: kills pay ×<see cref="GoldBoostStart"/> up to wave <see cref="GoldBoostUntil"/>, back to vanilla by <see cref="GoldBoostTo"/>.</summary>
        public const double GoldBoostStart = 3;
        public const int GoldBoostUntil = 5, GoldBoostTo = 25;

        /// <summary>
        /// Third playtest: a run starts with vanilla's 1,000 gold, and the early waves pay more instead, falling back to
        /// vanilla's income by wave 25 (as BTD6 cuts income once its late rounds arrive). Not counted in the run's power
        /// (RunPower): it stands in for the skill tree.
        /// </summary>
        public static double GoldBoost(int wave) => 1 + (GoldBoostStart - 1) * (1 - Smooth(wave, GoldBoostUntil, GoldBoostTo));

        /// <summary>
        /// Endless (after the book, docs/custom-waves-plan.md §9): vanilla's generated waves with vanilla's own +5% a wave,
        /// every monster times the last book wave's stat factor, so a board that beat wave 45 still meets resistance.
        /// </summary>
        public static double EndlessFactor => StatFactor(WaveBookLogic.LastWave);

        /// <summary>The endless factor of a lane mode.</summary>
        public static double EndlessFactorFor(int lanes) => StatFactor(WaveBookLogic.LastWave, lanes);
    }

    /// <summary>A group as it spawns in one run.</summary>
    public sealed class ResolvedGroup
    {
        public Group Def;
        public string Monster;
        public int Count;
        public double Mult;
        public double Start, Gap;
        /// <summary>Toughness of one monster (its children, periodic spawns and heals included; stat factor included) and of the group.</summary>
        public double Each, Toughness;
        /// <summary>Multiplier on the vanilla kill gold of its monsters (and their children).</summary>
        public double GoldFactor;
        public double End => Start + Gap * Math.Max(0, Count - 1);
    }

    /// <summary>A wave as it spawns in one run.</summary>
    public sealed class ResolvedWave
    {
        public Wave Def;
        public TierClasses Classes;
        public readonly List<ResolvedGroup> Groups = new List<ResolvedGroup>();
        public double Target, Toughness, Gold, TargetGold, Length, Rush;
        /// <summary>Stat factor of every monster (WaveCurve.StatFactor); counts and <see cref="ResolvedGroup.Mult"/> are at vanilla scale.</summary>
        public double StatFactor = 1;
        public int Count;
        public string Boss;
        /// <summary>The balance framework's view of the wave (its boss included).</summary>
        public WaveStats Stats;
        public readonly List<string> Problems = new List<string>();
    }

    public static class WaveResolver
    {
        /// <summary>Vanilla pace: two monsters a second in total.</summary>
        public const double StreamGap = 0.5;
        /// <summary>The rush index looks at the densest stretch of this many seconds.</summary>
        public const double RushWindow = 5;

        private static readonly Dictionary<string, (double Own, double Extra, double Gold)> unit = new Dictionary<string, (double, double, double)>();

        /// <summary>
        /// A monster's toughness as a·mult + b (a: its own layers, scaled by the stat multiplier; b: children, periodic
        /// spawns and heals, which aren't) and its kill gold with its children's.
        /// </summary>
        public static (double Own, double Extra, double Gold) Unit(string monster)
        {
            lock (unit)
            {
                if (unit.TryGetValue(monster, out var u)) return u;
                WaveStats s = WaveModel.Of(new[] { (monster, 1.0, 0, 1.0) }, 0);
                double own = MonsterRoster.Get(monster).Total;
                return unit[monster] = (own, s.Total - own, s.KillGold);
            }
        }

        public static ResolvedWave Resolve(Wave w, TierClasses classes, int lanes = WaveCurve.Lanes)
        {
            var r = new ResolvedWave { Def = w, Classes = classes, StatFactor = WaveCurve.StatFactor(w.Number, lanes) };
            double f = r.StatFactor;
            // Shapes are solved at vanilla scale (shape budget × pressure); the stat factor multiplies every monster after.
            double pressure = WaveCurve.WavePressure(w.Number, w.Pressure);
            double shape = WaveCurve.Shape(w.Number) * pressure;
            r.Target = shape * f;
            r.TargetGold = WaveCurve.Gold(w.Number) * pressure;
            if (w.VanillaBoss)
                foreach (var b in MonsterRoster.Bosses)
                    if (b.Wave == w.Number && (b.Class == 0 || b.Class == classes.Of(BossTier(w.Number)))) r.Boss = b.Monster;

            // Who, and the fixed groups first.
            var list = new List<(Group G, string M, double Own, double Extra)>();
            foreach (Group g in w.Groups)
            {
                string m = g.Who.Resolve(classes, w.Number);
                if (m == null) { r.Problems.Add($"wave {w.Number} classes {classes}: no monster for {g.Who}"); continue; }
                var u = Unit(m);
                list.Add((g, m, u.Own * (1 + g.Shield), u.Extra));
            }
            double fixedT = list.Where(x => x.G.Fixed).Sum(x => x.G.Count * (x.Own * x.G.Mult + x.Extra));
            double rest = shape - fixedT;
            double shares = list.Where(x => !x.G.Fixed).Sum(x => x.G.Share);
            if (shares > 0 && rest <= 0) r.Problems.Add($"wave {w.Number} classes {classes}: the fixed groups use up the budget");

            foreach (var x in list)
            {
                Group g = x.G;
                var rg = new ResolvedGroup { Def = g, Monster = x.M, Mult = g.Mult, Count = g.Count, Start = g.Start };
                double part = shares > 0 && !g.Fixed ? Math.Max(0, rest) * g.Share / shares : 0;
                if (g.SolvesCount) rg.Count = Math.Max(1, (int)Math.Round(part / (x.Own * g.Mult + x.Extra)));
                else if (g.SolvesMult) rg.Mult = Math.Max(1, (part / g.Count - x.Extra) / x.Own);
                rg.Each = (x.Own * rg.Mult + x.Extra) * f;
                rg.Toughness = rg.Each * rg.Count;
                r.Groups.Add(rg);
            }

            // Timing: groups without a gap share the vanilla stream (two monsters a second in total between them).
            int streamCount = r.Groups.Where(g => double.IsNaN(g.Def.Gap)).Sum(g => g.Count);
            double streamLength = streamCount * StreamGap;
            foreach (ResolvedGroup g in r.Groups)
                g.Gap = double.IsNaN(g.Def.Gap) ? streamLength / Math.Max(1, g.Count) : g.Def.Gap;

            r.Count = r.Groups.Sum(g => g.Count);
            r.Toughness = r.Groups.Sum(g => g.Toughness);
            r.Length = r.Groups.Count == 0 ? 0 : r.Groups.Max(g => g.End);
            r.Rush = RushIndex(r);

            // Gold: the wave's target split by vanilla kill gold times bounty.
            double weight = r.Groups.Sum(g => g.Count * Unit(g.Monster).Gold * g.Def.Bounty);
            foreach (ResolvedGroup g in r.Groups)
            {
                double vanilla = g.Count * Unit(g.Monster).Gold;
                g.GoldFactor = weight > 0 && vanilla > 0 ? r.TargetGold * (vanilla * g.Def.Bounty / weight) / vanilla : 0;
            }
            r.Gold = r.Groups.Sum(g => g.Count * Unit(g.Monster).Gold * g.GoldFactor);

            // Periodic heals are flat numbers in game and aren't scaled; the stats count them scaled (a small overestimate).
            r.Stats = WaveModel.Scale(WaveModel.Of(r.Groups.Select(g => (g.Monster, g.Mult * (1 + g.Def.Shield), g.Def.ExtraCastle, (double)g.Count)), r.Length, r.Boss), f);
            r.Stats.Wave = w.Number;
            r.Stats.KillGold = r.Gold;
            return r;
        }

        private static int BossTier(int wave) => wave == 25 ? 2 : wave == 35 ? 3 : wave == 45 ? 4 : 1;

        /// <summary>
        /// How packed the wave is: the toughness arriving in its densest <see cref="RushWindow"/> seconds over what an even
        /// spread over the wave's length would bring (1 = even; a one-monster wave counts as even).
        /// </summary>
        public static double RushIndex(ResolvedWave r)
        {
            var events = new List<(double T, double V)>();
            foreach (ResolvedGroup g in r.Groups)
                for (int i = 0; i < g.Count; i++) events.Add((g.Start + g.Gap * i, g.Each));
            if (events.Count < 2) return 1;
            events.Sort((a, b) => a.T.CompareTo(b.T));
            double best = 0, sum = 0;
            int lo = 0;
            for (int hi = 0; hi < events.Count; hi++)
            {
                sum += events[hi].V;
                while (events[hi].T - events[lo].T > RushWindow) sum -= events[lo++].V;
                best = Math.Max(best, sum);
            }
            double even = r.Toughness * Math.Min(1, RushWindow / Math.Max(RushWindow, r.Length));
            return even > 0 ? best / even : 1;
        }
    }

    /// <summary>The rules every wave book keeps (docs/custom-waves-plan.md §4), checked offline for all 27 classes.</summary>
    public static class WaveRules
    {
        /// <summary>Resolved toughness may miss its target by this share (counts are whole monsters).</summary>
        public const double Tolerance = 0.12;
        public static readonly int[] BossWaves = { 15, 25, 35, 45 };
        /// <summary>First wave of each tier (vanilla: SpawnManager.SpawnSelection).</summary>
        public static int Unlock(int tier) => tier == 2 ? 16 : tier == 3 ? 26 : tier == 4 ? 36 : 1;

        public static List<string> Check(IReadOnlyList<Wave> book, int lastWave)
        {
            var p = new List<string>();
            for (int n = 1; n <= lastWave; n++)
                if (book.Count < n || book[n - 1] == null || book[n - 1].Number != n) p.Add($"wave {n} missing or misnumbered");
            if (p.Count > 0) return p;

            for (int i = 0; i < lastWave; i++)
            {
                Wave w = book[i];
                string at = $"wave {w.Number}";
                bool boss = Array.IndexOf(BossWaves, w.Number) >= 0;
                if (boss != w.VanillaBoss) p.Add($"{at}: the vanilla boss belongs to waves 15/25/35/45 exactly");
                if (w.Kind == WaveKind.Key && (string.IsNullOrWhiteSpace(w.Name) || string.IsNullOrWhiteSpace(w.Warning)))
                    p.Add($"{at}: a key round needs a name and a warning");
                if (w.Kind != WaveKind.Key && w.Name != null) p.Add($"{at}: only key rounds are named");
                if (w.Kind == WaveKind.Regular && Math.Abs(w.Pressure - 1) > 1e-9) p.Add($"{at}: a regular wave sits on the curve (pressure 1)");
                if (w.Kind == WaveKind.Key && w.Pressure < 1) p.Add($"{at}: a key round is at or above the curve");
                if ((w.Kind == WaveKind.Breather || w.Kind == WaveKind.Intro) && w.Pressure >= 1) p.Add($"{at}: a breather or introduction is below the curve");
                if (w.Kind == WaveKind.Key && w.Pressure > 1.15 && i + 1 < lastWave)
                {
                    Wave next = book[i + 1];
                    if (next.Pressure > 0.9 && next.Kind != WaveKind.Boss) p.Add($"{at}: a hard key round is followed by a breather (wave {next.Number} at {next.Pressure:0.00})");
                }
                if (w.Groups.Count == 0) p.Add($"{at}: no groups");
                if (w.Groups.Any(g => !g.Fixed && g.Share <= 0)) p.Add($"{at}: a share must be positive");
                if (w.Groups.All(g => g.Fixed)) p.Add($"{at}: at least one group follows the budget");
                foreach (Group g in w.Groups)
                    if (g.Who.Tier > 1 && w.Number < Unlock(g.Who.Tier)) p.Add($"{at}: tier {g.Who.Tier} starts at wave {Unlock(g.Who.Tier)}");

                foreach (TierClasses c in TierClasses.All())
                    {
                        ResolvedWave r = w.Resolve(c);
                        p.AddRange(r.Problems);
                        if (r.Problems.Count > 0) continue;
                        double miss = r.Toughness / r.Target - 1;
                        // Whole monsters: each count-solved group may round by half a monster.
                        double rounding = r.Groups.Where(g => g.Def.SolvesCount).Sum(g => g.Each / 2) / r.Target;
                        if (Math.Abs(miss) > Tolerance + rounding) p.Add($"{at} classes {c}: toughness {r.Toughness:0} vs target {r.Target:0} ({miss:+0%;-0%})");
                        if (r.TargetGold > 0 && Math.Abs(r.Gold / r.TargetGold - 1) > 0.01) p.Add($"{at} classes {c}: gold {r.Gold:0} vs {r.TargetGold:0}");
                        if (r.Length > 150) p.Add($"{at} classes {c}: {r.Length:0} s is too long a stream");
                        if (boss && r.Boss == null) p.Add($"{at} classes {c}: no vanilla boss found");
                    }
            }
            return p;
        }
    }

    /// <summary>
    /// The wave report (docs/wave-report.md, written by the offline tests to tests/out/wave-report.md): the power curve
    /// and its sources, each wave's shape and toughness, and the key rounds' variant checks.
    /// </summary>
    public static class WaveReport
    {
        public static string Markdown(IReadOnlyList<Wave> book)
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("# Wave report");
            sb.AppendLine();
            sb.AppendLine("Generated by the offline tests (`WaveTests.WritesTheReport`) from `src/TreasureRun/Waves/WaveBookLogic.cs` and `src/TreasureRun/Balance/RunPower.cs`; copy `tests/out/wave-report.md` here after wave or curve changes. Design: [custom-waves-plan.md](custom-waves-plan.md). All constants are uncalibrated until B4 (the simulation).");
            sb.AppendLine();

            // ---- the curve
            sb.AppendLine("## The curve");
            sb.AppendLine();
            sb.AppendLine(string.Format(ci, "- **P(w)**: points a Treasure Run has gained over vanilla in wave *w* (`RunPower`): treasures from level-ups, boss and mini-boss chests, the better card pool and Points of Interest; each held at {0:0.##} of its points, ramped in over {1} waves, stacked over {2:0} axes (items add up within an axis, multiply across).", RunPower.HeldShare, RunPower.RampWaves, RunPower.Axes));
            sb.AppendLine(string.Format(ci, "- **Power** = e^(P/100) at {0} lanes (the tuning target; 1 lane has fewer boss chests). **S** = the pressure on top: the early ease (×{5:0.00} up to wave {6}, gone by {7}), then {1:0.00} up to wave {2}, {3:0.00} at {4}. Key rounds' own pressure phases in between waves {8} and {9}. **F** = Power × S multiplies every monster's health, armor, shield and regeneration; counts stay at vanilla scale.", WaveCurve.Lanes, WaveCurve.PressureStart, WaveCurve.PressureFrom, WaveCurve.PressureEnd, WaveCurve.PressureTo,
                WaveCurve.EaseStart, WaveCurve.EaseUntil, WaveCurve.EaseTo, WaveCurve.KeyRampFrom, WaveCurve.KeyRampTo));
            sb.AppendLine("- Gold stays vanilla's, so income per toughness falls behind by F.");
            sb.AppendLine("- The last columns are the sources' linear points (before stacking) at 4 lanes.");
            sb.AppendLine();
            sb.AppendLine("| Wave | P (4 lanes) | Power | S | F | P (1 lane) | Treasures 4 / 1 | " + string.Join(" | ", RunPower.Sources) + " |");
            sb.AppendLine("|---|---|---|---|---|---|---|" + string.Concat(RunPower.Sources.Select(_ => "---|")));
            for (int n = 1; n <= book.Count; n++)
            {
                if (n > 1 && n % 5 != 0 && n != 16 && n != 18 && n != 26 && n != 28 && n != 36 && n != 38) continue;
                sb.AppendLine(string.Format(ci, "| {0} | {1:0} | ×{2:0.0} | {3:0.00} | ×{4:0.0} | {5:0} | {6:0.0} / {7:0.0} | {8} |",
                    n, RunPower.Points(n, WaveCurve.Lanes), WaveCurve.Power(n), WaveCurve.Pressure(n), WaveCurve.StatFactor(n),
                    RunPower.Points(n, 1), RunPower.Treasures(n, WaveCurve.Lanes), RunPower.Treasures(n, 1),
                    string.Join(" | ", RunPower.Sources.Select(src => RunPower.LinearPoints(n, WaveCurve.Lanes, src).ToString("0", ci)))));
            }
            sb.AppendLine();
            sb.AppendLine(string.Format(ci, "Endless (after {0}): vanilla's generated waves, every monster ×{1:0.0} (the last wave's F).", WaveBookLogic.LastWave, WaveCurve.EndlessFactor));
            sb.AppendLine();

            // ---- the waves
            sb.AppendLine("## The waves");
            sb.AppendLine();
            sb.AppendLine("Pressure is the wave's own as played (key rounds above the curve, phased in early; breathers below). Toughness is health + armor + shield with children, periodic spawns and heals, the stat factor included; the range is over the 27 tier-class combinations; ×vanilla is over vanilla's expected wave. Rush: toughness in the densest 5 s over an even spread. Groups at vanilla scale, for classes 1/1/1.");
            sb.AppendLine();
            sb.AppendLine("| Wave | Kind | Name | Pressure | F | Toughness (min-max) | ×vanilla | Monsters | Length | Rush | Gold | Groups (classes 111) |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (Wave w in book)
            {
                var all = TierClasses.All().Select(c => w.Resolve(c)).Where(r => r.Problems.Count == 0).ToList();
                if (all.Count == 0) { sb.AppendLine($"| {w.Number} | {w.Kind} | unresolved |"); continue; }
                ResolvedWave a = all[0];
                string groups = string.Join("; ", a.Groups.Select(g =>
                {
                    var s = new StringBuilder($"{g.Count}× {g.Monster}");
                    if (g.Mult > 1.001) s.Append(string.Format(ci, " ×{0:0.0}", g.Mult));
                    if (g.Def.Route != LaneRoute.All) s.Append($" via {g.Def.Route}");
                    if (g.Def.Hasted) s.Append(" hasted");
                    if (g.Def.Fortified) s.Append(" fortified");
                    if (g.Def.Shield > 0) s.Append(string.Format(ci, " +{0:0%} shield", g.Def.Shield));
                    if (!double.IsNaN(g.Def.Gap)) s.Append(string.Format(ci, " every {0:0.##} s", g.Gap));
                    if (g.Start > 0) s.Append(string.Format(ci, " at {0:0.#} s", g.Start));
                    return s.ToString();
                }));
                if (a.Boss != null) groups = "boss " + a.Boss + (groups.Length > 0 ? "; " : "") + groups;
                sb.AppendLine(string.Format(ci, "| {0} | {1} | {2} | {3:0.00} | ×{4:0.0} | {5} – {6} | ×{7:0.0} | {8} | {9:0} s | {10:0.0} | {11:0} | {12} |",
                    w.Number, w.Kind, w.Name ?? "", WaveCurve.WavePressure(w.Number, w.Pressure), a.StatFactor, Big(all.Min(r => r.Toughness)), Big(all.Max(r => r.Toughness)),
                    a.Toughness / Math.Max(1, WaveModel.Get(w.Number).Total), a.Count, a.Length, a.Rush, a.Gold, groups));
            }
            sb.AppendLine();

            // ---- variant checks
            sb.AppendLine("## Variant checks");
            sb.AppendLine();
            sb.AppendLine(string.Format(ci, "How each reference-board variant meets the key round's shape, compared with how it meets vanilla's wave in the same lane mode, over the mixed board's (`WaveFit`; mean of the 27 class combinations). Above 1 the round suits the variant, below 1 it hits its weak spot. **Bold**: declared in the book (favoured ↑ at least {0:0.00}, punished ↓ at most {1:0.00}; checked by `WaveTests`, ✗ marks a miss). The formulas judge waves against each other only; lanes are modelled as density (a single-lane wave is met at full density), not coverage.", 1 + WaveFit.Margin, 1 - WaveFit.Margin));
            foreach (int lanes in new[] { WaveCurve.Lanes, 1 })
            {
                sb.AppendLine();
                sb.AppendLine($"**{lanes} lane{(lanes > 1 ? "s" : "")}**" + (lanes == WaveCurve.Lanes ? " (declared and checked)" : " (for comparison)"));
                sb.AppendLine();
                sb.AppendLine("| Wave | Name | " + string.Join(" | ", WaveFit.Variants) + " |");
                sb.AppendLine("|---|---|" + string.Concat(WaveFit.Variants.Select(_ => "---|")));
                foreach (Wave w in book.Where(x => x.Kind == WaveKind.Key))
                {
                    var cells = WaveFit.Variants.Select(v =>
                    {
                        double rel = WaveFit.Relative(w, v, lanes);
                        string t = rel.ToString("0.00", ci);
                        bool fav = w.Favours.Contains(v), pun = w.Punishes.Contains(v);
                        if (!fav && !pun) return t;
                        bool ok = fav ? rel >= 1 + WaveFit.Margin : rel <= 1 - WaveFit.Margin;
                        return $"**{t}** {(fav ? "↑" : "↓")}" + (ok || lanes != WaveCurve.Lanes ? "" : " ✗");
                    });
                    sb.AppendLine($"| {w.Number} | {w.Name} | " + string.Join(" | ", cells) + " |");
                }
            }
            return sb.ToString();
        }

        private static string Big(double v) =>
            v >= 1e6 ? (v / 1e6).ToString("0.0", CultureInfo.InvariantCulture) + "M"
            : v >= 1e4 ? (v / 1e3).ToString("0", CultureInfo.InvariantCulture) + "k"
            : v.ToString("0", CultureInfo.InvariantCulture);
    }
}
