using System.Threading.Tasks;
using AstraBricks.Core;

namespace AstraBricks.Simulation
{
    /// <summary>
    /// Runs a level many times with a given agent profile and collects the statistics.
    /// Each run is fully independent: fresh grid, fresh paddle, seeded random.
    /// </summary>
    public sealed class SimRunner
    {
        /// <summary>Simulation step, seconds. Fixed, so a run is reproducible.</summary>
        public float Dt = 1f / 60f;

        /// <summary>Hard time limit per run, seconds. Protects against a ball looping in a corridor.</summary>
        public float MaxSeconds = 600f;

        /// <summary>
        /// Balls lost before the run counts as failed. Mirrors the game: every level starts with
        /// LifeTracker.startLives = 3, buffs can raise the count up to maxLives = 10.
        /// The simulator models no pickups, so 3 is the honest budget; raise it to 10 to measure
        /// how many lives a weak player would actually need on a level.
        /// </summary>
        public int LivesLimit = 3;

        /// <summary>Use all cores. Turn off for deterministic profiling.</summary>
        public bool UseParallel = true;

        /// <summary>Runs are spread over seeds, so the start angle differs from run to run.</summary>
        public int SeedStride = 7919;

        public LevelStats Run(LevelMask mask, FieldParams field, AgentProfile profile, int runs, int seed)
        {
            var stats = new LevelStats(mask.Name, profile.Name, runs, mask.Cols * mask.Rows, mask.BrickCount());
            var results = new RunResult[runs];

            if (UseParallel && runs > 1)
            {
                Parallel.For(0, runs, i =>
                {
                    results[i] = RunOnce(mask, field, profile, seed + i * SeedStride);
                });
            }
            else
            {
                for (int i = 0; i < runs; i++)
                    results[i] = RunOnce(mask, field, profile, seed + i * SeedStride);
            }

            for (int i = 0; i < runs; i++) stats.Add(results[i]);

            stats.Complete();
            return stats;
        }

        public RunResult RunOnce(LevelMask mask, FieldParams field, AgentProfile profile, int seed)
        {
            var rng = new Rng(seed);
            var world = SimWorld.Create(field, mask);
            var ball = new BallSim(rng);

            IAgent agent;
            if (profile.BrickAim || !profile.Rigid) agent = new ReactiveAgent(profile);
            else agent = new IdealAgent(profile.Rigid, profile.AimJitter, profile.JitterPeriod);

            int cells = world.Grid.CellCount;
            var heat = new int[cells];

            world.Reset();
            agent.Reset(world, rng);
            ball.Launch(world);

            float time = 0f;
            float stall = 0f;
            float maxStall = 0f;
            int lives = 0;
            int hits = 0;
            bool win = false;
            bool timedOut = false;

            while (time < MaxSeconds)
            {
                agent.Update(world, ball, Dt);

                int aliveBefore = world.Grid.AliveCount;
                ball.Step(world, Dt);
                time += Dt;

                for (int i = 0; i < ball.BrickHitCount; i++)
                {
                    heat[ball.GetBrickHit(i).Index]++;
                    hits++;
                }

                if (world.Grid.AliveCount < aliveBefore)
                {
                    stall = 0f;
                }
                else
                {
                    stall += Dt;
                    if (stall > maxStall) maxStall = stall;
                }

                // The level is won when nothing breakable is left, exactly like the game: stable bricks
                // survive every ball on purpose, so waiting for them would always end in a timeout.
                if (world.Grid.BreakableAlive == 0)
                {
                    win = true;
                    break;
                }

                if (ball.Lost)
                {
                    lives++;
                    if (lives >= LivesLimit) break;

                    ball.AttachToPaddle(world);
                    ball.Launch(world);
                }
            }

            if (!win && time >= MaxSeconds) timedOut = true;

            var lastBricks = new int[cells];
            for (int i = 0; i < cells; i++)
                if (world.Grid.IsAlive(i)) lastBricks[i] = 1;

            return new RunResult
            {
                Win = win,
                TimedOut = timedOut,
                Time = time,
                Lives = lives,
                Hits = hits,
                MaxStall = maxStall,
                Heat = heat,
                LastBricks = lastBricks
            };
        }
    }
}
