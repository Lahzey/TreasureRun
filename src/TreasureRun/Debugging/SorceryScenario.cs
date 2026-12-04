using System.Collections;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Sorcery (vanilla's percent mana regeneration) works without the skill tree (Patches/ManaRegenPatches): with the
    /// percent of Sorcery I added, a wave regenerates mana every second; without it, nothing. Restores the percent.
    /// </summary>
    internal sealed class SorceryScenario : Scenario
    {
        public override string Name => "sorcery";
        public override string Description => "Sorcery: percent mana regeneration ticks during waves without the skill tree's Mana Generation.";

        public override IEnumerator Run(ScenarioContext c)
        {
            yield return PoiScenarios.OpenButtons(c);
            if (!DevConsole.GodMode) DevConsole.Execute("god");
            ResourceManager rm = ResourceManager.instance;
            float percent0 = rm.manaMaxRegenPercent;
            int gen0 = rm.manaGen;
            rm.manaGen = 0; // as in a Treasure Run (or a save without the skill tree's Mana Generation)
            rm.manaMaxRegenPercent = 0.02f;
            rm.maxMana = Mathf.Max(rm.maxMana, 100);
            DevConsole.Execute("wave");
            yield return null;
            rm.mana = 0;
            float t0 = Time.time;
            while (Time.time - t0 < 3.2f) yield return null;
            int gained = rm.mana;
            int expected = Mathf.FloorToInt(0.02f * rm.maxMana);
            c.Expect(gained >= 2 * expected, $"2% of {rm.maxMana} a second: {gained} mana in 3.2 s of a wave (at least {2 * expected})");
            rm.manaMaxRegenPercent = percent0;
            rm.manaGen = gen0;
            yield return PoiScenarios.OpenButtons(c);
        }
    }
}
