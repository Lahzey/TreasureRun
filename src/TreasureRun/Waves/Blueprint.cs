using System.Collections.Generic;
using System.Linq;
using TreasureRun.Cards;
using TreasureRun.Core;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Waves
{
    /// <summary>
    /// The Goblin Architect's blueprint lying where it fell. It sparkles like a chest (the chest's own particles) and,
    /// clicked, shows the chest's popup ("Goblin Blueprint", Open); opening it gives a card choice of tower and building
    /// unlocks only (as many as a level-up shows). With every tower already unlocked it says so and is used up. Clicks
    /// on it win over the castle and towers behind it (UI/ClickPriority).
    /// </summary>
    internal sealed class BlueprintPickup : MonoBehaviour, IBuildable
    {
        public static readonly HashSet<BlueprintPickup> All = new HashSet<BlueprintPickup>();
        public const string Title = "Goblin Blueprint", Subtitle = "Unlock a tower or building!";

        private static readonly HarmonyLib.AccessTools.FieldRef<TreasureChest, GameObject> ChestUi =
            HarmonyLib.AccessTools.FieldRefAccess<TreasureChest, GameObject>("uiObject");

        /// <summary>Makes the landed blueprint clickable (the chest's layer, a box round it) and gives it the chest's sparkles.</summary>
        public static BlueprintPickup Become(GameObject go)
        {
            GameObject prefab = SpawnManager.instance != null ? SpawnManager.instance.treasureChest : null;
            go.layer = prefab != null ? prefab.layer : 9;
            go.name = "TR_Blueprint";
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.8f, 0.5f, 0.8f);
            box.center = new Vector3(0f, 0.2f, 0f);
            Transform fx = prefab != null ? prefab.transform.Find("LevelupFX") : null;
            if (fx != null)
            {
                GameObject sparkles = Instantiate(fx.gameObject, go.transform, false);
                sparkles.name = "TR_BlueprintSparkles";
                sparkles.transform.localPosition = fx.localPosition;
            }
            var b = go.AddComponent<BlueprintPickup>();
            All.Add(b);
            return b;
        }

        private void OnDestroy() => All.Remove(this);

        /// <summary>A click: the chest's popup, titled for the blueprint (its Open calls <see cref="OpenFrom"/>).</summary>
        public void SpawnUI()
        {
            TreasureChest chest = SpawnManager.instance != null && SpawnManager.instance.treasureChest != null
                ? SpawnManager.instance.treasureChest.GetComponent<TreasureChest>() : null;
            GameObject uiPrefab = chest != null ? ChestUi(chest) : null;
            if (uiPrefab == null) { Use(); return; }
            GameObject ui = Instantiate(uiPrefab, transform.position, Quaternion.identity);
            ui.GetComponent<TreasureUI>().myChest = gameObject;
            foreach (UnityEngine.UI.Text t in ui.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                if (t.text == "Treasure Chest") t.text = Title;
                else if (t.text == "Treasure!") t.text = Subtitle;
            }
        }

        /// <summary>The popup's Open (CardAndChestPatches): the choice, then the blueprint is gone; else the popup closes.</summary>
        internal void OpenFrom(TreasureUI ui)
        {
            if (BlueprintOffer.Open(transform.position)) ui.Die();
            else UIManager.instance.CloseUI(ui.gameObject);
        }

        /// <summary>Opens the choice straight away (the bot, the agent); used up if it opened.</summary>
        public bool Use()
        {
            bool used = BlueprintOffer.Open(transform.position);
            if (used) Destroy(gameObject);
            return used;
        }

        public void Demolish() { }
        public void SetStats() { }
    }

    /// <summary>The blueprint's choice: a vanilla card draw from the unlock cards only, no treasure slots.</summary>
    internal static class BlueprintOffer
    {
        /// <summary>A blueprint's draw is being set up (the level-up treasure slots stay out of it).</summary>
        public static bool Drawing { get; private set; }

        /// <summary>Unlock cards that could be offered now.</summary>
        public static List<UpgradeCard> Unlocks(CardManager cm) =>
            cm == null ? new List<UpgradeCard>() : cm.availableCards.Where(c => CardRules.IsUnlock(c) && CardRules.IsDrawable(c) && !CardRules.IsBanned(c)).ToList();

        /// <summary>Opens the choice; false if it can't now (another choice is open: the blueprint stays).</summary>
        public static bool Open(Vector3 at)
        {
            CardManager cm = CardManager.instance;
            if (cm == null) return false;
            if (cm.drawingCards || TreasureOfferUI.IsShowing)
            {
                GameHelpers.FloatingText(at + Vector3.up * 0.8f, "Finish the current choice first", "Grey", 0.8f, 1f);
                return false;
            }
            List<UpgradeCard> unlocks = Unlocks(cm);
            SFXManager.instance?.PlaySound(Sound.CritBig, at);
            if (unlocks.Count == 0)
            {
                GameHelpers.FloatingText(at + Vector3.up * 0.8f, "Every tower is already unlocked", "Yellow", 1f, 1.6f);
                Plugin.Log.LogInfo("Blueprint: nothing left to unlock.");
                return true;
            }
            List<UpgradeCard> pool = cm.availableCards;
            cm.availableCards = unlocks;
            Drawing = true;
            try
            {
                Plugin.Log.LogInfo($"Blueprint: {unlocks.Count} unlocks to choose from.");
                cm.DrawCards(Mathf.Min(Mathf.Max(1, cm.baseCardDraw), unlocks.Count));
            }
            finally
            {
                cm.availableCards = pool;
                Drawing = false;
            }
            return true;
        }
    }
}
