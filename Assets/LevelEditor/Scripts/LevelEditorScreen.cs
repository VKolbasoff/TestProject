using System.Collections.Generic;
using System.Text.RegularExpressions;
using AstraBricks.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AstraBricks.LevelEditor
{
    /// <summary>
    /// Level editor, part one: level pools with drag-and-drop.
    /// The scene holds only the canvas, this screen builds everything from GameConfig at runtime:
    /// five pools of level cards (four campaign blocks of twenty slots and the spare pool five),
    /// a vertical scrollbar on the right side, and drag-and-drop that moves a level onto a slot.
    /// Dropping a level on a slot replaces the level there: the displaced level lands at the end of
    /// pool five. Dragging from a campaign slot leaves its old slot empty.
    /// Every change is written to GameConfig.asset right away.
    /// </summary>
    public class LevelEditorScreen : MonoBehaviour
    {
        [Tooltip("Game parameters asset: the campaign list and the spare pool are edited in place.")]
        public GameConfig config;

        [Tooltip("Background picture behind the level list (square nebula texture, cropped to the screen aspect).")]
        public Texture2D backgroundTexture;

        [Tooltip("Font of the labels and digits.")]
        public TMP_FontAsset font;

        [Tooltip("Rounded 9-slice sprite used for card frames, badges and the scrollbar.")]
        public Sprite frameSprite;

        [Header("Layout, reference pixels (1080 x 2400)")]
        [Tooltip("Cards in a row of a pool.")]
        public int columnsPerPool = 5;

        [Tooltip("Margin from the screen edges to the cards.")]
        public float sideMargin = 16f;

        [Tooltip("Gap between cards inside a pool.")]
        public float cardGap = 10f;

        [Tooltip("Gap between two pools.")]
        public float poolGap = 40f;

        [Tooltip("Height of the pool title row.")]
        public float poolHeaderHeight = 52f;

        [Tooltip("Height of the name and brick count row under the field preview.")]
        public float infoHeight = 38f;

        [Tooltip("Height of the top title bar.")]
        public float headerHeight = 96f;

        [Tooltip("Width of the scrollbar on the right side.")]
        public float scrollBarWidth = 36f;

        [Tooltip("Gap between the scrollbar and the screen edge / the cards.")]
        public float scrollBarInset = 6f;

        [Tooltip("Padding of the field preview inside a card.")]
        public float previewInset = 4f;

        [Header("Pointer")]
        [Tooltip("Pointer travel in screen pixels before a press turns into a drag.")]
        public float dragThreshold = 14f;

        [Tooltip("Scroll jump per mouse wheel notch, reference pixels.")]
        public float wheelStep = 180f;

        [Tooltip("While a card is dragged, the list scrolls when the pointer is closer than this to the top or bottom edge (reference pixels).")]
        public float dragScrollEdge = 110f;

        [Tooltip("Auto-scroll speed at full depth, reference pixels per second.")]
        public float dragScrollSpeed = 1400f;

        [Tooltip("Padding around the slot number badge that still counts as a tap on the number (opens the brick editor), reference pixels.")]
        public float slotTapPadding = 14f;

        [Header("Colours")]
        public Color backgroundTint = new Color(0.55f, 0.58f, 0.72f, 1f);
        public Color cardColor = new Color(1f, 1f, 1f, 0.10f);
        public Color cardTargetColor = new Color(0.45f, 0.80f, 1f, 0.34f);
        public Color cardSourceColor = new Color(1f, 1f, 1f, 0.04f);
        public Color emptySlotColor = new Color(1f, 0.42f, 0.36f, 0.12f);
        public Color previewColor = new Color(0.035f, 0.045f, 0.12f, 1f);
        public Color ghostColor = new Color(0.30f, 0.52f, 0.85f, 0.80f);
        public Color badgeColor = new Color(0f, 0f, 0f, 0.55f);

        /// <summary>One level card: field preview, slot number, difficulty digit and name.</summary>
        class Card
        {
            public RectTransform root;
            public Image frame;
            public RectTransform preview;
            public Image slotBadge;
            public TextMeshProUGUI slotLabel;
            public Image difficultyBadge;
            public TextMeshProUGUI difficultyLabel;
            public TextMeshProUGUI nameLabel;
            public TextMeshProUGUI bricksLabel;
            public TextMeshProUGUI emptyLabel;
            public int pool;    // 0..3 campaign blocks, 4 = spare pool five
            public int index;   // slot inside the pool
            public TextAsset asset;
        }

        static readonly Regex DifficultyRx = new Regex(@";[^\n]*\bdifficulty\s*[=:]?\s*(\d+)", RegexOptions.IgnoreCase);

        Canvas canvas;
        RectTransform canvasRt;
        RectTransform content;
        RectTransform viewport;
        RectTransform scrollArea;
        RectTransform track;
        RectTransform handle;

        readonly List<Card> cards = new List<Card>();
        readonly RectTransform[] poolRoots = new RectTransform[Campaign.Blocks + 1];

        float contentHeight;
        float scrollOffset;
        float cardWidth;
        float previewWidth;
        float previewHeight;
        float cardHeight;
        float pxPerUnit;
        float cellHeight;

        // Pointer state.
        int pressedCard = -1;
        Vector2 pressScreen;
        bool dragging;
        Card dragSource;
        Card hoverCard;
        RectTransform ghost;
        bool scrollDrag;
        float scrollDragStartOffset;
        Vector2 scrollDragStartScreen;
        bool listDrag;
        float listDragStartOffset;
        Vector2 listDragStartScreen;

        BrickEditorPanel brickEditor;
        Card editingCard;

        void Start()
        {
            if (config == null)
            {
                Debug.LogError("[level-editor] GameConfig is not assigned on LevelEditorScreen.");
                enabled = false;
                return;
            }

            canvas = GetComponent<Canvas>();
            canvasRt = (RectTransform)transform;

            MeasureCards();
            BuildBackground();
            BuildHeader();
            BuildScroll();

            for (int p = 0; p <= Campaign.Blocks; p++) RebuildPool(p);
            LayoutPools();

            brickEditor = new BrickEditorPanel
            {
                config = config,
                font = font,
                frameSprite = frameSprite,
                canvas = canvas,
                canvasRt = canvasRt,
                closed = OnBrickEditorClosed
            };
            brickEditor.Build();
        }

        /// <summary>
        /// Rebuilds every card from the config as it is right now (menu: Astra Bricks/Levels/Refresh Level
        /// Previews). Layout is measured again first, so a changed tallest block or pool size is picked up;
        /// the scroll position is kept. A drag in progress is cancelled.
        /// </summary>
        public void RefreshPreviews()
        {
            if (!enabled || canvasRt == null) return;

            if (dragging) EndDrag();
            pressedCard = -1;
            scrollDrag = false;
            listDrag = false;

            MeasureCards();
            for (int p = 0; p <= Campaign.Blocks; p++) RebuildPool(p);
            LayoutPools();
        }

        // ------------------------------------------------------------------ layout setup

        void MeasureCards()
        {
            float canvasWidth = canvasRt.rect.width;
            if (canvasWidth <= 1f) canvasWidth = 1080f;

            float columns = Mathf.Max(1, columnsPerPool);
            float usable = canvasWidth - scrollBarWidth - scrollBarInset * 2f - sideMargin * 2f;
            cardWidth = Mathf.Floor((usable - (columns - 1f) * cardGap) / columns);
            previewWidth = cardWidth - previewInset * 2f;
            pxPerUnit = previewWidth / Mathf.Max(1f, config.field.width);
            cellHeight = config.bricks.height * pxPerUnit;

            // Previews are cropped to the bricks: only the rows from the first brick row to the last
            // one are drawn, no empty sky above and no empty field below. The card is as tall as the
            // tallest block of the set, so the rows of the grid line up.
            int maxRows = Mathf.Max(RowSpanOf(config.bricks.levels), RowSpanOf(config.bricks.spareLevels));
            previewHeight = Mathf.Round(maxRows * cellHeight);
            cardHeight = previewInset * 2f + previewHeight + infoHeight;
        }

        /// <summary>Tallest block (in brick rows) over the given levels, at least 1.</summary>
        static int RowSpanOf(TextAsset[] assets)
        {
            int max = 1;
            if (assets == null) return max;

            for (int i = 0; i < assets.Length; i++)
            {
                var asset = assets[i];
                if (asset == null) continue;

                var mask = LevelMask.Parse(asset.name, asset.text);
                RowBounds(mask, out int first, out int last);
                if (first >= 0) max = Mathf.Max(max, last - first + 1);
            }

            return max;
        }

        /// <summary>First and last mask rows that hold a brick (-1 when the mask is empty).</summary>
        static void RowBounds(LevelMask mask, out int firstRow, out int lastRow)
        {
            firstRow = -1;
            lastRow = -1;
            if (mask == null) return;

            for (int row = 0; row < mask.Rows; row++)
            {
                bool any = false;
                for (int col = 0; col < mask.Cols; col++)
                {
                    if (mask.SymbolAt(col, row) != LevelMask.SymbolEmpty)
                    {
                        any = true;
                        break;
                    }
                }

                if (!any) continue;
                if (firstRow < 0) firstRow = row;
                lastRow = row;
            }
        }

        RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        TextMeshProUGUI CreateLabel(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment)
        {
            var rt = CreateRect(name, parent);
            var label = rt.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }

        void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        Image AddSliced(RectTransform rt, Color color)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = frameSprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        void BuildBackground()
        {
            var rt = CreateRect("Background", transform);
            Stretch(rt);
            if (backgroundTexture == null) return;

            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = backgroundTexture;
            raw.color = backgroundTint;
            raw.raycastTarget = false;

            // Square texture on a portrait screen: crop the width to keep the picture undistorted.
            float screenAspect = canvasRt.rect.width / Mathf.Max(1f, canvasRt.rect.height);
            float textureAspect = (float)backgroundTexture.width / Mathf.Max(1, backgroundTexture.height);
            float w = Mathf.Clamp01(screenAspect / textureAspect);
            raw.uvRect = new Rect(0.5f - w * 0.5f, 0f, w, 1f);
        }

        void BuildHeader()
        {
            var title = CreateLabel("EditorTitle", transform, "LEVEL EDITOR", 44f, new Color(1f, 1f, 1f, 0.92f),
                TextAlignmentOptions.Left);
            var titleRt = title.rectTransform;
            titleRt.anchorMin = titleRt.anchorMax = new Vector2(0f, 1f);
            titleRt.pivot = new Vector2(0f, 1f);
            titleRt.anchoredPosition = new Vector2(sideMargin + 4f, -22f);
            titleRt.sizeDelta = new Vector2(560f, 60f);

            var hint = CreateLabel("EditorHint", transform, "drag a level onto a slot — the old level goes to pool 5",
                18f, new Color(1f, 1f, 1f, 0.55f), TextAlignmentOptions.Right);
            var hintRt = hint.rectTransform;
            hintRt.anchorMin = hintRt.anchorMax = new Vector2(1f, 1f);
            hintRt.pivot = new Vector2(1f, 1f);
            hintRt.anchoredPosition = new Vector2(-(sideMargin + scrollBarWidth + scrollBarInset), -36f);
            hintRt.sizeDelta = new Vector2(520f, 36f);
        }

        void BuildScroll()
        {
            scrollArea = CreateRect("Scroll", transform);
            scrollArea.anchorMin = new Vector2(0f, 0f);
            scrollArea.anchorMax = new Vector2(1f, 1f);
            scrollArea.offsetMin = Vector2.zero;
            scrollArea.offsetMax = new Vector2(0f, -headerHeight);

            viewport = CreateRect("Viewport", scrollArea);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(-(scrollBarWidth + scrollBarInset * 2f), 0f);
            viewport.gameObject.AddComponent<RectMask2D>();

            content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);

            track = CreateRect("Scrollbar", scrollArea);
            track.anchorMin = new Vector2(1f, 0f);
            track.anchorMax = new Vector2(1f, 1f);
            track.pivot = new Vector2(1f, 0.5f);
            track.offsetMin = new Vector2(-(scrollBarWidth + scrollBarInset), 4f);
            track.offsetMax = new Vector2(-scrollBarInset, -4f);
            AddSliced(track, new Color(1f, 1f, 1f, 0.14f));

            handle = CreateRect("Handle", track);
            handle.anchorMin = new Vector2(0f, 1f);
            handle.anchorMax = new Vector2(1f, 1f);
            handle.pivot = new Vector2(0.5f, 1f);
            AddSliced(handle, new Color(1f, 1f, 1f, 0.75f));
        }

        // ------------------------------------------------------------------ pools and cards

        int PoolCount(int pool)
        {
            if (pool < Campaign.Blocks) return Campaign.LevelsPerBlock;
            var spare = config.bricks.spareLevels;
            return spare != null ? spare.Length : 0;
        }

        TextAsset AssetAt(int pool, int index)
        {
            if (pool < Campaign.Blocks)
            {
                var levels = config.bricks.levels;
                int slot = pool * Campaign.LevelsPerBlock + index;
                return levels != null && slot < levels.Length ? levels[slot] : null;
            }

            var spare = config.bricks.spareLevels;
            return spare != null && index < spare.Length ? spare[index] : null;
        }

        string PoolTitle(int pool)
        {
            if (pool < Campaign.Blocks) return "POOL " + (pool + 1);
            return "POOL 5 — SPARE (" + PoolCount(pool) + ")";
        }

        void RebuildPool(int pool)
        {
            cards.RemoveAll(c => c.pool == pool);
            if (poolRoots[pool] != null) Destroy(poolRoots[pool].gameObject);

            var root = CreateRect("Pool" + (pool + 1), content);
            root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
            root.pivot = new Vector2(0f, 1f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(0f, 0f);
            poolRoots[pool] = root;

            var title = CreateLabel("Title", root, PoolTitle(pool), 26f, new Color(1f, 1f, 1f, 0.85f),
                TextAlignmentOptions.Left);
            var titleRt = title.rectTransform;
            titleRt.anchorMin = titleRt.anchorMax = new Vector2(0f, 1f);
            titleRt.pivot = new Vector2(0f, 1f);
            titleRt.anchoredPosition = new Vector2(sideMargin + 4f, -8f);
            titleRt.sizeDelta = new Vector2(800f, 40f);

            int count = PoolCount(pool);
            if (pool == Campaign.Blocks && count == 0)
            {
                var none = CreateLabel("None", root, "no spare levels", 22f, new Color(1f, 1f, 1f, 0.45f),
                    TextAlignmentOptions.Left);
                var noneRt = none.rectTransform;
                noneRt.anchorMin = noneRt.anchorMax = new Vector2(0f, 1f);
                noneRt.pivot = new Vector2(0f, 1f);
                noneRt.anchoredPosition = new Vector2(sideMargin + 4f, -poolHeaderHeight);
                noneRt.sizeDelta = new Vector2(600f, 50f);
            }

            for (int i = 0; i < count; i++)
            {
                int row = i / Mathf.Max(1, columnsPerPool);
                int col = i % Mathf.Max(1, columnsPerPool);
                var card = CreateCard(root, pool, i);
                card.root.anchoredPosition = new Vector2(
                    sideMargin + col * (cardWidth + cardGap),
                    -(poolHeaderHeight + row * (cardHeight + cardGap)));
                cards.Add(card);
                RefreshCard(card);
            }
        }

        Card CreateCard(RectTransform parent, int pool, int index)
        {
            var card = new Card { pool = pool, index = index };

            var root = CreateRect("Card", parent);
            root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
            root.pivot = new Vector2(0f, 1f);
            root.sizeDelta = new Vector2(cardWidth, cardHeight);
            card.root = root;
            card.frame = AddSliced(root, cardColor);

            var preview = CreateRect("Preview", root);
            preview.anchorMin = preview.anchorMax = new Vector2(0f, 1f);
            preview.pivot = new Vector2(0f, 1f);
            preview.anchoredPosition = new Vector2(previewInset, -previewInset);
            preview.sizeDelta = new Vector2(previewWidth, previewHeight);
            card.preview = preview;
            AddSliced(preview, previewColor);

            // Difficulty digit: top-right corner of the card.
            var diffRt = CreateRect("Difficulty", root);
            diffRt.anchorMin = diffRt.anchorMax = new Vector2(1f, 1f);
            diffRt.pivot = new Vector2(1f, 1f);
            diffRt.anchoredPosition = new Vector2(-(previewInset + 4f), -(previewInset + 4f));
            diffRt.sizeDelta = new Vector2(42f, 30f);
            card.difficultyBadge = AddSliced(diffRt, badgeColor);

            card.difficultyLabel = CreateLabel("Digit", diffRt, "", 25f, Color.white, TextAlignmentOptions.Center);
            Stretch(card.difficultyLabel.rectTransform);

            // Slot number: top-left corner of the card.
            var slotRt = CreateRect("Slot", root);
            slotRt.anchorMin = slotRt.anchorMax = new Vector2(0f, 1f);
            slotRt.pivot = new Vector2(0f, 1f);
            slotRt.anchoredPosition = new Vector2(previewInset + 4f, -(previewInset + 4f));
            slotRt.sizeDelta = new Vector2(42f, 30f);
            card.slotBadge = AddSliced(slotRt, badgeColor);

            card.slotLabel = CreateLabel("Number", slotRt, "", 19f, new Color(1f, 1f, 1f, 0.92f),
                TextAlignmentOptions.Center);
            Stretch(card.slotLabel.rectTransform);

            // Footer: level name on the left, brick count on the right.
            card.nameLabel = CreateLabel("Name", root, "", 17f, new Color(1f, 1f, 1f, 0.72f),
                TextAlignmentOptions.Left);
            var nameRt = card.nameLabel.rectTransform;
            nameRt.anchorMin = new Vector2(0f, 0f);
            nameRt.anchorMax = new Vector2(1f, 0f);
            nameRt.pivot = new Vector2(0f, 0f);
            nameRt.anchoredPosition = new Vector2(previewInset + 4f, 6f);
            nameRt.sizeDelta = new Vector2(-previewInset * 2f - 64f, 26f);

            card.bricksLabel = CreateLabel("Bricks", root, "", 17f, new Color(1f, 1f, 1f, 0.5f),
                TextAlignmentOptions.Right);
            var bricksRt = card.bricksLabel.rectTransform;
            bricksRt.anchorMin = bricksRt.anchorMax = new Vector2(1f, 0f);
            bricksRt.pivot = new Vector2(1f, 0f);
            bricksRt.anchoredPosition = new Vector2(-(previewInset + 4f), 6f);
            bricksRt.sizeDelta = new Vector2(56f, 26f);

            // The empty placeholder lives on the card root, not in the preview: the preview children
            // are the bricks and are wiped and redrawn on every refresh.
            card.emptyLabel = CreateLabel("Empty", root, "empty", 22f, new Color(1f, 1f, 1f, 0.45f),
                TextAlignmentOptions.Center);
            var emptyRt = card.emptyLabel.rectTransform;
            emptyRt.anchorMin = emptyRt.anchorMax = new Vector2(0.5f, 1f);
            emptyRt.pivot = new Vector2(0.5f, 0.5f);
            emptyRt.anchoredPosition = new Vector2(0f, -(previewInset + previewHeight * 0.5f));
            emptyRt.sizeDelta = new Vector2(previewWidth, 40f);

            return card;
        }

        /// <summary>Reads the level of the card from the config and redraws its preview, digit and name.</summary>
        void RefreshCard(Card card)
        {
            card.asset = AssetAt(card.pool, card.index);

            bool isSlot = card.pool < Campaign.Blocks;
            int slotNumber = card.pool * Campaign.LevelsPerBlock + card.index + 1;
            card.slotBadge.gameObject.SetActive(isSlot);
            card.slotLabel.text = isSlot ? slotNumber.ToString() : "";

            // Preview bricks are children of the preview rect: drop the old ones.
            for (int i = card.preview.childCount - 1; i >= 0; i--)
                Destroy(card.preview.GetChild(i).gameObject);

            if (card.asset == null)
            {
                card.preview.sizeDelta = new Vector2(previewWidth, previewHeight);
                card.frame.color = isSlot ? emptySlotColor : cardColor;
                card.difficultyBadge.gameObject.SetActive(false);
                card.nameLabel.text = "";
                card.bricksLabel.text = "";
                card.emptyLabel.gameObject.SetActive(isSlot);
                return;
            }

            card.emptyLabel.gameObject.SetActive(false);
            card.frame.color = cardColor;

            string text = card.asset.text;
            int difficulty = ReadDifficulty(text);
            card.difficultyBadge.gameObject.SetActive(true);
            card.difficultyBadge.color = DifficultyColor(difficulty);
            card.difficultyLabel.text = difficulty > 0 ? difficulty.ToString() : "–";
            card.nameLabel.text = card.asset.name;

            var mask = LevelMask.Parse(card.asset.name, text);
            card.bricksLabel.text = mask.BrickCount().ToString();

            // The preview rect is cropped to the block itself: only its rows are shown.
            RowBounds(mask, out int firstRow, out int lastRow);
            int rows = firstRow >= 0 ? lastRow - firstRow + 1 : 1;
            card.preview.sizeDelta = new Vector2(previewWidth, Mathf.Round(rows * cellHeight));

            FillPreview(card, mask, firstRow);
        }

        /// <summary>
        /// Draws the level mask into the preview rect with the real brick sprites. The preview is
        /// cropped to the block: rows above the first brick row are skipped, the bricks start right
        /// at the top edge of the preview.
        /// </summary>
        void FillPreview(Card card, LevelMask mask, int firstRow)
        {
            if (mask == null || mask.Cols <= 0 || mask.Rows <= 0) return;

            var db = config.bricks.database;
            var types = db != null ? db.Ordered() : new BrickType[0];
            var steel = BrickField.TypesByMaterial(types, BrickMaterial.Steel);

            float cellWidth = previewWidth / mask.Cols;

            for (int row = firstRow; row < mask.Rows; row++)
            {
                int previewRow = row - firstRow;
                for (int col = 0; col < mask.Cols; col++)
                {
                    int symbol = mask.SymbolAt(col, row);
                    if (symbol == LevelMask.SymbolEmpty) continue;

                    var type = BrickField.TypeForSymbol(symbol, types, steel);
                    if (type == null || type.sprite == null) continue;

                    var rt = CreateRect("b", card.preview);
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 1f);
                    rt.anchoredPosition = new Vector2(col * cellWidth, -(previewRow * cellHeight));
                    rt.sizeDelta = new Vector2(cellWidth, cellHeight);

                    var image = rt.gameObject.AddComponent<Image>();
                    image.sprite = type.sprite;
                    image.raycastTarget = false;

                    // Invisible bricks (the first stage is empty) are drawn faint.
                    bool invisible = type.stages != null && type.stages.Length > 0 && type.stages[0] == null;
                    image.color = invisible ? new Color(1f, 1f, 1f, 0.32f) : Color.white;
                }
            }
        }

        // ------------------------------------------------------------------ pool layout and scrolling

        void LayoutPools()
        {
            float y = 0f;
            for (int p = 0; p <= Campaign.Blocks; p++)
            {
                int count = PoolCount(p);
                int rows = count > 0 ? Mathf.CeilToInt(count / (float)Mathf.Max(1, columnsPerPool)) : 1;
                float height = poolHeaderHeight + rows * cardHeight + (rows - 1) * cardGap;
                var root = poolRoots[p];
                if (root != null)
                {
                    root.anchoredPosition = new Vector2(0f, -y);
                    root.sizeDelta = new Vector2(0f, height);
                }

                y += height + poolGap;
            }

            contentHeight = y - poolGap + sideMargin;
            content.sizeDelta = new Vector2(0f, contentHeight);
            SetScroll(scrollOffset);
        }

        float MaxScroll
        {
            get { return Mathf.Max(0f, contentHeight - viewport.rect.height); }
        }

        void SetScroll(float value)
        {
            scrollOffset = Mathf.Clamp(value, 0f, MaxScroll);
            // The content is pinned by its top edge: raising it (positive y) opens the lower part of the list.
            content.anchoredPosition = new Vector2(0f, scrollOffset);

            float trackHeight = track.rect.height;
            float viewHeight = viewport.rect.height;
            float share = contentHeight > 1f ? Mathf.Clamp01(viewHeight / contentHeight) : 1f;
            float handleHeight = Mathf.Max(40f, trackHeight * share);
            handle.sizeDelta = new Vector2(0f, handleHeight);

            float t = MaxScroll > 0f ? scrollOffset / MaxScroll : 0f;
            handle.anchoredPosition = new Vector2(0f, -t * (trackHeight - handleHeight));
        }

        void ScrollFromTrack(Vector2 screen)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(track, screen, null, out Vector2 local)) return;
            float trackHeight = track.rect.height;
            if (trackHeight <= 1f) return;

            float t = Mathf.Clamp01((local.y + trackHeight * 0.5f) / trackHeight);   // 0 bottom .. 1 top
            SetScroll((1f - t) * MaxScroll);
        }

        /// <summary>Pointer pressed on the scrollbar: on the handle itself the drag keeps the current offset,
        /// on the empty track the handle first jumps under the pointer.</summary>
        void BeginScrollDrag(Vector2 screen)
        {
            scrollDrag = true;

            if (!RectTransformUtility.RectangleContainsScreenPoint(handle, screen, null))
                ScrollFromTrack(screen);

            scrollDragStartOffset = scrollOffset;
            scrollDragStartScreen = screen;
        }

        /// <summary>The held scrollbar follows the pointer: the handle moves by the same share of the track.</summary>
        void DragScroll(Vector2 screen)
        {
            float range = track.rect.height - handle.rect.height;
            if (range <= 1f) return;

            float scale = Mathf.Max(0.0001f, canvas != null ? canvas.scaleFactor : 1f);
            float delta = (screen.y - scrollDragStartScreen.y) / scale;   // moving the handle down lowers the list
            SetScroll(scrollDragStartOffset - delta * MaxScroll / range);
        }

        // ------------------------------------------------------------------ pointer input

        void Update()
        {
            if (!enabled || canvas == null) return;

            ReadPointer(out bool downNow, out bool pointerHeld, out bool releasedNow, out Vector2 screen);

            // The brick editor covers the whole screen: the pool list waits until it is closed.
            if (brickEditor != null && brickEditor.IsOpen)
            {
                brickEditor.Tick(downNow, pointerHeld, releasedNow, screen);
                return;
            }

            // Mouse wheel: only when the pointer is not over the scrollbar drag.
            var mouse = Mouse.current;
            if (mouse != null && !scrollDrag)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f)
                {
                    // The wheel comes as -1..1 per notch or as raw (-120..120) depending on the input settings.
                    float notches = Mathf.Abs(wheel) > 1.5f ? Mathf.Sign(wheel) : Mathf.Clamp(wheel, -3f, 3f);
                    SetScroll(scrollOffset - notches * wheelStep);
                }
            }

            if (downNow)
            {
                Card numberCard = NumberBadgeAt(screen);
                if (numberCard != null)
                {
                    OpenBrickEditor(numberCard);
                    return;
                }

                if (RectTransformUtility.RectangleContainsScreenPoint(track, screen, null))
                {
                    BeginScrollDrag(screen);
                }
                else
                {
                    pressedCard = CardIndexAt(screen);
                    pressScreen = screen;

                    // Press on the empty space between the cards drags the list itself.
                    if (pressedCard < 0)
                    {
                        listDrag = true;
                        listDragStartOffset = scrollOffset;
                        listDragStartScreen = screen;
                    }
                }
            }

            if (pointerHeld)
            {
                if (scrollDrag)
                {
                    DragScroll(screen);
                }
                else if (listDrag)
                {
                    float scale = Mathf.Max(0.0001f, canvas != null ? canvas.scaleFactor : 1f);
                    SetScroll(listDragStartOffset + (screen.y - listDragStartScreen.y) / scale);
                }
                else if (pressedCard >= 0 && pressedCard < cards.Count)
                {
                    if (!dragging && (screen - pressScreen).sqrMagnitude >= dragThreshold * dragThreshold)
                        BeginDrag(cards[pressedCard], screen);

                    if (dragging) UpdateDrag(screen);
                }
            }

            if (releasedNow || (!pointerHeld && (dragging || scrollDrag || listDrag)))
            {
                if (scrollDrag)
                {
                    scrollDrag = false;
                }
                else if (dragging)
                {
                    Card source = dragSource;
                    Card target = hoverCard != null && IsValidTarget(source, hoverCard) ? hoverCard : null;
                    EndDrag();
                    if (target != null) ApplyMove(source, target);
                }

                pressedCard = -1;
                scrollDrag = false;
                listDrag = false;
            }
        }

        /// <summary>Campaign card whose slot number badge is under the pointer, or null.</summary>
        Card NumberBadgeAt(Vector2 screen)
        {
            float pad = slotTapPadding;
            for (int i = cards.Count - 1; i >= 0; i--)
            {
                var card = cards[i];
                if (card.pool >= Campaign.Blocks || card.slotBadge == null || card.root == null) continue;
                if (!card.slotBadge.gameObject.activeInHierarchy) continue;

                var badgeRt = card.slotBadge.rectTransform;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(badgeRt, screen, null, out Vector2 local)) continue;
                Rect r = badgeRt.rect;
                if (local.x >= r.xMin - pad && local.x <= r.xMax + pad && local.y >= r.yMin - pad && local.y <= r.yMax + pad)
                    return card;
            }

            return null;
        }

        void OpenBrickEditor(Card card)
        {
            if (brickEditor == null || card == null) return;
            if (dragging) EndDrag();
            pressedCard = -1;
            scrollDrag = false;
            listDrag = false;

            editingCard = card;
            brickEditor.Open(card.pool * Campaign.LevelsPerBlock + card.index, card.asset);
        }

        void OnBrickEditorClosed()
        {
            if (editingCard != null) RefreshCard(editingCard);
            editingCard = null;
        }

        int CardIndexAt(Vector2 screen)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, screen, null)) return -1;

            for (int i = cards.Count - 1; i >= 0; i--)
            {
                var card = cards[i];
                if (card.root == null) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(card.root, screen, null)) return i;
            }

            return -1;
        }

        Card CardAt(Vector2 screen)
        {
            int index = CardIndexAt(screen);
            return index >= 0 ? cards[index] : null;
        }

        bool IsValidTarget(Card source, Card target)
        {
            if (source == null || target == null || source == target) return false;
            if (source.asset == null) return false;
            return target.pool < Campaign.Blocks;
        }

        void BeginDrag(Card source, Vector2 screen)
        {
            dragging = true;
            dragSource = source;
            hoverCard = null;

            if (source.frame != null) source.frame.color = cardSourceColor;

            ghost = CreateRect("DragGhost", canvasRt);
            ghost.anchorMin = ghost.anchorMax = new Vector2(0.5f, 0.5f);
            ghost.pivot = new Vector2(0.5f, 0.5f);
            ghost.sizeDelta = new Vector2(cardWidth, cardHeight);
            AddSliced(ghost, ghostColor);

            var label = CreateLabel("Name", ghost, source.asset != null ? source.asset.name : "", 18f,
                new Color(1f, 1f, 1f, 0.95f), TextAlignmentOptions.Center);
            Stretch(label.rectTransform);

            UpdateGhost(screen);
        }

        void UpdateDrag(Vector2 screen)
        {
            DragAutoScroll(screen);
            UpdateGhost(screen);

            Card target = CardAt(screen);
            if (!IsValidTarget(dragSource, target)) target = null;

            if (hoverCard != target)
            {
                if (hoverCard != null && hoverCard.frame != null) hoverCard.frame.color = CardBaseColor(hoverCard);
                hoverCard = target;
                if (hoverCard != null && hoverCard.frame != null) hoverCard.frame.color = cardTargetColor;
            }
        }

        /// <summary>Dragging a card to the top or bottom edge of the list scrolls it, so a drop target outside the visible part can be reached.</summary>
        void DragAutoScroll(Vector2 screen)
        {
            float bottom = viewport.TransformPoint(new Vector3(viewport.rect.xMin, viewport.rect.yMin, 0f)).y;
            float top = viewport.TransformPoint(new Vector3(viewport.rect.xMax, viewport.rect.yMax, 0f)).y;
            float edge = dragScrollEdge * Mathf.Max(0.0001f, canvas != null ? canvas.scaleFactor : 1f);
            if (edge <= 0.01f) return;

            float depth = 0f;
            if (screen.y > top - edge) depth = Mathf.Clamp01((screen.y - (top - edge)) / edge);
            else if (screen.y < bottom + edge) depth = -Mathf.Clamp01((bottom + edge - screen.y) / edge);

            if (Mathf.Abs(depth) < 0.001f) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            SetScroll(scrollOffset - depth * dragScrollSpeed * dt);
        }

        Color CardBaseColor(Card card)
        {
            if (card.asset == null && card.pool < Campaign.Blocks) return emptySlotColor;
            return cardColor;
        }

        void UpdateGhost(Vector2 screen)
        {
            if (ghost == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screen, null, out Vector2 local))
                ghost.anchoredPosition = local;
        }

        void EndDrag()
        {
            if (dragSource != null && dragSource.frame != null) dragSource.frame.color = CardBaseColor(dragSource);
            if (hoverCard != null && hoverCard.frame != null) hoverCard.frame.color = CardBaseColor(hoverCard);
            if (ghost != null) Destroy(ghost.gameObject);

            ghost = null;
            hoverCard = null;
            dragSource = null;
            dragging = false;
        }

        // ------------------------------------------------------------------ move and save

        void ApplyMove(Card source, Card target)
        {
            if (source == null || target == null || source == target) return;
            if (source.asset == null || target.pool >= Campaign.Blocks) return;

            var levels = new List<TextAsset>(config.bricks.levels ?? new TextAsset[0]);
            while (levels.Count < Campaign.Slots) levels.Add(null);

            var spare = new List<TextAsset>(config.bricks.spareLevels ?? new TextAsset[0]);

            int targetSlot = target.pool * Campaign.LevelsPerBlock + target.index;
            var displaced = levels[targetSlot];

            if (source.pool < Campaign.Blocks)
            {
                int sourceSlot = source.pool * Campaign.LevelsPerBlock + source.index;
                if (sourceSlot == targetSlot) return;

                // The dragged level takes the target slot, the old target level goes to pool five,
                // and the old slot of the dragged level stays empty.
                levels[targetSlot] = levels[sourceSlot];
                levels[sourceSlot] = null;
                if (displaced != null) spare.Add(displaced);
            }
            else
            {
                // From the spare pool: the target slot gets the dragged level, the displaced level
                // goes back to the end of the spare pool.
                levels[targetSlot] = source.asset;
                spare.Remove(source.asset);
                if (displaced != null) spare.Add(displaced);
            }

            // A level that lands in another block loses the bricks that block does not allow
            // (concrete from block 2, stable steel from block 3, explosive only in block 4).
#if UNITY_EDITOR
            LevelRules.EraseForbiddenBricks(levels[targetSlot], Campaign.BlockOf(targetSlot));
#endif

            config.bricks.levels = levels.ToArray();
            config.bricks.spareLevels = spare.ToArray();
            Persist();

            if (source.pool < Campaign.Blocks) RefreshCard(source);
            RefreshCard(target);
            RebuildPool(Campaign.Blocks);
            LayoutPools();
        }

        void Persist()
        {
#if UNITY_EDITOR
            if (config == null) return;
            UnityEditor.EditorUtility.SetDirty(config);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(config);
#endif
        }

        // ------------------------------------------------------------------ helpers

        int ReadDifficulty(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            var match = DifficultyRx.Match(text);
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out int difficulty)) return 0;
            return Mathf.Clamp(difficulty, 0, 10);
        }

        static Color DifficultyColor(int difficulty)
        {
            if (difficulty <= 0) return new Color(1f, 1f, 1f, 0.14f);
            if (difficulty <= 3) return new Color(0.22f, 0.60f, 0.34f, 0.92f);
            if (difficulty <= 6) return new Color(0.60f, 0.58f, 0.18f, 0.92f);
            if (difficulty <= 8) return new Color(0.76f, 0.46f, 0.15f, 0.92f);
            return new Color(0.72f, 0.22f, 0.22f, 0.92f);
        }

        /// <summary>Snapshot of the pointer this frame, the same devices the game buttons read.</summary>
        static void ReadPointer(out bool downNow, out bool pointerHeld, out bool releasedNow, out Vector2 screen)
        {
            downNow = false;
            pointerHeld = false;
            releasedNow = false;
            screen = Vector2.zero;

            var touch = Touchscreen.current;
            if (touch != null)
            {
                var press = touch.primaryTouch.press;
                if (press.isPressed || press.wasPressedThisFrame || press.wasReleasedThisFrame)
                {
                    downNow = press.wasPressedThisFrame;
                    pointerHeld = press.isPressed;
                    releasedNow = press.wasReleasedThisFrame;
                    screen = touch.primaryTouch.position.ReadValue();
                    return;
                }
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                var button = mouse.leftButton;
                downNow = button.wasPressedThisFrame;
                pointerHeld = button.isPressed;
                releasedNow = button.wasReleasedThisFrame;
                screen = mouse.position.ReadValue();
            }
        }
    }
}
