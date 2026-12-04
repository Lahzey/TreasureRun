using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TreasureRun.Core;

namespace TreasureRun.Waves
{
    /// <summary>
    /// The custom Treasure Run waves in game (docs/custom-waves-plan.md): whether they are on, the run's tier classes,
    /// each wave as it spawns in this run, its stat factor, and the text that announces it. Waves after 45 (endless)
    /// are vanilla's, with the endless factor.
    /// </summary>
    internal static class CustomWaves
    {
        public static bool Active => TreasureRunMode.Active && ModConfig.CustomWaves.Value && SpawnManager.instance != null;

        /// <summary>The run's tier classes (vanilla picks them when the game scene starts).</summary>
        public static TierClasses Classes
        {
            get
            {
                int[] t = SpawnManager.instance.tierClasses;
                return new TierClasses(t[0], t[1], t[2]);
            }
        }

        /// <summary>The run's lane count (vanilla's game mode, 1 to 4).</summary>
        public static int Lanes => GameManager.instance != null ? Math.Max(1, Math.Min(4, GameManager.instance.gameMode)) : WaveCurve.Lanes;

        /// <summary>Endless: custom waves on and past the book; vanilla generates the waves, tougher by WaveCurve.EndlessFactor.</summary>
        public static bool EndlessActive => Active && SpawnManager.instance.level > WaveBookLogic.LastWave;

        /// <summary>
        /// What a monster spawned in wave <paramref name="wave"/> is multiplied by (health, armor, shield, regeneration):
        /// the book wave's stat factor, endless's factor past the book, 1 when custom waves are off.
        /// </summary>
        /// <summary>Development: a multiplier on the stat factor (console <c>waves factor</c>), for calibration runs.</summary>
        public static double DevFactor = 1;

        /// <summary>Development: a multiplier on the waves' kill gold (console <c>waves gold</c>), for calibration runs.</summary>
        public static double DevGold = 1;

        public static double StatFactor(int wave)
        {
            if (!Active) return 1;
            return DevFactor * (wave > WaveBookLogic.LastWave ? WaveCurve.EndlessFactorFor(Lanes) : WaveCurve.StatFactor(Math.Max(1, wave), Lanes));
        }

        /// <summary>The stat factor of the wave being played (between waves: the last one's).</summary>
        public static double StatFactorNow => Active ? StatFactor(SpawnManager.instance.level) : 1;

        /// <summary>
        /// A Point of Interest's damage in wave <paramref name="wave"/>: its vanilla-scale damage (the *Logic value the
        /// balance framework rates against vanilla's waves) times the stat factor, so it keeps its share of the monsters' health.
        /// </summary>
        public static int Scaled(int damage, int wave) =>
            Math.Max(1, (int)Math.Min(int.MaxValue / 4, Math.Round(damage * StatFactor(wave))));

        /// <summary>Wave <paramref name="number"/> as it spawns in this run; null when off or past the book (endless).</summary>
        public static ResolvedWave Resolve(int number)
        {
            if (!Active) return null;
            Wave w = WaveBookLogic.Get(number);
            return w?.Resolve(Classes, Lanes);
        }

        /// <summary>
        /// Monster counts of wave <paramref name="wave"/> are multiplied by the castle's (Castle Town 1.5, a Colosseum
        /// champion wave 0). The Colosseum only flags its champion wave when it starts, so the next one is asked directly.
        /// </summary>
        public static float CountMultiplier(int wave)
        {
            Castles.CastleBehaviour b = Castles.CastleRuntime.Behaviour;
            if (b is Castles.ColosseumBehaviour) return Castles.ColosseumBehaviour.IsChampionWave(wave) ? 0f : 1f;
            return b?.SpawnCountMultiplier ?? 1f;
        }

        /// <summary>The count a group spawns with the castle's multiplier.</summary>
        public static int CountOf(ResolvedGroup g, float multiplier) =>
            g.Def.Chest || g.Def.Bearer ? g.Count : UnityEngine.Mathf.RoundToInt(g.Count * multiplier);

        /// <summary>"PumpkinMan" → "Pumpkin Man", "Skelleton" stays (vanilla's own spelling).</summary>
        public static string DisplayName(string monster)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < monster.Length; i++)
            {
                char c = monster[i];
                if (i > 0 && char.IsUpper(c) && char.IsLower(monster[i - 1])) sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>A chest bearer's name.</summary>
        public static string BearerName(string monster) => BearerLogic.IsBearer(monster) ? monster : "Treasure " + DisplayName(monster);

        /// <summary>The mini-boss's vanilla name (SpawnManager.tierXNames), or the monster's.</summary>
        public static string MiniBossName(int wave, ResolvedGroup g)
        {
            SpawnManager sm = SpawnManager.instance;
            int idx = (wave - 1 - 16) / 2;
            string[] names = idx < 5 ? sm.tier2Names : idx < 10 ? sm.tier3Names : sm.tier4Names;
            int k = idx % 5;
            return names != null && k >= 0 && k < names.Length ? names[k] : DisplayName(g.Monster);
        }

        /// <summary>
        /// The announcement of a wave (rich text for the wave panel and the console): title, the key round's warning,
        /// the boss, then one line per group with its count, monster and what is special about it.
        /// </summary>
        public static string Describe(ResolvedWave r, bool next, bool rich = true)
        {
            var ci = CultureInfo.InvariantCulture;
            string B(string s) => rich ? $"<b>{s}</b>" : s;
            string C(string s, string color) => rich ? $"<color={color}>{s}</color>" : s;
            var sb = new StringBuilder();
            Wave w = r.Def;
            string title = (next ? "Next: wave " : "Wave ") + w.Number;
            if (w.Kind == WaveKind.Key) sb.AppendLine(B(title + " — " + C(w.Name.ToUpperInvariant(), "#C0392B")));
            else sb.AppendLine(B(title + (w.Kind == WaveKind.Boss ? " — " + C("BOSS", "#C0392B") : "")));
            if (w.Kind == WaveKind.Key) sb.AppendLine(C(w.Warning, "#5A3A1A"));
            if (w.Kind == WaveKind.Intro) sb.AppendLine(C("New monsters lead this wave.", "#5A3A1A"));
            float m = CountMultiplier(w.Number);
            if (m == 0f) sb.AppendLine(C("Champion wave: a champion replaces the regular monsters.", "#5A3A1A"));
            if (r.StatFactor > 1.05) sb.AppendLine(C(string.Format(ci, "Monsters ×{0:0.#} vanilla toughness.", r.StatFactor), "#6B5B4B"));
            if (r.Boss != null) sb.AppendLine("Boss: " + DisplayName(r.Boss));
            foreach (ResolvedGroup g in r.Groups)
            {
                int n = CountOf(g, m);
                if (n <= 0) continue;
                if (g.Def.Chest) { sb.AppendLine($"Mini-boss: {MiniBossName(w.Number, g)}"); continue; }
                if (g.Def.Bearer)
                {
                    BearerLogic.Def b = BearerLogic.ByName(g.Monster);
                    sb.AppendLine(b == null ? $"Mini-boss: {BearerName(g.Monster)}, carrying a chest"
                        : $"Mini-boss: the {b.Name} ({b.Description}), carrying {(b.Drop == BearerDrop.Blueprint ? "a blueprint" : "a chest")}");
                    continue;
                }
                var line = new StringBuilder($"{n} {(g.Def.Elite ? "elite " : "")}{DisplayName(g.Monster)}");
                var tags = new List<string>();
                if (g.Mult > 1.05) tags.Add(string.Format(ci, "×{0:0.#} stats", g.Mult));
                if (g.Def.Hasted) tags.Add("hasted");
                if (g.Def.Fortified) tags.Add("fortified");
                if (g.Def.Shield > 0) tags.Add(string.Format(ci, "+{0:0%} shield", g.Def.Shield));
                if (g.Def.Armor > 0) tags.Add(string.Format(ci, "{0:0%} armor", g.Def.Armor));
                if (g.Def.Regen > 0) tags.Add($"+{g.Def.Regen:0} regen");
                if (n > 1 && g.Gap < 0.3) tags.Add("rush");
                switch (g.Def.Route)
                {
                    case LaneRoute.Nearest: tags.Add("shortest lane"); break;
                    case LaneRoute.Furthest: tags.Add("longest lane"); break;
                    case LaneRoute.One: tags.Add("one lane"); break;
                    case LaneRoute.Rotate: tags.Add("lane by lane"); break;
                }
                if (tags.Count > 0) line.Append(C(" (" + string.Join(", ", tags) + ")", "#6B5B4B"));
                sb.AppendLine(line.ToString());
            }
            return sb.ToString().Replace("\r\n", "\n").TrimEnd();
        }
    }
}
