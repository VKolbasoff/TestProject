using System;
using System.Collections.Generic;
using AstraBricks.Core;

namespace AstraBricks.Simulation
{
    /// <summary>
    /// Human-like agent. It does what a player actually does: waits under the ball while the ball flies up,
    /// then picks a brick it wants to hit and places the paddle so that the bounce angle points at it.
    /// Between the ball passes it goes for a buff token that will cross the paddle in reach and steps
    /// aside from a debuff. A constant reaction delay, an aim error and a periodic aim wobble stand in
    /// for human imprecision.
    /// </summary>
    public sealed class ReactiveAgent : IAgent
    {
        const int HistorySize = 512;

        /// <summary>Bounces steeper than this (degrees from vertical) are avoided: they waste a whole pass.</summary>
        const float VerticalAvoidanceAngle = 14f;

        readonly float[] history = new float[HistorySize];
        readonly AgentProfile profile;

        Rng rng;
        int head;
        int frames;

        float bias;
        float jitter;
        float jitterTimer;

        int targetCell = -1;
        float thinkTimer;

        public ReactiveAgent(AgentProfile profile)
        {
            this.profile = profile;
        }

        public string Name => profile.Name;

        public void Reset(SimWorld world, Rng rng)
        {
            this.rng = rng;

            head = 0;
            frames = 0;
            bias = profile.AimNoise > 0f ? rng.Range(-profile.AimNoise, profile.AimNoise) : 0f;
            jitter = 0f;
            jitterTimer = 0f;

            targetCell = -1;
            thinkTimer = 0f;

            for (int i = 0; i < HistorySize; i++) history[i] = world.Paddle.X;
        }

        public void Update(SimWorld world, IList<BallSim> balls, float dt)
        {
            if (balls == null || balls.Count == 0) return;

            UpdateJitter(dt);

            BallSim ball = AgentSight.PickBall(world, balls);
            float target = ChooseTarget(world, balls, ball, dt) + profile.AimError + bias + jitter;

            history[head] = target;
            head = (head + 1) % HistorySize;
            frames++;

            int delay = dt > 0f ? (int)(profile.ReactionTime / dt + 0.5f) : 0;
            if (delay > HistorySize - 1) delay = HistorySize - 1;
            if (delay > frames) delay = frames;

            int index = head - 1 - delay;
            while (index < 0) index += HistorySize;

            float delayed = history[index];

            if (profile.Rigid) world.Paddle.SetInstantly(delayed, world.Field);
            else world.Paddle.MoveTowards(delayed, dt, world.Field);
        }

        /// <summary>
        /// Where the paddle should go: under the ball while the ball is flying up,
        /// otherwise behind the impact point by the angle that sends the ball at a chosen brick.
        /// Pickups may take over the target while the ball is far from the paddle.
        /// </summary>
        float ChooseTarget(SimWorld world, IList<BallSim> balls, BallSim ball, float dt)
        {
            float impactX = PredictImpactX(world, ball);
            float target;

            // The ball is going up: there is nothing to aim at yet, wait where it will come down.
            if (ball.Direction.Y >= -1e-4f)
            {
                target = ball.Position.X;
            }
            else if (!profile.BrickAim)
            {
                target = impactX;
            }
            else
            {
                thinkTimer += dt;
                if (thinkTimer >= profile.ThinkInterval || targetCell < 0 || !world.Grid.IsAlive(targetCell))
                {
                    thinkTimer = 0f;
                    targetCell = PickCell(world, ball, impactX);
                }

                target = targetCell < 0 ? impactX : PaddleXForAngle(world, impactX, world.Grid.CellCenter(targetCell));
            }

            if (AgentSight.TryPickupOverride(world, balls, target, profile.ReactionTime, world.Paddle.X, out float pickupX))
                return pickupX;

            return target;
        }

        /// <summary>
        /// Brick to aim at: close to the impact point, low on the field, and off the vertical axis.
        /// The vertical penalty matters: a straight-up bounce drills one column and takes forever,
        /// while a diagonal bounce sweeps several bricks per pass. That is what a real player does.
        /// </summary>
        int PickCell(SimWorld world, BallSim ball, float impactX)
        {
            LevelGrid grid = world.Grid;
            float startY = world.Paddle.TopEdgeY + world.Field.BallRadius;
            float bestScore = float.MaxValue;
            int best = -1;

            for (int i = 0; i < grid.CellCount; i++)
            {
                if (!grid.IsAlive(i)) continue;

                Vec2 center = grid.CellCenter(i);
                float dx = center.X - impactX;
                float dy = center.Y - startY;

                float angle = dy > 1f ? (float)(Math.Atan2(Math.Abs(dx), dy) * 180.0 / Math.PI) : 90f;
                float verticalPenalty = angle < VerticalAvoidanceAngle ? (VerticalAvoidanceAngle - angle) * 2f : 0f;

                float score = Math.Abs(dx) + (center.Y - ball.Position.Y) * 0.15f + verticalPenalty;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>
        /// Paddle centre that makes the bounce angle point at the target.
        /// The paddle offset maps linearly to the bounce angle, so this is a straight inversion.
        /// </summary>
        float PaddleXForAngle(SimWorld world, float impactX, Vec2 target)
        {
            float startY = world.Paddle.TopEdgeY + world.Field.BallRadius;
            float dx = target.X - impactX;
            float dy = target.Y - startY;

            if (dy <= 0.001f) return impactX;

            float angle = (float)(Math.Atan2(dx, dy) * 180.0 / Math.PI);
            float limit = world.Field.PaddleBoundAngle;
            if (angle > limit) angle = limit;
            else if (angle < -limit) angle = -limit;

            float offset = limit > 0.0001f ? angle / limit : 0f;
            return impactX + offset * (world.Paddle.Width * 0.5f);
        }

        void UpdateJitter(float dt)
        {
            if (profile.AimJitter <= 0f) return;

            jitterTimer += dt;
            float period = profile.JitterPeriod > 0.01f ? profile.JitterPeriod : 0.15f;
            if (jitterTimer < period) return;

            jitterTimer = 0f;
            jitter = rng.Range(-profile.AimJitter, profile.AimJitter);
        }

        /// <summary>
        /// Where the ball will cross the paddle line if nothing but the side walls is in the way.
        /// Reflections are folded with a triangular wave, so no loop is needed.
        /// </summary>
        public static float PredictImpactX(SimWorld world, BallSim ball)
        {
            float dy = ball.Direction.Y;
            if (dy >= -1e-4f) return ball.Position.X;

            float radius = world.Field.BallRadius;
            float limLeft = -world.Field.HalfWidth + radius;
            float limRight = world.Field.HalfWidth - radius;
            float targetY = world.Paddle.TopEdgeY + radius;

            float t = (targetY - ball.Position.Y) / dy;
            float x = ball.Position.X + ball.Direction.X * t;

            float span = limRight - limLeft;
            if (span <= 1e-4f) return x;

            float p = (x - limLeft) % (2f * span);
            if (p < 0f) p += 2f * span;
            if (p > span) p = 2f * span - p;

            return limLeft + p;
        }
    }
}
