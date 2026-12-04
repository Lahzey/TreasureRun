using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// How close each wave came (for the bot and the AI agent): the deepest any monster got towards the castle, as a
    /// share of the shortest lane (1 = it reached the castle), and what leaked. Read every frame of a wave from vanilla's
    /// Pathfinder.distanceFromEnd; leaks from Enemy.AtEnd. Every mode.
    /// </summary>
    [HarmonyPatch]
    internal static class WaveWatch
    {
        public sealed class Outcome
        {
            public int Wave;
            /// <summary>Track left to the castle by the monster that got closest (cells).</summary>
            public float ClosestLeft = float.MaxValue;
            /// <summary>Length of the shortest lane during the wave.</summary>
            public float ShortestLane;
            public int Leaks;
            public readonly List<string> Leaked = new List<string>();

            /// <summary>How deep the deepest monster got along the shortest lane: 0 none came in, 1 it reached the castle.</summary>
            public float Depth => Leaks > 0 ? 1f : ShortestLane <= 0 || ClosestLeft == float.MaxValue ? 0f : Mathf.Clamp01(1f - ClosestLeft / ShortestLane);

            public override string ToString() =>
                $"wave {Wave}: deepest monster {Depth:P0} of the way along the shortest lane ({ClosestLeft:0} of {ShortestLane:0} left), " +
                $"{Leaks} leaked{(Leaked.Count > 0 ? " (" + string.Join(", ", Leaked.GroupBy(n => n).Select(g => $"{g.Count()} {g.Key}")) + ")" : "")}";
        }

        /// <summary>The wave running now (null between waves) and the last finished one.</summary>
        public static Outcome Current { get; private set; }
        public static Outcome Last { get; private set; }

        [HarmonyPostfix, HarmonyPatch(typeof(SpawnManager), "Update")]
        private static void UpdatePostfix(SpawnManager __instance)
        {
            bool running = __instance.combat || __instance.enemiesLeftToSpawn || __instance.currentEnemies.Count > 0;
            if (running)
            {
                if (Current == null || Current.Wave != __instance.level) Current = new Outcome { Wave = __instance.level };
                float shortest = float.MaxValue;
                foreach (Waypoint p in __instance.spawnPoints)
                    if (p != null && p.distanceFromEnd > 0f && p.distanceFromEnd < shortest) shortest = p.distanceFromEnd;
                if (shortest < float.MaxValue) Current.ShortestLane = shortest;
                foreach (Enemy e in __instance.currentEnemies)
                {
                    if (e == null) continue;
                    Pathfinder pf = e.GetComponent<Pathfinder>();
                    if (pf != null && pf.distanceFromEnd < 1e6f && pf.distanceFromEnd < Current.ClosestLeft) Current.ClosestLeft = Mathf.Max(0f, pf.distanceFromEnd);
                }
            }
            else if (Current != null)
            {
                Last = Current;
                Current = null;
            }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Enemy), nameof(Enemy.AtEnd))]
        private static void AtEndPrefix(Enemy __instance)
        {
            if (Current == null || __instance == null) return;
            Current.Leaks++;
            Current.Leaked.Add(__instance.gameObject.name.Replace("(Clone)", "").Trim());
        }

        /// <summary>A new game forgets the last one's waves.</summary>
        [HarmonyPostfix, HarmonyPatch(typeof(CardManager), nameof(CardManager.Start))]
        private static void ResetPostfix() { Current = null; Last = null; }
    }
}
