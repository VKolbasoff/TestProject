using System;
using System.Collections.Generic;

namespace AstraBricks.Core
{
    /// <summary>One brick touched by the ball (or a blast) during a single step.</summary>
    public struct BrickHit
    {
        public int Index;
        public bool Broke;

        /// <summary>Hits the brick lost: 1 for a regular touch, more for an explosion that only cracked concrete.</summary>
        public int Damage;

        /// <summary>True when the hit comes from an explosion blast, not from the ball or a bullet.</summary>
        public bool Blast;
    }

    /// <summary>
    /// Ball movement and collision, shared by the game and the simulator.
    /// No physics engine and no per-frame stepping: the ball advances exactly to the next real event
    /// (wall, paddle, brick), so the result never depends on the frame rate and cannot tunnel.
    /// The collision shape is the ball circle expressed as a Minkowski-expanded rectangle test.
    /// </summary>
    public sealed class BallSim
    {
        /// <summary>Guard against a pathological loop inside one step.</summary>
        const int MaxEventsPerStep = 32;

        /// <summary>Push-back after a bounce, so the ball never starts a step exactly on a surface.</summary>
        const float Skin = 0.001f;

        BrickHit[] brickHits = new BrickHit[16];

        /// <summary>Neighbours of a blasted brick, rebuilt on every explosion. Eight is the whole ring.</summary>
        readonly int[] blastCandidates = new int[8];

        /// <summary>Scratch list for the hits of an explosive brick chain.</summary>
        readonly List<BrickHit> explosionHits = new List<BrickHit>(16);

        public Vec2 Position;
        public Vec2 Direction = Vec2.Up;
        public bool Lost;

        /// <summary>Comet ball: breaks the brick and flies through instead of bouncing off.</summary>
        public bool Comet;

        /// <summary>Fireballs blow up the brick and its neighbours, then fly on.</summary>
        public bool Fireball;

        public readonly Rng Rng;

        /// <summary>Bricks hit during the last step.</summary>
        public int BrickHitCount { get; private set; }

        public int PaddleHits { get; private set; }

        /// <summary>X where the ball touched the paddle this step: the sticky paddle keeps the ball there.</summary>
        public float PaddleContactX { get; private set; }

        public int WallHits { get; private set; }

        /// <summary>Bounces off a steel brick this step. Such a bounce does no damage, it only repels the ball.</summary>
        public int SteelHits { get; private set; }

        public BallSim(Rng rng)
        {
            Rng = rng ?? new Rng(1);
        }

        public BrickHit GetBrickHit(int i) => brickHits[i];

        /// <summary>Puts the ball on the paddle, ready to launch.</summary>
        public void AttachToPaddle(SimWorld world)
        {
            Lost = false;
            BrickHitCount = 0;
            PaddleHits = 0;
            WallHits = 0;
            SteelHits = 0;
            Direction = Vec2.Up;
            Position = new Vec2(world.Paddle.X, world.Paddle.TopEdgeY + world.Field.BallRadius + Skin);
        }

        /// <summary>Puts the ball on the paddle and sends it up within the configured angle spread.</summary>
        public void Launch(SimWorld world)
        {
            LaunchFrom(world.Paddle.X, world);
        }

        /// <summary>Launches a ball waiting on the paddle from its own spot on the paddle top.</summary>
        public void LaunchFrom(float x, SimWorld world)
        {
            AttachToPaddle(world);

            Position = new Vec2(x, world.Paddle.TopEdgeY + world.Field.BallRadius + Skin);

            float spread = world.Field.StartAngleSpread;
            float angle = Rng.Range(-spread, spread);
            Direction = Vec2.FromDegrees(90f + angle);
        }

        /// <summary>
        /// Advances the ball by one time slice. Several collisions can happen inside one call;
        /// the caller reads BrickHitCount / PaddleHits / Lost afterwards.
        /// </summary>
        public void Step(SimWorld world, float dt)
        {
            BrickHitCount = 0;
            PaddleHits = 0;
            PaddleContactX = 0f;
            WallHits = 0;
            SteelHits = 0;

            if (Lost || dt <= 0f) return;

            FieldParams field = world.Field;
            LevelGrid grid = world.Grid;
            PaddleState paddle = world.Paddle;

            float radius = field.BallRadius;
            float remaining = field.BallSpeed * dt;
            if (remaining <= 0f) return;

            float limLeft = -field.HalfWidth + radius;
            float limRight = field.HalfWidth - radius;
            float limTop = field.HalfHeight - radius;
            float lossLine = -field.HalfHeight - radius * 2f;

            int guard = 0;

            while (remaining > 1e-5f && guard++ < MaxEventsPerStep)
            {
                if (Position.Y < lossLine)
                {
                    Lost = true;
                    return;
                }

                float bestT = remaining;
                int bestKind = 0;
                Vec2 bestNormal = Vec2.Zero;
                int bestCell = -1;

                // Side walls.
                // A negative time means the ball already sits outside the wall limit: this happens when the
                // radius grows while the ball is in the strip the smaller radius allowed (the Small ball buff
                // ends). It bounces right here instead of flying out of the field for good.
                if (Direction.X > 1e-6f)
                {
                    float t = (limRight - Position.X) / Direction.X;
                    if (t < 0f) t = 0f;
                    if (t < bestT)
                    {
                        bestT = t;
                        bestKind = 1;
                        bestNormal = new Vec2(-1f, 0f);
                    }
                }
                else if (Direction.X < -1e-6f)
                {
                    float t = (limLeft - Position.X) / Direction.X;
                    if (t < 0f) t = 0f;
                    if (t < bestT)
                    {
                        bestT = t;
                        bestKind = 1;
                        bestNormal = new Vec2(1f, 0f);
                    }
                }

                // Top wall.
                if (Direction.Y > 1e-6f)
                {
                    float t = (limTop - Position.Y) / Direction.Y;
                    if (t < 0f) t = 0f;
                    if (t < bestT)
                    {
                        bestT = t;
                        bestKind = 1;
                        bestNormal = new Vec2(0f, -1f);
                    }
                }

                // Paddle, expanded by the ball radius.
                {
                    float minX = paddle.X - paddle.Width * 0.5f - radius;
                    float maxX = paddle.X + paddle.Width * 0.5f + radius;
                    float minY = paddle.Y - paddle.Height * 0.5f - radius;
                    float maxY = paddle.Y + paddle.Height * 0.5f + radius;

                    if (RayAabb(Position, Direction, minX, minY, maxX, maxY, bestT, out float t, out Vec2 normal) && t < bestT)
                    {
                        bestT = t;
                        bestKind = 2;
                        bestNormal = normal;
                    }
                }

                // Bricks, expanded by the ball radius.
                for (int i = 0; i < grid.CellCount; i++)
                {
                    if (grid.HitsLeft(i) <= 0) continue;

                    grid.CellBounds(i, out float minX, out float minY, out float maxX, out float maxY);

                    if (RayAabb(Position, Direction, minX - radius, minY - radius, maxX + radius, maxY + radius, bestT, out float t, out Vec2 normal) && t < bestT)
                    {
                        bestT = t;
                        bestKind = 3;
                        bestNormal = normal;
                        bestCell = i;
                    }
                }

                if (bestKind == 0)
                {
                    Position += Direction * remaining;
                    remaining = 0f;
                    break;
                }

                if (bestT > 0f)
                {
                    Position += Direction * bestT;
                    remaining -= bestT;
                }

                if (bestNormal.SqrMagnitude < 1e-8f) bestNormal = -Direction.Normalized;

                switch (bestKind)
                {
                    case 1:
                        WallHits++;
                        Direction = Vec2.Reflect(Direction, bestNormal).Normalized;
                        Position += bestNormal * Skin;
                        break;

                    case 2:
                    {
                        // Any paddle contact counts as a top hit: the bounce angle comes from the contact
                        // point and the ball goes back on top of the paddle.
                        // A wall-style bounce off the side is not used: the paddle follows the finger with
                        // no speed of its own (it jumps up to maxCatchUpSpeed per frame while the ball keeps
                        // its BallSpeed), so a ball kicked sideways cannot outrun the paddle - it gets hit
                        // again every frame and the contact turns into a burst of bounces.
                        PaddleHits++;
                        float contactX = Position.X - radius * bestNormal.X;
                        PaddleContactX = contactX;
                        Direction = paddle.BounceDirection(contactX, field, Rng);
                        Position = new Vec2(Position.X, paddle.TopEdgeY + radius + Skin);
                        break;
                    }

                    case 3:
                    {
                        // Steel protection. A comet proof brick bounces the comet ball only, so a normal
                        // ball still wears it down hit by hit; a stable brick bounces every ball.
                        // No pickup opens either of them yet: see Docs/Design/TODO_AstraBricks.md.
                        bool blocked = grid.IsStable(bestCell) || (grid.IsCometProof(bestCell) && Comet);

                        if (blocked)
                        {
                            SteelHits++;
                            Direction = Vec2.Reflect(Direction, bestNormal).Normalized;
                            ApplyDeviation(field);
                            Position += bestNormal * Skin;
                            break;
                        }

                        if (Fireball)
                        {
                            ExplodeAt(grid, bestCell, field.FireballExtraBlocks);
                            Direction = Vec2.Reflect(Direction, bestNormal).Normalized;
                            ApplyDeviation(field);
                            Position += bestNormal * Skin;
                            break;
                        }

                        bool broke = Comet ? grid.KillCell(bestCell) : grid.HitCell(bestCell);
                        AddBrickHit(bestCell, broke);
                        if (broke && grid.IsExplosive(bestCell)) Detonate(grid, bestCell);

                        if (!Comet)
                        {
                            Direction = Vec2.Reflect(Direction, bestNormal).Normalized;
                            ApplyDeviation(field);
                        }

                        Position += bestNormal * Skin;
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// The fireball blast: the touched brick goes first, then up to <paramref name="extraBlocks"/>
        /// of its neighbours, picked at random among the ones that are still standing. Steel blocks and
        /// comet proof bricks are the two a blast cannot open, so they are never picked.
        /// </summary>
        void ExplodeAt(LevelGrid grid, int cell, int extraBlocks)
        {
            KillBrick(grid, cell);
            if (grid.IsExplosive(cell)) Detonate(grid, cell);

            if (extraBlocks <= 0) return;

            int col = grid.ColOf(cell);
            int row = grid.RowOf(cell);
            int candidates = 0;

            for (int dr = -1; dr <= 1; dr++)
            {
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0) continue;

                    int c = col + dc;
                    int r = row + dr;
                    if (c < 0 || c >= grid.Cols || r < 0 || r >= grid.Rows) continue;

                    int index = grid.IndexOf(c, r);
                    if (!grid.IsAlive(index)) continue;

                    // The blast does not touch bricks that only the missing special buff may open.
                    if (grid.IsStable(index) || grid.IsCometProof(index)) continue;

                    blastCandidates[candidates++] = index;
                }
            }

            for (int picked = 0; picked < extraBlocks && candidates > 0; )
            {
                int pick = Rng.Range(0, candidates);
                int index = blastCandidates[pick];
                blastCandidates[pick] = blastCandidates[--candidates];

                // A chain from an earlier pick may have taken the cell already.
                if (!grid.IsAlive(index)) continue;

                KillBrick(grid, index);
                if (grid.IsExplosive(index)) Detonate(grid, index);
                picked++;
            }
        }

        /// <summary>Kills one cell and reports it as a brick hit, so the field draws the break.</summary>
        void KillBrick(LevelGrid grid, int index)
        {
            grid.KillCell(index);
            AddBrickHit(index, true);
        }

        /// <summary>Explosive brick went off: resolve the ring blast and report the extra hits.</summary>
        void Detonate(LevelGrid grid, int origin)
        {
            explosionHits.Clear();
            BrickExplosion.Resolve(grid, origin, explosionHits);

            for (int i = 0; i < explosionHits.Count; i++)
            {
                var hit = explosionHits[i];
                AddBrickHit(hit.Index, hit.Broke, hit.Damage, hit.Blast);
            }
        }

        /// <summary>
        /// Records a brick hit of this step. The buffer grows when it runs full: a fireball blast adds
        /// a whole ring of hits at once, and dropping the extra hits would leave bricks standing over
        /// dead cells.
        /// </summary>
        void AddBrickHit(int index, bool broke, int damage = 1, bool blast = false)
        {
            if (BrickHitCount >= brickHits.Length) Array.Resize(ref brickHits, brickHits.Length * 2);

            brickHits[BrickHitCount].Index = index;
            brickHits[BrickHitCount].Broke = broke;
            brickHits[BrickHitCount].Damage = damage > 0 ? damage : 1;
            brickHits[BrickHitCount].Blast = blast;
            BrickHitCount++;
        }

        /// <summary>Horizontal guard and random spread applied after every brick bounce, as in the game.</summary>
        void ApplyDeviation(in FieldParams field)
        {
            // Random spread first, so the guard below always has the last word on the angle.
            // The sign is symmetric: an angle that only ever flattens would end in a sideways run.
            float rnd = Rng.Range(-field.RandomDeviation, field.RandomDeviation);
            Direction = new Vec2(Direction.X + rnd, Direction.Y - rnd).Normalized;

            // Horizontal guard: past the limit the horizontal part is cut back to it and the vertical
            // part is rebuilt from the unit circle, so the ball always leaves steeper than it came.
            float limit = Math.Max(0f, Math.Min(1f, field.MaxDeviation));
            if (Math.Abs(Direction.X) > limit)
            {
                float xSign = Direction.X < 0f ? -1f : 1f;
                float ySign = Direction.Y < 0f ? -1f : 1f;
                float vertical = (float)Math.Sqrt(Math.Max(0.0, 1.0 - limit * limit));
                Direction = new Vec2(xSign * limit, ySign * vertical);
            }
        }

        /// <summary>
        /// Slab ray/box test. Returns the entry distance along the (unit) direction and the normal
        /// of the face the ray enters through.
        /// </summary>
        public static bool RayAabb(Vec2 origin, Vec2 direction, float minX, float minY, float maxX, float maxY, float maxDistance, out float t, out Vec2 normal)
        {
            t = 0f;
            normal = Vec2.Zero;

            if (maxDistance <= 0f) return false;

            float enter = 0f;
            float exit = maxDistance;
            Vec2 enterNormal = Vec2.Zero;

            if (Math.Abs(direction.X) < 1e-6f)
            {
                if (origin.X < minX || origin.X > maxX) return false;
            }
            else
            {
                float inv = 1f / direction.X;
                float t1 = (minX - origin.X) * inv;
                float t2 = (maxX - origin.X) * inv;
                Vec2 n1 = new Vec2(-1f, 0f);

                if (t1 > t2)
                {
                    float swap = t1;
                    t1 = t2;
                    t2 = swap;
                    n1 = new Vec2(1f, 0f);
                }

                if (t1 > enter)
                {
                    enter = t1;
                    enterNormal = n1;
                }

                if (t2 < exit) exit = t2;
                if (enter > exit) return false;
            }

            if (Math.Abs(direction.Y) < 1e-6f)
            {
                if (origin.Y < minY || origin.Y > maxY) return false;
            }
            else
            {
                float inv = 1f / direction.Y;
                float t1 = (minY - origin.Y) * inv;
                float t2 = (maxY - origin.Y) * inv;
                Vec2 n1 = new Vec2(0f, -1f);

                if (t1 > t2)
                {
                    float swap = t1;
                    t1 = t2;
                    t2 = swap;
                    n1 = new Vec2(0f, 1f);
                }

                if (t1 > enter)
                {
                    enter = t1;
                    enterNormal = n1;
                }

                if (t2 < exit) exit = t2;
                if (enter > exit) return false;
            }

            // Origin already inside the box: push out through the nearest face.
            if (enterNormal.SqrMagnitude < 1e-8f)
            {
                float dl = origin.X - minX;
                float dr = maxX - origin.X;
                float db = origin.Y - minY;
                float dt = maxY - origin.Y;
                float m = Math.Min(Math.Min(dl, dr), Math.Min(db, dt));

                if (m == dl) enterNormal = new Vec2(-1f, 0f);
                else if (m == dr) enterNormal = new Vec2(1f, 0f);
                else if (m == db) enterNormal = new Vec2(0f, -1f);
                else enterNormal = new Vec2(0f, 1f);
            }

            t = enter;
            normal = enterNormal;
            return enter <= exit;
        }
    }
}
