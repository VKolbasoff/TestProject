namespace AstraBricks.Simulation
{
    /// <summary>
    /// Player model used to grade a level. The parameters mirror what a human does:
    /// how fast the hand reacts, how well it aims, how often it re-plans.
    /// AimJitter is essential: an agent that always hits the exact centre of the paddle sends the ball
    /// straight up and drills a single column forever, which no human does.
    /// Values are meant to be calibrated against real play session telemetry later.
    /// </summary>
    public struct AgentProfile
    {
        public string Name;

        /// <summary>Hand-to-paddle delay, seconds.</summary>
        public float ReactionTime;

        /// <summary>Constant aim offset, world units. Positive = aims to the right.</summary>
        public float AimError;

        /// <summary>Random aim offset drawn once per run, world units.</summary>
        public float AimNoise;

        /// <summary>Aim wobble amplitude, world units. Redrawn every JitterPeriod.</summary>
        public float AimJitter;

        /// <summary>How often the aim wobble is redrawn, seconds.</summary>
        public float JitterPeriod;

        /// <summary>True: the agent aims at bricks. False: it just returns the ball.</summary>
        public bool BrickAim;

        /// <summary>How often the agent picks a new target brick, seconds.</summary>
        public float ThinkInterval;

        /// <summary>True: the paddle snaps to the target. No smoothing, no physical limits.</summary>
        public bool Rigid;

        public static AgentProfile Robot()
        {
            return new AgentProfile
            {
                Name = "robot",
                ReactionTime = 0f,
                AimError = 0f,
                AimNoise = 0f,
                AimJitter = 0.3f,
                JitterPeriod = 0.10f,
                BrickAim = true,
                ThinkInterval = 0.05f,
                Rigid = true
            };
        }

        public static AgentProfile Expert()
        {
            return new AgentProfile
            {
                Name = "expert",
                ReactionTime = 0.10f,
                AimError = 0f,
                AimNoise = 0.5f,
                AimJitter = 1.2f,
                JitterPeriod = 0.15f,
                BrickAim = true,
                ThinkInterval = 0.15f,
                Rigid = false
            };
        }

        public static AgentProfile Average()
        {
            return new AgentProfile
            {
                Name = "average",
                ReactionTime = 0.18f,
                AimError = 0f,
                AimNoise = 1.0f,
                AimJitter = 2.4f,
                JitterPeriod = 0.20f,
                BrickAim = true,
                ThinkInterval = 0.25f,
                Rigid = false
            };
        }

        public static AgentProfile Rookie()
        {
            return new AgentProfile
            {
                Name = "rookie",
                ReactionTime = 0.32f,
                AimError = 0f,
                AimNoise = 1.5f,
                AimJitter = 4.0f,
                JitterPeriod = 0.25f,
                BrickAim = false,
                ThinkInterval = 0.35f,
                Rigid = false
            };
        }

        /// <summary>
        /// Calibrated against real Android sessions: no reaction delay (the thumb is fast),
        /// but a much wider aim spread than on a mouse. Measured p90 paddle-to-ball offset was
        /// 30 units against 4.7 on PC, and the player lost a ball every ~25 seconds.
        /// </summary>
        public static AgentProfile Phone(float jitter = 30f)
        {
            return new AgentProfile
            {
                Name = "phone",
                ReactionTime = 0f,
                AimError = 0f,
                AimNoise = 2f,
                AimJitter = jitter,
                JitterPeriod = 0.20f,
                BrickAim = true,
                ThinkInterval = 0.20f,
                Rigid = false
            };
        }

        /// <summary>
        /// Player model for grading levels against a human (25.12.2026, Kolbasoff: «тестеру нужно сделать
        /// человеческую реакцию, мы тестим для людей»). Reaction 0.2 s: a human hand-to-paddle delay
        /// (the 19.12.2026 calibration used 0.12 s, which is faster than a human reacts).
        /// Constant aim noise 1, wide aim slips of +-14 every 0.5 s, re-plan every 0.1 s.
        /// Old calibration against the real runs of 19.12.2026 on the ideal level 11 (6 clears):
        /// real runs mean 40.4 s, median 43.1 s, 2.7 lost events; the 0.12 s profile gave mean ~52 s,
        /// median ~42 s, ~1.4 lost events over 100 runs (timing median lined up, loss count did not).
        /// </summary>
        public static AgentProfile Player()
        {
            return new AgentProfile
            {
                Name = "player",
                ReactionTime = 0.20f,
                AimError = 0f,
                AimNoise = 1.0f,
                AimJitter = 14f,
                JitterPeriod = 0.5f,
                BrickAim = true,
                ThinkInterval = 0.10f,
                Rigid = false
            };
        }

        public static AgentProfile[] All() => new[] { Robot(), Expert(), Average(), Rookie(), Phone(), Player() };
    }
}
