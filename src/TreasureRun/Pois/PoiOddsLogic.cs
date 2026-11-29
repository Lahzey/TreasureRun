using System;
using System.Collections.Generic;

namespace TreasureRun.Pois
{
    /// <summary>
    /// How often Points of Interest turn up, and which (docs/poi-plan.md §2). Every new Expand button from wave 1 rolls
    /// for an omen (<see cref="OmenChance"/>); an omen is one POI by weight (<see cref="Weight"/>) among those available
    /// at the wave. Both go through luck (category POI): the omen check like any check, the pick as the best of the rolls
    /// with the rarer POI the better one. Pure, offline-tested.
    /// </summary>
    public static class PoiOddsLogic
    {
        /// <summary>
        /// Chance that a new Expand button gets an omen: about 1.5 POIs in a run to wave 45. A simulation of the vanilla map
        /// growth (TileManager.SpawnNewTile with its tile counts: 8 left, 16 straight, 8 right turns, 2 of each split,
        /// singles forced early and late, a dead end when the open ends match the waves left) gives about 43 buttons that
        /// roll in a run (one tile a wave; splits add a few, dead ends and the last wave take some). About 36.7 of them are
        /// used and become a section rather than a dead end, for 1 to 4 lanes (34-37 when the player expands at random,
        /// 36-37 when omens go first). 0.04 x 36.7 = 1.47 POIs, about 1.7 omens seen.
        /// </summary>
        public const double OmenChance = 0.04;

        /// <summary>Expected omen buttons used for a section in a full run (see <see cref="OmenChance"/>).</summary>
        public const double SectionsPerRun = 36.7;

        /// <summary>Omen weight of each POI: its share of the omens is its weight over the total of those available.</summary>
        public static readonly IReadOnlyDictionary<string, double> Weights = new Dictionary<string, double>
        {
            [BloodRitualLogic.Id] = 0.3,
            [LaboratoryLogic.Id] = 1,
            [LightningTrapLogic.Id] = 1,
            [LizardNestLogic.Id] = 1,
            ["merchant"] = 1,
            ["ascension_merchant"] = 0.3,
            ["legendary_merchant"] = 0.1,
            [SoulUrnLogic.Id] = 0.7,
            [WizardTowerLogic.Id] = 1,
        };

        public static double Weight(string id) =>
            Weights.TryGetValue(id, out double w) ? w : throw new ArgumentException($"POI '{id}' has no omen weight in PoiOddsLogic.Weights");
    }
}
