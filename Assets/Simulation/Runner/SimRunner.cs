using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AstraBricks.Core;

namespace AstraBricks.Simulation
{
    /// <summary>
    /// Runs a level many times with a given agent profile and collects the statistics.
    /// Each run is fully independent: fresh grid, fresh paddle, seeded random.
    /// The run copies the game loop: pickups drop, fall and are caught, modifiers scale the paddle,
    /// the ball and the bounce, multiball adds balls, the paddle guns shoot, a converting pickup turns
    /// the field column by column and the last brick crumbles after its timeout.
    /// </summary>
    public sealed class SimRunner
    {
        /// <summary>Simulation step, seconds. Fixed, so a run is reproducible.</summary>
        public float Dt = 1f / 60f;

        /// <summary>Hard time limit per run, seconds. Protects against a ball looping in a corridor.</summary>
        public float MaxSeconds = 600f;

        /// <summary>
        /// Overrides the life budget for experiments. 0 = take StartLives and MaxLives from SimRules,
        /// which mirror the LifeTracker of the game scene (3 start lives, cap 10).
        /// </summary>
        public int LivesLimit = 0;

        /// <summary>Use all cores. Turn off for deterministic profiling.</summary>
        public bool UseParallel = true;

        /// <summary>Runs are spread over seeds, so the start angle differs from run to run.</summary>
        public int SeedStride = 7919;

        struct PendingDrop
        {
            public float Due;
            public Vec2 Position;
        }

        public LevelStats Run(LevelMask mask, FieldParams field, AgentProfile profile, int runs, int seed)
        {
            return Run(mask, field, SimRules.CreateDefault(), profile, runs, seed);
        }

        /// <summary>Runs with explicit rules: the editor menu fills them straight from the game assets.</summary>
        public LevelStats Run(LevelMask mask, FieldParams field, SimRules rules, AgentProfile profile, int runs, int seed)
        {
            var stats = new LevelStats(mask.Name, profile.Name, runs, mask.Cols * mask.Rows, mask.BrickCount());
            var results = new RunResult[runs];

            if (UseParallel && runs > 1)
            {
                Parallel.For(0, runs, i =>
                {
                    results[i] = RunOnce(mask, field, rules, profile, seed + i * SeedStride);
                });
            }
            else
            {
                for (int i = 0; i < runs; i++)
                    results[i] = RunOnce(mask, field, rules, profile, seed + i * SeedStride);
            }

            for (int i = 0; i < runs; i++) stats.Add(results[i]);

            stats.Complete();
            return stats;
        }

        public RunResult RunOnce(LevelMask mask, FieldParams field, AgentProfile profile, int seed)
        {
            return RunOnce(mask, field, SimRules.CreateDefault(), profile, seed);
        }

        public RunResult RunOnce(LevelMask mask, FieldParams field, SimRules rules, AgentProfile profile, int seed)
        {
            if (rules == null) rules = SimRules.CreateDefault();

            var rng = new Rng(seed);
            var world = SimWorld.Create(field, mask, rules);
            var pickups = new PickupState(rules.Pickups);
            world.Pickups = pickups;
            var guns = new GunState();

            // The numbers the modifiers scale, read once so every frame starts from the same base.
            float basePaddleWidth = field.PaddleWidth;
            float baseBallSpeed = field.BallSpeed;
            float baseBallRadius = field.BallRadius;

            IAgent agent;
            if (profile.BrickAim || !profile.Rigid) agent = new ReactiveAgent(profile);
            else agent = new IdealAgent(profile.Rigid, profile.AimJitter, profile.JitterPeriod);

            int cells = world.Grid.CellCount;
            var heat = new int[cells];

            world.Reset();
            agent.Reset(world, rng);

            var balls = new List<BallSim>();
            var stuckBalls = new List<BallSim>();
            bool attached = true;

            int maxLives = Math.Max(1, rules.MaxLives);
            int lives = LivesLimit > 0 ? LivesLimit : Math.Max(1, Math.Min(maxLives, rules.StartLives));
            if (lives > maxLives) maxLives = lives;

            float lastBrickTimer = 0f;
            var pendingDrops = new List<PendingDrop>();
            float timedDropTimer = 0f;
            float nextTimedDrop = -1f;
            float timedDebuffTimer = 0f;
            float nextTimedDebuff = -1f;
            var caught = new List<PickupSpec>();
            var bulletHits = new List<BrickHit>();

            bool converting = false;
            int convertColumn = 0;
            float convertTimer = 0f;
            bool convertLeftToRight = true;
            int convertKindIndex = -1;
            var lastConvertPick = new Dictionary<int, int>();

            float time = 0f;
            float stall = 0f;
            float maxStall = 0f;
            int hits = 0;
            int paddleBounces = 0;
            int livesLost = 0;
            int ballLossEvents = 0;
            int drops = 0;
            int maxBalls = 1;
            var caughtCounts = new int[64];
            bool win = false;
            bool lost = false;
            bool timedOut = false;

            var first = new BallSim(new Rng(rng.Range(1, int.MaxValue)));
            first.AttachToPaddle(world);
            balls.Add(first);

            while (time < MaxSeconds)
            {
                float dt = Dt;

                // Modifier timers and the numbers they scale, every frame like ModifierService + SyncPaddle.
                pickups.UpdateTimers(dt);
                world.Paddle.Width = basePaddleWidth * pickups.PaddleWidthMultiplier;
                world.Field.BallSpeed = baseBallSpeed * pickups.BallSpeedMultiplier;
                world.Field.BallRadius = baseBallRadius * pickups.BallSizeMultiplier;
                world.Field.FixedPaddleAngle = pickups.FixedPaddleAngle;

                // The player taps right away: a ball waiting on the paddle launches at once.
                if (attached && balls.Count > 0)
                {
                    attached = false;
                    for (int i = 0; i < balls.Count; i++) balls[i].Launch(world);
                }

                // Sticky paddle: the balls that touched the paddle wait one frame on it and launch again.
                if (stuckBalls.Count > 0)
                {
                    for (int i = 0; i < stuckBalls.Count; i++)
                        if (stuckBalls[i] != null) stuckBalls[i].Launch(world);

                    stuckBalls.Clear();
                }

                // The agent moves the paddle.
                agent.Update(world, balls, dt);

                if (balls.Count > maxBalls) maxBalls = balls.Count;

                int aliveBefore = world.Grid.AliveCount;
                bool lostThisStep = false;
                bool comet = pickups.IsActive(PickupTargetCode.CometBall);
                bool fireball = pickups.IsActive(PickupTargetCode.Fireball);
                bool sticky = pickups.IsActive(PickupTargetCode.StickyPaddle);

                for (int i = balls.Count - 1; i >= 0; i--)
                {
                    var ball = balls[i];
                    ball.Comet = comet;
                    ball.Fireball = fireball;
                    ball.Step(world, dt);

                    for (int h = 0; h < ball.BrickHitCount; h++)
                    {
                        BrickHit hit = ball.GetBrickHit(h);
                        heat[hit.Index]++;
                        hits++;

                        if (hit.Broke) ScheduleDrop(world.Grid, rules.Bricks, pendingDrops, hit.Index, time);
                    }

                    paddleBounces += ball.PaddleHits;

                    // Sticky paddle: only the ball that touched it sticks (the same as in the game) and
                    // the next tap launches it from the paddle top; the other balls keep flying.
                    if (ball.PaddleHits > 0 && sticky)
                    {
                        ball.AttachToPaddle(world);
                        stuckBalls.Add(ball);
                    }

                    if (ball.Lost)
                    {
                        balls.RemoveAt(i);
                        lostThisStep = true;
                    }
                }

                // The game raises its lost event once per frame, however many balls fell together.
                if (lostThisStep) ballLossEvents++;

                // Every ball is gone: spend a life and put a new one on the paddle, or lose the level.
                if (balls.Count == 0)
                {
                    bool survived = false;
                    if (lives > 0)
                    {
                        lives--;
                        livesLost++;
                        survived = lives > 0;
                    }

                    if (!survived)
                    {
                        lost = true;
                        break;
                    }

                    var fresh = new BallSim(new Rng(rng.Range(1, int.MaxValue)));
                    fresh.AttachToPaddle(world);
                    balls.Add(fresh);
                    attached = true;
                }

                // Paddle guns: spawn moves, volleys, bullets.
                bulletHits.Clear();
                guns.Step(dt, world, rules.Guns, pickups.GunLevel, false, bulletHits);
                for (int h = 0; h < bulletHits.Count; h++)
                {
                    if (bulletHits[h].Broke) ScheduleDrop(world.Grid, rules.Bricks, pendingDrops, bulletHits[h].Index, time);
                }

                // Conversion wave: one column per delay, the first one was taken at once on the catch.
                if (converting)
                {
                    convertTimer -= dt;
                    if (convertTimer <= 0f)
                    {
                        ConvertColumn(world, rules.Bricks, convertColumn, convertLeftToRight, convertKindIndex);
                        convertColumn++;
                        convertTimer = Math.Max(0f, rules.Pickups.ConvertWaveColumnDelay);
                        if (convertColumn >= world.Grid.Cols) converting = false;
                    }
                }

                // Two independent clocks arm the next buff and the next debuff (debuffs are armed more often).
                // The first brick broken after an arming drops one of them.
                if (!pickups.TimedDropReady)
                {
                    float minGap = Math.Max(0.1f, Math.Min(rules.Pickups.SecondsBetweenMin, rules.Pickups.SecondsBetweenMax));
                    float maxGap = Math.Max(minGap, rules.Pickups.SecondsBetweenMax);

                    if (nextTimedDrop < 0f) nextTimedDrop = rng.Range(minGap, maxGap);

                    timedDropTimer += dt;
                    if (timedDropTimer >= nextTimedDrop) pickups.TimedDropReady = true;
                }

                if (!pickups.TimedDebuffDropReady)
                {
                    float minGap = Math.Max(0.1f, Math.Min(rules.Pickups.DebuffSecondsBetweenMin, rules.Pickups.DebuffSecondsBetweenMax));
                    float maxGap = Math.Max(minGap, rules.Pickups.DebuffSecondsBetweenMax);

                    if (nextTimedDebuff < 0f) nextTimedDebuff = rng.Range(minGap, maxGap);

                    timedDebuffTimer += dt;
                    if (timedDebuffTimer >= nextTimedDebuff) pickups.TimedDebuffDropReady = true;
                }

                // A brick finished its break wobble: the next broken brick drops an armed pickup.
                float nextTime = time + dt;
                for (int i = pendingDrops.Count - 1; i >= 0; i--)
                {
                    if (pendingDrops[i].Due > nextTime) continue;

                    var drop = pendingDrops[i];
                    pendingDrops.RemoveAt(i);

                    if (!pickups.TimedDropReady && !pickups.TimedDebuffDropReady) continue;

                    // One pickup per broken brick: when both are armed the debuff goes first and
                    // the buff stays armed, waiting for the next brick.
                    bool takeDebuff = pickups.TimedDebuffDropReady;
                    PickupSpec timedSpec;

                    if (takeDebuff)
                    {
                        pickups.TimedDebuffDropReady = false;
                        timedDebuffTimer = 0f;
                        nextTimedDebuff = -1f;
                        timedSpec = rules.Pickups.RandomPickup(rng, true);
                    }
                    else
                    {
                        pickups.TimedDropReady = false;
                        timedDropTimer = 0f;
                        nextTimedDrop = -1f;
                        timedSpec = rules.Pickups.RandomPickup(rng, false);
                    }

                    if (timedSpec != null)
                    {
                        pickups.Spawn(timedSpec, drop.Position, rng);
                        drops++;
                    }
                }

                // Pickup tokens fall and the paddle catches them.
                caught.Clear();
                pickups.Step(dt, world, caught);

                for (int c = 0; c < caught.Count; c++)
                {
                    var spec = caught[c];
                    if (spec == null) continue;

                    if (spec.Number >= 0 && spec.Number < caughtCounts.Length) caughtCounts[spec.Number]++;

                    // A pickup may cancel other kinds: the new one wins, together with the old timer.
                    if (spec.Cancels != null)
                        for (int k = 0; k < spec.Cancels.Length; k++) pickups.Cancel(spec.Cancels[k]);

                    switch (spec.Target)
                    {
                        case PickupTargetCode.Multiball:
                            SpawnExtraBalls(world, balls, Math.Max(1, spec.Amount), rng, ref attached);
                            break;

                        case PickupTargetCode.AddLife:
                            lives = Math.Min(maxLives, Math.Max(0, lives + Math.Max(1, spec.Amount)));
                            break;

                        case PickupTargetCode.RemoveLife:
                            if (lives > 0) lives--;
                            break;

                        case PickupTargetCode.ExtraTime:
                        case PickupTargetCode.RemoveTime:
                            // The level clock and its time bonus do not change the time to clear or the lives.
                            break;

                        case PickupTargetCode.ConvertBricks:
                        {
                            // One colour for the whole field, never the same colour as the previous conversion.
                            convertKindIndex = PickConvertKind(ResolveConvertKinds(rules.Bricks, spec), rng, lastConvertPick);
                            if (convertKindIndex >= 0)
                            {
                                convertLeftToRight = spec.WaveLeftToRight;
                                converting = true;
                                convertColumn = 0;
                                convertTimer = 0f;

                                // ConvertAll converts the first column at once, the rest follow on the delay.
                                ConvertColumn(world, rules.Bricks, 0, convertLeftToRight, convertKindIndex);
                                convertColumn = 1;
                                convertTimer = Math.Max(0f, rules.Pickups.ConvertWaveColumnDelay);
                                if (convertColumn >= world.Grid.Cols) converting = false;
                            }

                            break;
                        }

                        default:
                            pickups.ApplyTimed(spec);
                            break;
                    }
                }

                // The last life taken by the Lose life pickup ends the run at once, like the game does.
                if (lives <= 0)
                {
                    lost = true;
                    break;
                }

                // The last brick crumbles on its own after the timeout, so a level always ends.
                if (world.Grid.BreakableAlive > 0)
                {
                    if (world.Grid.BreakableAlive > 1 || attached)
                    {
                        lastBrickTimer = 0f;
                    }
                    else
                    {
                        lastBrickTimer += dt;

                        float extra = Math.Max(0, world.Grid.CellCount - 40) * Math.Max(0f, rules.LastBrickTimeoutPerBrick);
                        float limit = Math.Max(1f, rules.LastBrickTimeout) + extra;

                        if (lastBrickTimer >= limit) CrushLastBrick(world);
                    }
                }

                if (world.Grid.AliveCount < aliveBefore) stall = 0f;
                else
                {
                    stall += dt;
                    if (stall > maxStall) maxStall = stall;
                }

                time = nextTime;

                if (world.Grid.BreakableAlive == 0)
                {
                    win = true;
                    break;
                }
            }

            if (!win && !lost && time >= MaxSeconds) timedOut = true;

            var lastBricks = new int[cells];
            for (int i = 0; i < cells; i++)
                if (world.Grid.IsAlive(i)) lastBricks[i] = 1;

            return new RunResult
            {
                Win = win,
                TimedOut = timedOut,
                Time = time,
                Lives = livesLost,
                BallLossEvents = ballLossEvents,
                Drops = drops,
                Caught = caughtCounts,
                MaxBalls = maxBalls,
                Hits = hits,
                PaddleBounces = paddleBounces,
                MaxStall = maxStall,
                Heat = heat,
                LastBricks = lastBricks
            };
        }

        /// <summary>Schedules the pickup roll of a broken brick after its break wobble, like Brick.Break calls NotifyBroken.</summary>
        static void ScheduleDrop(LevelGrid grid, BrickCatalog catalog, List<PendingDrop> drops, int cell, float time)
        {
            float delay = 0.12f;

            if (catalog != null)
            {
                var kind = catalog.Kind(grid.Kind(cell));
                if (kind != null) delay = Math.Max(0.01f, kind.BreakShakeDuration);
            }

            drops.Add(new PendingDrop { Due = time + delay, Position = grid.CellCenter(cell) });
        }

        /// <summary>
        /// Kinds a converting pickup turns the bricks into: the target list when it names valid types,
        /// otherwise the single TargetBrick. Mirrors BrickField.ConvertAll.
        /// </summary>
        static int[] ResolveConvertKinds(BrickCatalog catalog, PickupSpec spec)
        {
            if (catalog == null || spec == null) return null;

            if (spec.TargetBricks != null && spec.TargetBricks.Length > 0)
            {
                var kinds = new List<int>();
                for (int i = 0; i < spec.TargetBricks.Length; i++)
                {
                    int kindIndex = catalog.IndexOfNumber(spec.TargetBricks[i]);
                    if (kindIndex >= 0 && !kinds.Contains(kindIndex)) kinds.Add(kindIndex);
                }

                if (kinds.Count > 0) return kinds.ToArray();
            }

            int single = catalog.IndexOfNumber(spec.TargetBrick);
            return single >= 0 ? new[] { single } : null;
        }

        /// <summary>
        /// Colour of one conversion: random from the candidate list, never the colour picked last time for the
        /// same list (remembered by its first kind index). Mirrors BrickField.PickConvertType.
        /// </summary>
        static int PickConvertKind(int[] candidates, Rng rng, Dictionary<int, int> lastPicks)
        {
            if (candidates == null || candidates.Length == 0) return -1;

            int key = candidates[0];
            int last;
            if (!lastPicks.TryGetValue(key, out last)) last = -1;

            int pick = candidates[0];
            if (candidates.Length > 1)
            {
                int start = rng.Range(0, candidates.Length);
                for (int i = 0; i < candidates.Length; i++)
                {
                    int candidate = candidates[(start + i) % candidates.Length];
                    if (candidate != last)
                    {
                        pick = candidate;
                        break;
                    }
                }
            }

            lastPicks[key] = pick;
            return pick;
        }

        /// <summary>Turns every living brick of one column into the picked kind, like BrickField.StepConvertWave.</summary>
        static void ConvertColumn(SimWorld world, BrickCatalog catalog, int columnIndex, bool leftToRight, int kindIndex)
        {
            if (catalog == null || kindIndex < 0) return;

            var grid = world.Grid;
            int col = leftToRight ? columnIndex : grid.Cols - 1 - columnIndex;
            if (col < 0 || col >= grid.Cols) return;

            var kind = catalog.Kind(kindIndex);
            if (kind == null) return;

            for (int row = 0; row < grid.Rows; row++)
            {
                int index = row * grid.Cols + col;
                if (!grid.IsAlive(index)) continue;

                grid.SetCell(index, Math.Max(1, kind.Hits), kind.Stable, kind.CometProof, kind.Explosive, kind.SteadyOnHit);
                grid.SetKind(index, kindIndex);
            }
        }

        /// <summary>The last brick crumbles by itself, like BallController.CrushLastBrick.</summary>
        static void CrushLastBrick(SimWorld world)
        {
            var grid = world.Grid;

            for (int i = 0; i < grid.CellCount; i++)
            {
                if (!grid.IsAlive(i) || grid.IsStable(i)) continue;

                grid.KillCell(i);
                return;
            }
        }

        /// <summary>Extra balls from the first ball: the multiball buff, like BallController.SpawnExtraBalls.</summary>
        static void SpawnExtraBalls(SimWorld world, List<BallSim> balls, int count, Rng rng, ref bool attached)
        {
            // Like the game: a ball waiting on the paddle launches first, and the extra balls fan out
            // around its new position and direction.
            if (attached)
            {
                attached = false;
                if (balls.Count > 0) balls[0].Launch(world);
            }

            Vec2 origin;
            Vec2 baseDirection;

            if (balls.Count == 0)
            {
                origin = new Vec2(world.Paddle.X, world.Paddle.TopEdgeY + world.Field.BallRadius);
                baseDirection = Vec2.Up;
            }
            else
            {
                origin = balls[0].Position;
                baseDirection = balls[0].Direction;
            }

            if (baseDirection.SqrMagnitude < 1e-6f) baseDirection = Vec2.Up;

            const float spread = 25f;

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : (i + 1f) / (count + 1);
                float angle = -spread + spread * 2f * t;

                Vec2 direction = baseDirection.Rotate(angle);
                if (direction.Y < 0.15f) direction = new Vec2(direction.X, 0.15f).Normalized;

                var sim = new BallSim(new Rng(rng.Range(1, int.MaxValue)))
                {
                    Position = origin,
                    Direction = direction.Normalized
                };

                balls.Add(sim);
            }
        }
    }
}
