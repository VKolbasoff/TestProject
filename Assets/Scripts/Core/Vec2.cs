using System;

namespace AstraBricks.Core
{
    /// <summary>
    /// Minimal 2D vector. The core has no UnityEngine dependency on purpose:
    /// the same code runs inside the game, inside the editor simulator and as a plain console build.
    /// </summary>
    [Serializable]
    public struct Vec2
    {
        public float X;
        public float Y;

        public Vec2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public static readonly Vec2 Zero = new Vec2(0f, 0f);
        public static readonly Vec2 Up = new Vec2(0f, 1f);

        public float SqrMagnitude => X * X + Y * Y;

        public float Magnitude => (float)Math.Sqrt(X * X + Y * Y);

        /// <summary>Unit vector; a zero vector stays zero instead of producing NaN.</summary>
        public Vec2 Normalized
        {
            get
            {
                float m = Magnitude;
                return m > 1e-6f ? new Vec2(X / m, Y / m) : Zero;
            }
        }

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);

        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);

        public static Vec2 operator -(Vec2 a) => new Vec2(-a.X, -a.Y);

        public static Vec2 operator *(Vec2 a, float s) => new Vec2(a.X * s, a.Y * s);

        public static Vec2 operator *(float s, Vec2 a) => new Vec2(a.X * s, a.Y * s);

        public static Vec2 operator /(Vec2 a, float s) => new Vec2(a.X / s, a.Y / s);

        public static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;

        /// <summary>Reflection of a direction off a surface with the given normal.</summary>
        public static Vec2 Reflect(Vec2 direction, Vec2 normal)
        {
            float d = 2f * Dot(direction, normal);
            return new Vec2(direction.X - d * normal.X, direction.Y - d * normal.Y);
        }

        /// <summary>Unit vector from an angle in degrees, measured from +X towards +Y (counter-clockwise).</summary>
        public static Vec2 FromDegrees(float degrees)
        {
            double r = degrees * Math.PI / 180.0;
            return new Vec2((float)Math.Cos(r), (float)Math.Sin(r));
        }

        /// <summary>Rotates the vector by an angle in degrees, counter-clockwise.</summary>
        public Vec2 Rotate(float degrees)
        {
            double r = degrees * Math.PI / 180.0;
            double c = Math.Cos(r);
            double s = Math.Sin(r);

            return new Vec2((float)(X * c - Y * s), (float)(X * s + Y * c));
        }

        public override string ToString() => "(" + X.ToString("0.###") + ", " + Y.ToString("0.###") + ")";
    }
}
