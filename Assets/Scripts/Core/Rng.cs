using System;

namespace AstraBricks.Core
{
    /// <summary>
    /// Deterministic pseudo random generator (xorshift32).
    /// The same seed always produces the same sequence, so a simulated run can be reproduced exactly.
    /// </summary>
    public sealed class Rng
    {
        uint state;

        public Rng(int seed)
        {
            Seed = seed;
            state = seed == 0 ? 0x9E3779B9u : unchecked((uint)seed);
        }

        /// <summary>Seed the generator was created with: the same seed gives the same sequence.</summary>
        public int Seed { get; private set; }

        public static Rng FromSeed(int seed) => new Rng(seed);

        public uint NextUInt()
        {
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>Uniform float in [min, max).</summary>
        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>Uniform int in [min, maxExclusive).</summary>
        public int Range(int min, int maxExclusive)
        {
            if (maxExclusive <= min) return min;
            uint span = (uint)(maxExclusive - min);
            return min + (int)(NextUInt() % span);
        }

        /// <summary>Copy of this generator: continuing from the copy gives the same sequence.</summary>
        public Rng Clone()
        {
            var copy = new Rng(1);
            copy.state = state;
            copy.Seed = Seed;
            return copy;
        }
    }
}
