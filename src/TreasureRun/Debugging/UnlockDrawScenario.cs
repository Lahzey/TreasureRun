using System.Collections;
using System.Linq;
using TreasureRun.Cards;
using TreasureRun.Core;
using TreasureRun.UI;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// Every level-up shows an unlock (Cards/UnlockBoostLogic, fourth playtest): fifteen level-up draws, each with at
    /// least one tower or building unlock as a card (not turned into a treasure) while any are left in the pool. Nothing
    /// is picked: each draw is closed again.
    /// </summary>
    internal sealed class UnlockDrawScenario : Scenario
    {
        public override string Name => "unlock-draws";
        public override string Description => "Level-ups: every draw shows a tower or building unlock as a card while any are left.";

        public override IEnumerator Run(ScenarioContext c)
        {
            c.Expect(TreasureRunMode.Active, "a Treasure Run");
            if (!TreasureRunMode.Active) yield break;
            CardManager cm = CardManager.instance;
            int shown = 0, draws = 0, buildings = 0;
            for (int i = 0; i < 15; i++)
            {
                int left = cm.availableCards.Count(u => CardRules.IsUnlock(u) && CardRules.IsDrawable(u));
                if (left == 0) break;
                cm.DrawCards(3);
                yield return null;
                if (!cm.drawingCards) { c.Info("the draw did not open"); break; }
                draws++;
                var unlocks = Enumerable.Range(0, 3).Where(k => LevelUpTreasureSlots.Get(k) == null && CardRules.IsUnlock(cm.cards[k])).ToList();
                if (unlocks.Count > 0) shown++;
                if (unlocks.Any(k => CardPool.TitleOf(cm.cards[k]).StartsWith("Building - "))) buildings++;
                LevelUpTreasureSlots.Clear();
                CardPanel.FinishPick(cm);
                yield return null;
            }
            c.Expect(draws >= 10 && shown == draws, $"every level-up shows an unlock as a card ({shown} of {draws} draws)");
            c.Info($"{buildings} of {draws} draws showed a building unlock");
        }
    }
}
