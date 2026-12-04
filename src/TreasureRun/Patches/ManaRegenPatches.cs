using HarmonyLib;
using UnityEngine;

namespace TreasureRun.Patches
{
    /// <summary>
    /// Percent mana regeneration (the Sorcery cards, Mana Banks) ticks without the skill tree. Vanilla's
    /// <c>ResourceManager.Update</c> counts its one-second timer down only when the skill tree's Mana Generation is owned
    /// (<c>manaGen &gt; 0</c>), so without it Sorcery does nothing; a Treasure Run ignores the skill tree, so there it never
    /// works (first playtest). This counts the timer down in that case too, during waves as vanilla does; the next
    /// <c>Update</c> then adds the percent as usual. Every mode: a new save without the upgrade has the same bug.
    /// </summary>
    [HarmonyPatch(typeof(ResourceManager), "Update")]
    internal static class ManaRegenPatches
    {
        private static void Postfix(ResourceManager __instance)
        {
            if (__instance.manaGen > 0 || __instance.manaMaxRegenPercent <= 0f || __instance.manaTimer <= 0f) return;
            if (SpawnManager.instance == null || !SpawnManager.instance.combat) return;
            __instance.manaTimer -= Time.deltaTime;
        }
    }
}
