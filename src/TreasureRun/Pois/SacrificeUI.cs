using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TreasureRun.Core;
using TreasureRun.Treasures;
using TreasureRun.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TreasureRun.Pois
{
    /// <summary>
    /// The Blood Ritual's sacrifice window (docs/poi-plan.md §10): every owned treasure in a scrolling list, with tabs by
    /// rarity (each with its count). Treasures that can't be given up (ascensions, one-time effects: the rules of
    /// selling) are dimmed with the reason. A click picks one; the button gives it up after a second click. Screen-space
    /// uGUI built in code, 1920 x 1080 reference units; while it is open the map gets no clicks.
    /// </summary>
    public static class SacrificeUI
    {
        private static GameObject root;
        private static View view;

        public static bool IsOpen => root != null;
        public static BloodRitual Current { get; private set; }

        public static void Open(BloodRitual ritual)
        {
            if (ritual == null) return;
            Close();
            UIManager.instance?.SetNewUI(null);
            Current = ritual;
            root = new GameObject("TR_SacrificeWindow");
            UnityEngine.Object.DontDestroyOnLoad(root);
            view = root.AddComponent<View>();
            view.Build();
            if (CameraController.instance != null) CameraController.instance.enabled = false;
            SFXManager.instance?.ButtonClick();
        }

        public static void Close()
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
            view = null;
            Current = null;
            if (CameraController.instance != null && !MerchantShopUI.IsOpen) CameraController.instance.enabled = true;
        }

        /// <summary>Scenarios: picks a treasure by id (true if it is listed and can be given up).</summary>
        internal static bool Select(string id) => view != null && view.Select(id);
        /// <summary>Scenarios: presses the sacrifice button (twice to give it up).</summary>
        internal static void Press() => view?.Press();
        /// <summary>Scenarios: switches the tab (-1: all, else a rarity).</summary>
        internal static void Tab(int rarity) => view?.SetTab(rarity);
        /// <summary>Scenarios: the rows listed in the current tab (ids).</summary>
        internal static List<string> Listed() => view != null ? view.Listed() : new List<string>();

        [HarmonyPatch(typeof(UIManager), "Update")]
        internal static class UIManagerPatch
        {
            [HarmonyPrefix]
            private static bool Prefix()
            {
                if (!IsOpen) return true;
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)) Close();
                return false;
            }
        }

        private static readonly Color Backdrop = new Color(0.04f, 0f, 0.01f, 0.6f), Border = new Color(0.6f, 0.07f, 0.11f), Panel = new Color(0.11f, 0.04f, 0.05f),
                                      Card = new Color(0.18f, 0.07f, 0.08f), CardHover = new Color(0.26f, 0.1f, 0.11f), CardPicked = new Color(0.42f, 0.08f, 0.11f),
                                      Text = new Color(0.95f, 0.88f, 0.86f), Muted = new Color(0.7f, 0.58f, 0.57f), Title = new Color(1f, 0.42f, 0.4f),
                                      Button = new Color(0.72f, 0.1f, 0.14f), ButtonText = new Color(1f, 0.93f, 0.9f), Disabled = new Color(0.3f, 0.16f, 0.17f);

        private sealed class Row
        {
            public TreasureDef Def;
            public int Count;
            public string Why;
            public Image Fill;
        }

        private sealed class View : MonoBehaviour
        {
            private const float W = 980f, H = 700f;
            private Font font;
            private RectTransform list;
            private Text hint, buttonLabel;
            private Image buttonImage;
            private Button button;
            private readonly List<Row> rows = new List<Row>();
            private readonly List<(int rarity, Image fill, Text label)> tabs = new List<(int, Image, Text)>();
            private int tab = -1;
            private TreasureDef picked;
            private float confirmUntil;

            public void Build()
            {
                font = UiFont();
                var canvas = gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 60;
                var scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                gameObject.AddComponent<GraphicRaycaster>();

                RectTransform backdrop = MenuKit.Rect("Backdrop", transform);
                MenuKit.Stretch(backdrop);
                backdrop.gameObject.AddComponent<Image>().color = Backdrop;
                backdrop.gameObject.AddComponent<Button>().onClick.AddListener(Close);

                RectTransform panel = MenuKit.Rect("Panel", transform);
                panel.sizeDelta = new Vector2(W, H);
                Frame(panel, Border, Panel, 6f);
                panel.gameObject.AddComponent<Image>().color = Color.clear;

                Label(Place(MenuKit.Rect("Title", panel), 0f, 1f, 1f, 1f, 32f, -78f, -100f, -22f), "Sacrifice a treasure", 38, Title, TextAnchor.MiddleLeft, FontStyle.Bold);
                Label(Place(MenuKit.Rect("Subtitle", panel), 0f, 1f, 1f, 1f, 34f, -112f, -40f, -76f),
                      "The ritual takes one treasure for good: its effect is lost. Ascensions and one-time treasures can't be given.", 19, Muted, TextAnchor.MiddleLeft);

                RectTransform close = Place(MenuKit.Rect("Close", panel), 1f, 1f, 1f, 1f, -78f, -76f, -26f, -24f);
                Frame(close, Border, Card, 3f);
                var hit = close.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                var closeButton = close.gameObject.AddComponent<Button>();
                closeButton.targetGraphic = hit;
                closeButton.onClick.AddListener(Close);
                Label(close, "X", 26, Text, TextAnchor.MiddleCenter, FontStyle.Bold);

                Tabs(panel);
                List(panel);

                RectTransform hintRt = Place(MenuKit.Rect("Hint", panel), 0f, 0f, 1f, 0f, 32f, 24f, -330f, 92f);
                hint = Label(hintRt, "", 18, Muted, TextAnchor.MiddleLeft);
                RectTransform btn = Place(MenuKit.Rect("Sacrifice", panel), 1f, 0f, 1f, 0f, -312f, 28f, -30f, 88f);
                buttonImage = Rounded(btn, Disabled);
                button = btn.gameObject.AddComponent<Button>();
                button.targetGraphic = buttonImage;
                button.onClick.AddListener(Press);
                buttonLabel = Label(btn, "", 21, ButtonText, TextAnchor.MiddleCenter, FontStyle.Bold);
                Fill();
                UpdateButton();
            }

            private void Tabs(RectTransform panel)
            {
                RectTransform row = Place(MenuKit.Rect("Tabs", panel), 0f, 1f, 1f, 1f, 30f, -172f, -30f, -124f);
                HorizontalLayoutGroup h = MenuKit.Horizontal(row.gameObject, 8f, TextAnchor.MiddleLeft, expandWidth: true);
                h.childForceExpandHeight = true;
                var owned = Owned();
                AddTab(row, -1, "All", owned.Sum(o => o.count), Text);
                for (int r = 0; r < RarityInfo.Count; r++)
                {
                    var rarity = (Rarity)r;
                    AddTab(row, r, rarity.ToString(), owned.Where(o => o.def.Rarity == rarity).Sum(o => o.count), RarityInfo.IconColor(rarity));
                }
            }

            private void AddTab(RectTransform row, int rarity, string name, int count, Color color)
            {
                RectTransform t = MenuKit.Rect("Tab" + name, row);
                Image fill = Rounded(t, Card);
                var b = t.gameObject.AddComponent<Button>();
                b.targetGraphic = fill;
                b.onClick.AddListener(() => SetTab(rarity));
                Text label = Label(t, $"{name} <color={RarityInfo.Hex(Muted)}>{count}</color>", 18, count > 0 ? color : Color.Lerp(color, Panel, 0.55f),
                                   TextAnchor.MiddleCenter, FontStyle.Bold);
                tabs.Add((rarity, fill, label));
            }

            private void List(RectTransform panel)
            {
                RectTransform frame = Place(MenuKit.Rect("ListFrame", panel), 0f, 0f, 1f, 1f, 30f, 104f, -30f, -182f);
                Frame(frame, Color.Lerp(Border, Panel, 0.5f), Color.Lerp(Panel, Card, 0.4f), 2f);
                RectTransform viewport = MenuKit.Rect("Viewport", frame);
                MenuKit.Stretch(viewport, 8f, 8f, 6f, 6f);
                viewport.gameObject.AddComponent<RectMask2D>();
                viewport.gameObject.AddComponent<Image>().color = Color.clear;
                list = MenuKit.Rect("Content", viewport);
                list.anchorMin = new Vector2(0f, 1f);
                list.anchorMax = new Vector2(1f, 1f);
                list.pivot = new Vector2(0.5f, 1f);
                list.sizeDelta = Vector2.zero;
                var grid = list.gameObject.AddComponent<GridLayoutGroup>();
                grid.cellSize = new Vector2(448f, 50f);
                grid.spacing = new Vector2(8f, 6f);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 2;
                grid.padding = new RectOffset(2, 2, 2, 2);
                MenuKit.FitContent(list.gameObject, false, true);
                var sr = frame.gameObject.AddComponent<ScrollRect>();
                sr.viewport = viewport;
                sr.content = list;
                sr.horizontal = false;
                sr.movementType = ScrollRect.MovementType.Clamped;
                sr.scrollSensitivity = 30f;
            }

            private static List<(TreasureDef def, int count)> Owned() =>
                TreasureRunMode.Run == null ? new List<(TreasureDef, int)>()
                : TreasureRunMode.Run.OwnedTreasures.GroupBy(id => id).Select(g => (def: TreasureRegistry.Get(g.Key), count: g.Count()))
                    .Where(x => x.def != null).ToList();

            /// <summary>Lists the current tab: those that can be given first, then by rarity (rarest last) and name.</summary>
            private void Fill()
            {
                foreach (Transform child in list) Destroy(child.gameObject);
                rows.Clear();
                var shown = Owned().Where(o => tab < 0 || (int)o.def.Rarity == tab)
                                   .OrderBy(o => BloodRitual.WhyNot(o.def) != null).ThenBy(o => o.def.Rarity).ThenBy(o => o.def.Name).ToList();
                if (shown.Count == 0)
                    Label(MenuKit.Rect("None", list), tab < 0 ? "You have no treasures." : "No treasures of this rarity.", 18, Muted, TextAnchor.MiddleLeft);
                foreach (var (def, count) in shown) AddRow(def, count);
                foreach (var (rarity, fill, _) in tabs) fill.color = rarity == tab ? CardPicked : Card;
                if (picked != null && shown.All(o => o.def != picked)) { picked = null; confirmUntil = 0f; }
                UpdateRows();
            }

            private void AddRow(TreasureDef def, int count)
            {
                RectTransform rt = MenuKit.Rect(def.Id, list);
                string why = BloodRitual.WhyNot(def);
                Image fill = Rounded(rt, Card);
                var row = new Row { Def = def, Count = count, Why = why, Fill = fill };
                rows.Add(row);
                if (why != null) rt.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
                var b = rt.gameObject.AddComponent<Button>();
                b.targetGraphic = fill;
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => Pick(row));
                var hover = rt.gameObject.AddComponent<Hover>();
                hover.Enter = () => { hint.text = Describe(row); if (row.Def != picked) fill.color = CardHover; };
                hover.Exit = () => { hint.text = picked != null ? Describe(rows.FirstOrDefault(x => x.Def == picked)) : ""; UpdateRows(); };

                RectTransform iconRt = Place(MenuKit.Rect("Icon", rt), 0f, 0.5f, 0f, 0.5f, 10f, -15f, 40f, 15f);
                var icon = iconRt.gameObject.AddComponent<Image>();
                icon.sprite = TreasureIcons.Gem;
                icon.color = RarityInfo.IconColor(def.Rarity);
                icon.raycastTarget = false;
                Text name = Label(Place(MenuKit.Rect("Name", rt), 0f, 0f, 1f, 1f, 50f, 0f, -110f, 0f),
                                  def.Name + (count > 1 ? $" <color={RarityInfo.Hex(Muted)}>x{count}</color>" : ""), 19, RarityInfo.IconColor(def.Rarity),
                                  TextAnchor.MiddleLeft, FontStyle.Bold);
                name.resizeTextForBestFit = true; name.resizeTextMinSize = 12; name.resizeTextMaxSize = 19;
                Label(Place(MenuKit.Rect("Tag", rt), 1f, 0f, 1f, 1f, -108f, 0f, -10f, 0f), why != null ? "can't give" : def.Rarity.ToString(), 15, Muted, TextAnchor.MiddleRight);
            }

            private static string Describe(Row r)
            {
                if (r == null) return "";
                return r.Why != null ? $"<b>{r.Def.Name}</b> can't be given: {r.Why}" : $"<b>{r.Def.Name}</b> ({r.Def.Rarity}): {r.Def.Description}";
            }

            private void Pick(Row row)
            {
                if (row.Why != null) { hint.text = Describe(row); return; }
                picked = row.Def;
                confirmUntil = 0f;
                hint.text = Describe(row);
                SFXManager.instance?.ButtonClick();
                UpdateRows();
                UpdateButton();
            }

            public bool Select(string id)
            {
                Row row = rows.FirstOrDefault(r => r.Def.Id == id);
                if (row == null || row.Why != null) return false;
                Pick(row);
                return true;
            }

            public List<string> Listed() => rows.Select(r => r.Def.Id).ToList();

            public void SetTab(int rarity)
            {
                tab = rarity;
                Fill();
                UpdateButton();
            }

            private void UpdateRows()
            {
                foreach (Row r in rows) if (r.Fill != null) r.Fill.color = r.Def == picked ? CardPicked : Card;
            }

            public void Press()
            {
                if (picked == null || Current == null) return;
                if (Time.unscaledTime > confirmUntil)
                {
                    confirmUntil = Time.unscaledTime + 4f;
                    SFXManager.instance?.ButtonClick();
                    UpdateButton();
                    return;
                }
                BloodRitual ritual = Current;
                TreasureDef def = picked;
                Close();
                if (!ritual.Sacrifice(def)) GameHelpers.FloatingText(ritual.Slot + Vector3.up * 1.6f, "It can't be given", "Grey", 1f, 0.8f);
            }

            private void UpdateButton()
            {
                if (button == null) return;
                bool can = picked != null;
                bool confirming = can && Time.unscaledTime <= confirmUntil;
                button.interactable = can;
                buttonImage.color = !can ? Disabled : confirming ? Title : Button;
                buttonLabel.text = !can ? "Pick a treasure" : confirming ? "Sure? It's gone for good" : $"Sacrifice {picked.Name}";
                buttonLabel.resizeTextForBestFit = true;
                buttonLabel.resizeTextMinSize = 12;
                buttonLabel.resizeTextMaxSize = 21;
            }

            private void Update()
            {
                if (Current == null || Current.Step != RitualStep.Sacrifice) { Close(); return; }
                if (confirmUntil > 0f && Time.unscaledTime > confirmUntil) { confirmUntil = 0f; UpdateButton(); }
            }

            // ----- widgets

            private static RectTransform Place(RectTransform rt, float minX, float minY, float maxX, float maxY, float left, float bottom, float right, float top)
            {
                rt.anchorMin = new Vector2(minX, minY);
                rt.anchorMax = new Vector2(maxX, maxY);
                rt.offsetMin = new Vector2(left, bottom);
                rt.offsetMax = new Vector2(right, top);
                return rt;
            }

            private Text Label(RectTransform parent, string text, int size, Color color, TextAnchor align, FontStyle style = FontStyle.Normal)
            {
                RectTransform rt = MenuKit.Rect("Text", parent);
                MenuKit.Stretch(rt);
                var t = rt.gameObject.AddComponent<Text>();
                t.font = font;
                t.fontSize = size;
                t.fontStyle = style;
                t.alignment = align;
                t.color = color;
                t.supportRichText = true;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.raycastTarget = false;
                t.text = text;
                return t;
            }

            private static Image Rounded(RectTransform rt, Color color)
            {
                Image img = rt.gameObject.GetComponent<Image>() ?? rt.gameObject.AddComponent<Image>();
                img.sprite = ShopTextures.Round;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.4f;
                img.color = color;
                return img;
            }

            private static void Frame(RectTransform rt, Color border, Color fill, float width)
            {
                RectTransform b = MenuKit.Rect("Border", rt);
                MenuKit.Stretch(b);
                Rounded(b, border).raycastTarget = false;
                RectTransform f = MenuKit.Rect("Fill", rt);
                MenuKit.Stretch(f, width, width, width, width);
                Rounded(f, fill).raycastTarget = false;
                b.SetAsFirstSibling();
                f.SetSiblingIndex(1);
            }

            private static Font UiFont()
            {
                CardManager cm = CardManager.instance;
                if (cm != null && cm.titles != null && cm.titles.Length > 0 && cm.titles[0] != null) return cm.titles[0].font;
                return Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
        }

        private sealed class Hover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public Action Enter, Exit;
            public void OnPointerEnter(PointerEventData e) => Enter?.Invoke();
            public void OnPointerExit(PointerEventData e) => Exit?.Invoke();
        }
    }
}
