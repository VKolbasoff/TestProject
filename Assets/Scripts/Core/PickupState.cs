using System;
using System.Collections.Generic;

namespace AstraBricks.Core
{
    /// <summary>One running buff or debuff with its timer. Mirrors ModifierService.ActiveModifier.</summary>
    public sealed class ActiveModifier
    {
        public PickupSpec Spec;
        public float Remaining;

        /// <summary>How many times the same pickup was caught while it was running. Only the guns use it.</summary>
        public int Stacks = 1;
    }

    /// <summary>A buff or debuff token falling through the field. Mirrors the Pickup component.</summary>
    public sealed class PickupToken
    {
        public PickupSpec Spec;
        public Vec2 Position;
        public Vec2 Velocity;
        public float HalfSize;
        public bool IsDebuff => Spec != null && Spec.IsDebuff;
    }

    /// <summary>
    /// Pickup tokens, active effects and the drop of one level run. Copies the game one for one:
    /// timed drop, Pickup motion and catch, ModifierService timers, stacks, cancels and products.
    /// The instant effects (multiball, lives, conversion) are applied by the runner, like ModifierService
    /// calls into BallController, LifeTracker and BrickField.
    /// </summary>
    public sealed class PickupState
    {
        public PickupRules Rules { get; }

        readonly List<PickupToken> tokens = new List<PickupToken>();
        readonly List<ActiveModifier> active = new List<ActiveModifier>();

        /// <summary>
        /// True once the buff clock armed the next buff. The first broken brick after that drops it
        /// (or the debuff, when both are armed). Set by SimRunner, like BrickField.UpdateTimedDrop.
        /// </summary>
        public bool TimedDropReady;

        /// <summary>
        /// True once the debuff clock armed the next debuff. Its own clock, apart from
        /// the buff one. One broken brick drops one pickup: the debuff goes first when both are armed.
        /// </summary>
        public bool TimedDebuffDropReady;

        public PickupState(PickupRules rules)
        {
            Rules = rules ?? new PickupRules();
        }

        public IReadOnlyList<PickupToken> Tokens => tokens;

        public IReadOnlyList<ActiveModifier> Active => active;

        public int TokenCount => tokens.Count;

        public int ActiveCount => active.Count;

        /// <summary>Clears everything for a fresh run.</summary>
        public void Reset()
        {
            tokens.Clear();
            active.Clear();
            TimedDropReady = false;
            TimedDebuffDropReady = false;
        }

        /// <summary>Spawns a falling token at the given position with the launch speed and angle of the config.</summary>
        public PickupToken Spawn(PickupSpec spec, Vec2 position, Rng rng)
        {
            if (spec == null) return null;

            float minSpeed = Math.Min(Rules.LaunchSpeedMin, Rules.LaunchSpeedMax);
            float maxSpeed = Math.Max(Rules.LaunchSpeedMin, Rules.LaunchSpeedMax);
            float speed = rng.Range(minSpeed, maxSpeed);
            float angle = rng.Range(-Rules.LaunchAngle, Rules.LaunchAngle) * (float)(Math.PI / 180.0);

            var token = new PickupToken
            {
                Spec = spec,
                Position = position,
                Velocity = new Vec2((float)Math.Sin(angle), (float)Math.Cos(angle)) * speed,
                HalfSize = Rules.Size * 0.5f
            };

            tokens.Add(token);
            return token;
        }

        /// <summary>
        /// Moves every token one frame and reports the ones the paddle caught into <paramref name="caught"/>.
        /// Mirrors Pickup.Update: gravity first, wall bounce, catch test against the paddle rectangle,
        /// and the token is gone once it is below the field.
        /// </summary>
        public void Step(float dt, SimWorld world, List<PickupSpec> caught)
        {
            if (tokens.Count == 0) return;

            float gravity = Rules.Gravity;
            float bounce = Clamp01(Rules.WallBounce);
            var paddle = world.Paddle;
            float paddleHalfHeight = paddle.Height * 0.5f;
            float paddleHalfWidth = paddle.Width * 0.5f;
            float paddleTop = paddle.TopEdgeY;
            float paddleBottom = paddle.Y - paddleHalfHeight;

            for (int i = tokens.Count - 1; i >= 0; i--)
            {
                var token = tokens[i];

                token.Velocity.Y -= gravity * dt;

                var next = token.Position + token.Velocity * dt;

                float halfW = world.Field.HalfWidth - token.HalfSize;
                float halfH = world.Field.HalfHeight - token.HalfSize;

                if (next.X < -halfW)
                {
                    next.X = -halfW;
                    token.Velocity.X = Math.Abs(token.Velocity.X) * bounce;
                }
                else if (next.X > halfW)
                {
                    next.X = halfW;
                    token.Velocity.X = -Math.Abs(token.Velocity.X) * bounce;
                }

                if (next.Y > halfH)
                {
                    next.Y = halfH;
                    token.Velocity.Y = -Math.Abs(token.Velocity.Y) * bounce;
                }

                token.Position = next;

                float half = token.HalfSize;
                if (next.Y <= paddleTop + half && next.Y >= paddleBottom - half &&
                    Math.Abs(next.X - paddle.X) <= paddleHalfWidth + half)
                {
                    if (caught != null) caught.Add(token.Spec);
                    tokens.RemoveAt(i);
                    continue;
                }

                // Missed: the token is gone once it is below the field.
                if (next.Y < -world.Field.HalfHeight - half * 2f) tokens.RemoveAt(i);
            }
        }

        /// <summary>Adds or refreshes a timed effect. Mirrors ModifierService.Apply for timed targets.</summary>
        public void ApplyTimed(PickupSpec spec)
        {
            if (spec == null) return;

            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].Spec != null && active[i].Spec.Number == spec.Number)
                {
                    active[i].Remaining = spec.Duration;

                    if (spec.Target == PickupTargetCode.Guns)
                        active[i].Stacks = Math.Min(MaxStacks(spec), active[i].Stacks + 1);

                    return;
                }
            }

            active.Add(new ActiveModifier { Spec = spec, Remaining = spec.Duration, Stacks = 1 });
        }

        /// <summary>Stops every running effect of the given kind at once. Mirrors ModifierService.Cancel.</summary>
        public void Cancel(int target)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i].Spec != null && active[i].Spec.Target == target) active.RemoveAt(i);
            }
        }

        /// <summary>Counts the timed effects down. Mirrors ModifierService.Update.</summary>
        public void UpdateTimers(float dt)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var mod = active[i];
                if (mod.Spec == null || mod.Spec.Duration <= 0f) continue;

                mod.Remaining -= dt;
                if (mod.Remaining <= 0f) active.RemoveAt(i);
            }
        }

        public float PaddleWidthMultiplier => Product(PickupTargetCode.PaddleWidth);

        public float BallSpeedMultiplier => Product(PickupTargetCode.BallSpeed);

        public float BallSizeMultiplier => Product(PickupTargetCode.BallSize);

        /// <summary>Fixed bounce angle off the paddle while the Angle45 debuff runs, 0 when it is not active.</summary>
        public float FixedPaddleAngle
        {
            get
            {
                for (int i = 0; i < active.Count; i++)
                {
                    var spec = active[i].Spec;
                    if (spec == null || spec.Target != PickupTargetCode.Angle45) continue;

                    int angle = spec.Amount;
                    if (angle < 1) angle = 1;
                    if (angle > 89) angle = 89;
                    return angle;
                }

                return 0f;
            }
        }

        /// <summary>True while an effect of this kind is running.</summary>
        public bool IsActive(int target)
        {
            for (int i = 0; i < active.Count; i++)
                if (active[i].Spec != null && active[i].Spec.Target == target) return true;

            return false;
        }

        /// <summary>Paddle gun level: 0 when the gun buff is not running, one higher per recatch up to its amount.</summary>
        public int GunLevel
        {
            get
            {
                for (int i = 0; i < active.Count; i++)
                {
                    var spec = active[i].Spec;
                    if (spec == null || spec.Target != PickupTargetCode.Guns) continue;

                    int stacks = active[i].Stacks;
                    int max = MaxStacks(spec);
                    if (stacks < 1) stacks = 1;
                    if (stacks > max) stacks = max;
                    return stacks;
                }

                return 0;
            }
        }

        static int MaxStacks(PickupSpec spec)
        {
            return spec != null ? Math.Max(1, spec.Amount) : 1;
        }

        float Product(int target)
        {
            float result = 1f;

            for (int i = 0; i < active.Count; i++)
            {
                var spec = active[i].Spec;
                if (spec == null || spec.Target != target) continue;
                result *= Math.Max(0.01f, spec.Multiplier);
            }

            return result;
        }

        static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
