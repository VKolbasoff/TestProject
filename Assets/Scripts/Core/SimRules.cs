using System;

namespace AstraBricks.Core
{
    /// <summary>Values of the game's PickupTarget enum. Kept as numbers so the core stays free of the game assembly.</summary>
    public static class PickupTargetCode
    {
        public const int PaddleWidth = 0;
        public const int BallSpeed = 1;
        public const int Multiball = 2;
        public const int CometBall = 3;
        public const int ScoreMultiplier = 4;
        public const int StickyPaddle = 5;
        public const int BallSize = 6;
        public const int AddLife = 7;
        public const int RemoveLife = 8;
        public const int Fireball = 9;
        public const int Guns = 10;
        public const int ExtraTime = 11;
        public const int ConvertBricks = 12;
        public const int RemoveTime = 13;
        public const int Angle45 = 14;
    }

    /// <summary>One pickup definition as the simulator needs it. Mirrors PickupDefinition.</summary>
    public sealed class PickupSpec
    {
        public int Number;
        public int Target;
        public int[] Cancels = new int[0];
        public float Multiplier = 1f;
        public int Amount = 1;
        public float Duration;
        public float Weight = 1f;
        public bool IsDebuff;
        public int TargetBrick;
        public int[] TargetBricks = new int[0];
        public bool WaveLeftToRight = true;
    }

    /// <summary>Pickup drops, token motion and the pickup catalogue of one run. Mirrors PickupSettings and PickupDatabase.</summary>
    public sealed class PickupRules
    {
        public float SecondsBetweenMin = 8f;
        public float SecondsBetweenMax = 12f;
        public float DebuffSecondsBetweenMin = 3f;
        public float DebuffSecondsBetweenMax = 4f;
        public float LaunchSpeedMin = 22f;
        public float LaunchSpeedMax = 30f;
        public float LaunchAngle = 14f;
        public float Gravity = 70f;
        public float WallBounce = 0.7f;
        public float Size = 12f;
        public float ConvertWaveColumnDelay = 0.05f;
        public PickupSpec[] Pickups = new PickupSpec[0];

        /// <summary>Sum of all drop weights. 0 = nothing can drop.</summary>
        public float TotalWeight
        {
            get
            {
                if (Pickups == null) return 0f;

                float total = 0f;
                for (int i = 0; i < Pickups.Length; i++)
                    if (Pickups[i] != null) total += Math.Max(0f, Pickups[i].Weight);

                return total;
            }
        }

        /// <summary>Random pickup, weighted by its drop weight. Mirrors PickupDatabase.RandomPickup.</summary>
        public PickupSpec RandomPickup(Rng rng)
        {
            float total = TotalWeight;
            if (total <= 0f || Pickups == null || Pickups.Length == 0) return null;

            float roll = rng.Range(0f, total);
            PickupSpec last = null;

            for (int i = 0; i < Pickups.Length; i++)
            {
                var p = Pickups[i];
                if (p == null || p.Weight <= 0f) continue;

                last = p;
                roll -= p.Weight;
                if (roll <= 0f) return p;
            }

            // Never fall back to the tail of the array: it may be empty or weightless.
            return last;
        }

        /// <summary>
        /// Random pickup of one kind, weighted among its own kind only: true picks a debuff, false picks a buff.
        /// Mirrors PickupDatabase.RandomPickup(bool debuff). Null when that kind has no drop weight.
        /// </summary>
        public PickupSpec RandomPickup(Rng rng, bool debuff)
        {
            if (Pickups == null || Pickups.Length == 0) return null;

            float total = 0f;
            for (int i = 0; i < Pickups.Length; i++)
                if (Pickups[i] != null && Pickups[i].IsDebuff == debuff) total += Math.Max(0f, Pickups[i].Weight);

            if (total <= 0f) return null;

            float roll = rng.Range(0f, total);
            PickupSpec last = null;

            for (int i = 0; i < Pickups.Length; i++)
            {
                var p = Pickups[i];
                if (p == null || p.IsDebuff != debuff) continue;

                last = p;
                roll -= Math.Max(0f, p.Weight);
                if (roll <= 0f) return p;
            }

            return last;
        }
    }

    /// <summary>Paddle gun numbers. Mirrors GameConfig.guns.</summary>
    public sealed class GunRules
    {
        public float FireInterval = 0.55f;
        public float BulletSpeed = 120f;
        public int Damage = 1;
        public float MountInset = -1.5f;
        public float MountHeight = -3.2f;

        /// <summary>Height of the gun sprite that sets the muzzle, game units (sprite bounds * gunScale).</summary>
        public float GunHeight = 6f;

        /// <summary>Height of the bullet sprite, game units (sprite bounds * bulletScale).</summary>
        public float BulletHeight = 3f;

        public float SlideTime = 0.18f;
        public float RotateTime = 0.2f;
        public float DropTime = 0.15f;

        /// <summary>Time the guns need to come out before the first volley.</summary>
        public float SpawnTime => Math.Max(0f, SlideTime) + Math.Max(0f, RotateTime) + Math.Max(0f, DropTime);
    }

    /// <summary>
    /// Everything the simulator needs beyond FieldParams: the brick catalogue, the pickup rules and
    /// the level rules that live outside FieldParams. In the editor it is filled straight from the
    /// game assets (GameConfig, BrickDatabase, PickupDatabase), so the numbers cannot drift.
    /// </summary>
    public sealed class SimRules
    {
        public float LastBrickTimeout = 20f;
        public float LastBrickTimeoutPerBrick = 0.2f;
        public int StartLives = 3;
        public int MaxLives = 10;

        public BrickCatalog Bricks = new BrickCatalog();
        public PickupRules Pickups = new PickupRules();
        public GunRules Guns = new GunRules();

        /// <summary>
        /// Fallback that mirrors the current assets for runners without Unity (Tools/SimConsole).
        /// The editor menu reads the real assets instead. Keep in sync when the assets change.
        /// </summary>
        public static SimRules CreateDefault()
        {
            var rules = new SimRules();

            rules.Bricks = new BrickCatalog
            {
                Types = new[]
                {
                    Glass(1, 0, 0.04f), Glass(2, 1, 0.06f), Glass(3, 2, 0.08f), Glass(4, 3, 0.10f), Glass(5, 4, 0.12f),
                    Steel(6, 0), Steel(7, 1), Steel(8, 2), Steel(9, 3), Steel(10, 4),
                    Concrete(11),
                    Stable(12),
                    Hidden(13, 30), Hidden(14, 35),
                    Explosive(15)
                }
            };

            rules.Pickups = new PickupRules
            {
                LaunchSpeedMin = 22f,
                LaunchSpeedMax = 30f,
                LaunchAngle = 14f,
                Gravity = 70f,
                WallBounce = 0.7f,
                Size = 12f,
                ConvertWaveColumnDelay = 0.05f,
                Pickups = new[]
                {
                    Pickup(1, PickupTargetCode.PaddleWidth, 1.6f, 2, 24f, 300f, false),
                    Pickup(2, PickupTargetCode.PaddleWidth, 0.8f, 2, 20f, 50f, true),
                    Pickup(3, PickupTargetCode.BallSpeed, 0.78f, 2, 20f, 100f, false),
                    Pickup(4, PickupTargetCode.BallSpeed, 1.3f, 2, 20f, 50f, true),
                    Pickup(5, PickupTargetCode.Multiball, 1f, 2, 0f, 200f, false),
                    Pickup(6, PickupTargetCode.CometBall, 1f, 2, 10f, 100f, false, new[] { PickupTargetCode.Fireball }),
                    Pickup(7, PickupTargetCode.ScoreMultiplier, 2f, 2, 12f, 100f, false),
                    Pickup(8, PickupTargetCode.StickyPaddle, 1f, 2, 10f, 100f, false),
                    Pickup(9, PickupTargetCode.BallSize, 0.6f, 2, 20f, 50f, true),
                    Pickup(10, PickupTargetCode.AddLife, 1f, 1, 0f, 150f, false),
                    Pickup(11, PickupTargetCode.RemoveLife, 1f, 1, 0f, 50f, true),
                    Pickup(12, PickupTargetCode.Fireball, 1f, 1, 10f, 100f, false, new[] { PickupTargetCode.CometBall }),
                    Pickup(13, PickupTargetCode.Guns, 1f, 1, 15f, 150f, false),
                    Pickup(14, PickupTargetCode.ExtraTime, 1f, 60, 0f, 100f, false),
                    Pickup(15, PickupTargetCode.ConvertBricks, 1f, 1, 0f, 50f, true, null, 11, false),
                    Pickup(16, PickupTargetCode.RemoveTime, 1f, 60, 0f, 50f, true),
                    Pickup(17, PickupTargetCode.ConvertBricks, 1f, 1, 0f, 100f, false, null, 1, true),
                    Pickup(18, PickupTargetCode.Angle45, 1f, 45, 15f, 50f, true)
                }
            };

            return rules;
        }

        static BrickKind Glass(int number, int color, float shake)
        {
            return new BrickKind { Number = number, Hits = 1, Material = 0, Color = color, BreakShakeDuration = shake, Points = 10 };
        }

        static BrickKind Steel(int number, int color)
        {
            return new BrickKind { Number = number, Hits = 2, Material = 1, Color = color, BreakShakeDuration = 0.12f, Points = 15 };
        }

        static BrickKind Concrete(int number)
        {
            return new BrickKind { Number = number, Hits = 4, Material = 1, Color = 1, SteadyOnHit = true, BreakShakeDuration = 0.12f, Points = 40 };
        }

        static BrickKind Stable(int number)
        {
            return new BrickKind { Number = number, Hits = 1, Material = 1, Color = 3, Stable = true, CometProof = true, BreakShakeDuration = 0.12f, Points = 100 };
        }

        static BrickKind Hidden(int number, int points)
        {
            return new BrickKind { Number = number, Hits = 2, Material = 0, Color = 4, StartsHidden = true, BreakShakeDuration = 0.12f, Points = points };
        }

        static BrickKind Explosive(int number)
        {
            return new BrickKind { Number = number, Hits = 1, Material = 0, Color = 0, Explosive = true, BreakShakeDuration = 0.12f, Points = 30 };
        }

        static PickupSpec Pickup(int number, int target, float multiplier, int amount, float duration, float weight, bool isDebuff, int[] cancels = null, int targetBrick = 0, bool waveLeftToRight = true)
        {
            return new PickupSpec
            {
                Number = number,
                Target = target,
                Multiplier = multiplier,
                Amount = amount,
                Duration = duration,
                Weight = weight,
                IsDebuff = isDebuff,
                Cancels = cancels ?? new int[0],
                TargetBrick = targetBrick,
                WaveLeftToRight = waveLeftToRight
            };
        }
    }
}
