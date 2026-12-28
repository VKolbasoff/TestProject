using System;
using System.Collections.Generic;

namespace AstraBricks.Core
{
    /// <summary>One bullet of the paddle guns flying up its column.</summary>
    public sealed class GunBullet
    {
        public float X;
        public float Y;
    }

    /// <summary>
    /// Paddle guns without the picture. Mirrors PaddleGuns: the guns come out after the buff is caught,
    /// the first volley leaves when the spawn moves finish, then a volley every fireInterval. A volley
    /// fires both guns from the paddle ends; a bullet takes damage off the lowest living brick in its
    /// column, a stable brick eats the bullet without damage, and the bullet is gone above the field.
    /// </summary>
    public sealed class GunState
    {
        readonly List<GunBullet> bullets = new List<GunBullet>();

        /// <summary>Scratch list for the hits of an explosive brick chain hit by a bullet.</summary>
        readonly List<BrickHit> explosionHits = new List<BrickHit>(16);

        int lastLevel;
        float spawnElapsed;
        float fireTimer;

        public IReadOnlyList<GunBullet> Bullets => bullets;

        public int BulletCount => bullets.Count;

        public void Reset()
        {
            bullets.Clear();
            lastLevel = 0;
            spawnElapsed = 0f;
            fireTimer = 0f;
        }

        /// <summary>
        /// One frame of the guns. Bullet hits are added to <paramref name="hits"/> as breakable hits with
        /// Broke = true when the bullet broke the brick, so the runner can roll the pickup drop.
        /// </summary>
        public void Step(float dt, SimWorld world, GunRules cfg, int level, bool levelCleared, List<BrickHit> hits)
        {
            if (levelCleared)
            {
                bullets.Clear();
                lastLevel = 0;
                return;
            }

            if (cfg == null) return;

            if (level != lastLevel)
            {
                // The buff just started: the spawn moves start from scratch.
                if (level > 0 && lastLevel <= 0)
                {
                    spawnElapsed = 0f;
                    fireTimer = 0f;
                }

                lastLevel = level;
            }

            if (level > 0) spawnElapsed += dt;

            bool ready = level > 0 && spawnElapsed >= cfg.SpawnTime;

            if (ready)
            {
                fireTimer -= dt;
                if (fireTimer <= 0f)
                {
                    FireVolley(world, cfg);
                    fireTimer = Math.Max(0.02f, cfg.FireInterval);
                }
            }

            UpdateBullets(dt, world, cfg, hits);
        }

        void FireVolley(SimWorld world, GunRules cfg)
        {
            var paddle = world.Paddle;
            float mountX = Math.Max(0f, paddle.Width * 0.5f - cfg.MountInset);
            float muzzleY = paddle.Y + cfg.MountHeight + cfg.GunHeight;
            float y = muzzleY + cfg.BulletHeight * 0.5f;

            bullets.Add(new GunBullet { X = paddle.X - mountX, Y = y });
            bullets.Add(new GunBullet { X = paddle.X + mountX, Y = y });
        }

        void UpdateBullets(float dt, SimWorld world, GunRules cfg, List<BrickHit> hits)
        {
            if (bullets.Count == 0) return;

            float step = Math.Max(0f, cfg.BulletSpeed) * dt;
            float top = world.Field.HalfHeight;

            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                var bullet = bullets[i];

                float from = bullet.Y;
                float to = from + step;

                if (TryHitBrick(world.Grid, bullet.X, from, to, cfg.Damage, hits))
                {
                    bullets.RemoveAt(i);
                    continue;
                }

                if (to > top)
                {
                    bullets.RemoveAt(i);
                    continue;
                }

                bullet.Y = to;
            }
        }

        /// <summary>Checks the cells the bullet crosses: the lowest living brick in its column stops it.</summary>
        bool TryHitBrick(LevelGrid grid, float x, float y0, float y1, int damage, List<BrickHit> hits)
        {
            int cols = grid.Cols;
            int rows = grid.Rows;
            if (cols <= 0 || rows <= 0) return false;

            float cellWidth = Math.Max(0.0001f, grid.CellWidth);
            float cellHeight = Math.Max(0.0001f, grid.CellHeight);

            int col = FloorToInt((x - grid.Left) / cellWidth);
            if (col < 0 || col >= cols) return false;

            int rowFrom = FloorToInt((grid.Top - y0) / cellHeight);
            int rowTo = FloorToInt((grid.Top - y1) / cellHeight);

            // The bullet flies up: a larger row index is lower, so the first brick met is the largest row.
            for (int row = rowFrom; row >= rowTo; row--)
            {
                if (row < 0 || row >= rows) continue;

                int cell = row * cols + col;
                if (!grid.IsAlive(cell)) continue;

                // Mirrors BallController.BulletHit: a stable brick takes no damage, the bullet still goes.
                if (damage > 0 && !grid.IsStable(cell))
                {
                    bool broke = false;
                    for (int i = 0; i < damage && grid.IsAlive(cell); i++)
                        if (grid.HitCell(cell)) broke = true;

                    if (broke)
                    {
                        bool explosive = grid.IsExplosive(cell);
                        if (hits != null) hits.Add(new BrickHit { Index = cell, Broke = true, Damage = 1 });

                        if (explosive)
                        {
                            explosionHits.Clear();
                            BrickExplosion.Resolve(grid, cell, explosionHits);
                            if (hits != null) hits.AddRange(explosionHits);
                        }
                    }
                }

                return true;
            }

            return false;
        }

        static int FloorToInt(float value)
        {
            return (int)Math.Floor(value);
        }
    }
}
