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

        /// <summary>Lives spent on lost balls: every time all balls were gone and a life paid for it.</summary>
        public int Lives;

        /// <summary>Frames where at least one ball fell: what the game telemetry records as a lost event.</summary>
        public int BallLossEvents;

        /// <summary>Pickup tokens dropped during the run.</summary>
        public int Drops;

        /// <summary>Pickup tokens caught, indexed by the pickup number of the database.</summary>
        public int[] Caught;

        /// <summary>Most balls on the field at once (multiball).</summary>
        public int MaxBalls;

        public int Hits;

        /// <summary>Ball bounces off the paddle during the run.</summary>
        public int PaddleBounces;

        /// <summary>Longest stretch without a single brick breaking, seconds.</summary>
        public float MaxStall;

        /// <summary>Ball hits per cell, summed over the run.</summary>
        public int[] Heat;

        /// <summary>1 for every cell that still held a brick when the run ended.</summary>
        public int[] LastBricks;
    }
}
