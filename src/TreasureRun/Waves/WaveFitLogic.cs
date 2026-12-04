using System;
using System.Collections.Generic;
using System.Linq;
using TreasureRun.Balance;

namespace TreasureRun.Waves
{
    /// <summary>
    /// The variant checks (docs/custom-waves-plan.md §6.2): how each reference-board variant meets a wave's shape, against
    /// how it meets a vanilla wave of the same toughness. A key round is a real check when the variants disagree: The Horde
    /// should favour the area board and punish the single-target one, Colossi the reverse.
    ///
    /// The formulas only judge waves against each other (absolute numbers are uncalibrated), so a fit is relative:
    ///  - fit(v) = headroom of variant v against the wave's shape × (shape toughness / vanilla toughness) / headroom of v
    ///    against vanilla's wave, both in the same lane mode: 1 = the shape is just as hard as its toughness says;
    ///    compared with the mixed board's fit: above 1 the shape suits v, below 1 it hits v's weak spot;
    ///  - the shape is taken at vanilla scale (without the stat factor): a Treasure Run board is the vanilla board times
    ///    e^(P/100) and the wave the shape times the same factor (and the pressure), so under the framework's
    ///    log-additive points the stat factor cancels out of the comparison;
    ///  - a wave whose toughness mostly takes one lane (Nearest, Furthest, One) is met at its full density.
    /// </summary>
    public static class WaveFit
    {
        /// <summary>A favoured variant does at least this much better than the mixed board, a punished one this much worse.</summary>
        public const double Margin = 0.05;

        public static readonly BoardVariant[] Variants = (BoardVariant[])Enum.GetValues(typeof(BoardVariant));

        /// <summary>The lanes the wave's density is split over: 1 when most of its toughness takes a single lane.</summary>
        public static int LanesFor(ResolvedWave r, int lanes)
        {
            double single = r.Groups.Where(g => g.Def.Route == LaneRoute.Nearest || g.Def.Route == LaneRoute.Furthest || g.Def.Route == LaneRoute.One)
                .Sum(g => g.Toughness);
            return single > r.Toughness / 2 ? 1 : lanes;
        }

        public static double Fit(ResolvedWave r, BoardVariant v, int lanes)
        {
            int wave = r.Def.Number;
            // Against vanilla's wave in the same lane mode: what the round tests beyond the usual (4 lanes thin out every
            // wave and favour single-target boards in general; that is the mode's, not the round's).
            Board vanilla = ReferenceBoards.Get(wave, v);
            vanilla.Lanes = lanes;
            double h0 = Evaluator.Evaluate(vanilla).Combined;
            Board b = ReferenceBoards.Get(wave, v);
            b.Lanes = LanesFor(r, lanes);
            b.Faces = WaveModel.Scale(r.Stats, 1 / r.StatFactor);
            double h = Evaluator.Evaluate(b).Combined;
            double ratio = r.Toughness / r.StatFactor / Math.Max(1, WaveModel.Get(wave).Total);
            return h0 > 0 ? h * ratio / h0 : 0;
        }

        /// <summary>Fit of a variant over the mixed board's (1 = no difference), averaged over the 27 tier-class combinations.</summary>
        public static double Relative(Wave w, BoardVariant v, int lanes) =>
            TierClasses.All().Select(c => w.Resolve(c)).Where(r => r.Problems.Count == 0)
                .Average(r => Fit(r, v, lanes) / Math.Max(1e-9, Fit(r, BoardVariant.Mixed, lanes)));

        /// <summary>The key rounds' declared variants that the formulas disagree with.</summary>
        public static List<string> Check(IReadOnlyList<Wave> book, int lanes)
        {
            var p = new List<string>();
            foreach (Wave w in book)
            {
                foreach (BoardVariant v in w.Favours)
                {
                    double rel = Relative(w, v, lanes);
                    if (rel < 1 + Margin) p.Add($"wave {w.Number} ({w.Name}) should favour {v}: {rel:0.00} of the mixed board's fit");
                }
                foreach (BoardVariant v in w.Punishes)
                {
                    double rel = Relative(w, v, lanes);
                    if (rel > 1 - Margin) p.Add($"wave {w.Number} ({w.Name}) should punish {v}: {rel:0.00} of the mixed board's fit");
                }
            }
            return p;
        }
    }
}
