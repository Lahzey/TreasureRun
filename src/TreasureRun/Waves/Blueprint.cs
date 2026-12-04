using System.Collections.Generic;
using System.Linq;
using TreasureRun.Cards;
using TreasureRun.Core;
using TreasureRun.UI;
using UnityEngine;

namespace TreasureRun.Waves
{
    /// <summary>
    /// The Goblin Architect's blueprint lying where it fell: clicked like a chest, it opens a card choice of tower and
    /// building unlocks only (as many as a level-up shows). With every tower already unlocked it says so and is used up.
    /// </summary>
    internal sealed class BlueprintPickup : MonoBehaviour, IBuildable
    {
        public static readonly HashSet<BlueprintPickup> All = new HashSet<BlueprintPickup>();

        /// <summary>Makes the landed blueprint clickable (the chest's layer, a box round it).</summary>
        public static BlueprintPickup Become(GameObject go)
        {
            GameObject prefab = SpawnManager.instance != null ? SpawnManager.instance.treasureChest : null;
            go.layer = prefab != null ? prefab.layer : 9;
            go.name = "TR_Blueprint";
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.8f, 0.5f, 0.8f);
            box.center = new Vector3(0f, 0.2f, 0f);
            var b = go.AddComponent<BlueprintPickup>();
            All.Add(b);
            return b;
        }

        private void OnDestroy() => All.Remove(this);

        public void SpawnUI()
        {
            if (BlueprintOffer.Open(transform.position)) Destroy(gameObject);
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
