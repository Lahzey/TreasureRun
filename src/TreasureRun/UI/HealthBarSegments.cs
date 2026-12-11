using HarmonyLib;

namespace TreasureRun.UI
{
    /// <summary>Applies <see cref="HealthBarSegmentsLogic"/> to every monster health bar (every mode).</summary>
    [HarmonyPatch]
    internal static class HealthBarSegments
    {
        /// <summary>Off only for measurements (perf bars).</summary>
        internal static bool Enabled = true;

        [HarmonyPrefix, HarmonyPatch(typeof(HealthBar), nameof(HealthBar.SetHealth))]
        private static void SetHealthPrefix(int max, ref int scaleDegree)
        {
            if (Enabled) scaleDegree = HealthBarSegmentsLogic.Scale(max, scaleDegree);
        }
    }
}
