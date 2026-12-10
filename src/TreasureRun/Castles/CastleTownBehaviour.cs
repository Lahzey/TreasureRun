using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TreasureRun.Core;
using UnityEngine;

namespace TreasureRun.Castles
{
    /// <summary>
    /// Castle Town: earns income like a house (x2) for every building/tower edge-adjacent to the castle's 3x3
    /// footprint. 1.5x monsters per wave, each dropping 2/3 of its gold (the same kill gold in total). The income comes
    /// from the land instead: houses appear twice as often, and the hamlet tile (vanilla's RHamlet, a village of houses)
    /// is far more likely, guaranteed by wave <see cref="HamletGuaranteeBy"/> where the map allows a right turn.
    /// </summary>
    [HarmonyPatch]
    internal sealed class CastleTownBehaviour : CastleBehaviour
    {
        public const float IncomePerBuilding = 2f;
        public const float SpawnMultiplier = 1.5f;
        /// <summary>Kill gold of each monster: exactly what the extra monsters add (the same total as vanilla).</summary>
        public const float GoldPerMonster = 1f / SpawnMultiplier;
        /// <summary>Houses (vanilla tile decorations) appear this much more often (each slot's chance, capped at 100%).</summary>
        public const float HouseChanceMultiplier = 2f;
        /// <summary>Extra copies of the hamlet tile in every tile choice that could place it (vanilla: one among 8 right turns).</summary>
        public const int HamletExtraCopies = 4;
        /// <summary>From this wave on, the first tile that could be the hamlet is the hamlet, until one stands.</summary>
        public const int HamletForcedFrom = 4;
        /// <summary>The wave by which a hamlet stands (when the map allowed a right turn), for the description.</summary>
        public const int HamletGuaranteeBy = 10;
        public const string HamletPrefab = "RHamlet";

        private IncomeGenerator income;

        public override float SpawnCountMultiplier => SpawnMultiplier;

        public override float GoldMultiplier(GoldSource source) => source == GoldSource.Kill ? GoldPerMonster : 1f;

        public override float DecorationChance(SpawnableObject decoration, float chance) =>
            decoration is House ? Mathf.Min(1f, chance * HouseChanceMultiplier) : chance;

        public override void OnGameStart()
        {
            if (CastleObject == null) return;
            // A vanilla income generator on the castle: pays incomeTimesLevel x level each wave (with the usual popup).
            income = CastleObject.AddComponent<IncomeGenerator>();
            income.incomePerRound = 0;
            income.incomeTimesLevel = 0f;
        }

        public override void OnBeforeWaveStart(int nextLevel)
        {
            if (income == null || CastleObject == null) return;
            int adjacent = CountAdjacentBuildings(CastleObject.transform.position);
            income.incomeTimesLevel = IncomePerBuilding * adjacent;
        }

        /// <summary>Player buildings on the 12 cells sharing an edge with the castle's 3x3 footprint.</summary>
        private static int CountAdjacentBuildings(Vector3 castle)
        {
            int cx = Mathf.RoundToInt(castle.x), cz = Mathf.RoundToInt(castle.z);
            var seen = new HashSet<GameObject>();
            int count = 0;

            void Check(Component c)
            {
                if (c == null || !seen.Add(c.gameObject)) return;
                int dx = Mathf.Abs(Mathf.RoundToInt(c.transform.position.x) - cx);
                int dz = Mathf.Abs(Mathf.RoundToInt(c.transform.position.z) - cz);
                if ((dx == 2 && dz <= 1) || (dz == 2 && dx <= 1)) count++;
            }

            foreach (Tower t in Object.FindObjectsOfType<Tower>()) Check(t);
            foreach (Mine m in Object.FindObjectsOfType<Mine>()) Check(m);
            foreach (ManaBank m in Object.FindObjectsOfType<ManaBank>()) Check(m);
            foreach (University u in Object.FindObjectsOfType<University>()) Check(u);
            foreach (ManaSiphon s in Object.FindObjectsOfType<ManaSiphon>()) Check(s);
            foreach (HauntedHouse h in Object.FindObjectsOfType<HauntedHouse>()) Check(h);
            return count;
        }

        // ------------------------------------------------------------------ the hamlet tile

        private static bool IsHamlet(GameObject go) => go != null && go.name.StartsWith(HamletPrefab);

        /// <summary>Whether a hamlet tile already stands on the map.</summary>
        public static bool HamletStands() => Object.FindObjectsOfType<TerrainTile>().Any(t => IsHamlet(t.gameObject));

        [HarmonyPostfix, HarmonyPatch(typeof(TileManager), "SpawnSelectionNormal"), HarmonyPriority(Priority.High)]
        private static void HamletNormal(ref List<GameObject> spawnList) => Hamlet(spawnList);

        [HarmonyPostfix, HarmonyPatch(typeof(TileManager), "SpawnSelectionSplitMode"), HarmonyPriority(Priority.High)]
        private static void HamletSplit(ref List<GameObject> spawnList) => Hamlet(spawnList);

        /// <summary>More hamlets in Castle Town's tile choices, and the first one forced from <see cref="HamletForcedFrom"/>.</summary>
        private static void Hamlet(List<GameObject> list)
        {
            if (!(CastleRuntime.Behaviour is CastleTownBehaviour) || list == null) return;
            GameObject hamlet = list.FirstOrDefault(IsHamlet);
            if (hamlet == null) return;
            if (SpawnManager.instance != null && SpawnManager.instance.level >= HamletForcedFrom && !HamletStands())
            {
                list.Clear();
                list.Add(hamlet);
                return;
            }
            for (int i = 0; i < HamletExtraCopies; i++) list.Add(hamlet);
        }
    }
}
