using TreasureRun.Core;
using TreasureRun.Waves;
using UnityEngine;
using UnityEngine.UI;

namespace TreasureRun.UI
{
    /// <summary>
    /// The wave announcement (docs/custom-waves-plan.md §4.5): between waves it shows the next wave, with a key round's
    /// name and warning, its boss and mini-boss and every group (count, monster, what is special); during a wave the
    /// running one. A framed panel in the game's style at the top left, under the vanilla level and score. Created per
    /// GameScene during a Treasure Run with custom waves.
    /// </summary>
    internal static class WavePanel
    {
        private const float Width = 330f, PadX = 14f, PadTop = 10f, PadBottom = 12f;

        private static GameObject root;
        private static RectTransform panel;
        private static Text text;

        public static void Create(CardManager cm)
        {
            Destroy();
            if (!ModConfig.CustomWaves.Value) return;
            // A development aid for now (docs/custom-waves-plan.md §9): the waves are meant to be learned, like BTD6's.
            if (!ModConfig.WavePreview.Value) return;
            Font font = cm.titles[0].font;
            Image cardBg = cm.titles[0].transform.parent.GetComponent<Image>();

            root = new GameObject("TR_WavePanel");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 39;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            panel = MenuKit.Rect("Panel", root.transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(12f, -120f);
            var bg = panel.gameObject.AddComponent<Image>();
            bg.sprite = cardBg != null ? cardBg.sprite : null;
            bg.type = bg.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = 5f;
            bg.color = new Color(1f, 1f, 1f, 0.92f);
            bg.raycastTarget = false;
            panel.sizeDelta = new Vector2(Width, 100f);

            var tr = MenuKit.Rect("Text", panel);
            MenuKit.Stretch(tr, PadX, PadX, PadBottom, PadTop);
            text = tr.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = 17;
            text.color = new Color(0.2f, 0.2f, 0.2f);
            text.alignment = TextAnchor.UpperLeft;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;

            root.AddComponent<Watcher>();
        }

        public static void Destroy()
        {
            if (root != null) Object.Destroy(root);
            root = null;
        }

        /// <summary>The panel's text now (scenarios check it).</summary>
        public static string Text => text != null && root != null && root.activeSelf && panel.gameObject.activeSelf ? text.text : null;

        private static void Refresh()
        {
            if (text == null) return;
            SpawnManager sm = SpawnManager.instance;
            bool fighting = sm.combat;
            ResolvedWave r = CustomWaves.Resolve(fighting ? sm.level : sm.level + 1);
            panel.gameObject.SetActive(r != null);
            if (r == null) return;
            text.text = CustomWaves.Describe(r, next: !fighting);
            // Sized to the text (wrapped at the panel's width), measured directly: layout fitting left a gap.
            TextGenerationSettings settings = text.GetGenerationSettings(new Vector2(Width - 2 * PadX, 0f));
            float h = text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text, settings) / text.pixelsPerUnit;
            panel.sizeDelta = new Vector2(Width, Mathf.Ceil(h) + PadTop + PadBottom);
        }

        /// <summary>Rebuilds the text when the wave, the fight state or the castle's count multiplier changes.</summary>
        private sealed class Watcher : MonoBehaviour
        {
            private int level = -1;
            private bool combat;
            private float multiplier = -1f;

            private void Update()
            {
                SpawnManager sm = SpawnManager.instance;
                if (sm == null) return;
                float m = CustomWaves.CountMultiplier(sm.level + 1);
                if (sm.level == level && sm.combat == combat && m == multiplier) return;
                level = sm.level; combat = sm.combat; multiplier = m;
                Refresh();
            }
        }
    }
}
