using System.Collections.Generic;
using UnityEngine;

namespace AstraBricks.SlideTest
{
    /// <summary>
    /// Test 3 of the slide sandbox: a couple of lines of bricks take random hits. A hit brick does not
    /// break right away: if the cell above it is free, it is pushed away from the player one cell up
    /// (up to a couple of times); when it has no drift left, or there is nowhere to move, the next
    /// hit breaks it. When the field is emptied it is rebuilt, so the drift can be watched again.
    /// Self-contained: bricks are built at runtime from the shared generated sprite.
    /// </summary>
    public class SlideDrift : MonoBehaviour
    {
        [Header("Grid")]
        [Tooltip("Columns in the grid. Brick width is FieldWidth / columns.")]
        public int columns = 10;

        [Tooltip("Total grid rows from the top: the free rows above the lines are where bricks drift into.")]
        public int gridRows = 6;

        [Tooltip("Row index (from the top) the first line starts on; rows above it stay free for drifting.")]
        public int startRow = 2;

        [Tooltip("How many full lines of bricks stand.")]
        public int rows = 2;

        [Tooltip("Playfield width in world units (the game field is 100 wide).")]
        public float fieldWidth = 100f;

        [Tooltip("Playfield height in world units (the game field is 170 tall).")]
        public float fieldHeight = 170f;

        [Tooltip("Brick height in units.")]
        public float brickHeight = 5f;

        [Tooltip("Gap between the top edge of the field and the first row.")]
        public float topOffset = 25f;

        [Tooltip("Gap left between neighboring bricks, units.")]
        public float brickGap = 0.5f;

        [Tooltip("Row colours cycled from top to bottom.")]
        public Color[] rowColors =
        {
            new Color(0.95f, 0.30f, 0.35f, 1f),
            new Color(0.98f, 0.66f, 0.20f, 1f),
            new Color(0.90f, 0.85f, 0.25f, 1f),
            new Color(0.35f, 0.80f, 0.45f, 1f),
            new Color(0.30f, 0.60f, 0.95f, 1f),
            new Color(0.65f, 0.40f, 0.90f, 1f)
        };

        [Header("Drift")]
        [Tooltip("Seconds between two random hits.")]
        public float hitInterval = 0.8f;

        [Tooltip("How many cells a brick can be pushed up before the next hit breaks it.")]
        public int maxDrifts = 2;

        [Tooltip("Seconds one cell of drift takes.")]
        public float moveDuration = 0.18f;

        [Tooltip("Scale bump at the moment of the hit, share of the brick's size; 1 = no bump.")]
        public float hitPop = 1.15f;

        [Tooltip("Seconds to wait after the last brick is gone before the field is rebuilt.")]
        public float rebuildDelay = 1.5f;

        class Brick
        {
            public Transform tr;
            public int col;
            public int row;
            public int driftsLeft;
            public Vector3 baseScale;
            public bool moving;
            public float moveT;
            public Vector3 fromPos;
            public Vector3 toPos;
        }

        readonly List<Brick> bricks = new List<Brick>();
        Brick[,] cells;
        Transform content;
        float hitTimer;
        float rebuildTimer;
        bool built;

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            Build();
        }

        void Update()
        {
            if (!Application.isPlaying || !built) return;

            float dt = Time.deltaTime;

            // Drift animation: the brick slides one cell up with a little pop that settles back.
            for (int i = 0; i < bricks.Count; i++)
            {
                var b = bricks[i];
                if (!b.moving) continue;

                b.moveT += dt;
                float p = Mathf.Clamp01(b.moveT / Mathf.Max(0.01f, moveDuration));
                float eased = 1f - (1f - p) * (1f - p);
                b.tr.localPosition = Vector3.LerpUnclamped(b.fromPos, b.toPos, eased);
                b.tr.localScale = b.baseScale * Mathf.Lerp(Mathf.Max(1f, hitPop), 1f, eased);

                if (p >= 1f)
                {
                    b.tr.localPosition = b.toPos;
                    b.tr.localScale = b.baseScale;
                    b.moving = false;
                }
            }

            if (bricks.Count == 0)
            {
                rebuildTimer += dt;
                if (rebuildTimer >= rebuildDelay) Build();
                return;
            }

            hitTimer += dt;
            if (hitTimer < hitInterval) return;
            hitTimer = 0f;
            HitRandom();
        }

        void HitRandom()
        {
            int candidates = 0;
            for (int i = 0; i < bricks.Count; i++)
                if (!bricks[i].moving) candidates++;
            if (candidates == 0) return;

            int pick = Random.Range(0, candidates);
            for (int i = 0; i < bricks.Count; i++)
            {
                var b = bricks[i];
                if (b.moving) continue;
                if (pick-- > 0) continue;

                Hit(b);
                return;
            }
        }

        void Hit(Brick b)
        {
            bool canDrift = b.driftsLeft > 0 && b.row > 0 && cells[b.row - 1, b.col] == null;

            if (canDrift)
            {
                // Pushed away from the player, one cell up: it does not break, it gives way.
                cells[b.row, b.col] = null;
                b.row--;
                cells[b.row, b.col] = b;
                b.driftsLeft--;

                b.moving = true;
                b.moveT = 0f;
                b.fromPos = b.tr.localPosition;
                b.toPos = CellPos(b.col, b.row);
                b.tr.localScale = b.baseScale * Mathf.Max(1f, hitPop);
                return;
            }

            // Nowhere to go or no drift left: this hit breaks it.
            cells[b.row, b.col] = null;
            bricks.Remove(b);
            Destroy(b.tr.gameObject);
        }

        void Build()
        {
            Clear();
            built = true;
            hitTimer = 0f;
            rebuildTimer = 0f;

            int cols = Mathf.Max(1, columns);
            int rowsTotal = Mathf.Max(1, gridRows);
            cells = new Brick[rowsTotal, cols];

            var rootGo = new GameObject("Drift");
            rootGo.transform.SetParent(transform, false);
            content = rootGo.transform;

            int startR = Mathf.Clamp(startRow, 0, rowsTotal - 1);
            int lineCount = Mathf.Min(Mathf.Max(1, rows), rowsTotal - startR);

            float brickW = fieldWidth / cols;
            float sizeW = Mathf.Max(0.1f, brickW - brickGap);
            float sizeH = Mathf.Max(0.1f, brickHeight - brickGap);

            for (int i = 0; i < lineCount; i++)
            {
                int row = startR + i;
                for (int col = 0; col < cols; col++)
                {
                    var go = new GameObject($"Brick_{row}_{col}");
                    go.transform.SetParent(content, false);
                    go.transform.localPosition = CellPos(col, row);

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = SlideField.BlockSprite();
                    sr.color = rowColors != null && rowColors.Length > 0
                        ? rowColors[i % rowColors.Length]
                        : Color.white;

                    var bounds = sr.sprite.bounds.size;
                    var scale = new Vector3(sizeW / bounds.x, sizeH / bounds.y, 1f);
                    go.transform.localScale = scale;

                    var b = new Brick
                    {
                        tr = go.transform,
                        col = col,
                        row = row,
                        driftsLeft = Mathf.Max(0, maxDrifts),
                        baseScale = scale
                    };
                    bricks.Add(b);
                    cells[row, col] = b;
                }
            }
        }

        Vector3 CellPos(int col, int row)
        {
            float cols = Mathf.Max(1, columns);
            float brickW = fieldWidth / cols;
            float left = -fieldWidth * 0.5f;
            float top = fieldHeight * 0.5f - topOffset;
            return new Vector3(left + (col + 0.5f) * brickW, top - (row + 0.5f) * brickHeight, 0f);
        }

        void Clear()
        {
            bricks.Clear();
            cells = null;
            content = null;
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }
    }
}
