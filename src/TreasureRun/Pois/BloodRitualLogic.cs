using System;
using System.Collections.Generic;
using TreasureRun.Balance;
using TreasureRun.Core;

namespace TreasureRun.Pois
{
    /// <summary>The steps of the Blood Ritual, in order (docs/poi-plan.md Â§10).</summary>
    public enum RitualStep
    {
        /// <summary>Infuse it with mana (a slider sets how fast).</summary>
        Mana = 0,
        /// <summary>Offer gold.</summary>
        Gold = 1,
        /// <summary>Sacrifice a treasure.</summary>
        Sacrifice = 2,
        /// <summary>Kills by the tower in its centre (killing blows).</summary>
        Kills = 3,
        /// <summary>Complete: the tower is entombed, the ritual is a tower of its own.</summary>
        Done = 4,
    }

    /// <summary>The entombed tower's attack, one per kind of attacking tower (the Lookout lands no killing blows).</summary>
    public enum BloodAttack
    {
        Lance, Comet, Storm, Hail, Boil, Rot, Saws, Thorns, Feast, Boulder, Blade, Moon, Ravens, Ray,
    }

    /// <summary>An attack of the entombed tower: what it looks like to the player and to the balance model.</summary>
    public sealed class BloodAttackDef
    {
        public BloodAttack Attack;
        /// <summary>The tower kind whose entombing gives it.</summary>
        public TowerKind From;
        public string Name, Description;
        /// <summary>The balance model's attack shape (Evaluator), close to what the attack does in the game.</summary>
        public AttackShape Shape;
        /// <summary>Seconds between attacks (between hits for a beam or a jet).</summary>
        public double Interval;
        /// <summary>Reach in cells from the ritual's centre.</summary>
        public double Range;
        /// <summary>Blast radius, or a line's length as a multiple of the range.</summary>
        public double Area;
        /// <summary>Base damage of one hit as a multiple of <see cref="BloodRitualLogic.Power"/>.</summary>
        public double Factor;
        public int Health, Armor, Shield;
        /// <summary>More monsters per attack than the shape alone gives (several tendrils, aiming at groups).</summary>
        public double Targets = 1;
        /// <summary>Hits per monster per attack (a saw that comes back hits twice).</summary>
        public double HitsEach = 1;
        /// <summary>Freeze chance per hit (the vanilla stun).</summary>
        public double Freeze;
        public double Accuracy = 1;
        /// <summary>A second part of the attack with its own timing and numbers (the Crimson Storm's great strike), or null.</summary>
        public BloodAttackDef Second;
        /// <summary>The second part's name in the balance breakdown.</summary>
        public string SecondName;
    }

    /// <summary>
    /// The Blood Ritual POI (docs/poi-plan.md Â§10): a 3x3 ritual circle somewhere in its section. Four steps, in order:
    /// infuse <see cref="ManaNeeded"/> mana (up to <see cref="MaxManaPerSecond"/> a second), offer <see cref="GoldNeeded"/>
    /// gold, sacrifice a treasure, then <see cref="KillsNeeded"/> killing blows by the tower built in its centre (any
    /// tower, swapped at will). Then the tower is entombed in spikes of frozen blood and the ritual becomes one tower whose
    /// attack echoes the entombed kind's (<see cref="Defs"/>), with fixed damage by wave (<see cref="Power"/>). Pure,
    /// offline-tested.
    /// </summary>
    public static class BloodRitualLogic
    {
        public const string Id = "blood_ritual";
        public const int MinWave = 8;
        /// <summary>No omens after this wave: a later ritual would have no time to pay off.</summary>
        public const int LastOmenWave = 38;
        public const float Weight = 0.7f;

        public const int ManaNeeded = 1500, MaxManaPerSecond = 30;
        public const int GoldNeeded = 1500;
        public const int KillsNeeded = 100;

        /// <summary>Every hit of the entombed tower leaves bleed equal to this share of the damage it dealt.</summary>
        public const double BleedShare = 0.5;

        /// <summary>The ritual's 3x3 (local cells from its centre cell); the centre is where the tower stands.</summary>
        public static bool InCircle(int dx, int dz) => Math.Abs(dx) <= 1 && Math.Abs(dz) <= 1;

        /// <summary>The step the ritual is at.</summary>
        public static RitualStep StepOf(int mana, bool goldPaid, bool sacrificed, int kills)
        {
            if (mana < ManaNeeded) return RitualStep.Mana;
            if (!goldPaid) return RitualStep.Gold;
            if (!sacrificed) return RitualStep.Sacrifice;
            return kills < KillsNeeded ? RitualStep.Kills : RitualStep.Done;
        }

        /// <summary>The ritual's progress over its four steps (0..1), each step a quarter.</summary>
        public static double Progress(int mana, bool goldPaid, bool sacrificed, int kills)
        {
            switch (StepOf(mana, goldPaid, sacrificed, kills))
            {
                case RitualStep.Mana: return 0.25 * Math.Max(0, mana) / ManaNeeded;
                case RitualStep.Gold: return 0.25;
                case RitualStep.Sacrifice: return 0.5;
                case RitualStep.Kills: return 0.75 + 0.25 * Math.Max(0, kills) / KillsNeeded;
                default: return 1;
            }
        }

        /// <summary>Mana the ritual still takes, at most what is left to infuse.</summary>
        public static int ManaWanted(int infused, int due) => Math.Max(0, Math.Min(due, ManaNeeded - infused));

        // ------------------------------------------------------------------ the entombed tower

        public static readonly BloodAttackDef[] Defs =
        {
            new BloodAttackDef
            {
                // 5 bolts a second on each of the 3 monsters furthest along (one volley of three every 0.2 s).
                Attack = BloodAttack.Lance, From = TowerKind.Crossbow, Name = "Blood Volley",
                Description = "Rains bolts of frozen blood out of red sigils over the three monsters furthest along, five a second on each.",
                Shape = AttackShape.Single, Interval = LanceVolley, Range = 7.5, Factor = 0.15, Health = 10, Armor = 5, Shield = 5, Targets = LanceTargets,
            },
            new BloodAttackDef
            {
                Attack = BloodAttack.Comet, From = TowerKind.Morter, Name = "Blood Comet",
                Description = "Hurls a great comet of frozen blood at the largest group; it bursts into a wide ring of spikes.",
                Shape = AttackShape.Blast, Interval = 2.4, Range = 8, Area = 3.6, Factor = 2, Health = 10, Armor = 12, Shield = 5, Targets = 1.3,
            },
            new BloodAttackDef
            {
                // The storm wears down everything in its reach twice a second; every 3 s a great strike on the toughest.
                Attack = BloodAttack.Storm, From = TowerKind.TeslaCoil, Name = "Crimson Storm",
                Description = "A storm round the spikes wears down every monster in it, and every 3 seconds a great bolt strikes the toughest one.",
                Shape = AttackShape.Pulse, Interval = StormTick, Range = 7, Factor = 0.16, Health = 6, Armor = 3, Shield = 10,
                SecondName = "Crimson Storm: great strike",
                Second = new BloodAttackDef
                {
                    Shape = AttackShape.Single, Interval = StormStrikeInterval, Range = 7, Factor = 3, Health = 10, Armor = 8, Shield = 12,
                },
            },
            new BloodAttackDef
            {
                Attack = BloodAttack.Hail, From = TowerKind.Frost, Name = "Blood Hail",
                Description = "Icicles of frozen blood rain on the path all round it in a blood-red snow, freezing what they hit for a moment.",
                Shape = AttackShape.Dropper, Interval = 0.25, Range = 7, Area = 0.8, Factor = 0.25, Health = 6, Armor = 6, Shield = 6, Freeze = 0.1,
            },
            new BloodAttackDef
            {
                // Four jets, one from each pillar, each with its own prey: mostly four monsters, partly the same.
                Attack = BloodAttack.Boil, From = TowerKind.FlameThrower, Name = "Boiling Blood",
                Description = "Four jets of scalding blood, one from each pillar, burn through everything in their way: at the monster furthest along, the softest, the one nearest death and the fastest.",
                Shape = AttackShape.Line, Interval = 0.2, Range = 6, Area = 1, Factor = 0.07, Health = 6, Armor = 9, Shield = 3, Targets = 3,
            },
            new BloodAttackDef
            {
                Attack = BloodAttack.Rot, From = TowerKind.PoisonSprayer, Name = "Blood Rot",
                Description = "Flasks of rotten blood shatter into pools on the path that eat away at whatever wades through.",
                Shape = AttackShape.Blast, Interval = 1, Range = 7, Area = 1.8, Factor = 0.52, Health = 5, Armor = 3, Shield = 9, HitsEach = 3,
            },
            new BloodAttackDef
            {
                // A blade every WhirlInterval, straight out to the reach, the direction turning: rated as a pulse on
                // everything in reach, each monster hit by a blade's share of the circle (WhirlHitChance).
                Attack = BloodAttack.Saws, From = TowerKind.Shredder, Name = "Blood Maelstrom",
                Description = "Flings blades of red ice out without pause, in a turning spiral, cutting every monster they pass.",
                Shape = AttackShape.Pulse, Interval = WhirlInterval, Range = 7, Factor = 0.14, Health = 20, Armor = 10, Shield = 10, HitsEach = WhirlHitChance,
            },
            new BloodAttackDef
            {
                Attack = BloodAttack.Thorns, From = TowerKind.Encampment, Name = "Blood Thorns",
                Description = "Plants thorns of frozen blood in the path that erupt under the monsters.",
                Shape = AttackShape.Mines, Interval = 0.8, Range = 6, Area = 1.2, Factor = 1, Health = 10, Armor = 15, Shield = 5,
            },
            new BloodAttackDef
            {
                Attack = BloodAttack.Feast, From = TowerKind.VampireLair, Name = "Sanguine Feast",
                Description = "Tendrils reach out and drain the blood of up to eight monsters at once.",
                Shape = AttackShape.Single, Interval = 1.2, Range = 7, Factor = 0.65, Health = 10, Armor = 5, Shield = 5, Targets = 8,
            },
            new BloodAttackDef
            {
                Attack = BloodAttack.Boulder, From = TowerKind.Cannon, Name = "Blood Boulder",
                Description = "Rolls a boulder of frozen blood back up the path, crushing everything in its way.",
                Shape = AttackShape.Saw, Interval = 2.2, Range = 8, Factor = 0.3, Health = 10, Armor = 20, Shield = 5,
            },
            new BloodAttackDef
            {
                Attack = BloodAttack.Blade, From = TowerKind.Monument, Name = "Blood Blade",
                Description = "A giant sword of frozen blood falls on the monster furthest along and cracks the ground round it.",
                Shape = AttackShape.Blast, Interval = 1, Range = 9, Area = 2.2, Factor = 0.75, Health = 10, Armor = 5, Shield = 15,
            },
            new BloodAttackDef
            {
                Attack = BloodAttack.Moon, From = TowerKind.Obelisk, Name = "Blood Moon",
                // The pillars take turns; every fifth shot is the mega beam (the second part), so the turns are 4 in 5.
                Description = "The pillars take turns beaming onto the toughest monster in reach; every fifth shot they beam into the crystal, which fires a mega beam twice as hard.",
                Shape = AttackShape.Blast, Interval = 1.2, Range = 10, Factor = 1.9, Health = 5, Armor = 10, Shield = 2, Area = 1.8, HitsEach = 0.8,
                SecondName = "Blood Moon: mega beam",
                Second = new BloodAttackDef
                {
                    Shape = AttackShape.Blast, Interval = 1.2 * MoonMegaEvery, Range = 10, Area = 3, Factor = 3.8, Health = 5, Armor = 10, Shield = 2,
                },
            },
            new BloodAttackDef
            {
                Attack = BloodAttack.Ravens, From = TowerKind.Radar, Name = "Blood Ravens",
                // Three ravens always on the wing; each pass through the monsters pierces everything on its line.
                Description = "Three ravens of red ice fly round it without rest, swooping through the monsters and piercing all in their way.",
                Shape = AttackShape.Pierce, Interval = 0.4, Range = 9, Area = 0.5, Factor = 0.25, Health = 20, Armor = 10, Shield = 10,
            },
            new BloodAttackDef
            {
                // Every 4 s: the bolt's blast (main part) and the massive hit on its prey (second part).
                Attack = BloodAttack.Ray, From = TowerKind.ParticleCannon, Name = "Blood Judgement",
                Description = "A great sigil glides out over the toughest monster within 20 and calls down a huge bolt of lightning: a massive hit on it, a strong one all round.",
                Shape = AttackShape.Blast, Interval = 4, Range = 20, Area = 3.6, Factor = 5, Health = 10, Armor = 10, Shield = 10,
                SecondName = "Blood Judgement: the bolt on its prey",
                Second = new BloodAttackDef
                {
                    Shape = AttackShape.Single, Interval = 4, Range = 20, Factor = 10, Health = 15, Armor = 10, Shield = 20,
                },
            },
        };

        /// <summary>The Blood Volley: seconds between volleys, and monsters (bolts) per volley.</summary>
        public const double LanceVolley = 0.2;
        public const int LanceTargets = 3;
        /// <summary>The Crimson Storm: seconds between the storm's ticks on everything in it, and between its great strikes.</summary>
        public const double StormTick = 0.5, StormStrikeInterval = 3;

        /// <summary>
        /// The Blood Boulder: how far back up the path it rolls, as a multiple of the reach (from the monster furthest
        /// along, through the queue).
        /// </summary>
        public const double RunLength = 1.6;

        /// <summary>
        /// The Blood Maelstrom: seconds between blades, degrees a second its aim turns, and the share of blades that hit a
        /// given monster in reach (a blade's cut, 0.84 cells wide, of the circle at about 4 cells: 0.84 / 25).
        /// </summary>
        public const double WhirlInterval = 0.03, WhirlTurn = 300, WhirlHitChance = 0.034;

        /// <summary>The Blood Moon: every this many shots is the mega beam.</summary>
        public const int MoonMegaEvery = 5;

        /// <summary>
        /// The Blood Moon's sound pitch for a shot of the cycle (0 to MoonMegaEvery - 1): from more than two octaves down,
        /// half an octave higher each shot (0.21, 0.30, 0.42, 0.59), and the mega beam on the next rung (0.84). The sounds
        /// are rendered at these pitches with the same length (SfxTool, moon_rung_1-5), not pitched in the game.
        /// </summary>
        public static float MoonPitch(int turn) => (float)(MoonPitchStart * Math.Pow(2, 0.5 * Math.Max(0, turn)));

        public const double MoonPitchStart = 0.21;

        public static BloodAttackDef Def(BloodAttack a) => Defs[(int)a];

        /// <summary>The attack an entombed tower of this kind gives (null: the Lookout and anything that isn't a tower).</summary>
        public static BloodAttack? AttackOf(TowerKind kind)
        {
            foreach (BloodAttackDef d in Defs) if (d.From == kind) return d.Attack;
            return null;
        }

        /// <summary>
        /// The entombed tower's base damage unit at a wave (fixed: no treasure or card changes it), each attack's hits a
        /// multiple of it (<see cref="BloodAttackDef.Factor"/>). It grows as w^1.6: about what kills the wave's average
        /// monster in one hit at x10 health, x5 armor and x5 shield around wave 14 (118), falling behind later (a fifth
        /// short at wave 28, a third at 40), so the ritual is strongest right after an early completion and can't hold the
        /// late waves alone (48 at wave 8, 209 at 20, 401 at 30, 630 at 40).
        /// </summary>
        public static double Power(int wave)
        {
            double w = Math.Max(1, wave);
            return Math.Max(10, PowerScale * Math.Pow(w, PowerExponent));
        }

        public const double PowerScale = 1.73, PowerExponent = 1.6;

        /// <summary>Base damage of one hit of an attack at a wave.</summary>
        public static int Damage(BloodAttack a, int wave) => Damage(Def(a), wave);

        /// <summary>Base damage of one hit of an attack (or its second part) at a wave.</summary>
        public static int Damage(BloodAttackDef d, int wave) => Math.Max(1, (int)Math.Round(d.Factor * Power(wave)));

        /// <summary>Bleed left by a hit that dealt <paramref name="dealt"/> damage.</summary>
        public static int BleedOf(int dealt) => Math.Max(0, (int)Math.Round(dealt * BleedShare));

        // ------------------------------------------------------------------ balance

        /// <summary>
        /// Waves from the omen until the ritual is complete, as rated: the mana takes most of it (3000 mana is several
        /// waves of a mana economy), the kills a wave or two.
        /// </summary>
        public const int CompletionDelay = 4;

        /// <summary>
        /// Gold a mana is worth when rated: the slider lets a player give only the mana they have spare (a siphon's spill
        /// over the cap, mana between spells), so a tenth of a gold a mana.
        /// </summary>
        public const double ManaGold = 0.1;

        /// <summary>Points of the treasure a player sacrifices: the least useful one they own, three quarters of a Common's.</summary>
        public const double SacrificePoints = 9;

        /// <summary>The attack as fixed sources for the balance model at a power: its main part, and its second if it has one.</summary>
        public static List<(TowerInfo info, BloodAttackDef part)> InfosAt(BloodAttack a, double power)
        {
            BloodAttackDef d = Def(a);
            var result = new List<(TowerInfo, BloodAttackDef)> { (Part(d, d.Name, power), d) };
            if (d.Second != null) result.Add((Part(d.Second, d.SecondName ?? d.Name, power), d.Second));
            return result;
        }

        private static TowerInfo Part(BloodAttackDef d, string name, double power) => new TowerInfo
        {
            Kind = TowerKind.Poi, Name = name, Damage = (int)Math.Round(d.Factor * d.HitsEach * power),
            HealthMult = d.Health, ArmorMult = d.Armor, ShieldMult = d.Shield,
            Interval = d.Interval, Range = Math.Max(1, d.Range - PathOffset), Shape = d.Shape, Area = d.Area, Accuracy = d.Accuracy, Bleed = BleedShare,
        };

        /// <summary>
        /// Reach the balance model takes off: the model's towers stand next to the path, but the ritual's centre is at
        /// least two cells from it (its 3x3 touches no path), usually more, so less of the path is in its reach.
        /// </summary>
        public const double PathOffset = 1.5;
    }

    /// <summary>
    /// The Blood Ritual's section: a generic section (paths from every exit to the centre, random hills); the ritual
    /// circle takes a random 3x3 of grass that no path touches, chosen after the paths are laid (so at plain height 1;
    /// the hills come afterwards and leave it alone). Every exit combination has one: the paths are a cross at most.
    /// </summary>
    public sealed class BloodRitualStyle : SectionStyle
    {
        public override void Shape(SectionLayout l, IRng rng)
        {
            List<(int x, int z)> windows = Windows(l);
            if (windows.Count == 0) return;
            var (cx, cz) = windows[rng.Range(0, windows.Count)];
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    l.Cells[cx + dx, cz + dz] = SectionCell.Reserved;
                    l.Height[cx + dx, cz + dz] = 1;
                }
        }

        /// <summary>Centres of every 3x3 of grass in a layout.</summary>
        public static List<(int x, int z)> Windows(SectionLayout l)
        {
            var result = new List<(int x, int z)>();
            for (int x = 1; x < SectionLayout.Size - 1; x++)
                for (int z = 1; z < SectionLayout.Size - 1; z++)
                {
                    bool ok = true;
                    for (int dx = -1; dx <= 1 && ok; dx++)
                        for (int dz = -1; dz <= 1 && ok; dz++)
                            ok = l.IsGrass(x + dx, z + dz);
                    if (ok) result.Add((x, z));
                }
            return result;
        }

        /// <summary>The ritual's centre cell in a generated layout (the middle of its reserved 3x3).</summary>
        public static (int x, int z) CentreOf(SectionLayout l)
        {
            for (int x = 1; x < SectionLayout.Size - 1; x++)
                for (int z = 1; z < SectionLayout.Size - 1; z++)
                {
                    bool all = true;
                    for (int dx = -1; dx <= 1 && all; dx++)
                        for (int dz = -1; dz <= 1 && all; dz++)
                            all = l.Cells[x + dx, z + dz] == SectionCell.Reserved;
                    if (all) return (x, z);
                }
            return (SectionLayout.Half, SectionLayout.Half);
        }
    }
}
