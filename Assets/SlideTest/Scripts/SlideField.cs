using System;
using System.Collections.Generic;
using UnityEngine;

namespace AstraBricks.SlideTest
{
    /// <summary>
    /// Sandbox field for the shooter idea: a plain grid of bricks that slides down the playfield in
    /// steps, with nothing else on screen, so the feel of a descending field can be judged on its own.
    /// Self-contained: the bricks are built at runtime from a generated sprite, no prefabs and no
    /// game config involved.
    /// </summary>
    public class SlideField : MonoBehaviour
    {
        [Header("Grid")]
        [Tooltip("Columns in the grid. Brick width is FieldWidth / columns.")]
        public int columns = 10;

        [Tooltip("Filled rows the field starts with.")]
        public int rows = 6;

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

        [Header("Frame")]
        [Tooltip("Draw thin bars around the field so the motion reads against a fixed border.")]
        public bool showFrame = true;

        [Tooltip("Frame bar thickness, units.")]
        public float frameThickness = 0.8f;

        [Tooltip("Frame colour.")]
        public Color frameColor = new Color(1f, 1f, 1f, 0.25f);

        [Header("Slide")]
        [Tooltip("Seconds between two slide steps.")]
        public float stepInterval = 3f;

        [Tooltip("How far the field drops per step, in brick rows.")]
        public float rowsPerStep = 1f;

        [Tooltip("Seconds the field takes to drop to the target row and dip below it, seconds.")]
        public float stepDuration = 0.35f;

        [Tooltip("Overshoot of a step, share of one step: the field dips past the target and settles back. 0 = no dip.")]
        [Range(0f, 0.5f)]
        public float overshoot = 0.25f;

        [Tooltip("Seconds the field takes to rise from the dip back up to the target row.")]
        public float settleDuration = 0.25f;

        [Tooltip("Where the lowest brick edge stops, world Y. The game paddle line is around -68.")]
        public float bottomY = -68f;

        [Tooltip("Start over from the top when the field reaches the bottom. Off = the field stops there.")]
        public bool loop = true;

        Transform bricksRoot;
        Transform content; // everything the field spawns lives under it, so a rebuild keeps the ball rig alive

        readonly List<Brick> bricks = new List<Brick>();

        float offset;       // current downward shift of the field, units
        float stepFrom;     // shift at the start of the running step
        float stepTo;       // shift the running step moves to
        float dipUnits;     // how far below stepTo the step dips before settling back
        float stepElapsed;  // seconds into the running step
        float waitTimer;    // seconds until the next step starts
        bool moving;

        static Sprite blockSprite;

        /// <summary>One brick of the field, as the ball sees it.</summary>
        public class Brick
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 halfSize;
        }

        /// <summary>Bricks still standing, for the ball to hit.</summary>
        public IReadOnlyList<Brick> Bricks => bricks;

        /// <summary>Fired after the field is (re)built from the top.</summary>
        public event Action Rebuilt;

        /// <summary>Removes a brick knocked out by the ball.</summary>
        public void RemoveBrick(Brick brick)
        {
            if (brick == null) return;
            bricks.Remove(brick);
            if (brick.tr == null) return;
            if (Application.isPlaying) Destroy(brick.tr.gameObject);
            else DestroyImmediate(brick.tr.gameObject);
        }

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            Build();
        }

        void Update()
        {
            if (!Application.isPlaying || bricksRoot == null) return;

            if (moving)
            {
                stepElapsed += Time.deltaTime;
                float travelTime = Mathf.Max(0.01f, stepDuration);
                float settleTime = Mathf.Max(0f, settleDuration);

                if (stepElapsed < travelTime)
                {
                    // Drop toward the target row and a bit past it: the field ends up below the
                    // target line, like a heavy slab sinking past it.
                    float p = Mathf.Clamp01(stepElapsed / travelTime);
                    float eased = 1f - (1f - p) * (1f - p);
                    offset = Mathf.LerpUnclamped(stepFrom, stepTo + dipUnits, eased);
                }
                else if (dipUnits > 0.0001f && stepElapsed < travelTime + settleTime)
                {
                    // Inertia: the field rises back up to the target line, fast first then easing out.
                    float p = Mathf.Clamp01((stepElapsed - travelTime) / settleTime);
                    offset = stepTo + dipUnits * (1f - p) * (1f - p);
                }
                else
                {
                    offset = stepTo;
                    ApplyOffset();
                    moving = false;
                    waitTimer = 0f;

                    if (loop && offset >= MaxOffset() - 0.0001f) RestartField();
                    return;
                }

                ApplyOffset();
                return;
            }

            waitTimer += Time.deltaTime;
            if (waitTimer < stepInterval) return;

            waitTimer = 0f;
            float limit = MaxOffset();
            if (limit <= 0.0001f) return;

            if (offset >= limit - 0.0001f)
            {
                if (loop) RestartField();
                return;
            }

            stepFrom = offset;
            stepTo = Mathf.Min(limit, offset + rowsPerStep * brickHeight);
            dipUnits = (stepTo - stepFrom) * overshoot;
            stepElapsed = 0f;
            moving = true;
        }

        /// <summary>Farthest downward shift before the lowest brick edge reaches bottomY.</summary>
        float MaxOffset()
        {
            float baseBottom = fieldHeight * 0.5f - topOffset - rows * brickHeight;
            return Mathf.Max(0f, baseBottom - bottomY);
        }

        void ApplyOffset()
        {
            if (bricksRoot != null) bricksRoot.localPosition = new Vector3(0f, -offset, 0f);
        }

        void RestartField()
        {
            Build();
        }

        /// <summary>Drops the current look and builds a fresh one: frame stays, bricks start from the top.</summary>
        void Build()
        {
            Clear();

            offset = 0f;
            moving = false;
            waitTimer = 0f;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(transform, false);
            content = contentGo.transform;

            if (showFrame) BuildFrame();

            var rootGo = new GameObject("Bricks");
            rootGo.transform.SetParent(content, false);
            bricksRoot = rootGo.transform;

            int cols = Mathf.Max(1, columns);
            int rowCount = Mathf.Max(1, rows);
            float brickW = fieldWidth / cols;
            float sizeW = Mathf.Max(0.1f, brickW - brickGap);
            float sizeH = Mathf.Max(0.1f, brickHeight - brickGap);
            float left = -fieldWidth * 0.5f;
            float top = fieldHeight * 0.5f - topOffset;

            for (int row = 0; row < rowCount; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    float x = left + (col + 0.5f) * brickW;
                    float y = top - (row + 0.5f) * brickHeight;

                    var go = new GameObject($"Brick_{row}_{col}");
                    go.transform.SetParent(bricksRoot, false);
                    go.transform.localPosition = new Vector3(x, y, 0f);

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = BlockSprite();
                    sr.color = rowColors != null && rowColors.Length > 0
                        ? rowColors[row % rowColors.Length]
                        : Color.white;

                    var bounds = sr.sprite.bounds.size;
                    go.transform.localScale = new Vector3(sizeW / bounds.x, sizeH / bounds.y, 1f);

                    bricks.Add(new Brick
                    {
                        tr = go.transform,
                        sr = sr,
                        halfSize = new Vector2(sizeW * 0.5f, sizeH * 0.5f)
                    });
                }
            }

            Rebuilt?.Invoke();
        }

        void BuildFrame()
        {
            float t = Mathf.Max(0.1f, frameThickness);
            float halfW = fieldWidth * 0.5f;
            float halfH = fieldHeight * 0.5f;

            Bar("Frame_Top", new Vector2(0f, halfH + t * 0.5f), new Vector2(fieldWidth + t * 2f, t));
            Bar("Frame_Bottom", new Vector2(0f, -halfH - t * 0.5f), new Vector2(fieldWidth + t * 2f, t));
            Bar("Frame_Left", new Vector2(-halfW - t * 0.5f, 0f), new Vector2(t, fieldHeight));
            Bar("Frame_Right", new Vector2(halfW + t * 0.5f, 0f), new Vector2(t, fieldHeight));
        }

        void Bar(string name, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(content, false);
            go.transform.localPosition = new Vector3(position.x, position.y, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = BlockSprite();
            sr.color = frameColor;

            var bounds = sr.sprite.bounds.size;
            go.transform.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
        }

        void Clear()
        {
            bricksRoot = null;
            bricks.Clear();
            if (content == null) return;

            if (Application.isPlaying) Destroy(content.gameObject);
            else DestroyImmediate(content.gameObject);
            content = null;
        }

        /// <summary>Rounded-corner block sprite, warmed at the top: one shared generated texture, 1x1 unit.</summary>
        public static Sprite BlockSprite()
        {
            if (blockSprite != null) return blockSprite;

            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "SlideBrick";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float radius = size * 0.22f;
            float half = size * 0.5f;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;

                    float dx = Mathf.Max(0f, Mathf.Abs(px - half) - (half - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(py - half) - (half - radius));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;

                    float alpha = Mathf.Clamp01(0.5f - dist);
                    float shade = Mathf.Lerp(0.72f, 1f, py / size);

                    byte v = (byte)Mathf.RoundToInt(255f * shade);
                    pixels[y * size + x] = new Color32(v, v, v, (byte)Mathf.RoundToInt(255f * alpha));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            blockSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            blockSprite.name = "SlideBrick";
            return blockSprite;
        }
    }
}
