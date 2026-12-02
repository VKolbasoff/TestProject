using System;
using System.Collections.Generic;
using AstraBricks.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstraBricks
{
    /// <summary>
    /// Balls. Movement is manual, no physics engine: every ball advances exactly to the next real collision
    /// (wall, paddle, brick) through AstraBricks.Core.BallSim — the same code the level simulator runs.
    /// The controller owns a list of balls, so one brick, one grid and one set of stats are shared by all of them.
    /// </summary>
    [ExecuteAlways]
    public class BallController : MonoBehaviour
    {
        /// <summary>One flying ball: its simulation state and the object drawn for it.</summary>
        sealed class BallUnit
        {
            public BallSim Sim;
            public Transform Visual;
            public SpriteRenderer Renderer;
        }

        [Tooltip("Game parameters asset. When empty, default values are used.")]
        public GameConfig config;

        [Tooltip("Paddle the ball starts on and bounces off.")]
        public PaddleController paddle;

        [Tooltip("Brick grid the ball collides with. Empty = walls and paddle only.")]
        public BrickField field;

        readonly List<BallUnit> units = new List<BallUnit>();

        bool attached = true;
        float idleTimer;
        Vector3 lastVisualScale = Vector3.zero;

        SimWorld world;
        int worldLayoutVersion = int.MinValue;

        GameConfig Cfg => GameConfig.Resolve(config);

        /// <summary>Speed multiplier from active buffs and debuffs: 1 = unchanged.</summary>
        float SpeedMultiplier =>
            ModifierService.Current != null ? ModifierService.Current.BallSpeedMultiplier : 1f;

        public bool Attached => attached;

        public float Radius => Cfg.ball.radius;

        /// <summary>Balls in play, including the one sitting on the paddle.</summary>
        public int BallCount => units.Count;

        /// <summary>Bricks still standing, exactly as the simulation sees them.</summary>
        public int BricksLeft => world != null ? world.Grid.AliveCount : 0;

        /// <summary>Position of the first ball, for telemetry and debugging.</summary>
        public Vector3 BallPosition => units.Count > 0 && units[0].Visual != null
            ? units[0].Visual.position
            : transform.position;

        /// <summary>Direction of the first ball, for telemetry and debugging.</summary>
        public Vector2 SimDirection =>
            units.Count > 0 && units[0].Sim != null
                ? new Vector2(units[0].Sim.Direction.X, units[0].Sim.Direction.Y)
                : Vector2.zero;

        /// <summary>Raised for every brick the ball touches: cell index and whether that hit broke it.</summary>
        public event Action<int, bool> BrickTouched;

        /// <summary>Raised when a ball bounces off the paddle.</summary>
        public event Action PaddleBounced;

        /// <summary>Raised when a ball bounces off a wall.</summary>
        public event Action WallBounced;

        /// <summary>Raised when a ball goes below the field.</summary>
        public event Action BallLost;

        void Awake()
        {
            if (paddle == null) paddle = FindAnyObjectByType<PaddleController>();
            if (field == null) field = FindAnyObjectByType<BrickField>();
        }

        void OnDestroy()
        {
            for (int i = units.Count - 1; i >= 0; i--)
            {
                var visual = units[i].Visual;
                if (visual != null && visual != transform) Destroy(visual.gameObject);
            }

            units.Clear();
        }

        void Update()
        {
            ApplyVisualSize();

            // Outside Play mode only the visual size is kept in sync with GameConfig:
            // the ball must not snap to a stale scene scale when Play stops.
            if (!Application.isPlaying) return;

            EnsureWorld();
            SyncPaddle();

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
            var own = GetComponent<SpriteRenderer>();
            if (own == null || own.sprite == null) return;

            var sprite = own.sprite.bounds.size;
            if (sprite.x <= 0f || sprite.y <= 0f) return;

            float diameter = Cfg.ball.radius * 2f;
            var scale = new Vector3(diameter / sprite.x, diameter / sprite.y, 1f);
            if ((scale - lastVisualScale).sqrMagnitude <= 0.000001f) return;

            lastVisualScale = scale;

            for (int i = 0; i < units.Count; i++)
                if (units[i].Visual != null) units[i].Visual.localScale = scale;

            // The extra balls are inactive outside Play; their scale is set when they are created.
            if (units.Count == 0) transform.localScale = scale;
        }

        bool LaunchRequested()
        {
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;

            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) return true;

            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) return true;

            return false;
        }

        void FollowPaddle()
        {
            if (paddle == null || units.Count == 0) return;

            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                unit.Sim.Position = new Vec2(paddle.transform.position.x, paddle.TopEdgeY + Cfg.ball.radius);
                unit.Sim.Direction = Vec2.Up;
                if (unit.Visual != null)
                    unit.Visual.position = new Vector3(unit.Sim.Position.X, unit.Sim.Position.Y, unit.Visual.position.z);
            }
        }

        void Launch()
        {
            if (world == null || units.Count == 0) return;

            attached = false;
            idleTimer = 0f;

            for (int i = 0; i < units.Count; i++) units[i].Sim.Launch(world);
            ApplyPositions();
        }

        void Move(float dt)
        {
            if (world == null || units.Count == 0) return;

            bool paddleHit = false;
            bool wallHit = false;
            bool lostAny = false;

            for (int i = units.Count - 1; i >= 0; i--)
            {
                var unit = units[i];
                unit.Sim.Step(world, dt);

                // The grid is already updated inside the step; the bricks only need their own hit reaction.
                for (int h = 0; h < unit.Sim.BrickHitCount; h++)
                {
                    BrickHit hit = unit.Sim.GetBrickHit(h);
                    BrickTouched?.Invoke(hit.Index, hit.Broke);

                    Brick brick = field != null ? field.BrickAt(hit.Index) : null;
                    if (brick != null) brick.Hit();
                }

                if (unit.Sim.PaddleHits > 0) paddleHit = true;
                if (unit.Sim.WallHits > 0) wallHit = true;

                if (unit.Sim.Lost)
                {
                    RemoveUnit(unit);
                    lostAny = true;
                    continue;
                }

                if (unit.Visual != null)
                    unit.Visual.position = new Vector3(unit.Sim.Position.X, unit.Sim.Position.Y, unit.Visual.position.z);
            }

            if (paddleHit)
            {
                var sound = SoundPlayer.Current;
                if (sound != null) sound.PlayPaddleHit();

                if (paddle != null) paddle.Kick();

                PaddleBounced?.Invoke();
            }

            if (wallHit) WallBounced?.Invoke();
            if (lostAny) BallLost?.Invoke();

            if (units.Count == 0) ResetToPaddle();
        }

        void ApplyPositions()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit.Visual == null) continue;

                unit.Visual.position = new Vector3(unit.Sim.Position.X, unit.Sim.Position.Y, unit.Visual.position.z);
            }
        }

        /// <summary>
        /// Spawns extra balls from the first ball: the multiball buff.
        /// The new balls fan out around the current direction, so they do not overlap.
        /// </summary>
        public void SpawnExtraBalls(int count)
        {
            if (count <= 0 || world == null) return;

            EnsureWorld();

            Vec2 origin;
            Vec2 baseDirection;

            if (units.Count == 0)
            {
                origin = new Vec2(paddle != null ? paddle.transform.position.x : 0f, paddle != null ? paddle.TopEdgeY + Cfg.ball.radius : 0f);
                baseDirection = Vec2.Up;
            }
            else
            {
                origin = units[0].Sim.Position;
                baseDirection = units[0].Sim.Direction;
            }

            if (baseDirection.SqrMagnitude < 1e-6f) baseDirection = Vec2.Up;

            bool wasAttached = attached;
            if (wasAttached)
            {
                attached = false;
                idleTimer = 0f;
                units[0].Sim.Launch(world);
            }

            const float spread = 25f;

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : (i + 1f) / (count + 1f);
                float angle = Mathf.Lerp(-spread, spread, t);

                Vec2 direction = baseDirection.Rotate(angle);
                if (direction.Y < 0.15f) direction = new Vec2(direction.X, 0.15f).Normalized;

                AddUnit(origin, direction);
            }
        }

        BallUnit AddUnit(Vec2 position, Vec2 direction)
        {
            var sim = new BallSim(new Rng(UnityEngine.Random.Range(1, int.MaxValue)))
            {
                Position = position,
                Direction = direction.Normalized
            };

            GameObject go = new GameObject("Ball_extra");
            go.transform.SetParent(transform.parent, false);

            var renderer = go.AddComponent<SpriteRenderer>();
            var own = GetComponent<SpriteRenderer>();

            if (own != null)
            {
                renderer.sprite = own.sprite;
                renderer.sortingOrder = own.sortingOrder;
                renderer.sortingLayerID = own.sortingLayerID;
                renderer.sharedMaterial = own.sharedMaterial;
            }

            var spriteSize = renderer.sprite != null ? renderer.sprite.bounds.size : Vector3.one;
            float diameter = Cfg.ball.radius * 2f;
            go.transform.localScale = new Vector3(
                spriteSize.x > 0f ? diameter / spriteSize.x : 1f,
                spriteSize.y > 0f ? diameter / spriteSize.y : 1f,
                1f);

            var unit = new BallUnit
            {
                Sim = sim,
                Visual = go.transform,
                Renderer = renderer
            };

            units.Add(unit);

            go.transform.position = new Vector3(position.X, position.Y, transform.position.z);

            return unit;
        }

        void RemoveUnit(BallUnit unit)
        {
            units.Remove(unit);

            if (unit.Visual == null) return;

            if (unit.Visual == transform)
            {
                // The first ball lives on this object: hide it instead of destroying the controller.
                if (unit.Renderer != null) unit.Renderer.enabled = false;
                return;
            }

            Destroy(unit.Visual.gameObject);
        }

        /// <summary>Rebuilds the simulated world when the brick layout changed.</summary>
        void EnsureWorld()
        {
            int version = field != null ? field.LayoutVersion : 0;
            if (world != null && version == worldLayoutVersion) return;

            worldLayoutVersion = version;

            FieldParams parameters = CurrentFieldParams();
            LevelGrid grid = BuildGrid(parameters);

            world = new SimWorld
            {
                Field = parameters,
                Grid = grid,
                Paddle = PaddleState.Create(parameters)
            };

            ResetBalls();
        }

        /// <summary>Drops every flying ball and puts a single one back on the paddle.</summary>
        void ResetBalls()
        {
            for (int i = units.Count - 1; i >= 0; i--)
            {
                var unit = units[i];
                if (unit.Visual == null || unit.Visual == transform) continue;
                Destroy(unit.Visual.gameObject);
            }

            units.Clear();

            var own = GetComponent<SpriteRenderer>();
            if (own != null) own.enabled = true;

            var sim = new BallSim(new Rng(UnityEngine.Random.Range(1, int.MaxValue)));
            sim.AttachToPaddle(world);

            units.Add(new BallUnit
            {
                Sim = sim,
                Visual = transform,
                Renderer = own
            });

            attached = true;
            idleTimer = 0f;
            ApplyPositions();
        }

        LevelGrid BuildGrid(in FieldParams parameters)
        {
            if (field == null || field.Columns <= 0 || field.Rows <= 0)
                return new LevelGrid(1, 1, 1f, 1f, 0f, 0f, new int[1], null);

            int count = field.Columns * field.Rows;
            var hits = new int[count];

            for (int i = 0; i < count; i++) hits[i] = field.CellHits(i);

            return new LevelGrid(
                field.Columns, field.Rows,
                field.CellWidth, field.CellHeight,
                field.Left, field.Top,
                hits, null);
        }

        FieldParams CurrentFieldParams()
        {
            var cfg = Cfg;

            return new FieldParams
            {
                Width = cfg.field.width,
                Height = cfg.field.height,
                WallThickness = cfg.field.wallThickness,

                BallRadius = cfg.ball.radius,
                BallSpeed = cfg.ball.speed * SpeedMultiplier,
                MaxDeviation = cfg.ball.maxDeviation,
                RandomDeviation = cfg.ball.randomDeviation,
                StartAngleSpread = cfg.ball.startAngleSpread,

                PaddleWidth = cfg.paddle.width,
                PaddleHeight = cfg.paddle.height,
                PaddleHeightAboveBottom = cfg.paddle.heightAboveBottom,
                PaddleBoundAngle = cfg.paddle.boundDirection,
                PaddleFollowTime = cfg.paddle.followTime,
                PaddleMaxCatchUpSpeed = cfg.paddle.maxCatchUpSpeed,

                BrickHeight = cfg.bricks.height,
                BrickTopOffset = cfg.bricks.topOffset
            };
        }

        /// <summary>Copies the live paddle pose and size into the simulated world every frame.</summary>
        void SyncPaddle()
        {
            if (world == null || paddle == null) return;

            var position = paddle.transform.position;

            world.Paddle.X = position.x;
            world.Paddle.Y = position.y;

            // The paddle collider already carries the buff width; fall back to the config when there is none.
            world.Paddle.Width = paddle.HalfWidth > 0.001f ? paddle.HalfWidth * 2f : Cfg.paddle.width;
            world.Paddle.Height = paddle.HalfHeight > 0.001f ? paddle.HalfHeight * 2f : Cfg.paddle.height;

            world.Field.BallSpeed = Cfg.ball.speed * SpeedMultiplier;
        }

        /// <summary>Puts a single ball back on the paddle: after a loss or a level restart.</summary>
        public void ResetToPaddle()
        {
            if (world == null) return;

            ResetBalls();
        }
    }
}
