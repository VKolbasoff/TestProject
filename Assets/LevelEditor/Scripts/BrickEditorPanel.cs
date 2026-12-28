using System.Collections.Generic;
using System.IO;
using System.Text;
using AstraBricks.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AstraBricks.LevelEditor
{
    /// <summary>
    /// Brick editor overlay of the level editor. The grid is a fixed ten by seventeen field of dim
    /// transparent brick placeholders that show the cells of the level. The tray at the bottom holds
    /// every brick type: dragging a brick from the tray onto a cell places it, dragging a brick out
    /// of the grid removes it. The level number in the top-left corner exits back to the pools.
    /// Every change is written into the level mask text asset right away.
    /// </summary>
    public sealed class BrickEditorPanel
    {
        public GameConfig config;
        public TMP_FontAsset font;
        public Sprite frameSprite;
        public Canvas canvas;
        public RectTransform canvasRt;

        /// <summary>Called after the panel is closed, so the host can redraw the edited card.</summary>
        public System.Action closed;

        public bool IsOpen { get; private set; }

        /// <summary>Zero based campaign slot being edited.</summary>
        public int Slot { get; private set; }

        const float SideMargin = 40f;
        const float HeaderHeight = 132f;
        const float ExitButtonSize = 96f;
        const float BadgePadding = 12f;
        const float DragThreshold = 14f;
        const float TrayGap = 10f;
        const float TrayPadding = 14f;
        const float TrayBottom = 24f;
        const float HintGap = 10f;
        const float HintHeight = 28f;
        const float TrayGapAbove = 16f;
        const int TrayColumns = 5;

        /// <summary>Base grid height in rows (ten columns by seventeen rows).</summary>
        const int GridRows = 17;

        static readonly Color BackColor = new Color(0.03f, 0.04f, 0.10f, 0.98f);
        static readonly Color GridBackColor = new Color(0.05f, 0.07f, 0.16f, 0.9f);
        static readonly Color PlaceholderColor = new Color(0.55f, 0.64f, 0.95f, 0.17f);
        static readonly Color CellHighlightColor = new Color(0.45f, 0.85f, 1f, 0.30f);
        static readonly Color DeleteTint = new Color(1f, 0.42f, 0.38f, 0.95f);
        static readonly Color GhostTint = new Color(1f, 1f, 1f, 0.9f);
        static readonly Color InvisibleTint = new Color(1f, 1f, 1f, 0.35f);
        static readonly Color FrameColor = new Color(1f, 1f, 1f, 0.10f);
        static readonly Color BadgeColor = new Color(1f, 1f, 1f, 0.16f);

        /// <summary>Level mask symbols of the palette, in the order of the brick database.</summary>
        static readonly int[] PaletteSymbols =
        {
            LevelMask.SymbolGlass1, LevelMask.SymbolGlass1 + 1, LevelMask.SymbolGlass1 + 2,
            LevelMask.SymbolGlass1 + 3, LevelMask.SymbolGlass1 + 4,
            LevelMask.SymbolSteelRed, LevelMask.SymbolSteelRed + 1, LevelMask.SymbolSteelRed + 2,
            LevelMask.SymbolSteelRed + 3, LevelMask.SymbolSteelRed + 4,
            LevelMask.SymbolHard, LevelMask.SymbolStable,
            LevelMask.SymbolInvisible, LevelMask.SymbolInvisible2,
            LevelMask.SymbolExplosive
        };

        struct PaletteItem
        {
            public int symbol;
            public BrickType type;
            public RectTransform rect;
            public Image image;
        }

        enum PressKind { None, Palette, Grid }

        RectTransform root;
        RectTransform gridHost;
        RectTransform gridBack;
        RectTransform tray;
        RectTransform exitButton;
        TextMeshProUGUI exitLabel;
        RectTransform highlight;
        RectTransform hintRt;
        RectTransform ghost;
        Image ghostImage;

        Sprite placeholderSprite;

        int cols;
        int rows;
        float cellWidth;
        float cellHeight;
        float gridWidth;
        float gridHeight;

        int[] cells;
        RectTransform[] cellRects;
        Image[] cellImages;
        readonly List<PaletteItem> palette = new List<PaletteItem>();

        // Editing target.
        string assetPath;
        TextAsset asset;
        string commentHeader = "";
        int block;

        // Pointer state.
        PressKind pressKind;
        int pressIndex = -1;
        Vector2 pressScreen;
        bool dragging;
        int dragSymbol;
        int dragFrom = -1;

        // ------------------------------------------------------------------ construction

        /// <summary>Builds the overlay once under the canvas; it stays hidden until Open is called.</summary>
        public void Build()
        {
            cols = Mathf.Max(1, config.bricks.columns);

            var db = config.bricks.database;
            var types = db != null ? db.Ordered() : new BrickType[0];
            placeholderSprite = null;
            for (int i = 0; i < types.Length; i++)
            {
                if (types[i] != null && types[i].sprite != null)
                {
                    placeholderSprite = types[i].sprite;
                    break;
                }
            }

            root = CreateRect("BrickEditor", canvasRt);
            Stretch(root);
            var back = root.gameObject.AddComponent<Image>();
            back.color = BackColor;
            back.raycastTarget = false;

            BuildExitButton();
            BuildGridShell();

            tray = CreateRect("Tray", root);
            tray.anchorMin = tray.anchorMax = new Vector2(0.5f, 0f);
            tray.pivot = new Vector2(0.5f, 0f);
            tray.anchoredPosition = new Vector2(0f, TrayBottom);
            AddSliced(tray, FrameColor);

            BuildHint();

            root.gameObject.SetActive(false);
        }

        void BuildExitButton()
        {
            exitButton = CreateRect("ExitButton", root);
            exitButton.anchorMin = exitButton.anchorMax = new Vector2(0f, 1f);
            exitButton.pivot = new Vector2(0f, 1f);
            exitButton.anchoredPosition = new Vector2(20f, -20f);
            exitButton.sizeDelta = new Vector2(ExitButtonSize, ExitButtonSize);
            AddSliced(exitButton, BadgeColor);

            exitLabel = CreateLabel("Number", exitButton, "", 58f, Color.white, TextAlignmentOptions.Center);
            Stretch(exitLabel.rectTransform);
        }

        void BuildGridShell()
        {
            gridBack = CreateRect("GridBack", root);
            gridBack.anchorMin = gridBack.anchorMax = new Vector2(0.5f, 1f);
            gridBack.pivot = new Vector2(0f, 1f);
            AddSliced(gridBack, GridBackColor);

            gridHost = CreateRect("Grid", root);
            gridHost.anchorMin = gridHost.anchorMax = new Vector2(0.5f, 1f);
            gridHost.pivot = new Vector2(0f, 1f);

            highlight = CreateRect("Highlight", gridHost);
            highlight.anchorMin = highlight.anchorMax = new Vector2(0f, 1f);
            highlight.pivot = new Vector2(0f, 1f);
            AddSliced(highlight, CellHighlightColor);
            highlight.gameObject.SetActive(false);

            ghost = CreateRect("Ghost", root);
            ghost.anchorMin = ghost.anchorMax = new Vector2(0.5f, 0.5f);
            ghost.pivot = new Vector2(0.5f, 0.5f);
            ghostImage = ghost.gameObject.AddComponent<Image>();
            ghostImage.raycastTarget = false;
            ghost.gameObject.SetActive(false);
        }

        /// <summary>
        /// Fits the grid and the tray into the canvas: the cell is as large as the width allows but
        /// never so tall that the grid and the tray below it would overlap. On a short or wide Game
        /// view the cell shrinks, the tray stays pinned to the bottom edge and the bricks in it keep
        /// the exact size of a grid brick.
        /// </summary>
        void Measure()
        {
            float width = canvasRt.rect.width > 1f ? canvasRt.rect.width : 1080f;
            float height = canvasRt.rect.height > 1f ? canvasRt.rect.height : 2400f;

            cols = Mathf.Max(1, config.bricks.columns);
            float ratio = config.bricks.height * cols / Mathf.Max(1f, config.field.width);
            if (ratio <= 0f) ratio = 0.5f;

            int paletteCount = PaletteItems().Count;
            int paletteCols = Mathf.Min(TrayColumns, Mathf.Max(1, paletteCount));
            int paletteRows = paletteCount > 0 ? Mathf.CeilToInt(paletteCount / (float)paletteCols) : 0;

            float fixedHeight = HeaderHeight + HintGap + HintHeight + TrayGapAbove + TrayBottom
                + TrayPadding * 2f + Mathf.Max(0, paletteRows - 1) * TrayGap;
            float heightCell = (height - fixedHeight) / Mathf.Max(1f, (rows + paletteRows) * ratio);
            float widthCell = (width - SideMargin * 2f) / cols;

            cellWidth = Mathf.Max(24f, Mathf.Floor(Mathf.Min(widthCell, heightCell)));
            cellHeight = Mathf.Max(1f, Mathf.Round(cellWidth * ratio));
            gridWidth = cellWidth * cols;

            if (ghost != null) ghost.sizeDelta = new Vector2(cellWidth * 1.05f, cellHeight * 1.05f);
            if (highlight != null) highlight.sizeDelta = new Vector2(cellWidth, cellHeight);
            if (hintRt != null) hintRt.sizeDelta = new Vector2(Mathf.Max(1f, width - SideMargin * 2f), HintHeight);
        }

        List<(int symbol, BrickType type)> PaletteItems()
        {
            var db = config.bricks.database;
            var types = db != null ? db.Ordered() : new BrickType[0];
            var steel = BrickField.TypesByMaterial(types, BrickMaterial.Steel);

            var items = new List<(int symbol, BrickType type)>();
            for (int i = 0; i < PaletteSymbols.Length; i++)
            {
                // Only the bricks that may stand on a level of this block.
                if (!LevelRules.IsSymbolAllowed(block, PaletteSymbols[i])) continue;

                var type = BrickField.TypeForSymbol(PaletteSymbols[i], types, steel);
                if (type == null || type.sprite == null) continue;
                items.Add((PaletteSymbols[i], type));
            }

            return items;
        }

        /// <summary>Rebuilds the tray with the current cell size: palette bricks are never scaled, they are cell sized.</summary>
        void RebuildTray()
        {
            for (int i = tray.childCount - 1; i >= 0; i--)
                Object.Destroy(tray.GetChild(i).gameObject);
            palette.Clear();

            var items = PaletteItems();
            if (items.Count == 0)
            {
                tray.sizeDelta = Vector2.zero;
                return;
            }

            int columns = Mathf.Min(TrayColumns, items.Count);
            int paletteRows = Mathf.CeilToInt(items.Count / (float)columns);
            float trayWidth = TrayPadding * 2f + columns * cellWidth + (columns - 1) * TrayGap;
            float trayHeight = TrayPadding * 2f + paletteRows * cellHeight + (paletteRows - 1) * TrayGap;
            tray.sizeDelta = new Vector2(trayWidth, trayHeight);

            for (int i = 0; i < items.Count; i++)
            {
                int row = i / columns;
                int col = i % columns;

                var itemRt = CreateRect("Brick_" + items[i].symbol, tray);
                itemRt.anchorMin = itemRt.anchorMax = new Vector2(0f, 0f);
                itemRt.pivot = new Vector2(0f, 0f);
                itemRt.sizeDelta = new Vector2(cellWidth, cellHeight);
                itemRt.anchoredPosition = new Vector2(
                    TrayPadding + col * (cellWidth + TrayGap),
                    trayHeight - TrayPadding - row * (cellHeight + TrayGap) - cellHeight);

                // Cell sized brick: the same pixel size as a brick on the grid, no scaling.
                var image = itemRt.gameObject.AddComponent<Image>();
                image.sprite = items[i].type.sprite;
                image.raycastTarget = false;
                image.color = IsInvisible(items[i].type) ? InvisibleTint : Color.white;

                palette.Add(new PaletteItem
                {
                    symbol = items[i].symbol,
                    type = items[i].type,
                    rect = itemRt,
                    image = image
                });
            }
        }

        void BuildHint()
        {
            var hint = CreateLabel("Hint", root,
                "drag a brick from the tray onto the grid — drag a brick out of the grid to remove it",
                20f, new Color(1f, 1f, 1f, 0.5f), TextAlignmentOptions.Center);
            hintRt = hint.rectTransform;
            hintRt.anchorMin = hintRt.anchorMax = new Vector2(0.5f, 1f);
            hintRt.pivot = new Vector2(0.5f, 1f);
            hintRt.sizeDelta = new Vector2(1000f, HintHeight);
        }

        // ------------------------------------------------------------------ open and close

        /// <summary>Opens the editor for the given zero based campaign slot.</summary>
        public void Open(int slot, TextAsset levelAsset)
        {
            if (root == null) Build();

            Slot = slot;
            block = Campaign.BlockOf(slot);
            asset = levelAsset;
            assetPath = null;
            commentHeader = "";

#if UNITY_EDITOR
            if (asset != null) assetPath = UnityEditor.AssetDatabase.GetAssetPath(asset);
#endif
            if (asset != null) commentHeader = CommentLines(asset.text);

            int baseRows = Mathf.Max(GridRows, config.bricks.rows);
            rows = baseRows;
            cells = null;

            if (asset != null)
            {
                var mask = LevelMask.Parse(asset.name, asset.text);
                rows = Mathf.Max(baseRows, mask.Rows);
                cells = new int[cols * rows];

                int copyCols = Mathf.Min(cols, mask.Cols);
                int copyRows = Mathf.Min(rows, mask.Rows);
                for (int row = 0; row < copyRows; row++)
                    for (int col = 0; col < copyCols; col++)
                        cells[row * cols + col] = mask.SymbolAt(col, row);
            }
            else
            {
                cells = new int[cols * rows];
            }

            exitLabel.text = (slot + 1).ToString();
            Measure();
            RebuildTray();
            BuildGrid();

            ResetPointer();
            IsOpen = true;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
        }

        void Close()
        {
            if (!IsOpen) return;
            ResetPointer();
            IsOpen = false;
            root.gameObject.SetActive(false);
            closed?.Invoke();
        }

        // ------------------------------------------------------------------ grid

        void BuildGrid()
        {
            for (int i = gridHost.childCount - 1; i >= 0; i--)
            {
                var child = gridHost.GetChild(i).gameObject;
                if (child == highlight.gameObject) continue;
                Object.Destroy(child);
            }

            // Child order: highlight stays first, cells follow it.
            highlight.SetAsFirstSibling();
            highlight.gameObject.SetActive(false);

            gridHeight = cellHeight * rows;
            gridHost.anchoredPosition = new Vector2(-gridWidth * 0.5f, -HeaderHeight);
            gridHost.sizeDelta = new Vector2(gridWidth, gridHeight);

            gridBack.anchoredPosition = new Vector2(-gridWidth * 0.5f - 8f, -HeaderHeight + 8f);
            gridBack.sizeDelta = new Vector2(gridWidth + 16f, gridHeight + 16f);
            if (hintRt != null) hintRt.anchoredPosition = new Vector2(0f, -(HeaderHeight + gridHeight + HintGap));

            cellRects = new RectTransform[cells.Length];
            cellImages = new Image[cells.Length];

            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    int index = row * cols + col;

                    var rect = CreateRect("Cell", gridHost);
                    rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                    rect.pivot = new Vector2(0f, 1f);
                    rect.anchoredPosition = new Vector2(col * cellWidth, -row * cellHeight);
                    rect.sizeDelta = new Vector2(cellWidth, cellHeight);
                    cellRects[index] = rect;

                    // Dim transparent brick placeholder: shows the cell of the grid.
                    var placeholder = rect.gameObject.AddComponent<Image>();
                    placeholder.sprite = placeholderSprite;
                    placeholder.type = Image.Type.Simple;
                    placeholder.color = PlaceholderColor;
                    placeholder.raycastTarget = false;

                    RedrawCell(index);
                }
            }
        }

        void RedrawCell(int index)
        {
            if (index < 0 || index >= cells.Length) return;

            int symbol = cells[index];
            var type = symbol != LevelMask.SymbolEmpty ? TypeFor(symbol) : null;
            var image = cellImages[index];

            if (type == null || type.sprite == null)
            {
                if (image != null)
                {
                    Object.Destroy(image.gameObject);
                    cellImages[index] = null;
                }

                return;
            }

            if (image == null)
            {
                var rt = CreateRect("Brick", cellRects[index]);
                Stretch(rt);
                image = rt.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                cellImages[index] = image;
            }

            image.sprite = type.sprite;
            image.color = IsInvisible(type) ? InvisibleTint : Color.white;
        }

        BrickType TypeFor(int symbol)
        {
            var db = config.bricks.database;
            var types = db != null ? db.Ordered() : new BrickType[0];
            var steel = BrickField.TypesByMaterial(types, BrickMaterial.Steel);
            return BrickField.TypeForSymbol(symbol, types, steel);
        }

        static bool IsInvisible(BrickType type)
        {
            return type != null && type.hits == 2 && type.stages != null && type.stages.Length > 0 && type.stages[0] == null;
        }

        // ------------------------------------------------------------------ pointer

        /// <summary>Drives the panel from the pointer snapshot the host reads every frame.</summary>
        public void Tick(bool downNow, bool pointerHeld, bool releasedNow, Vector2 screen)
        {
            if (!IsOpen) return;

            if (downNow)
            {
                if (PointInRect(exitButton, screen, BadgePadding))
                {
                    Close();
                    return;
                }

                pressKind = PressKind.None;
                pressIndex = -1;

                int paletteIndex = PaletteAt(screen);
                if (paletteIndex >= 0)
                {
                    pressKind = PressKind.Palette;
                    pressIndex = paletteIndex;
                    pressScreen = screen;
                }
                else
                {
                    int cell = CellAt(screen);
                    if (cell >= 0 && cells[cell] != LevelMask.SymbolEmpty)
                    {
                        pressKind = PressKind.Grid;
                        pressIndex = cell;
                        pressScreen = screen;
                    }
                }
            }

            if (pointerHeld && pressKind != PressKind.None)
            {
                if (!dragging && (screen - pressScreen).sqrMagnitude >= DragThreshold * DragThreshold)
                    BeginDrag();

                if (dragging) UpdateDrag(screen);
            }

            if (releasedNow || (!pointerHeld && (dragging || pressKind != PressKind.None)))
            {
                if (dragging) FinishDrag(screen);
                ResetPointer();
            }
        }

        void ResetPointer()
        {
            pressKind = PressKind.None;
            pressIndex = -1;
            dragging = false;
            dragSymbol = LevelMask.SymbolEmpty;
            if (dragFrom >= 0) RedrawCell(dragFrom);
            dragFrom = -1;

            if (ghost != null) ghost.gameObject.SetActive(false);
            if (highlight != null) highlight.gameObject.SetActive(false);
        }

        void BeginDrag()
        {
            if (pressKind == PressKind.Palette)
            {
                if (pressIndex < 0 || pressIndex >= palette.Count) return;
                dragSymbol = palette[pressIndex].symbol;
                dragFrom = -1;
            }
            else
            {
                if (pressIndex < 0 || pressIndex >= cells.Length) return;
                dragSymbol = cells[pressIndex];
                if (dragSymbol == LevelMask.SymbolEmpty) return;
                dragFrom = pressIndex;

                // Dim the brick waiting in the grid while its ghost travels.
                if (cellImages[dragFrom] != null) cellImages[dragFrom].color = new Color(1f, 1f, 1f, 0.3f);
            }

            var type = TypeFor(dragSymbol);
            if (type == null || type.sprite == null) return;

            ghostImage.sprite = type.sprite;
            ghostImage.color = GhostTint;
            ghost.gameObject.SetActive(true);
            ghost.SetAsLastSibling();
            dragging = true;
        }

        void UpdateDrag(Vector2 screen)
        {
            if (ghost != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screen, null, out Vector2 local))
                ghost.anchoredPosition = local;

            int cell = CellAt(screen);
            if (cell >= 0)
            {
                highlight.gameObject.SetActive(true);
                highlight.SetAsLastSibling();
                int row = cell / cols;
                int col = cell % cols;
                highlight.anchoredPosition = new Vector2(col * cellWidth, -row * cellHeight);
                highlight.sizeDelta = new Vector2(cellWidth, cellHeight);
                ghostImage.color = GhostTint;
            }
            else
            {
                highlight.gameObject.SetActive(false);
                // A brick dragged out of the grid is about to be removed.
                ghostImage.color = dragFrom >= 0 ? DeleteTint : new Color(1f, 1f, 1f, 0.45f);
            }
        }

        void FinishDrag(Vector2 screen)
        {
            int target = CellAt(screen);
            int symbol = dragSymbol;
            int from = dragFrom;

            // Hide the ghost and restore the source cell before the grid is redrawn.
            dragFrom = -1;
            if (ghost != null) ghost.gameObject.SetActive(false);
            if (highlight != null) highlight.gameObject.SetActive(false);
            if (from >= 0) RedrawCell(from);

            if (from < 0)
            {
                // Came from the tray: drop on a cell places the brick there.
                if (target >= 0 && cells[target] != symbol)
                {
                    cells[target] = symbol;
                    RedrawCell(target);
                    Save();
                }

                return;
            }

            // Came from the grid.
            if (target < 0)
            {
                // Dropped outside the grid (for example dragged down to the tray): remove it.
                if (cells[from] != LevelMask.SymbolEmpty)
                {
                    cells[from] = LevelMask.SymbolEmpty;
                    RedrawCell(from);
                    Save();
                }

                return;
            }

            if (target == from) return;

            // Move to the cell under the pointer, replacing whatever stood there.
            cells[from] = LevelMask.SymbolEmpty;
            cells[target] = symbol;
            RedrawCell(from);
            RedrawCell(target);
            Save();
        }

        int CellAt(Vector2 screen)
        {
            if (gridHost == null) return -1;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(gridHost, screen, null, out Vector2 local)) return -1;

            if (local.x < 0f || local.x >= gridWidth || local.y > 0f || local.y <= -gridHeight) return -1;

            int col = Mathf.Clamp(Mathf.FloorToInt(local.x / cellWidth), 0, cols - 1);
            int row = Mathf.Clamp(Mathf.FloorToInt(-local.y / cellHeight), 0, rows - 1);
            return row * cols + col;
        }

        int PaletteAt(Vector2 screen)
        {
            for (int i = 0; i < palette.Count; i++)
                if (PointInRect(palette[i].rect, screen, 0f)) return i;
            return -1;
        }

        // ------------------------------------------------------------------ save

        /// <summary>Writes the grid into the level mask file; a slot without a level gets a new file.</summary>
        void Save()
        {
#if UNITY_EDITOR
            if (config == null) return;

            string text = BuildMaskText(commentHeader);

            if (string.IsNullOrEmpty(assetPath))
            {
                string path = NewLevelPath();
                File.WriteAllText(path, text, new UTF8Encoding(false));
                UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceUpdate);
                asset = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                assetPath = path;

                var levels = new List<TextAsset>(config.bricks.levels ?? new TextAsset[0]);
                while (levels.Count < Campaign.Slots) levels.Add(null);
                levels[Slot] = asset;
                config.bricks.levels = levels.ToArray();
                UnityEditor.EditorUtility.SetDirty(config);
                UnityEditor.AssetDatabase.SaveAssetIfDirty(config);
                return;
            }

            File.WriteAllText(assetPath, text, new UTF8Encoding(false));
            UnityEditor.AssetDatabase.ImportAsset(assetPath, UnityEditor.ImportAssetOptions.ForceUpdate);
#endif
        }

        /// <summary>Level text: the comment lines of the old file stay on top, then the grid rows.</summary>
        string BuildMaskText(string comments)
        {
            var builder = new StringBuilder();
            if (!string.IsNullOrEmpty(comments))
            {
                builder.Append(comments);
                if (!comments.EndsWith("\n")) builder.Append('\n');
            }

            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cols; col++)
                    builder.Append(LevelMask.CharOfSymbol(cells[row * cols + col]));

                if (row < rows - 1) builder.Append('\n');
            }

            return builder.ToString();
        }

        static string CommentLines(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";

            var builder = new StringBuilder();
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            foreach (string line in normalized.Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0) continue;
                if (trimmed[0] != ';' && trimmed[0] != '/') continue;
                builder.Append(trimmed).Append('\n');
            }

            return builder.ToString();
        }

        /// <summary>Free path for a new level file of this slot in the levels folder.</summary>
        string NewLevelPath()
        {
#if UNITY_EDITOR
            const string folder = "Assets/Config/Levels";
            if (!UnityEditor.AssetDatabase.IsValidFolder(folder))
                UnityEditor.AssetDatabase.CreateFolder("Assets/Config", "Levels");

            string baseName = "editor_level_" + (Slot + 1).ToString("00");
            string path = folder + "/" + baseName + ".txt";
            int suffix = 2;
            while (File.Exists(path) || UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(path) != null)
            {
                path = folder + "/" + baseName + "_" + suffix + ".txt";
                suffix++;
            }

            return path;
#else
            return "";
#endif
        }

        // ------------------------------------------------------------------ helpers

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

        static void Stretch(RectTransform rt)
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

        static bool PointInRect(RectTransform rt, Vector2 screen, float padding)
        {
            if (rt == null) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, null, out Vector2 local)) return false;

            Rect r = rt.rect;
            return local.x >= r.xMin - padding && local.x <= r.xMax + padding
                && local.y >= r.yMin - padding && local.y <= r.yMax + padding;
        }
    }
}
