using System;
using System.Collections.Generic;
using AstraBricks.Core;

namespace AstraBricks.Simulation
{
    /// <summary>
    /// What the agents look at besides the ball: which ball is the most urgent and where the pickup
    /// tokens will cross the paddle line. The prediction repeats the token motion of Pickup.Update,
    /// so a token is caught on the very frame the game would catch it.
    /// </summary>
    public static class AgentSight
    {
        const float PredictStep = 1f / 60f;
        const float LookAheadSeconds = 4f;

        /// <summary>The ball that reaches the paddle first: the one a player has to deal with now.</summary>
        public static BallSim PickBall(SimWorld world, IList<BallSim> balls)
        {
            BallSim best = null;
            float bestT = float.MaxValue;

            for (int i = 0; i < balls.Count; i++)
            {
                var ball = balls[i];
                if (ball == null || ball.Lost) continue;

                float t = TimeToPaddle(world, ball);
                if (t < bestT)
                {
                    bestT = t;
                    best = ball;
                }
            }

            return best ?? balls[0];
        }

        /// <summary>
        /// Rough time until a ball reaches the paddle line. A ball flying up is assumed to come back
        /// after a full trip to the top wall; real bricks usually bring it back sooner, which makes
        /// the estimate a safe upper bound.
        /// </summary>
        public static float TimeToPaddle(SimWorld world, BallSim ball)
        {
            float speed = Math.Max(0.001f, world.Field.BallSpeed);
            float vy = ball.Direction.Y * speed;

            if (vy < -1e-4f)
            {
                float targetY = world.Paddle.TopEdgeY + world.Field.BallRadius;
                float t = (targetY - ball.Position.Y) / vy;
                return t > 0f ? t : 0f;
            }

            float limTop = world.Field.HalfHeight - world.Field.BallRadius;
            float up = Math.Max(0f, limTop - ball.Position.Y) / Math.Max(0.001f, vy);
            return 2f * up;
        }

        /// <summary>
        /// Where and when a falling token crosses the paddle catch band if nothing catches it.
        /// False when it never gets there within the look-ahead (bounces up again or falls off).
        /// </summary>
        public static bool PredictCatch(SimWorld world, PickupToken token, float maxSeconds, out float tCatch, out float xCatch)
        {
            tCatch = 0f;
            xCatch = 0f;

            var rules = world.Pickups != null ? world.Pickups.Rules : null;
            if (rules == null || token == null) return false;

            var paddle = world.Paddle;
            float half = token.HalfSize;
            float yTop = paddle.TopEdgeY + half;
            float yBottom = paddle.Y - paddle.Height * 0.5f - half;
            float bottom = -world.Field.HalfHeight - half * 2f;
            float halfW = world.Field.HalfWidth - half;
            float halfH = world.Field.HalfHeight - half;
            float bounce = rules.WallBounce;
            if (bounce < 0f) bounce = 0f;
            if (bounce > 1f) bounce = 1f;

            Vec2 pos = token.Position;
            Vec2 vel = token.Velocity;

            int steps = (int)(maxSeconds / PredictStep);

            for (int i = 0; i <= steps; i++)
            {
                if (pos.Y <= yTop && pos.Y >= yBottom)
                {
                    tCatch = i * PredictStep;
                    xCatch = pos.X;
                    return true;
                }

                if (pos.Y < bottom) return false;

                vel.Y -= rules.Gravity * PredictStep;
                var next = pos + vel * PredictStep;

                if (next.X < -halfW)
                {
                    next.X = -halfW;
                    vel.X = Math.Abs(vel.X) * bounce;
                }
                else if (next.X > halfW)
                {
                    next.X = halfW;
                    vel.X = -Math.Abs(vel.X) * bounce;
                }

                if (next.Y > halfH)
                {
                    next.Y = halfH;
                    vel.Y = -Math.Abs(vel.Y) * bounce;
                }

                pos = next;
            }

            return false;
        }

        /// <summary>
        /// Where the paddle should go to work the pickups instead of the ball: catch the nearest reachable
        /// buff before the ball needs the paddle, or step aside from a debuff that would fall onto the
        /// paddle while the ball is elsewhere. False when the plain ball target stays the best choice.
        /// </summary>
        public static bool TryPickupOverride(SimWorld world, IList<BallSim> balls, float ballTargetX, float reactionTime, float currentX, out float targetX)
        {
            targetX = 0f;

            var pickups = world.Pickups;
            if (pickups == null || pickups.TokenCount == 0) return false;

            float maxSpeed = world.Field.PaddleMaxCatchUpSpeed > 0.001f ? world.Field.PaddleMaxCatchUpSpeed : 400f;

            float tDanger = float.MaxValue;
            for (int i = 0; i < balls.Count; i++)
            {
                float t = TimeToPaddle(world, balls[i]);
                if (t < tDanger) tDanger = t;
            }

            var tokens = pickups.Tokens;
            PickupToken best = null;
            float bestT = float.MaxValue;
            float bestX = 0f;

            for (int i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i];
                if (token.Spec == null || token.IsDebuff) continue;
                if (!PredictCatch(world, token, LookAheadSeconds, out float tCatch, out float xCatch)) continue;

                // The paddle has to get under the token by the time it drops into the catch band.
                float reach = Math.Abs(xCatch - currentX) / maxSpeed + reactionTime;
                if (reach > tCatch + 0.05f) continue;

                // And it has to be back under the ball before the ball comes down.
                float back = Math.Abs(ballTargetX - xCatch) / maxSpeed + reactionTime;
                if (tCatch + back + 0.1f > tDanger) continue;

                if (tCatch < bestT)
                {
                    bestT = tCatch;
                    best = token;
                    bestX = xCatch;
                }
            }

            if (best != null)
            {
                targetX = bestX;
                return true;
            }

            // Avoid a debuff that would fall onto the paddle if it stayed at the ball target.
            PickupToken threat = null;
            float threatT = float.MaxValue;
            float threatX = 0f;
            float threatHalf = 0f;

            for (int i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i];
                if (token.Spec == null || !token.IsDebuff) continue;
                if (!PredictCatch(world, token, 3f, out float tCatch, out float xCatch)) continue;

                float catchHalf = world.Paddle.Width * 0.5f + token.HalfSize + 0.5f;
                if (Math.Abs(xCatch - ballTargetX) > catchHalf) continue;

                float back = Math.Abs(ballTargetX - xCatch) / maxSpeed + reactionTime;
                if (tCatch + back + 0.05f > tDanger) continue;

                if (tCatch < threatT)
                {
                    threatT = tCatch;
                    threat = token;
                    threatX = xCatch;
                    threatHalf = token.HalfSize;
                }
            }

            if (threat != null)
            {
                float shift = world.Paddle.Width * 0.5f + threatHalf + 1f;
                float limit = Math.Max(0f, world.Field.HalfWidth - world.Paddle.Width * 0.5f);
                float left = threatX - shift;
                float right = threatX + shift;
                bool leftOk = left >= -limit;
                bool rightOk = right <= limit;

                float pick = ballTargetX;
                if (leftOk && rightOk) pick = Math.Abs(left - currentX) <= Math.Abs(right - currentX) ? left : right;
                else if (leftOk) pick = left;
                else if (rightOk) pick = right;

                targetX = pick;
                return true;
            }

            return false;
        }
    }
}
