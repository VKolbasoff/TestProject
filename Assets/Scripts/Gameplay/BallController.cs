using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Ball. Movement is manual, no physics: one step per frame, a forward ray and two side rays,
    /// reflection off the hit normal, and for the paddle the angle comes from the hit point.
    /// All numbers come from GameConfig.
    /// </summary>
    [ExecuteAlways]
    public class BallController : MonoBehaviour
    {
        [Tooltip("Game parameters asset. When empty, default values are used.")]
        public GameConfig config;

        [Tooltip("Paddle the ball starts on and bounces off.")]
        public PaddleController paddle;

        [Tooltip("Layers that count as collisions.")]
        public LayerMask collisionMask = ~0;

        Vector2 direction = Vector2.up;
        bool attached = true;
        float idleTimer;
        int lastSideHitFrame = -100;
        Vector3 lastVisualScale = Vector3.zero;

        GameConfig Cfg => GameConfig.Resolve(config);

        /// <summary>Speed multiplier from active buffs and debuffs: 1 = unchanged.</summary>
        float SpeedMultiplier =>
            ModifierService.Current != null ? ModifierService.Current.BallSpeedMultiplier : 1f;

        public bool Attached => attached;

        public float Radius => Cfg.ball.radius;

        void Awake()
        {
            if (paddle == null) paddle = FindAnyObjectByType<PaddleController>();
        }

        void Update()
        {
            ApplyVisualSize();

            // Outside Play mode only the visual size is kept in sync with GameConfig:
            // the ball must not snap to a stale scene scale when Play stops.
            if (!Application.isPlaying) return;

            if (attached)
            {
                FollowPaddle();
                idleTimer += Time.deltaTime;
                if (idleTimer >= Cfg.ball.autoStartDelay || LaunchRequested())
                {
                    Launch();
                }
                return;
            }

            Move(Time.deltaTime);
        }

        /// <summary>The sprite is scaled so that the visual radius matches the config.</summary>
        void ApplyVisualSize()
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return;

            var sprite = sr.sprite.bounds.size;
            if (sprite.x <= 0f || sprite.y <= 0f) return;

            float diameter = Cfg.ball.radius * 2f;
            var scale = new Vector3(diameter / sprite.x, diameter / sprite.y, 1f);
            if ((scale - lastVisualScale).sqrMagnitude > 0.000001f)
            {
                lastVisualScale = scale;
                transform.localScale = scale;
            }
        }

        bool LaunchRequested()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;

            var touch = UnityEngine.InputSystem.Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) return true;

            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) return true;

            return false;
        }

        void FollowPaddle()
        {
            if (paddle == null) return;
            transform.position = new Vector3(
                paddle.transform.position.x,
                paddle.TopEdgeY + Cfg.ball.radius,
                transform.position.z);
        }

        void Launch()
        {
            attached = false;
            idleTimer = 0f;

            float angle = Random.Range(-Cfg.ball.startAngleSpread, Cfg.ball.startAngleSpread);
            direction = Quaternion.AngleAxis(angle, Vector3.forward) * Vector3.up;
            direction.Normalize();
        }

        void Move(float dt)
        {
            var cfg = Cfg;
            float step = cfg.ball.speed * SpeedMultiplier * dt;
            if (step <= 0f) return;

            float radius = cfg.ball.radius;
            float fieldBottom = -cfg.field.height * 0.5f;

            Vector2 position = transform.position;
            Vector2 delta = direction * step;

            var hit = Cast(position, delta, radius);
            if (hit.collider != null)
            {
                OnHit(hit, cfg);
                return;
            }

            Vector2 next = position + delta;
            if (next.y < fieldBottom - radius * 2f)
            {
                ResetToPaddle();
                return;
            }

            transform.position = new Vector3(next.x, next.y, transform.position.z);
        }

        RaycastHit2D Cast(Vector2 position, Vector2 delta, float radius)
        {
            float length = delta.magnitude;
            if (length <= 0f) return default;

            Vector2 dir = delta.normalized;
            Vector2 offset = dir * radius;

            var hit = Physics2D.Raycast(position + offset, dir, length, collisionMask);
            if (hit.collider != null) return hit;

            if (lastSideHitFrame + Cfg.ball.sideRayCooldownFrames >= Time.frameCount) return default;

            Vector2 left = position + new Vector2(-offset.y, offset.x);
            hit = Physics2D.Raycast(left, dir, length, collisionMask);
            if (hit.collider != null)
            {
                lastSideHitFrame = Time.frameCount;
                return hit;
            }

            Vector2 right = position + new Vector2(offset.y, -offset.x);
            hit = Physics2D.Raycast(right, dir, length, collisionMask);
            if (hit.collider != null)
            {
                lastSideHitFrame = Time.frameCount;
                return hit;
            }

            return default;
        }

        void OnHit(RaycastHit2D hit, GameConfig cfg)
        {
            var bat = hit.collider.GetComponent<PaddleController>();

            if (bat != null)
            {
                var sound = SoundPlayer.Current;
                if (sound != null) sound.PlayPaddleHit();

                bat.Kick();

                direction = bat.GetBoundDirection(hit.point);
                transform.position = new Vector3(
                    transform.position.x,
                    bat.TopEdgeY + cfg.ball.radius,
                    transform.position.z);
                return;
            }

            var brick = hit.collider.GetComponent<Brick>();
            if (brick != null) brick.Hit();

            direction = Vector2.Reflect(direction, hit.normal);

            if (Mathf.Abs(direction.x) > cfg.ball.maxDeviation)
            {
                direction.y -= 1f - cfg.ball.maxDeviation;
                direction.Normalize();
            }

            float rnd = direction.x > 0f
                ? Random.Range(0f, cfg.ball.randomDeviation)
                : Random.Range(-cfg.ball.randomDeviation, 0f);
            direction.x += rnd;
            direction.y -= rnd;
            direction.Normalize();
        }

        public void ResetToPaddle()
        {
            attached = true;
            idleTimer = 0f;
            direction = Vector2.up;
            FollowPaddle();
        }
    }
}
