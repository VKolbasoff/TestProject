using System;

namespace AstraBricks.Simulation
{
    /// <summary>Result of a single simulated run.</summary>
    public struct RunResult
    {
        public bool Win;
        public bool TimedOut;

        /// <summary>Seconds until the last brick broke (or until the run gave up).</summary>
        public float Time;

        /// <summary>Balls lost during the run.</summary>
        public int Lives;

        public int Hits;

        /// <summary>Longest stretch without a single brick breaking, seconds.</summary>
        public float MaxStall;

        /// <summary>Ball hits per cell, summed over the run.</summary>
        public int[] Heat;

        /// <summary>1 for every cell that still held a brick when the run ended.</summary>
        public int[] LastBricks;
    }
}
