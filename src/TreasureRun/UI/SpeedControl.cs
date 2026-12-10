using HarmonyLib;
using TreasureRun.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TreasureRun.UI
{
    /// <summary>
    /// Game speed (fourth playtest: a full run took over an hour): a button at the bottom right cycles 1× → 2× → 5×, and
    /// the hotkey (setting General.SpeedKey, F) does the same. Works in every mode. The choice survives the pause menu
    /// (vanilla's UnPause sets the time scale back to 1) and is reset to 1× in every new game. Code that sets the time
    /// scale itself (the dev console's <c>speed</c>, the bot, scenarios) is left alone: the button shows the actual speed.
    /// </summary>
    [HarmonyPatch]
    internal static class SpeedControl
    {
        /// <summary>The button in the bottom right corner (reference pixels, 1920 x 1080): its margin to the edges and size.</summary>
        public const float Margin = 24f, Width = 84f, Height = 48f;
        /// <summary>Screen height the button takes from the bottom (the treasure list stops above it), 0 when it is off.</summary>
        public static float ReservedBottom => ModConfig.SpeedButton.Value ? Margin + Height : 0f;

        public static readonly float[] Levels = { 1f, 2f, 5f };

        /// <summary>The speed the player chose.</summary>
        public static float Chosen { get; private set; } = 1f;

        private static GameObject root;
        private static Text label;

        /// <summary>Next level (wraps round to 1×).</summary>
        public static void Cycle()
        {
            int i = System.Array.IndexOf(Levels, Chosen);
            Set(Levels[(i + 1) % Levels.Length]);
        }

        public static void Set(float speed)
        {
            Chosen = speed;
            bool paused = PauseMenu.instance != null && PauseMenu.instance.paused;
            if (!paused && Time.timeScale > 0f) Time.timeScale = speed;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(PauseMenu), nameof(PauseMenu.UnPause))]
        private static void UnPausePostfix()
        {
            if (Chosen != 1f) Time.timeScale = Chosen;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(CardManager), nameof(CardManager.Start))]
        private static void CardManagerStartPostfix(CardManager __instance)
        {
            Chosen = 1f;
            Create(__instance);
        }

        private static void Create(CardManager cm)
        {
            if (root != null) Object.Destroy(root);
            if (!ModConfig.SpeedButton.Value) return;
            Font font = cm.titles[0].font;
            Image cardBg = cm.titles[0].transform.parent.GetComponent<Image>();

            root = new GameObject("TR_SpeedControl");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 38;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            RectTransform button = MenuKit.Rect("Button", root.transform);
            button.anchorMin = button.anchorMax = button.pivot = new Vector2(1f, 0f);
            button.anchoredPosition = new Vector2(-Margin, Margin);
            button.sizeDelta = new Vector2(Width, Height);
            var bg = button.gameObject.AddComponent<Image>();
            bg.sprite = cardBg != null ? cardBg.sprite : null;
            bg.type = bg.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = 5f;
            bg.color = new Color(1f, 1f, 1f, 0.92f);
            var b = button.gameObject.AddComponent<Button>();
            b.onClick.AddListener(Cycle);

            RectTransform tr = MenuKit.Rect("Label", button);
            MenuKit.Stretch(tr);
            label = tr.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = 24;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.2f, 0.2f, 0.2f);
            label.raycastTarget = false;

            root.AddComponent<Watcher>();
        }

        private sealed class Watcher : MonoBehaviour
        {
            private float shown = -1f;

            private void Update()
            {
                if (Input.GetKeyDown(ModConfig.SpeedKey.Value) && !DevConsole.IsOpen) Cycle();
                bool paused = PauseMenu.instance != null && PauseMenu.instance.paused;
                // The actual speed (the console, the bot and scenarios may set their own); paused shows the chosen one.
                float s = paused || Time.timeScale <= 0f ? Chosen : Time.timeScale;
                if (Mathf.Abs(s - shown) < 0.001f || label == null) return;
                shown = s;
                label.text = (s >= 1f ? s.ToString("0.#") : s.ToString("0.##")) + "×";
                label.color = s > 1.01f ? new Color(0.75f, 0.35f, 0.05f) : new Color(0.2f, 0.2f, 0.2f);
            }
        }
    }
}
