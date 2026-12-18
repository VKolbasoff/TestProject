using System;

namespace AstraBricks.Core
{
    /// <summary>
    /// Paddle state and the control response that the game applies in PaddleController:
    /// smoothing with followTime plus a catch-up speed limit. Keeping it here means the simulated
    /// paddle follows the same curve as the real one.
    /// </summary>
    public sealed class PaddleState
    {
        public float X;
        public float Y;
        public float Width;
        public float Height;

        public float TopEdgeY => Y + Height * 0.5f;

        public float BottomEdgeY => Y - Height * 0.5f;

        public static PaddleState Create(in FieldParams field)
        {
            return new PaddleState
            {
                X = 0f,
                Y = -field.HalfHeight + field.PaddleHeightAboveBottom,
                Width = field.PaddleWidth,
                Height = field.PaddleHeight
            };
        }

        /// <summary>Furthest allowed centre position, so the paddle stays inside the field.</summary>
        public float Limit(in FieldParams field) => Math.Max(0f, field.HalfWidth - Width * 0.5f);

        /// <summary>Moves towards the pointer target exactly like PaddleController does.</summary>
        public void MoveTowards(float targetX, float dt, in FieldParams field)
        {
            float limit = Limit(field);
            if (targetX > limit) targetX = limit;
            else if (targetX < -limit) targetX = -limit;

            if (dt <= 0f) return;

            float step = targetX - X;

            if (field.PaddleFollowTime > 0.0001f)
                step *= 1f - (float)Math.Exp(-dt / field.PaddleFollowTime);

            if (field.PaddleMaxCatchUpSpeed > 0.0001f)
            {
                float max = field.PaddleMaxCatchUpSpeed * dt;
                if (step > max) step = max;
                else if (step < -max) step = -max;
            }

            X += step;
        }

        /// <summary>Puts the paddle straight under the target: the "perfect robot" control mode.</summary>
        public void SetInstantly(float targetX, in FieldParams field)
        {
            float limit = Limit(field);
            if (targetX > limit) targetX = limit;
            else if (targetX < -limit) targetX = -limit;

            X = targetX;
        }

        /// <summary>
        /// Bounce direction off the paddle, driven by the contact point offset, like GetBoundDirection.
        /// With a fixed angle the contact point only picks the side; a dead-centre hit takes a random side.
        /// </summary>
        public Vec2 BounceDirection(float contactX, in FieldParams field, Rng rng = null)
        {
            float half = Math.Max(0.0001f, Width * 0.5f);
            float offset = (contactX - X) / half;
            if (offset > 1f) offset = 1f;
            else if (offset < -1f) offset = -1f;

            float degrees;

            if (field.FixedPaddleAngle > 0f)
            {
                float side;
                if (Math.Abs(offset) < 1e-4f) side = rng != null && rng.NextFloat() < 0.5f ? -1f : 1f;
                else side = offset < 0f ? -1f : 1f;

                degrees = field.FixedPaddleAngle * side;
            }
            else
            {
                degrees = field.PaddleBoundAngle * offset;
            }

            float angle = degrees * (float)(Math.PI / 180.0);
            return new Vec2((float)Math.Sin(angle), (float)Math.Cos(angle)).Normalized;
        }
    }
}
