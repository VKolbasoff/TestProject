using System.Collections.Generic;
using AstraBricks.Core;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Brick that broke loose from the field: it shakes in place, lets go and falls under gravity
    /// with a tumble and a sideways drift, the same motion as the slide sandbox prototype (SlideWallFall).
    /// It is not a grid cell anymore: besides the field it is checked by the ball, the bullets and the paddle.
    /// One hit from the ball or a bullet destroys it; reaching the paddle spends a life.
    /// </summary>
    public class FallingBlock : MonoBehaviour
    {
        static readonly List<FallingBlock> active = new List<FallingBlock>();

        /// <summary>Blocks currently shaking or falling. Empty between levels.</summary>
        public static IReadOnlyList<FallingBlock> Active => active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            active.Clear();
        }

        GameConfig config;
        BallController balls;

        Vector3 home;
        float halfWidth;
        float halfHeight;
        float angle;
        float shakeElapsed;
        float spin;
        float spinDirection;
        float fallStartAngle;
        float driftX;
        float fallVelocity;
        bool shaking;
        bool falling;
        bool resolved;

        GameConfig Cfg => GameConfig.Resolve(config);

        /// <summary>
        /// Detaches a brick into a falling block and starts its shake. The caller takes the cell off the grid
        /// and destroys the brick right after; the block keeps the picture and the place of the brick.
        /// </summary>
        public static FallingBlock Spawn(GameConfig config, BrickField field, BallController balls, Brick brick)
        {
            if (brick == null) return null;

            var sprite = brick.CurrentSprite;
            if (sprite == null) return null;

            var cfg = GameConfig.Resolve(config);
            var settings = cfg.fallingBlocks;

            var brickTransform = brick.transform;
            var go = new GameObject("FallingBlock");
            go.transform.SetParent(brickTransform.parent, false);
            go.transform.localPosition = brickTransform.localPosition;
            go.transform.localScale = brick.VisualScale;
            go.transform.localRotation = Quaternion.identity;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = brick.CurrentColor;
            sr.sortingOrder = settings.sortingOrder;

            var block = go.AddComponent<FallingBlock>();
            block.config = config;
            block.balls = balls;
            block.home = brickTransform.localPosition;
            block.halfWidth = field != null ? field.CellWidth * 0.5f : 5f;
            block.halfHeight = field != null ? field.CellHeight * 0.5f : 2.5f;
            block.shaking = true;
            block.shakeElapsed = 0f;
            block.angle = 0f;

            active.Add(block);
            block.ApplyRock(0f);
            return block;
        }

        void OnDisable()
        {
            active.Remove(this);
        }

        void Update()
        {
            if (!Application.isPlaying || resolved) return;

            if (balls != null && balls.LevelCleared)
            {
                Resolve();
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            var settings = Cfg.fallingBlocks;

            if (shaking)
            {
                UpdateShake(dt, settings);
                return;
            }

            if (falling) UpdateFall(dt, settings);
        }

        /// <summary>Rocks the block around its bottom edge, building up to the letting go.</summary>
        void UpdateShake(float dt, FallingBlockSettings settings)
        {
            shakeElapsed += dt;
            float duration = Mathf.Max(0.01f, settings.shakeDuration);
            float p = Mathf.Clamp01(shakeElapsed / duration);
            float phase = shakeElapsed * settings.shakeFrequency * Mathf.PI * 2f;
            float amplitude = settings.shakeAngle * Mathf.Pow(p, Mathf.Max(0.1f, settings.shakeGrowth));
            angle = Mathf.Sin(phase) * amplitude;

            if (shakeElapsed >= duration)
            {
                // Lets go: keeps its lean, tumbles in the direction of the last swing and drifts sideways a little.
                float dir = Mathf.Cos(phase) >= 0f ? 1f : -1f;
                shaking = false;
                falling = true;
                fallVelocity = settings.fallSpeed;
                spin = dir * settings.fallSpin;
                spinDirection = dir;
                fallStartAngle = angle;
                driftX = -dir * Random.Range(0.3f, 1f) * settings.fallDrift;
                ApplyRock(angle);
            }
            else
            {
                ApplyRock(angle);
            }
        }

        /// <summary>Drops under gravity, checks the paddle and removes the block once it is below the field.</summary>
        void UpdateFall(float dt, FallingBlockSettings settings)
        {
            fallVelocity += settings.gravity * dt;

            Vector3 p = transform.localPosition;
            p.y -= fallVelocity * dt;
            p.x += driftX * dt;
            transform.localPosition = p;

            if (settings.fallSpinMaxAngle > 0f)
            {
                // Turns only up to the limit and then falls without tumbling any further.
                float limit = fallStartAngle + spinDirection * settings.fallSpinMaxAngle;
                angle = Mathf.MoveTowards(angle, limit, Mathf.Abs(spin) * dt);
            }
            else
            {
                angle += spin * dt;
            }
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);

            if (CheckPaddleHit()) return;

            float bottom = -Cfg.field.height * 0.5f - settings.removeBelowField;
            if (p.y < bottom) Resolve();
        }

        /// <summary>Leans the block by the angle around its bottom edge, so it rocks in place instead of spinning.</summary>
        void ApplyRock(float a)
        {
            transform.localRotation = Quaternion.Euler(0f, 0f, a);
            float rad = a * Mathf.Deg2Rad;
            transform.localPosition = home + new Vector3(-Mathf.Sin(rad) * halfHeight, (Mathf.Cos(rad) - 1f) * halfHeight, 0f);
        }

        /// <summary>A falling block that reaches the paddle spends a life, exactly like a lost ball.</summary>
        bool CheckPaddleHit()
        {
            if (balls == null) return false;

            var paddle = balls.paddle;
            if (paddle == null || !paddle.gameObject.activeInHierarchy) return false;

            Vector3 wp = transform.position;
            Vector3 pc = paddle.transform.position;

            if (Mathf.Abs(wp.x - pc.x) > paddle.HalfWidth + halfWidth) return false;
            if (Mathf.Abs(wp.y - pc.y) > paddle.HalfHeight + halfHeight) return false;

            resolved = true;
            balls.PaddleStruckByFallingBlock();
            Destroy(gameObject);
            return true;
        }

        /// <summary>Removes the block without points: it fell off the field or the level ended.</summary>
        void Resolve()
        {
            if (resolved) return;
            resolved = true;
            Destroy(gameObject);
        }

        /// <summary>Killed by the ball or a bullet: one hit. Points were already awarded when the block broke loose.</summary>
        public void KillByHit()
        {
            if (resolved) return;
            resolved = true;

            var sound = SoundPlayer.Current;
            if (sound != null) sound.PlayBrickGlassHit();

            Destroy(gameObject);
        }

        /// <summary>True when the block box overlaps the circle of a ball.</summary>
        bool OverlapsCircle(Vec2 position, float radius)
        {
            Vector3 wp = transform.position;
            float cx = Mathf.Clamp(position.X, wp.x - halfWidth, wp.x + halfWidth);
            float cy = Mathf.Clamp(position.Y, wp.y - halfHeight, wp.y + halfHeight);
            float dx = position.X - cx;
            float dy = position.Y - cy;
            return dx * dx + dy * dy <= radius * radius;
        }

        /// <summary>True when the block box crosses the vertical path of a bullet at x from y0 to y1.</summary>
        bool OverlapsVerticalSegment(float x, float y0, float y1)
        {
            Vector3 wp = transform.position;
            if (x < wp.x - halfWidth || x > wp.x + halfWidth) return false;

            float low = Mathf.Min(y0, y1);
            float high = Mathf.Max(y0, y1);
            return high >= wp.y - halfHeight && low <= wp.y + halfHeight;
        }

        /// <summary>The ball ploughs through the block: any block the ball touches dies in one hit.</summary>
        public static void HitByBall(Vec2 position, float radius)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var block = active[i];
                if (block == null || block.resolved) continue;
                if (block.OverlapsCircle(position, radius)) block.KillByHit();
            }
        }

        /// <summary>Bullet check: the lowest block crossed by the bullet dies in one hit. Returns true when it met one.</summary>
        public static bool HitByBullet(float x, float y0, float y1)
        {
            FallingBlock target = null;
            float lowest = float.MaxValue;

            for (int i = 0; i < active.Count; i++)
            {
                var block = active[i];
                if (block == null || block.resolved) continue;
                if (!block.OverlapsVerticalSegment(x, y0, y1)) continue;

                float y = block.transform.position.y;
                if (y < lowest)
                {
                    lowest = y;
                    target = block;
                }
            }

            if (target == null) return false;

            target.KillByHit();
            return true;
        }

        /// <summary>Takes every falling block off the scene: the level is over or rebuilt.</summary>
        public static void DestroyAll()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var block = active[i];
                if (block == null) continue;
                block.resolved = true;
                Destroy(block.gameObject);
            }
            active.Clear();
        }
    }
}
