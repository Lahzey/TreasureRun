using System.Collections;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Debugging
{
    /// <summary>
    /// The speed button (UI/SpeedControl): it cycles 1× → 2× → 5× → 1×, and the chosen speed comes back after the pause
    /// menu (vanilla's UnPause sets 1). Leaves the game at 1×.
    /// </summary>
    internal sealed class SpeedControlScenario : Scenario
    {
        public override string Name => "speed";
        public override string Description => "Speed button: cycles 1x, 2x, 5x and keeps the speed through the pause menu.";

        public override IEnumerator Run(ScenarioContext c)
        {
            float scale0 = Time.timeScale;
            SpeedControl.Set(1f);
            SpeedControl.Cycle();
            c.ExpectNear(Time.timeScale, 2f, 0.001f, "one press: 2x");
            SpeedControl.Cycle();
            c.ExpectNear(Time.timeScale, 5f, 0.001f, "two presses: 5x");
            PauseMenu.instance.Pause();
            c.ExpectNear(Time.timeScale, 0f, 0.001f, "the pause menu stops the game");
            PauseMenu.instance.UnPause();
            c.ExpectNear(Time.timeScale, 5f, 0.001f, "closing the pause menu goes back to 5x, not vanilla's 1x");
            yield return null;
            SpeedControl.Cycle();
            c.ExpectNear(Time.timeScale, 1f, 0.001f, "a third press: back to 1x");
            c.Expect(GameObject.Find("TR_SpeedControl") != null, "the button is on screen");
            SpeedControl.Set(1f);
            Time.timeScale = scale0;
        }
    }
}
