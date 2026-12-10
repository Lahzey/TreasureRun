using System.Collections.Generic;
using TreasureRun.Balance;
using static TreasureRun.Waves.W;

namespace TreasureRun.Waves
{
    /// <summary>
    /// The Treasure Run waves 1-45 (docs/custom-waves-plan.md §4): regular waves as mixes whose counts follow the curve,
    /// named key rounds above it, each followed by a breather, an introduction when a tier unlocks, and the vanilla
    /// bosses with an escort. Odd waves from 17 also get the vanilla mini-boss (with its chest chance). The shapes are
    /// authored at vanilla scale; WaveCurve's stat factor brings them to Treasure Run strength. Key rounds declare the
    /// board variants they favour and punish (WaveFit). First draft, pure, offline-tested (WaveRules, WaveFit).
    /// </summary>
    public static class WaveBookLogic
    {
        public const int LastWave = 45;

        private static IReadOnlyList<Wave> book;

        /// <summary>Waves 1 to <see cref="LastWave"/>, index = number - 1.</summary>
        public static IReadOnlyList<Wave> Waves => book ?? (book = Build());

        public static Wave Get(int number) => number >= 1 && number <= LastWave ? Waves[number - 1] : null;

        private static readonly Pick Goblin = T1("Goblin"), Orc = T1("Orc"), ArmoredGoblin = T1("Armored Goblin"), Troll = T1("Troll"),
                                     ArmoredOrc = T1("Armored Orc"), Ram = T1("Ram"), Cyclops = T1("Cyclops");

        private static List<Wave> Build()
        {
            var w = new List<Wave>
            {
                // ---- 1-15: tier 1 ----
                Regular((Goblin, 1)),
                Regular((Goblin, 1)),
                Regular((Goblin, 0.5), (Orc, 0.5)),
                Regular((Goblin, 0.3), (Orc, 0.7)),
                Regular((Orc, 0.5), (ArmoredGoblin, 0.5)),
                Key("Iron Line", "Nothing but Armored Goblins, thick with armor: bring armor damage.", 1.25)
                    .Add(Share(ArmoredGoblin, 1).Armored(0.7)),
                Breather(0.8, (Goblin, 0.2), (Orc, 0.5), (Troll, 0.3)),
                Regular((Orc, 0.3), (ArmoredGoblin, 0.3), (Troll, 0.4)),
                Regular((ArmoredGoblin, 0.3), (Troll, 0.4), (ArmoredOrc, 0.3)),
                Regular((Troll, 0.4), (ArmoredOrc, 0.6)),
                Key("The Horde", "A horde of goblins and orcs, all at once: area damage.", 1.3).InLaneBlocks()
                    .Favouring(BoardVariant.Area, BoardVariant.CannonLine).Punishing(BoardVariant.SingleTarget, BoardVariant.Tall)
                    .Add(Share(Goblin, 0.4).Every(0.1))
                    .Add(Share(Orc, 0.6).Every(0.12).At(0.05)),
                Breather(0.8, (Troll, 0.5), (ArmoredOrc, 0.3), (Ram, 0.2)),
                Key("Giants", "Four giant Cyclopes: single-target damage.", 1.25)
                    .Punishing(BoardVariant.DamageOverTime, BoardVariant.Area, BoardVariant.CannonLine)
                    .Add(Elites(Cyclops, 4, 1).Every(4)),
                Breather(0.8, (ArmoredOrc, 0.4), (Ram, 0.3), (Troll, 0.3)),
                Boss((Cyclops, 0.4), (ArmoredOrc, 0.3), (Ram, 0.3)),

                // ---- 16-25: tier 2 ----
                Intro(T(2, 1), 3, 0.85, (Cyclops, 0.5), (Ram, 0.5)),
                Regular((T(2, 1), 0.7), (Cyclops, 0.3)),
                Regular((T(2, 1), 0.3), (T(2, 2), 0.4), (Cyclops, 0.3)),
                Key("Battering Rams", "Rams: each one breaks into five monsters.", 1.3)
                    .Favouring(BoardVariant.Area, BoardVariant.CannonLine, BoardVariant.DamageOverTime).Punishing(BoardVariant.SingleTarget, BoardVariant.Tall)
                    .Add(Share(Ram, 1)),
                Breather(0.8, (T(2, 2), 0.5), (T(2, 3), 0.5)),
                Regular((T(2, 2), 0.3), (T(2, 3), 0.4), (Ram, 0.3)),
                Key("Stampede", "The fastest monsters, hasted: slows and long reach.", 1.25)
                    .Punishing(BoardVariant.DamageOverTime, BoardVariant.Area)
                    .Add(Share(T(2, Role.Fastest), 1).Haste()),
                Breather(0.8, (T(2, 3), 0.5), (T(2, 4), 0.5)),
                Regular((T(2, 3), 0.3), (T(2, 4), 0.4), (T(2, 5), 0.3)),
                Boss((T(2, 4), 0.5), (T(2, 5), 0.5)),

                // ---- 26-35: tier 3 ----
                Intro(T(3, 1), 3, 0.85, (T(2, 5), 0.6), (T(2, 3), 0.4)),
                Regular((T(3, 1), 0.4), (T(2, 5), 0.3), (T(2, 4), 0.3)),
                Key("Shield Wall", "The most shielded monsters, with extra shields: shield damage.", 1.25)
                    .Punishing(BoardVariant.Area, BoardVariant.CannonLine)
                    .Add(Share(T(2, Role.MostShield), 0.5).Shielded(0.5))
                    .Add(Share(T(3, Role.MostShield), 0.5).Shielded(0.5)),
                Breather(0.8, (T(3, 1), 0.5), (T(3, 2), 0.5)),
                Regular((T(3, 1), 0.3), (T(3, 2), 0.4), (T(3, 3), 0.3)),
                Key("Flank", "The whole wave comes down the shortest lane.", 1.15)
                    .Punishing(BoardVariant.SingleTarget, BoardVariant.Tall)
                    .Add(Share(T(3, 2), 0.4).Via(LaneRoute.Nearest))
                    .Add(Share(T(3, 3), 0.4).Via(LaneRoute.Nearest))
                    .Add(Share(T(3, 1), 0.2).Via(LaneRoute.Nearest)),
                Breather(0.8, (T(3, 2), 0.5), (T(3, 3), 0.5)),
                Key("Unyielding", "Monsters that shrug off damage over time or heal: burst damage.", 1.25)
                    .Punishing(BoardVariant.DamageOverTime)
                    .Add(Share(T(3, Role.Immune), 0.6))
                    .Add(Share(T(3, Role.Regen), 0.4)),
                Breather(0.8, (T(3, 3), 0.5), (T(3, 4), 0.5)),
                Boss((T(3, 4), 0.5), (T(3, 5), 0.5)),

                // ---- 36-45: tier 4 ----
                Intro(T(4, 1), 3, 0.85, (T(3, 5), 0.5), (T(3, 4), 0.5)),
                Regular((T(4, 1), 0.4), (T(3, 5), 0.3), (T(3, 4), 0.3)),
                Key("The Rush", "A packed rush of monsters with two elites behind it: area damage under pressure.", 1.4)
                    .Favouring(BoardVariant.Area, BoardVariant.DamageOverTime, BoardVariant.CannonLine).Punishing(BoardVariant.SingleTarget, BoardVariant.Tall)
                    .Add(Share(T(3, Role.Weakest), 0.4).Every(0.15))
                    .Add(Share(T(3, 4), 0.4).Every(0.15).At(2))
                    .Add(Elites(T(3, 5), 2, 0.2).Every(1).At(18).Via(LaneRoute.Furthest)),
                Breather(0.75, (T(4, 1), 0.5), (T(4, 2), 0.5)),
                Regular((T(4, 2), 0.4), (T(4, 3), 0.3), (T(4, 1), 0.3)),
                Key("Colossi", "Five colossal monsters: single-target damage.", 1.3)
                    .Punishing(BoardVariant.Area, BoardVariant.DamageOverTime, BoardVariant.CannonLine)
                    .Add(Elites(T(4, Role.Toughest), 5, 1).Every(4)),
                Breather(0.8, (T(4, 3), 0.5), (T(4, 4), 0.5)),
                Key("Everything", "Fast, shielded, armored, immune and splitting, from every lane: all of it.", 1.35)
                    .Add(Share(T(4, Role.Fastest), 0.2).Haste().Every(1.5).Via(LaneRoute.Rotate))
                    .Add(Share(T(4, Role.MostShield), 0.2).Shielded(0.3).Every(1.5).Via(LaneRoute.Rotate))
                    .Add(Share(T(4, Role.MostArmor), 0.2).Every(1.5).Via(LaneRoute.Rotate))
                    .Add(Share(T(3, Role.Immune), 0.2).Every(1.5).Via(LaneRoute.Rotate))
                    .Add(Share(T(4, Role.Splitter), 0.2).Every(1.5).Via(LaneRoute.Rotate)),
                Breather(0.85, (T(4, 4), 0.5), (T(4, 5), 0.5)),
                Boss((T(4, 5), 0.4), (T(4, 4), 0.3), (T(4, 3), 0.3)),
            };

            for (int i = 0; i < w.Count; i++)
            {
                w[i].Number = i + 1;
                AddMiniBoss(w[i]);
                AddChestBearer(w[i]);
            }
            return w;
        }

        /// <summary>
        /// Chest bearers (fourth playtest): a chest gives one treasure offer, so a boss no longer gives two or three; instead
        /// a unique mini-boss on these waves always drops a chest (Waves/BearerLogic: the Treasure Troll, the Treasure
        /// Turtle, the Arcane Thief). With the bosses a chest comes every five waves up to 35, except at 5.
        /// </summary>
        public static readonly int[] ChestBearerWaves = { 10, 20, 30 };

        /// <summary>Wave 5's Goblin Architect drops a blueprint instead: an offer of tower unlocks.</summary>
        public static readonly int[] BlueprintWaves = { 5 };

        private static void AddChestBearer(Wave w)
        {
            BearerLogic.Def d = BearerLogic.AtWave(w.Number);
            if (d == null) return;
            Group g = Count(Pick.Bearer(d.Kind), 1);
            g.Bearer = true; // a bearer that gets through costs its drop, not extra castle health
            w.Groups.Add(g.At(3));
        }

        /// <summary>
        /// The vanilla mini-boss of odd waves 17-45 (SpawnManager.SpawnMiniBoss): the class's monster in turn, tier 2 on
        /// 17-25, 3 on 27-35, 4 on 37-45, with the tier as stat multiplier and a 50% chest chance.
        /// </summary>
        private static void AddMiniBoss(Wave w)
        {
            if (w.Number < 17 || w.Number % 2 == 0) return;
            int idx = (w.Number - 17) / 2, tier = idx < 5 ? 2 : idx < 10 ? 3 : 4;
            Group g = Count(T(tier, idx % 5 + 1), 1).AsElite(tier);
            g.Chest = true;
            w.Groups.Insert(0, g);
        }
    }
}
