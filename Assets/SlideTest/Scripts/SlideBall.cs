using UnityEngine;
using UnityEngine.InputSystem;

namespace AstraBricks.SlideTest
{
    /// <summary>
    /// Minimal paddle and ball for test 1 of the slide sandbox: the paddle follows the pointer along
    /// the bottom, a tap launches the ball, the ball bounces off the walls and the paddle and knocks
    /// bricks out of the sliding field. Not the game's physics: a small self-contained loop for
    /// judging how knocking bricks out feels while the field keeps stepping down.
    /// </summary>
    public class SlideBall : MonoBehaviour
    {
        [Header("Field")]
        [Tooltip("Sliding field this ball plays against (the same GameObject).")]
        public SlideField field;

        [Tooltip("Playfield width in world units.")]
        public float fieldWidth = 100f;

        [Tooltip("Playfield height in world units.")]
        public float fieldHeight = 170f;

        [Header("Ball")]
        [Tooltip("Ball radius, units.")]
        public float ballRadius = 2.5f;

        [Tooltip("Ball speed, units per second.")]
        public float ballSpeed = 90f;

        [Tooltip("Launch angle spread around straight up, degrees.")]
        public float launchSpread = 5f;

        [Tooltip("Angle off vertical when the ball hits the paddle edge, degrees.")]
        public float paddleBounceAngle = 60f;

        [Header("Paddle")]
        [Tooltip("Paddle width, units.")]
        public float paddleWidth = 30f;

        [Tooltip("Paddle height, units.")]
        public float paddleHeight = 5f;

        [Tooltip("Paddle centre height above the bottom edge of the field, units.")]
        public float paddleBottomOffset = 14.5f;

        [Header("Look")]
        public Color paddleColor = new Color(0.95f, 0.95f, 1f, 1f);
        public Color ballColor = new Color(1f, 1f, 1f, 1f);

        Transform paddle;
        Transform ball;
        Vector3 ballPos;
        Vector2 vel;
        bool onPaddle = true;
        bool subscribed;

        static Sprite circleSprite;

        void OnEnable()
        {
            if (field != null && !subscribed)
            {
                field.Rebuilt += ResetBall;
                subscribed = true;
            }

            if (!Application.isPlaying) return;
            BuildRig();
            ResetBall();
        }

        void BuildRig()
        {
            if (paddle == null)
            {
                var pgo = new GameObject("Paddle");
                pgo.transform.SetParent(transform, false);

                var psr = pgo.AddComponent<SpriteRenderer>();
                psr.sprite = SlideField.BlockSprite();
                psr.color = paddleColor;
                psr.sortingOrder = 1;

                var pb = psr.sprite.bounds.size;
                pgo.transform.localScale = new Vector3(paddleWidth / pb.x, paddleHeight / pb.y, 1f);
                paddle = pgo.transform;
            }

            if (ball == null)
            {
                var bgo = new GameObject("Ball");
                bgo.transform.SetParent(transform, false);

                var bsr = bgo.AddComponent<SpriteRenderer>();
                bsr.sprite = CircleSprite();
                bsr.color = ballColor;
                bsr.sortingOrder = 2;

                bgo.transform.localScale = new Vector3(ballRadius * 2f, ballRadius * 2f, 1f);
                ball = bgo.transform;
            }

            PlacePaddle(paddle.position.x);
        }

        /// <summary>Puts the ball back on the paddle: waiting for a tap to launch.</summary>
        void ResetBall()
        {
            onPaddle = true;
            vel = Vector2.zero;
            if (ball == null) return;
            PlaceBallOnPaddle();
        }

        void Update()
        {
            if (!Application.isPlaying || field == null || paddle == null || ball == null) return;

            ReadPointer(out bool downNow, out bool active, out Vector2 screen);
            if (active)
            {
                Vector2 world = ScreenToWorld(screen);
                PlacePaddle(world.x);
            }

            if (onPaddle)
            {
                PlaceBallOnPaddle();
                if (downNow) Launch();
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Sub-steps so a fast ball never skips through a brick.
            float speed = vel.magnitude;
            int steps = Mathf.Max(1, Mathf.CeilToInt(speed * dt / Mathf.Max(0.1f, ballRadius * 0.5f)));
            float sdt = dt / steps;

            for (int s = 0; s < steps; s++)
                if (!Step(sdt)) return;
        }

        void Launch()
        {
            float spread = Random.Range(-launchSpread, launchSpread);
            float a = (90f + spread) * Mathf.Deg2Rad;
            vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ballSpeed;
            onPaddle = false;
        }

        void PlacePaddle(float x)
        {
            float limit = fieldWidth * 0.5f - paddleWidth * 0.5f;
            paddle.position = new Vector3(Mathf.Clamp(x, -limit, limit), Bottom() + paddleBottomOffset, 0f);
        }

        void PlaceBallOnPaddle()
        {
            ballPos = new Vector3(paddle.position.x, paddle.position.y + paddleHeight * 0.5f + ballRadius, 0f);
            ball.position = ballPos;
        }

        float Bottom() => -fieldHeight * 0.5f;

        /// <summary>One small move of the ball with all collisions. False = the ball was missed and reset.</summary>
        bool Step(float dt)
        {
            float halfW = fieldWidth * 0.5f;
            float halfH = fieldHeight * 0.5f;
            float r = ballRadius;

            ballPos += new Vector3(vel.x, vel.y, 0f) * dt;

            // Walls: left, right, top. The bottom means the ball is missed.
            if (ballPos.x - r < -halfW) { ballPos.x = -halfW + r; vel.x = Mathf.Abs(vel.x); }
            else if (ballPos.x + r > halfW) { ballPos.x = halfW - r; vel.x = -Mathf.Abs(vel.x); }

            if (ballPos.y + r > halfH) { ballPos.y = halfH - r; vel.y = -Mathf.Abs(vel.y); }

            if (ballPos.y - r < -halfH)
            {
                ResetBall();
                return false;
            }

            // Paddle: the hit offset sets the bounce angle, centre goes straight up, edges go wide.
            if (vel.y < 0f)
            {
                float dxp = ballPos.x - paddle.position.x;
                float dyp = ballPos.y - paddle.position.y;
                if (Mathf.Abs(dxp) < paddleWidth * 0.5f + r && Mathf.Abs(dyp) < paddleHeight * 0.5f + r)
                {
                    float hit = Mathf.Clamp(dxp / (paddleWidth * 0.5f), -1f, 1f);
                    float angle = hit * paddleBounceAngle * Mathf.Deg2Rad;
                    vel = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * vel.magnitude;
                    ballPos.y = paddle.position.y + paddleHeight * 0.5f + r;
                }
            }

            // Bricks: axis-aligned overlap, resolved along the shallower axis; a hit brick goes away.
            var bricks = field.Bricks;
            for (int i = bricks.Count - 1; i >= 0; i--)
            {
                var b = bricks[i];
                if (b == null || b.tr == null) continue;

                Vector3 c = b.tr.position;
                float ox = (b.halfSize.x + r) - Mathf.Abs(ballPos.x - c.x);
                float oy = (b.halfSize.y + r) - Mathf.Abs(ballPos.y - c.y);
                if (ox <= 0f || oy <= 0f) continue;

                if (ox < oy)
                {
                    float dir = ballPos.x >= c.x ? 1f : -1f;
                    ballPos.x = c.x + dir * (b.halfSize.x + r);
                    vel.x = Mathf.Abs(vel.x) * dir;
                }
                else
                {
                    float dir = ballPos.y >= c.y ? 1f : -1f;
                    ballPos.y = c.y + dir * (b.halfSize.y + r);
                    vel.y = Mathf.Abs(vel.y) * dir;
                }

                field.RemoveBrick(b);
                break;
            }

            ball.position = ballPos;
            return true;
        }

        static Vector2 ScreenToWorld(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return screen;
            var w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            return new Vector2(w.x, w.y);
        }

        /// <summary>Pointer this frame: mouse moves the paddle always, touch only while pressed.</summary>
        static void ReadPointer(out bool downNow, out bool active, out Vector2 screen)
        {
            downNow = false;
            active = false;
            screen = Vector2.zero;

            var touch = Touchscreen.current;
            if (touch != null && (touch.primaryTouch.press.isPressed || touch.primaryTouch.press.wasReleasedThisFrame))
            {
                downNow = touch.primaryTouch.press.wasPressedThisFrame;
                active = true;
                screen = touch.primaryTouch.position.ReadValue();
                return;
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                downNow = mouse.leftButton.wasPressedThisFrame;
                active = true;
                screen = mouse.position.ReadValue();
            }
        }

        /// <summary>Soft round ball sprite, 1x1 unit, one shared generated texture.</summary>
        static Sprite CircleSprite()
        {
            if (circleSprite != null) return circleSprite;

            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "SlideBall";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float half = size * 0.5f;
            float radius = half - 1f;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dy = y + 0.5f - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * alpha));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            circleSprite.name = "SlideBall";
            return circleSprite;
        }
    }
}
