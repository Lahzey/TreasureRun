using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TreasureRun.UI
{
    /// <summary>
    /// Who gets a mouse click (every mode). Vanilla's UIManager raycasts every left click into the world and opens the
    /// first thing hit, even when the click was on screen UI (picking a level-up card also selected the tower behind it),
    /// and a chest or the Goblin Architect's blueprint lying by the castle lost the click to the castle's big click box.
    /// <list type="bullet">
    /// <item>a click on UI (screen or world-space popups) stays with the UI: no world click, and no building in build mode</item>
    /// <item>out of build mode, pickups (chests, blueprints) win over everything else under the cursor; otherwise the nearest hit, like vanilla</item>
    /// </list>
    /// The replacement of UIManager.Update runs last, after the prefixes that take the input for themselves (the merchant
    /// shop, the sacrifice, aiming a Firing Line), and steps aside while they do.
    /// </summary>
    [HarmonyPatch]
    internal static class ClickPriority
    {
        private static readonly AccessTools.FieldRef<UIManager, GameObject> CurrentUi = AccessTools.FieldRefAccess<UIManager, GameObject>("currentUI");
        private static readonly RaycastHit[] hits = new RaycastHit[32];

        /// <summary>The pointer is over UI that takes clicks (a raycast target of any canvas).</summary>
        public static bool PointerOverUi() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        /// <summary>Something else owns the clicks right now (their own UIManager prefixes handle Escape and closing).</summary>
        private static bool InputTaken =>
            Pois.MerchantShopUI.IsOpen || Pois.SacrificeUI.IsOpen || Ascensions.Phase2.FiringLineAim.Aiming != null;

        /// <summary>A pickup: clicks on it win.</summary>
        private static bool IsPickup(Collider c) =>
            c != null && (c.GetComponent<TreasureChest>() != null || c.GetComponent<Waves.BlueprintPickup>() != null);

        [HarmonyPrefix, HarmonyPatch(typeof(UIManager), "Update"), HarmonyPriority(Priority.Last)]
        private static bool UIManagerUpdate(UIManager __instance)
        {
            if (InputTaken) return false;
            GameObject current = CurrentUi(__instance);
            if (Input.GetKeyDown(KeyCode.Escape) && current != null) __instance.CloseUI(current);
            if (BuildingManager.instance != null && !BuildingManager.instance.buildMode && Input.GetMouseButtonDown(0))
            {
                if (CameraController.instance != null && CameraController.instance.firstPersonMode && !Input.GetKey(KeyCode.LeftShift)) return false;
                if (!PointerOverUi()) Click(__instance);
            }
            if (Input.GetMouseButtonDown(1)) __instance.CloseUI(CurrentUi(__instance));
            return false;
        }

        /// <summary>The world click: the nearest pickup under the cursor, else the nearest hit (vanilla).</summary>
        private static void Click(UIManager ui)
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            int n = Physics.RaycastNonAlloc(ray, hits, 2000f, ui.clickableMask, QueryTriggerInteraction.Collide);
            if (n == 0) return;
            var ordered = hits.Take(n).OrderBy(h => h.distance).ToList();
            RaycastHit chosen = ordered.FirstOrDefault(h => IsPickup(h.collider));
            if (chosen.collider == null) chosen = ordered[0];
            chosen.collider.GetComponent<IBuildable>()?.SpawnUI();
        }

        /// <summary>In build mode a click on UI (a build button, a card) builds nothing under it.</summary>
        [HarmonyPrefix, HarmonyPatch(typeof(BuildingManager), "Update"), HarmonyPriority(Priority.First)]
        private static bool BuildingManagerUpdate(BuildingManager __instance) =>
            !(__instance.buildMode && Input.GetMouseButtonDown(0) && PointerOverUi());
    }
}
