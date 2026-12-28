using System.Collections.Generic;
using UnityEngine;

namespace AstraBricks.SlideTest
{
    /// <summary>
    /// Test 2 of the slide sandbox: a wall of bricks stands still, then one brick at a time starts to
    /// shake, breaks loose and falls down with gravity, leaving holes in the wall. When the wall is
    /// gone it is rebuilt from the top, so the drop can be watched again and again.
    /// Self-contained like SlideField: bricks are built at runtime from the shared generated sprite.
    /// </summary>
    public class SlideWallFall : MonoBehaviour
    {
        [Header("Wall")]
        [Tooltip("Columns in the wall. Brick width is FieldWidth / columns.")]
        public int columns = 10;

        [Tooltip("Filled rows the wall starts with.")]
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

        [Header("Drop")]
        [Tooltip("Seconds between two bricks breaking loose.")]
        public float dropInterval = 1.2f;

        [Tooltip("Seconds a brick shakes before it lets go.")]
        public float shakeDuration = 0.45f;

        [Tooltip("Peak wobble angle while shaking, degrees.")]
        public float shakeAngle = 9f;

        [Tooltip("Wobbles per second while shaking.")]
        public float shakeFrequency = 9f;

        [Tooltip("How the rocking builds up: 1 = grows evenly, 2 = starts barely noticeable and builds toward the end.")]
        public float shakeGrowth = 2f;

        [Tooltip("Spin of a brick while falling, degrees per second.")]
        public float fallSpin = 90f;

        [Tooltip("Horizontal drift of a brick while falling, units per second.")]
        public float fallDrift = 2f;

        [Tooltip("Downward acceleration of a fallen brick, units per second squared.")]
        public float gravity = 220f;

        [Tooltip("Downward speed a brick starts its fall with, units per second.")]
        public float fallSpeed = 15f;

        [Tooltip("World Y below which a fallen brick is removed.")]
        public float killY = -100f;

        [Tooltip("Seconds to wait after the last brick fell before the wall is rebuilt.")]
        public float rebuildDelay = 1.5f;

        class WallBrick
        {
            public Transform tr;
            public Vector3 home;
            public float halfHeight;
            public float angle;
            public float spin;
            public float driftX;
            public float shakeT;
            public float fallV;
            public bool shaking;
            public bool falling;
        }

        readonly List<WallBrick> bricks = new List<WallBrick>();
        float dropTimer;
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

            for (int i = bricks.Count - 1; i >= 0; i--)
            {
                var b = bricks[i];

                if (b.falling)
                {
                    b.fallV += gravity * dt;
                    var p = b.tr.localPosition;
                    p.y -= b.fallV * dt;
                    p.x += b.driftX * dt;
                    b.tr.localPosition = p;

                    // Keeps tumbling while it drops, starting from the lean it broke loose with.
                    b.angle += b.spin * dt;
                    b.tr.localRotation = Quaternion.Euler(0f, 0f, b.angle);

                    if (p.y < killY)
                    {
                        Destroy(b.tr.gameObject);
                        bricks.RemoveAt(i);
                    }
                    continue;
                }

                if (b.shaking)
                {
                    b.shakeT += dt;
                    float duration = Mathf.Max(0.01f, shakeDuration);
                    float p = Mathf.Clamp01(b.shakeT / duration);
                    float phase = b.shakeT * shakeFrequency * Mathf.PI * 2f;
                    float amp = shakeAngle * Mathf.Pow(p, Mathf.Max(0.1f, shakeGrowth));
                    b.angle = Mathf.Sin(phase) * amp;

                    if (b.shakeT >= duration)
                    {
                        // Lets go: it keeps its lean, picks up a tumble in the direction of the last
                        // swing and drifts sideways a little, so the fall is not a straight drop.
                        float dir = Mathf.Cos(phase) >= 0f ? 1f : -1f;
                        b.shaking = false;
                        b.falling = true;
                        b.fallV = fallSpeed;
                        b.spin = dir * fallSpin;
                        b.driftX = -dir * Random.Range(0.3f, 1f) * fallDrift;
                        ApplyRock(b, b.angle);
                    }
                    else
                    {
                        // Rocking builds up gradually from nothing: tiny sway first, wide swings at the end.
                        ApplyRock(b, b.angle);
                    }
                }
            }

            if (bricks.Count == 0)
            {
                rebuildTimer += dt;
                if (rebuildTimer >= rebuildDelay) Build();
                return;
            }

            dropTimer += dt;
            if (dropTimer < dropInterval) return;
            dropTimer = 0f;
            StartRandomShake();
        }

        /// <summary>Leans the brick by the angle around its bottom edge, so it rocks in place instead of spinning mid-air.</summary>
        static void ApplyRock(WallBrick b, float angle)
        {
            b.tr.localRotation = Quaternion.Euler(0f, 0f, angle);
            float rad = angle * Mathf.Deg2Rad;
            b.tr.localPosition = b.home + new Vector3(-Mathf.Sin(rad) * b.halfHeight, (Mathf.Cos(rad) - 1f) * b.halfHeight, 0f);
        }

        void StartRandomShake()
        {
            int candidates = 0;
            for (int i = 0; i < bricks.Count; i++)
                if (!bricks[i].shaking && !bricks[i].falling) candidates++;
            if (candidates == 0) return;

            int pick = Random.Range(0, candidates);
            for (int i = 0; i < bricks.Count; i++)
            {
                var b = bricks[i];
                if (b.shaking || b.falling) continue;
                if (pick-- > 0) continue;

                b.shaking = true;
                b.shakeT = 0f;
                b.angle = 0f;
                return;
            }
        }

        void Build()
        {
            Clear();
            built = true;
            dropTimer = 0f;
            rebuildTimer = 0f;

            int cols = Mathf.Max(1, columns);
            int rowCount = Mathf.Max(1, rows);
            float brickW = fieldWidth / cols;
            float sizeW = Mathf.Max(0.1f, brickW - brickGap);
            float sizeH = Mathf.Max(0.1f, brickHeight - brickGap);
            float left = -fieldWidth * 0.5f;
            float top = fieldHeight * 0.5f - topOffset;

            var rootGo = new GameObject("Wall");
            rootGo.transform.SetParent(transform, false);

            for (int row = 0; row < rowCount; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    float x = left + (col + 0.5f) * brickW;
                    float y = top - (row + 0.5f) * brickHeight;

                    var go = new GameObject($"Brick_{row}_{col}");
                    go.transform.SetParent(rootGo.transform, false);
                    go.transform.localPosition = new Vector3(x, y, 0f);

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = SlideField.BlockSprite();
                    sr.color = rowColors != null && rowColors.Length > 0
                        ? rowColors[row % rowColors.Length]
                        : Color.white;

                    var bounds = sr.sprite.bounds.size;
                    go.transform.localScale = new Vector3(sizeW / bounds.x, sizeH / bounds.y, 1f);

                    bricks.Add(new WallBrick
                    {
                        tr = go.transform,
                        home = go.transform.localPosition,
                        halfHeight = sizeH * 0.5f
                    });
                }
            }
        }

        void Clear()
        {
            bricks.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }
    }
}
