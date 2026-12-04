using System;
using System.Linq;
using TreasureRun.Balance;

namespace TreasureRun.Waves
{
    /// <summary>The unique mini-bosses of the bearer waves (docs/custom-waves-plan.md §20).</summary>
    public enum BearerKind
    {
        /// <summary>Wave 5: a goblin architect with a rolled-up blueprint; it drops the blueprint (a tower unlock offer).</summary>
        Architect,
        /// <summary>Wave 10: a big green troll with a club and a treasure chest on its back; slow, regenerates.</summary>
        TreasureTroll,
        /// <summary>Wave 20: a turtle with a treasure chest on its shell; slow, mostly armor, a hard shell (flat reduction).</summary>
        TreasureTurtle,
        /// <summary>Wave 30: a hooded arcane thief with a chest under his arm; fast, half shield, stunned when it breaks.</summary>
        ArcaneThief,
    }

    /// <summary>What a bearer drops when it dies.</summary>
    public enum BearerDrop { Chest, Blueprint }

    /// <summary>
    /// The bearer waves' unique monsters (pure: stats at vanilla scale, the wave's stat factor comes on top in game like for
    /// every monster). Each carries its drop as part of its model; it falls off when the bearer dies and lies there to be
    /// picked up (a chest: one treasure offer; the blueprint: an offer of tower unlocks only).
    /// </summary>
    public static class BearerLogic
    {
        public sealed class Def
        {
            public BearerKind Kind;
            public string Name;
            public int Wave;
            public int Health, Armor, Shield;
            public float Speed;
            public int HealthRegen;
            /// <summary>Kill gold before the wave's gold factor (vanilla's monster level).</summary>
            public int Gold;
            public BearerDrop Drop;
            public string Description;
            public int Total => Health + Armor + Shield;
        }

        /// <summary>
        /// Wave-20 tower base damage in played runs (recordings, waves 19-21): Ballista 21, Mortar 44, Radar 29, Cannon 25,
        /// Frost 11, Poison 8. A shell of 6 takes about a third off a Ballista's hits, a seventh off a Mortar's, and most of
        /// a Frost Keep's or a sprayer's (their damage over time goes through untouched).
        /// </summary>
        public const int TurtleShell = 6;
        /// <summary>The thief is stunned this long when his shield breaks.</summary>
        public const float ThiefStunSeconds = 3f;

        public static readonly Def[] All =
        {
            new Def
            {
                Kind = BearerKind.Architect, Name = "Goblin Architect", Wave = 5, Health = 600, Speed = 1.75f, Gold = 5, Drop = BearerDrop.Blueprint,
                Description = "drops a blueprint: a choice of new towers",
            },
            new Def
            {
                // The old bearer was a Troll x2 (1,600 health, 25 regen); it walks slower (more time in range) and heals more.
                Kind = BearerKind.TreasureTroll, Name = "Treasure Troll", Wave = 10, Health = 2000, HealthRegen = 40, Speed = 1.25f, Gold = 10, Drop = BearerDrop.Chest,
                Description = "slow, regenerates",
            },
            new Def
            {
                // A quarter health, three quarters armor; about the old bearer's toughness (Vampire x2 8,000 to Orb x2 16,000).
                Kind = BearerKind.TreasureTurtle, Name = "Treasure Turtle", Wave = 20, Health = 2500, Armor = 7500, Speed = 1f, Gold = 20, Drop = BearerDrop.Chest,
                Description = $"slow, armored, a hard shell takes {TurtleShell} off every hit (not burns, bleeds or poison)",
            },
            new Def
            {
                // Half shield, half health; the old bearer was Imp x2 14,000 to Demon x2 20,000.
                Kind = BearerKind.ArcaneThief, Name = "Arcane Thief", Wave = 30, Shield = 8000, Health = 8000, Speed = 2.75f, Gold = 30, Drop = BearerDrop.Chest,
                Description = $"fast, shielded, stunned for {ThiefStunSeconds:0} s when his shield breaks",
            },
        };

        public static Def Get(BearerKind k) => All.First(d => d.Kind == k);
        public static Def ByName(string name) => name == null ? null : All.FirstOrDefault(d => d.Name == name);
        public static Def AtWave(int wave) => All.FirstOrDefault(d => d.Wave == wave);
        public static bool IsBearer(string monster) => ByName(monster) != null;

        /// <summary>The monster roster's entries (the wave model, its report and the simulation read them).</summary>
        public static Monster ToMonster(Def d) =>
            new Monster(d.Name, d.Wave, d.Health, d.Armor, d.Shield, d.Speed, d.HealthRegen, 0, 0, Immunity.None,
                        1, d.Gold - d.Wave, true, null, Array.Empty<Cry>());

        /// <summary>
        /// The turtle's shell on one hit: like fortify, it comes off the base damage before the layer multiplier, never
        /// below 1. Damage over time (vanilla passes -999 as its base damage) is already 1 and untouched.
        /// </summary>
        public static int ShellReduce(int baseDamage) => Math.Max(1, baseDamage - TurtleShell);
    }
}
