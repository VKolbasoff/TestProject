using System.Collections.Generic;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Paddle guns: the gun buff puts a cannon on each end of the paddle, and every further catch of
    /// the buff raises the gun level (gun_01..gun_04). While the buff runs both guns shoot bullets
    /// straight up on a timer; a bullet takes off the configured hits of the first brick it meets
    /// and disappears. Positions, sizes, rate of fire and the bullet itself live in GameConfig.guns.
    /// </summary>
    [ExecuteAlways]
    public class PaddleGuns : MonoBehaviour
    {
        [Tooltip("Game parameters asset.")]
        public GameConfig config;

        [Tooltip("Paddle the guns ride on. Empty = the paddle on this object.")]
        public PaddleController paddle;

        [Tooltip("Ball controller: the grid the bullets hit. Empty = found in the scene.")]
        public BallController balls;

        sealed class Bullet
        {
            public Transform transform;
            public float x;
            public float y;
        }

        readonly List<Bullet> bullets = new List<Bullet>();

        SpriteRenderer leftGun;
        SpriteRenderer rightGun;
        int lastLevel = -1;
        float fireTimer;
        int nextBullet;
        float spawnElapsed;

        GameConfig Cfg => GameConfig.Resolve(config);

        void Awake()
        {
            EnsureGuns();
        }

        void OnEnable()
        {
            EnsureGuns();
        }

        void OnDisable()
        {
            // The finish takes the bullets away with the paddle. Hiding the paddle for the settings
            // pause keeps the guns and the volley timer as they are: the pulse simply continues when the
            // screen closes instead of replaying the spawn animation and the first volley all over again.
            if (Application.isPlaying && balls != null && balls.LevelCleared) ClearBullets();
        }

        /// <summary>Finds the gun sprites or builds them once as children of the paddle. Works in the editor too.</summary>
        void EnsureGuns()
        {
            if (paddle == null) paddle = GetComponent<PaddleController>();
            if (paddle == null) return;

            leftGun = FindOrCreate("Gun_Left", leftGun);
            rightGun = FindOrCreate("Gun_Right", rightGun);
        }

        SpriteRenderer FindOrCreate(string gunName, SpriteRenderer known)
        {
            if (known != null) return known;

            var existing = transform.Find(gunName);
            var sr = existing != null ? existing.GetComponent<SpriteRenderer>() : null;

            if (sr == null)
            {
                var go = existing != null ? existing.gameObject : new GameObject(gunName);
                go.transform.SetParent(transform, false);
                sr = go.AddComponent<SpriteRenderer>();
            }

            return sr;
        }

        void Update()
        {
            var cfg = Cfg.guns;

            if (!Application.isPlaying)
            {
                // Outside Play the first gun level is drawn upright on its port, so the mounts can be tuned by eye.
                if (cfg.levels != null && cfg.levels.Length > 0) ApplyGuns(1, TotalSpawnTime(cfg));
                return;
            }

            if (balls == null) balls = FindAnyObjectByType<BallController>();

            var modifiers = ModifierService.Current;
            int level = modifiers != null ? modifiers.GunLevel : 0;
            if (balls != null && balls.LevelCleared) level = 0;

            float dt = Time.deltaTime;
            float totalSpawn = TotalSpawnTime(cfg);

            if (level != lastLevel)
            {
                // The buff just started: the guns begin sliding out from behind the paddle, lying flat.
                if (level > 0 && lastLevel <= 0)
                {
                    spawnElapsed = 0f;
                    fireTimer = 0f;
                }

                lastLevel = level;
            }

            if (level > 0) spawnElapsed += dt;

            ApplyGuns(level, spawnElapsed);

            // The guns only shoot once every move is done: they have to stand beside the paddle first.
            bool ready = level > 0 && spawnElapsed >= totalSpawn;

            if (ready)
            {
                fireTimer -= dt;
                if (fireTimer <= 0f)
                {
                    FireVolley();
                    fireTimer = Mathf.Max(0.02f, cfg.fireInterval);
                }
            }

            UpdateBullets(dt);
        }

        static float TotalSpawnTime(GunSettings cfg)
        {
            return Mathf.Max(0f, cfg.slideTime) + Mathf.Max(0f, cfg.rotateTime) + Mathf.Max(0f, cfg.dropTime);
        }

        /// <summary>
        /// Shows the gun sprites of the level and puts them where the spawn animation has got to by now:
        /// first move — the gun lies flat behind the paddle and slides out to its side;
        /// second move — it turns from lying to pointing up;
        /// third move — the upright gun lowers to its mount height. 0 = hidden, the elapsed time is clamped.
        /// </summary>
        void ApplyGuns(int level, float elapsed)
        {
            if (leftGun == null || rightGun == null) EnsureGuns();
            if (leftGun == null || rightGun == null || paddle == null) return;

            var cfg = Cfg.guns;
            var sprites = cfg.levels;
            var sprite = level > 0 && sprites != null && sprites.Length > 0
                ? sprites[Mathf.Clamp(level - 1, 0, sprites.Length - 1)]
                : null;

            bool show = sprite != null;
            if (leftGun.enabled != show) leftGun.enabled = show;
            if (rightGun.enabled != show) rightGun.enabled = show;
            if (!show) return;

            if (leftGun.sprite != sprite) leftGun.sprite = sprite;
            if (rightGun.sprite != sprite) rightGun.sprite = sprite;
            if (leftGun.sortingOrder != cfg.gunSortingOrder) leftGun.sortingOrder = cfg.gunSortingOrder;
            if (rightGun.sortingOrder != cfg.gunSortingOrder) rightGun.sortingOrder = cfg.gunSortingOrder;

            float scale = Mathf.Max(0.01f, cfg.gunScale);
            var wantedScale = new Vector3(scale, scale, 1f);
            if (leftGun.transform.localScale != wantedScale) leftGun.transform.localScale = wantedScale;
            if (rightGun.transform.localScale != wantedScale) rightGun.transform.localScale = wantedScale;

            float gunHeight = sprite.bounds.size.y * scale;
            var leftPose = GunPose(-1f, gunHeight, elapsed, cfg);
            var rightPose = GunPose(1f, gunHeight, elapsed, cfg);

            if (leftGun.transform.localPosition != leftPose.Position) leftGun.transform.localPosition = leftPose.Position;
            if (rightGun.transform.localPosition != rightPose.Position) rightGun.transform.localPosition = rightPose.Position;
            if (leftGun.transform.localRotation != leftPose.Rotation) leftGun.transform.localRotation = leftPose.Rotation;
            if (rightGun.transform.localRotation != rightPose.Rotation) rightGun.transform.localRotation = rightPose.Rotation;
        }

        struct Pose
        {
            public Vector3 Position;
            public Quaternion Rotation;
        }

        /// <summary>
        /// Pose of one gun at the given moment of the spawn. The pivot is the bottom centre of the gun:
        /// it starts behind the paddle centre lying flat at the hidden height (the barrel pointing away
        /// from the paddle), slides sideways out from behind the paddle, turns around that pivot to point up,
        /// and only then lowers from the hidden height to the mount height.
        /// </summary>
        Pose GunPose(float sign, float gunHeight, float elapsed, GunSettings cfg)
        {
            float mountX = MountX();
            float slide = Mathf.Max(0f, cfg.slideTime);
            float rotate = Mathf.Max(0f, cfg.rotateTime);
            float drop = Mathf.Max(0f, cfg.dropTime);
            float hiddenY = cfg.spawnHeight;

            // First move: slide out from behind the paddle, lying flat at the hidden height.
            float slideK = slide > 0f ? Mathf.Clamp01(elapsed / slide) : 1f;
            slideK = 1f - (1f - slideK) * (1f - slideK);
            float pivotX = sign * mountX * slideK;

            // Second move: turn from lying flat to pointing up. The left gun lies with its barrel to the left,
            // the right one to the right, so both turn towards the vertical.
            float rotateK = rotate > 0f ? Mathf.Clamp01((elapsed - slide) / rotate) : 1f;
            rotateK = 1f - (1f - rotateK) * (1f - rotateK);
            float lyingAngle = -90f * sign;
            float angle = rotateK >= 1f ? 0f : Mathf.Lerp(lyingAngle, 0f, rotateK);

            // Third move: lower the upright gun from behind the paddle to its working height.
            float dropK = drop > 0f ? Mathf.Clamp01((elapsed - slide - rotate) / drop) : 1f;
            dropK = 1f - (1f - dropK) * (1f - dropK);
            float pivotY = Mathf.Lerp(hiddenY, cfg.mountHeight, dropK);

            float radians = angle * Mathf.Deg2Rad;
            var position = new Vector3(
                pivotX - Mathf.Sin(radians) * gunHeight * 0.5f,
                pivotY + Mathf.Cos(radians) * gunHeight * 0.5f,
                0f);

            return new Pose
            {
                Position = position,
                Rotation = Quaternion.Euler(0f, 0f, angle)
            };
        }

        /// <summary>How far the gun mount is from the paddle centre along X, units.</summary>
        float MountX()
        {
            float half = paddle != null ? paddle.HalfWidth : 0f;
            return Mathf.Max(0f, half - Cfg.guns.mountInset);
        }

        /// <summary>Shoots both guns at once: one bullet from every muzzle, one sound for the volley.</summary>
        void FireVolley()
        {
            if (balls == null || balls.LevelCleared) return;

            var cfg = Cfg.guns;
            if (paddle == null) return;

            var bullet = NextBulletSprite();
            if (bullet == null) return;

            FireFrom(-1f, bullet);
            FireFrom(1f, bullet);

            // Recoil: the paddle sags and springs back on every volley, the same kick a ball bounce gives it.
            paddle.Kick();

            var sound = SoundPlayer.Current;
            if (sound != null) sound.PlayGunShot();
        }

        /// <summary>
        /// Bullet sprite of the next volley. With several sprites in the list they go in turn,
        /// so the variants can be compared live; with one sprite every shot uses it.
        /// </summary>
        Sprite NextBulletSprite()
        {
            var sprites = Cfg.guns.bulletSprites;
            if (sprites == null || sprites.Length == 0) return null;

            for (int i = 0; i < sprites.Length; i++)
            {
                int index = (nextBullet + i) % sprites.Length;
                if (sprites[index] == null) continue;

                nextBullet = (index + 1) % sprites.Length;
                return sprites[index];
            }

            return null;
        }

        /// <summary>Spawns one bullet straight above the muzzle, its bottom edge at the top of the gun.</summary>
        void FireFrom(float sign, Sprite bulletSprite)
        {
            var cfg = Cfg.guns;
            float scale = Mathf.Max(0.01f, cfg.bulletScale);
            float bulletHeight = bulletSprite.bounds.size.y * scale;

            var paddlePosition = paddle.transform.position;
            float x = paddlePosition.x + sign * MountX();
            float muzzleY = paddlePosition.y + cfg.mountHeight + CurrentGunHeight();
            float y = muzzleY + bulletHeight * 0.5f;

            var go = new GameObject("Bullet");
            go.transform.SetParent(transform.parent, true);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            go.transform.position = new Vector3(x, y, paddlePosition.z);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = bulletSprite;
            sr.sortingOrder = cfg.bulletSortingOrder;

            bullets.Add(new Bullet { transform = go.transform, x = x, y = y });
        }

        /// <summary>Height of the gun sprite in game units: the muzzle sits at the mount plus this.</summary>
        float CurrentGunHeight()
        {
            var cfg = Cfg.guns;
            if (cfg.levels == null || cfg.levels.Length == 0) return 0f;

            var sprite = cfg.levels[0];
            if (leftGun != null && leftGun.sprite != null) sprite = leftGun.sprite;
            if (sprite == null) return 0f;

            return sprite.bounds.size.y * Mathf.Max(0.01f, cfg.gunScale);
        }

        /// <summary>Moves the bullets up, hits the bricks they meet and drops the ones that left the field.</summary>
        void UpdateBullets(float dt)
        {
            if (bullets.Count == 0) return;

            if (balls != null && balls.LevelCleared)
            {
                ClearBullets();
                return;
            }

            var cfg = Cfg;
            float step = Mathf.Max(0f, cfg.guns.bulletSpeed) * dt;
            float top = cfg.field.height * 0.5f;

            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                var bullet = bullets[i];

                if (bullet.transform == null)
                {
                    bullets.RemoveAt(i);
                    continue;
                }

                float from = bullet.y;
                float to = from + step;

                // Falling blocks are outside the grid: a bullet kills the first one it crosses in one hit.
                if (FallingBlock.HitByBullet(bullet.x, from, to))
                {
                    if (bullets.Count == 0) return;
                    if (i < bullets.Count && bullets[i] == bullet) DestroyBullet(i);
                    continue;
                }

                if (TryHitBrick(bullet.x, from, to))
                {
                    // A killing bullet may finish the level: the finish hides the paddle, and hiding it
                    // clears the bullets. In that case the list is already gone and there is nothing to remove.
                    if (bullets.Count == 0) return;
                    if (i < bullets.Count && bullets[i] == bullet) DestroyBullet(i);
                    continue;
                }

                if (to > top)
                {
                    DestroyBullet(i);
                    continue;
                }

                bullet.y = to;
                bullet.transform.position = new Vector3(bullet.x, bullet.y, bullet.transform.position.z);
            }
        }

        /// <summary>
        /// Checks the cells the bullet crosses from y0 to y1: the lowest living brick in its column stops it.
        /// Returns true when the bullet met a brick, whether the brick took damage or not.
        /// </summary>
        bool TryHitBrick(float x, float y0, float y1)
        {
            if (balls == null) return false;

            var field = balls.field;
            if (field == null) return false;

            int columns = field.Columns;
            int rows = field.Rows;
            if (columns <= 0 || rows <= 0) return false;

            int col = Mathf.FloorToInt((x - field.Left) / Mathf.Max(0.0001f, field.CellWidth));
            if (col < 0 || col >= columns) return false;

            int rowFrom = RowAt(field, y0);
            int rowTo = RowAt(field, y1);

            // The bullet flies up: larger row index is lower, so the first brick met is the largest row.
            for (int row = rowFrom; row >= rowTo; row--)
            {
                if (row < 0 || row >= rows) continue;

                int cell = row * columns + col;
                if (!balls.CellAlive(cell)) continue;

                balls.BulletHit(cell, Cfg.guns.damage);
                return true;
            }

            return false;
        }

        static int RowAt(BrickField field, float y)
        {
            return Mathf.FloorToInt((field.Top - y) / Mathf.Max(0.0001f, field.CellHeight));
        }

        void DestroyBullet(int index)
        {
            var bullet = bullets[index];
            bullets.RemoveAt(index);

            if (bullet.transform != null) Destroy(bullet.transform.gameObject);
        }

        void ClearBullets()
        {
            for (int i = 0; i < bullets.Count; i++)
                if (bullets[i].transform != null) Destroy(bullets[i].transform.gameObject);

            bullets.Clear();
        }
    }
}
