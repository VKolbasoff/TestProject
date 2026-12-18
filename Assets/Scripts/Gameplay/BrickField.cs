using System.Collections.Generic;
using AstraBricks.Core;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Brick layout: either a level mask from GameConfig.bricks.layout, or a brickColumns x brickRows grid
    /// with glass on top, a steel band in the middle and glass again at the bottom.
    /// Each brick fills its whole cell.
    /// </summary>
    public class BrickField : MonoBehaviour
    {
        [Tooltip("Game parameters asset. When empty, default values are used.")]
        public GameConfig config;

        [Tooltip("Parent for the bricks. Empty = this object.")]
        public Transform parent;

        [Tooltip("Where points for broken bricks go.")]
        public ScoreTracker score;

        readonly List<GameObject> bricks = new List<GameObject>();
        int signature = int.MinValue;

        /// <summary>Brick of every grid cell, indexed row * columns + col. Null when the cell is empty.</summary>
        Brick[] cellBricks = new Brick[0];

        /// <summary>Type of every grid cell, indexed row * columns + col.</summary>
        BrickType[] cellTypes = new BrickType[0];

        /// <summary>Bumped on every rebuild, so listeners know the grid changed.</summary>
        public int LayoutVersion { get; private set; }

        int brokenSinceDrop;
        int nextDropAfter = -1;

        // Conversion wave: every standing brick turns into convertType column by column.
        BrickType convertType;
        bool convertLeftToRight;
        bool converting;
        int convertColumn;
        float convertTimer;
        BallController convertBall;

        /// <summary>
        /// True when the layout showed at least one brick right after the build. A level built entirely
        /// from invisible bricks keeps its secret: the automatic reveal is off there.
        /// </summary>
        bool startedWithVisible;

        int columns;
        int rows;

        float parTime;

        public int Columns => columns > 0 ? columns : Mathf.Max(1, Cfg.bricks.columns);

        public int Rows => rows > 0 ? rows : Mathf.Max(1, Cfg.bricks.rows);

        /// <summary>World X of the left edge of column 0.</summary>
        public float Left => -Cfg.field.width * 0.5f;

        /// <summary>World Y of the top edge of row 0.</summary>
        public float Top => Cfg.field.height * 0.5f - Cfg.bricks.topOffset;

        public float CellWidth => Cfg.field.width / Mathf.Max(1, Columns);

        public float CellHeight => Cfg.bricks.height;

        /// <summary>Par time of the current level in seconds, 0 when the level does not set one.</summary>
        public float ParTime => parTime;

        /// <summary>Brick that still stands in the cell, or null when it is empty or already breaking.</summary>
        public Brick BrickAt(int index)
        {
            if (cellBricks == null || index < 0 || index >= cellBricks.Length) return null;
            return cellBricks[index];
        }

        /// <summary>Ball hits the cell brick needs at the start of the layout.</summary>
        public int CellHits(int index)
        {
            if (cellTypes == null || index < 0 || index >= cellTypes.Length) return 0;
            var type = cellTypes[index];
            return type != null ? Mathf.Max(1, type.hits) : 0;
        }

        /// <summary>True when the cell holds a stable brick that only the comet ball can break.</summary>
        public bool CellStable(int index)
        {
            if (cellTypes == null || index < 0 || index >= cellTypes.Length) return false;
            var type = cellTypes[index];
            return type != null && type.stable;
        }

        /// <summary>True when the cell holds a comet proof brick: the comet ball bounces off it.</summary>
        public bool CellCometProof(int index)
        {
            if (cellTypes == null || index < 0 || index >= cellTypes.Length) return false;
            var type = cellTypes[index];
            return type != null && type.cometProof;
        }

        GameConfig Cfg => GameConfig.Resolve(config);

        /// <summary>Brick tuning from the config, shared with the bricks this field spawns.</summary>
        public BrickSettings Bricks => Cfg.bricks;

        void Awake()
        {
            Rebuild();
        }

        void Update()
        {
            int s = Signature();
            if (s != signature) Rebuild(s);

            UpdateConvertWave();
        }

        /// <summary>
        /// Converts every standing brick into the given type of the database, column by column with a
        /// small delay, left to right or right to left. The wave starts at once; a new wave replaces an
        /// unfinished one.
        /// </summary>
        public void ConvertAll(int brickNumber, bool leftToRight)
        {
            var database = Cfg.bricks.database;
            var type = database != null ? database.Find(brickNumber) : null;
            if (type == null) return;

            convertType = type;
            convertLeftToRight = leftToRight;
            converting = true;
            convertColumn = 0;
            convertTimer = 0f;
            convertBall = FindAnyObjectByType<BallController>();

            StepConvertWave();
        }

        /// <summary>Moves the conversion wave one column every convertWaveColumnDelay seconds.</summary>
        void UpdateConvertWave()
        {
            if (!converting) return;

            convertTimer -= Time.deltaTime;
            if (convertTimer > 0f) return;

            StepConvertWave();
        }

        /// <summary>
        /// Converts one column of the wave: the whole column turns at once, then the wave moves to
        /// the next one. Bricks that are already breaking are left alone.
        /// </summary>
        void StepConvertWave()
        {
            if (!converting || convertType == null)
            {
                converting = false;
                return;
            }

            int col = convertLeftToRight ? convertColumn : columns - 1 - convertColumn;

            if (col >= 0 && col < columns)
            {
                for (int row = 0; row < rows; row++)
                {
                    int index = row * columns + col;
                    var brick = BrickAt(index);
                    if (brick == null || brick.IsBreaking) continue;

                    cellTypes[index] = convertType;
                    brick.Convert(convertType);

                    if (convertBall != null) convertBall.SyncCellType(index, convertType);
                }
            }

            convertColumn++;
            convertTimer = Mathf.Max(0f, Cfg.pickups.convertWaveColumnDelay);

            if (convertColumn >= columns) converting = false;
        }

        /// <summary>Layout settings fingerprint: when it changes, the grid is rebuilt.</summary>
        int Signature()
        {
            var cfg = Cfg;
            unchecked
            {
                int h = 17;
                h = h * 31 + cfg.bricks.columns;
                h = h * 31 + cfg.bricks.rows;
                h = h * 31 + Mathf.RoundToInt(cfg.field.width * 100f);
                h = h * 31 + Mathf.RoundToInt(cfg.field.height * 100f);
                h = h * 31 + Mathf.RoundToInt(cfg.bricks.height * 100f);
                h = h * 31 + Mathf.RoundToInt(cfg.bricks.topOffset * 100f);
                h = h * 31 + Mathf.RoundToInt(cfg.bricks.steelBottomShare * 100f);
                h = h * 31 + cfg.bricks.glassBottomRows;
                h = h * 31 + HashTypes(cfg.bricks.database);
                h = h * 31 + HashLayout(ActiveLayout(cfg));
                h = h * 31 + LevelFlow.Index(cfg);
                return h;
            }
        }

        /// <summary>Layout text fingerprint: the grid is rebuilt when the mask file changes.</summary>
        static int HashLayout(TextAsset layout)
        {
            if (layout == null || string.IsNullOrEmpty(layout.text)) return 0;

            unchecked
            {
                string text = layout.text;
                int h = text.Length;
                for (int i = 0; i < text.Length; i++) h = h * 31 + text[i];
                return h;
            }
        }

        /// <summary>Catalogue fingerprint: the grid is rebuilt when types, hits or points change.</summary>
        static int HashTypes(BrickDatabase database)
        {
            if (database == null || database.types == null) return 0;

            unchecked
            {
                int h = database.types.Length;
                for (int i = 0; i < database.types.Length; i++)
                {
                    var t = database.types[i];
                    if (t == null) continue;
                    h = h * 31 + t.number;
                    h = h * 31 + t.hits;
                    h = h * 31 + t.points;
                }
                return h;
            }
        }

        public void Rebuild()
        {
            Rebuild(Signature());
        }

        public void Rebuild(int newSignature)
        {
            signature = newSignature;
            Clear();
            LayoutVersion++;

            brokenSinceDrop = 0;
            nextDropAfter = -1;

            var cfg = Cfg;
            var root = parent != null ? parent : transform;

            var layout = ActiveLayout(cfg);
            if (layout != null)
            {
                var mask = LevelMask.Parse(layout.name, layout.text);
                parTime = mask.ParTime;
                BuildFromMask(cfg, root, mask);
            }
            else
            {
                parTime = 0f;
                BuildFromBands(cfg, root);
            }

            startedWithVisible = HasVisibleBrick();
        }

        /// <summary>True when at least one brick of the fresh grid is visible without a hit.</summary>
        bool HasVisibleBrick()
        {
            for (int i = 0; i < cellBricks.Length; i++)
            {
                var brick = cellBricks[i];
                if (brick != null && !brick.IsHidden) return true;
            }

            return false;
        }

        /// <summary>The level text to build: an entry of the campaign list when it is set, otherwise the single layout.</summary>
        static TextAsset ActiveLayout(GameConfig cfg)
        {
            var levels = cfg.bricks.levels;

            if (levels != null && levels.Length > 0)
            {
                int index = Mathf.Clamp(LevelFlow.Index(cfg), 0, levels.Length - 1);
                if (levels[index] != null) return levels[index];
            }

            return cfg.bricks.layout;
        }

        /// <summary>Grid from a level mask: only the cells the mask marks are filled.</summary>
        void BuildFromMask(GameConfig cfg, Transform root, LevelMask mask)
        {
            // An empty mask (an empty file or only comment lines) leaves the grid empty: the level
            // plays as a sandbox with the usual warning, instead of reading cells that do not exist.
            if (mask == null || mask.Cols <= 0 || mask.Rows <= 0)
            {
                columns = 0;
                rows = 0;
                cellBricks = new Brick[0];
                cellTypes = new BrickType[0];
                return;
            }

            columns = Mathf.Max(1, mask.Cols);
            rows = Mathf.Max(1, mask.Rows);

            float brickW = cfg.field.width / columns;
            float brickH = cfg.bricks.height;
            float left = -cfg.field.width * 0.5f;
            float top = cfg.field.height * 0.5f - cfg.bricks.topOffset;
            var size = new Vector2(brickW, brickH);

            var types = cfg.bricks.database != null ? cfg.bricks.database.Ordered() : new BrickType[0];
            var steel = TypesByMaterial(types, BrickMaterial.Steel);

            cellBricks = new Brick[columns * rows];
            cellTypes = new BrickType[columns * rows];

            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < columns; col++)
                {
                    int symbol = mask.SymbolAt(col, row);
                    if (symbol == LevelMask.SymbolEmpty) continue;

                    var type = TypeForSymbol(symbol, types, steel);
                    if (type == null) continue;

                    float x = left + (col + 0.5f) * brickW;
                    float y = top - (row + 0.5f) * brickH;

                    var brick = CreateBrick(root, col, row, type, new Vector3(x, y, 0f), size);
                    bricks.Add(brick.gameObject);
                    cellBricks[row * columns + col] = brick;
                    cellTypes[row * columns + col] = type;
                }
            }
        }

        /// <summary>
        /// Invisible brick type: 'I' takes the first one by number, 'J' the second one.
        /// A type counts as invisible when it has two hits and its first stage is empty.
        /// </summary>
        static BrickType InvisibleFor(int symbol, BrickType[] types)
        {
            bool wantSecond = symbol == LevelMask.SymbolInvisible2;
            BrickType first = null;
            BrickType second = null;

            for (int i = 0; i < types.Length; i++)
            {
                var t = types[i];
                if (t == null) continue;
                if (!(t.hits == 2 && t.stages != null && t.stages.Length > 0 && t.stages[0] == null)) continue;

                if (first == null || t.number < first.number)
                {
                    second = first;
                    first = t;
                }
                else if (second == null || t.number < second.number)
                {
                    second = t;
                }
            }

            return wantSecond && second != null ? second : first;
        }

        /// <summary>Mask character to brick type: colour number for glass, letter marks for special bricks.</summary>
        static BrickType TypeForSymbol(int symbol, BrickType[] types, BrickType[] steel)
        {
            // Steel by colour: 'b' = blue steel brick and so on.
            if (symbol >= LevelMask.SymbolSteelRed)
            {
                int color = symbol - LevelMask.SymbolSteelRed;
                for (int i = 0; i < types.Length; i++)
                {
                    var t = types[i];
                    if (t != null && t.material == BrickMaterial.Steel && (int)t.color == color) return t;
                }
            }

            if (symbol == LevelMask.SymbolInvisible || symbol == LevelMask.SymbolInvisible2)
                return InvisibleFor(symbol, types);

            if (symbol == LevelMask.SymbolHard || symbol == LevelMask.SymbolStable)
            {
                BrickType match = null;

                for (int i = 0; i < types.Length; i++)
                {
                    var t = types[i];
                    if (t == null) continue;

                    bool ok = symbol == LevelMask.SymbolStable ? t.stable : t.hits >= 4;

                    if (!ok) continue;

                    if (match == null || t.number < match.number) match = t;
                }

                if (match != null) return match;
            }

            if (symbol == LevelMask.SymbolReinforced)
            {
                // The reinforced mark stands for the toughest brick in the catalogue.
                BrickType strongest = null;
                for (int i = 0; i < types.Length; i++)
                {
                    if (types[i] == null) continue;
                    if (strongest == null || types[i].hits > strongest.hits) strongest = types[i];
                }

                return strongest;
            }

            if (symbol == LevelMask.SymbolSteel)
                return steel.Length > 0 ? steel[0] : (types.Length > 0 ? types[types.Length - 1] : null);

            for (int i = 0; i < types.Length; i++)
                if (types[i] != null && types[i].number == symbol) return types[i];

            return types.Length > 0 ? types[Mathf.Clamp(symbol - 1, 0, types.Length - 1)] : null;
        }

        /// <summary>Grid from the config: full rows, glass on top, steel band, glass again at the bottom.</summary>
        void BuildFromBands(GameConfig cfg, Transform root)
        {
            int cols = Mathf.Max(1, cfg.bricks.columns);
            int bandRows = Mathf.Max(1, cfg.bricks.rows);

            columns = cols;
            rows = bandRows;

            float brickW = cfg.field.width / cols;
            float brickH = cfg.bricks.height;
            float left = -cfg.field.width * 0.5f;
            float top = cfg.field.height * 0.5f - cfg.bricks.topOffset;
            var size = new Vector2(brickW, brickH);
            var types = cfg.bricks.database != null ? cfg.bricks.database.Ordered() : new BrickType[0];
            var glass = TypesByMaterial(types, BrickMaterial.Glass);
            var steel = TypesByMaterial(types, BrickMaterial.Steel);
            int steelRows = Mathf.RoundToInt(bandRows * Mathf.Clamp01(cfg.bricks.steelBottomShare));
            int glassRows = Mathf.Clamp(cfg.bricks.glassBottomRows, 0, bandRows);

            cellBricks = new Brick[cols * bandRows];
            cellTypes = new BrickType[cols * bandRows];

            for (int row = 0; row < bandRows; row++)
            {
                var type = TypeForRow(row, bandRows, steelRows, glassRows, types, glass, steel);

                // No catalogue entry for this row: leave it empty. A brick without a type would have no
                // sprite and no hits in the grid, so it could never be broken or even be seen.
                if (type == null)
                {
                    Debug.LogWarning("[bricks] no brick type for row " + row + "/" + bandRows
                        + ": the brick database has no glass or steel types, the row stays empty.", this);
                    continue;
                }

                for (int col = 0; col < cols; col++)
                {
                    float x = left + (col + 0.5f) * brickW;
                    float y = top - (row + 0.5f) * brickH;
                    var brick = CreateBrick(root, col, row, type, new Vector3(x, y, 0f), size);
                    bricks.Add(brick.gameObject);
                    cellBricks[row * cols + col] = brick;
                    cellTypes[row * cols + col] = type;
                }
            }
        }

        /// <summary>
        /// Brick type for a row: the bottom part of the grid is steel, the top part is glass,
        /// and each part cycles through its own types in hierarchy order.
        /// </summary>
        static BrickType TypeForRow(int row, int rows, int steelRows, int glassRows, BrickType[] all, BrickType[] glass, BrickType[] steel)
        {
            // Three bands from top to bottom: glass, steel, glass again.
            int glassStart = Mathf.Clamp(rows - glassRows, 0, rows);
            int steelStart = Mathf.Clamp(glassStart - steelRows, 0, rows);

            bool isGlass;
            int index;

            if (row >= glassStart)
            {
                isGlass = true;
                index = row - glassStart;
            }
            else if (row >= steelStart)
            {
                isGlass = false;
                index = row - steelStart;
            }
            else
            {
                isGlass = true;
                index = row;
            }

            var list = isGlass ? glass : steel;
            if (list == null || list.Length == 0) list = all;
            if (list == null || list.Length == 0) return null;

            return list[index % list.Length];
        }

        /// <summary>Types of one material, in hierarchy order. Empty when the catalogue has none.</summary>
        static BrickType[] TypesByMaterial(BrickType[] types, BrickMaterial material)
        {
            if (types == null || types.Length == 0) return new BrickType[0];

            int count = 0;
            for (int i = 0; i < types.Length; i++)
                if (types[i] != null && types[i].material == material) count++;

            var result = new BrickType[count];
            int n = 0;
            for (int i = 0; i < types.Length; i++)
                if (types[i] != null && types[i].material == material) result[n++] = types[i];

            return result;
        }

        void Clear()
        {
            for (int i = 0; i < bricks.Count; i++)
            {
                var go = bricks[i];
                if (go == null) continue;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
            bricks.Clear();
            cellBricks = new Brick[0];
            cellTypes = new BrickType[0];
            columns = 0;
            rows = 0;

            converting = false;
            convertType = null;
        }

        Brick CreateBrick(Transform root, int col, int row, BrickType type, Vector3 position, Vector2 size)
        {
            var sprite = type != null ? type.sprite : null;
            int number = type != null ? type.number : 0;

            var go = new GameObject($"Brick_{number}_{col}_{row}");
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;

            // The sprite lives on a child so that wobbling and tilting never move the collider:
            // the brick stays axis-aligned and the cell stays exactly size.
            var visual = new GameObject("Sprite");
            visual.transform.SetParent(go.transform, false);
            visual.transform.localScale = SpriteScale(sprite, size);

            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;

            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;

            var brick = go.AddComponent<Brick>();
            brick.Init(this, type);

            return brick;
        }

        /// <summary>Broken brick: drop it from the list, award points and maybe drop a pickup.</summary>
        public void NotifyBroken(Brick brick, int points)
        {
            if (brick == null) return;

            bricks.Remove(brick.gameObject);
            if (score != null) score.Add(points);
            TryDropPickup(brick.transform.position);

            // The end of a level must not turn into a blind hunt: once only invisible bricks stand,
            // the player gets to see them.
            RevealHiddenWhenAlone();
        }

        /// <summary>
        /// Reveals the invisible bricks when every brick still standing is invisible.
        /// Returns true when something was revealed. Bricks that are already breaking do not count.
        /// </summary>
        public bool RevealHiddenWhenAlone()
        {
            if (!Cfg.bricks.revealHiddenWhenAlone) return false;

            // A level that hides every brick on purpose keeps its own rule: the player digs them out by hitting.
            if (!startedWithVisible) return false;

            int standing = 0;
            int hidden = 0;

            for (int i = 0; i < cellBricks.Length; i++)
            {
                var brick = cellBricks[i];
                if (brick == null || brick.IsBreaking) continue;

                standing++;
                if (brick.IsHidden) hidden++;
            }

            if (standing == 0 || hidden == 0 || hidden < standing) return false;

            for (int i = 0; i < cellBricks.Length; i++)
            {
                var brick = cellBricks[i];
                if (brick != null) brick.Reveal();
            }

            return true;
        }

        /// <summary>Rolls the drop and spawns a falling pickup where the brick stood.</summary>
        void TryDropPickup(Vector3 position)
        {
            var cfg = Cfg;
            var database = cfg.pickups.database;
            if (database == null || database.Count == 0) return;

            var settings = cfg.pickups;

            if (settings.dropMode == PickupDropMode.EveryNBlocks)
            {
                int min = Mathf.Max(1, Mathf.Min(settings.blocksBetweenMin, settings.blocksBetweenMax));
                int max = Mathf.Max(min, settings.blocksBetweenMax);

                if (nextDropAfter < 0) nextDropAfter = Random.Range(min, max + 1);

                brokenSinceDrop++;
                if (brokenSinceDrop < nextDropAfter) return;

                brokenSinceDrop = 0;
                nextDropAfter = Random.Range(min, max + 1);
            }
            else
            {
                if (Random.value > settings.dropChance) return;
            }

            var definition = database.RandomPickup();
            if (definition == null) return;

            SpawnPickup(definition, position);
        }

        /// <summary>Creates a falling pickup token at the given position.</summary>
        public Pickup SpawnPickup(PickupDefinition definition, Vector3 position)
        {
            if (definition == null) return null;

            var cfg = Cfg;
            var go = new GameObject($"Pickup_{definition.number}");
            go.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
            go.transform.position = position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 50;

            var pickup = go.AddComponent<Pickup>();
            pickup.Init(definition, cfg, FindAnyObjectByType<PaddleController>(), cfg.pickups.size);
            return pickup;
        }

        /// <summary>
        /// Text form of the current layout, in the same format the level simulator reads.
        /// Recorded with the telemetry, so a real session can be replayed in the simulator.
        /// </summary>
        public string BuildMaskText()
        {
            int cols = Columns;
            int rows = Rows;
            var builder = new System.Text.StringBuilder(cols * rows + rows);

            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    int index = row * cols + col;
                    var type = cellTypes != null && index < cellTypes.Length ? cellTypes[index] : null;
                    builder.Append(SymbolOf(type));
                }

                if (row < rows - 1) builder.Append('\n');
            }

            return builder.ToString();
        }

        /// <summary>Mask character of a brick type: empty, one-hit, steel or reinforced.</summary>
        static char SymbolOf(BrickType type)
        {
            if (type == null) return '.';
            if (type.hits >= 3) return '@';
            if (type.material == BrickMaterial.Steel) return '#';
            if (type.number >= 1 && type.number <= 5) return (char)('0' + type.number);
            return '3';
        }

        /// <summary>Scale that makes the sprite match the cell exactly.</summary>
        public static Vector3 SpriteScale(Sprite sprite, Vector2 size)
        {
            if (sprite == null) return Vector3.one;
            var bounds = sprite.bounds.size;
            if (bounds.x <= 0f || bounds.y <= 0f) return Vector3.one;
            return new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
        }
    }
}
