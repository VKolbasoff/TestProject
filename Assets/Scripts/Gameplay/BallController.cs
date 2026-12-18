using System;
using System.Collections.Generic;
using AstraBricks.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstraBricks
{
    /// <summary>
    /// Balls. Movement is manual, no physics engine: every ball advances exactly to the next real collision
    /// (wall, paddle, brick) through AstraBricks.Core.BallSim — the same code the level simulator runs.
    /// The controller owns a list of balls, so one brick, one grid and one set of stats are shared by all of them.
    /// </summary>
    [ExecuteAlways]
    public class BallController : MonoBehaviour
    {
        /// <summary>One flying ball: its simulation state and the object drawn for it.</summary>
        sealed class BallUnit
        {
            public BallSim Sim;
            public Transform Visual;
            public BallVisual View;
        }

        [Tooltip("Game parameters asset. When empty, default values are used.")]
        public GameConfig config;

        [Tooltip("Paddle the ball starts on and bounces off.")]
        public PaddleController paddle;

        [Tooltip("Brick grid the ball collides with. Empty = walls and paddle only.")]
        public BrickField field;

        [Tooltip("Explosion prefab spawned when a fireball hits a brick. Empty = no effect.")]
        public ParticleSystem explosionPrefab;

        [Tooltip("Ball look: sprite, comet trail and comet particles. Extra balls are spawned from it.")]
        public BallVisual ballPrefab;

        readonly List<BallUnit> units = new List<BallUnit>();

        /// <summary>Visual of the first ball: the child view that lives on this object.</summary>
        BallVisual mainView;

        bool attached = true;
        float idleTimer;
        float lastVisualDiameter = -1f;

        float levelStartTime;

        /// <summary>Seconds added to the level time limit by pickups, counted on top of rating.levelTimeSeconds.</summary>
        float timeBonusSeconds;

        /// <summary>Time the run took, fixed at the finish: the clock in the HUD reads it after the level ends.</summary>
        float levelTimeAtFinish;

        /// <summary>
        /// Level clock runs from the first launch, not from the level build: the time the player spends
        /// looking at the field before the tap is not counted against the par.
        /// </summary>
        bool levelTimerRunning;
        int ballLosses;
        int lastStars;
        float resultTimer;

        /// <summary>True when the level actually holds bricks. An empty grid has no win condition.</summary>
        bool hasBricks;

        SimWorld world;
        int worldLayoutVersion = int.MinValue;

        float lastBrickTimer;

        /// <summary>The level is over: ball and paddle are gone, the finish sequence is running.</summary>
        bool levelCleared;

        /// <summary>The finish was a win, not a lost level.</summary>
        bool finishedWon;

        bool briefingShown;
        float finishWait;

        /// <summary>The brief report has played out: the stars and the bonus have been shown.</summary>
        bool briefingDone;

        /// <summary>Who shows the report. Empty when the scene has none, then there is nothing to wait for.</summary>
        ResultHud report;

        /// <summary>How long the report has been playing, for the safety timeout.</summary>
        float briefingPlayTime;

        /// <summary>A report that never reports back must not hang the level.</summary>
        const float MaxBriefingPlayTime = 10f;

        GameConfig Cfg => GameConfig.Resolve(config);

        /// <summary>Speed multiplier from active buffs and debuffs: 1 = unchanged.</summary>
        float SpeedMultiplier =>
            ModifierService.Current != null ? ModifierService.Current.BallSpeedMultiplier : 1f;

        /// <summary>Ball radius multiplier from active buffs and debuffs: 1 = unchanged.</summary>
        float SizeMultiplier =>
            ModifierService.Current != null ? ModifierService.Current.BallSizeMultiplier : 1f;

        /// <summary>True while the comet ball breaks bricks and flies through them.</summary>
        bool Comet =>
            ModifierService.Current != null && ModifierService.Current.IsActive(PickupTarget.CometBall);

        /// <summary>True while balls stick to the paddle on contact.</summary>
        bool Sticky =>
            ModifierService.Current != null && ModifierService.Current.IsActive(PickupTarget.StickyPaddle);

        /// <summary>True while balls blow up bricks on contact.</summary>
        bool Fireball =>
            ModifierService.Current != null && ModifierService.Current.IsActive(PickupTarget.Fireball);

        /// <summary>Visual of the first ball: the child view on this object, null when the scene has none.</summary>
        BallVisual MainView
        {
            get
            {
                if (mainView == null) mainView = GetComponentInChildren<BallVisual>(true);
                return mainView;
            }
        }

        public bool Attached => attached;

        public float Radius => Cfg.ball.radius;

        /// <summary>Balls in play, including the one sitting on the paddle.</summary>
        public int BallCount => units.Count;

        /// <summary>Stars earned for the level that just ended, 0 while the level is running.</summary>
        public int LastStars => lastStars;

        /// <summary>Par time of the current level: the level's own value, or the config default.</summary>
        public float ParTime => field != null && field.ParTime > 0f ? field.ParTime : Cfg.rating.parTimeSeconds;

        /// <summary>Seconds on the level clock since the first launch, 0 while the clock has not started.</summary>
        public float LevelTimeElapsed => levelTimerRunning ? Mathf.Max(0f, Time.time - levelStartTime) : 0f;

        /// <summary>Time the current level gives: the config limit plus every time pickup caught, never below zero.</summary>
        public float LevelTimeLimit => Mathf.Max(0f, Mathf.Max(0f, Cfg.rating.levelTimeSeconds) + timeBonusSeconds);

        /// <summary>Adds seconds to the level time limit. The clock and the time bonus both count from the new limit.</summary>
        public void AddTime(float seconds)
        {
            if (seconds <= 0f) return;
            timeBonusSeconds += seconds;
        }

        /// <summary>
        /// Takes seconds off the level time limit. The limit never drops below zero, and the clock and
        /// the time bonus count from the shortened limit, so the level can run out of time at once.
        /// </summary>
        public void RemoveTime(float seconds)
        {
            if (seconds <= 0f) return;

            float baseLimit = Mathf.Max(0f, Cfg.rating.levelTimeSeconds);
            timeBonusSeconds = Mathf.Max(-baseLimit, timeBonusSeconds - seconds);
        }

        /// <summary>
        /// Time the finished run took. Stays put after the level ends, so the HUD clock keeps the final
        /// number instead of counting on under the report.
        /// </summary>
        public float LevelTimeAtFinish => Mathf.Max(0f, levelTimeAtFinish);

        /// <summary>True once the ball has been launched and the level clock is running.</summary>
        public bool LevelClockRunning => levelTimerRunning;

        /// <summary>True when the level is over and the briefing is on screen.</summary>
        public bool LevelCleared => levelCleared;

        /// <summary>Bricks still standing, exactly as the simulation sees them.</summary>
        public int BricksLeft => world != null ? world.Grid.AliveCount : 0;

        /// <summary>Bricks that still block the level finish. Stable bricks are ignored.</summary>
        public int BreakableLeft => world != null ? world.Grid.BreakableAlive : 0;

        /// <summary>True when the grid cell still holds a brick. Bullets check this before hitting.</summary>
        public bool CellAlive(int index)
        {
            return world != null && index >= 0 && index < world.Grid.CellCount && world.Grid.IsAlive(index);
        }

        /// <summary>
        /// The brick in the cell changed type in place, like when a pickup converts the whole field:
        /// the simulated grid takes the new hits, stable and comet proof flags.
        /// </summary>
        public void SyncCellType(int index, BrickType type)
        {
            if (world == null || type == null) return;

            var grid = world.Grid;
            if (index < 0 || index >= grid.CellCount || !grid.IsAlive(index)) return;

            grid.SetCell(index, Mathf.Max(1, type.hits), type.stable, type.cometProof);
        }

        /// <summary>
        /// Bullet hit: takes hits off the brick in the cell and plays the brick reaction the same way a ball hit does.
        /// The grid stays the judge: a dead cell gives nothing, a stable brick gives nothing.
        /// Returns true when the brick broke.
        /// </summary>
        public bool BulletHit(int cell, int damage)
        {
            if (world == null || levelCleared || damage <= 0) return false;

            var grid = world.Grid;
            if (cell < 0 || cell >= grid.CellCount || !grid.IsAlive(cell)) return false;
            if (grid.IsStable(cell)) return false;

            bool broke = false;
            int applied = 0;
            for (int i = 0; i < damage && grid.IsAlive(cell); i++)
            {
                applied++;
                if (grid.HitCell(cell)) broke = true;
            }

            var brick = field != null ? field.BrickAt(cell) : null;
            if (brick != null)
            {
                // The brick's own hit counter follows the grid hit for hit, so its damage stage matches.
                if (broke) brick.Blast(true);
                else if (applied > 0) brick.Hit(applied);
            }

            if (broke) CheckLevelState(0f);
            return broke;
        }

        /// <summary>Position of the first ball, for telemetry and debugging.</summary>
        public Vector3 BallPosition => units.Count > 0 && units[0].Visual != null
            ? units[0].Visual.position
            : transform.position;

        /// <summary>Direction of the first ball, for telemetry and debugging.</summary>
        public Vector2 SimDirection =>
            units.Count > 0 && units[0].Sim != null
                ? new Vector2(units[0].Sim.Direction.X, units[0].Sim.Direction.Y)
                : Vector2.zero;

        /// <summary>Raised for every brick the ball touches: cell index and whether that hit broke it.</summary>
        public event Action<int, bool> BrickTouched;

        /// <summary>Raised once when the level is finished: stars earned and what the run looked like.</summary>
        public event Action<int, LevelResult> LevelCompleted;

        /// <summary>Raised when a ball bounces off the paddle.</summary>
        public event Action PaddleBounced;

        /// <summary>Raised when a ball bounces off a wall.</summary>
        public event Action WallBounced;

        /// <summary>Raised when a ball goes below the field.</summary>
        public event Action BallLost;

        void Awake()
        {
            if (paddle == null) paddle = FindAnyObjectByType<PaddleController>();
            if (field == null) field = FindAnyObjectByType<BrickField>();

            // The first scene of a launch may wipe the saved campaign; the next levels keep it.
            // Play mode only: the component is [ExecuteAlways], so an Awake in the editor would wipe the
            // save on disk just by opening the scene.
            if (Application.isPlaying) ProgressStore.PrepareLaunch(Cfg.rating.resetProgressOnLaunch);
        }

        void OnDestroy()
        {
            for (int i = units.Count - 1; i >= 0; i--)
            {
                var visual = units[i].Visual;
                if (visual == null || visual == transform) continue;

                // The first ball's view is a child of this object and goes away with it.
                if (visual.parent == transform) continue;

                Destroy(visual.gameObject);
            }

            units.Clear();
        }

        void Update()
        {
            ApplyVisualSize();

            // Outside Play mode only the visual size is kept in sync with GameConfig:
            // the ball must not snap to a stale scene scale when Play stops.
            if (!Application.isPlaying) return;

            EnsureWorld();
            SyncPaddle();

            // The level is over: the finish sequence runs the show, the field does not move.
            // Checked before the attached branch: a finish must never leave a ball waiting on the paddle.
            if (levelCleared)
            {
                StepFinish(Time.deltaTime);
                return;
            }

            if (attached)
            {
                FollowPaddle();
                idleTimer += Time.deltaTime;
                if (idleTimer >= Cfg.ball.autoStartDelay || LaunchRequested())
                {
                    Launch();
                }
                return;
            }

            Move(Time.deltaTime);
            CheckLevelState(Time.deltaTime);
        }

        /// <summary>
        /// Level end: every breakable brick is gone, so the next level loads.
        /// Stable bricks do not hold the level. When a single brick is left it crumbles on its own
        /// after a timeout, so the level cannot stall forever.
        /// A grid with no bricks at all is a sandbox (walls and paddle only, as the field tooltip
        /// promises): it never ends by itself, there is no wall to clear.
        /// </summary>
        void CheckLevelState(float dt)
        {
            if (world == null || levelCleared) return;

            // Without bricks there is nothing to clear: the empty grid would otherwise announce a
            // victory on the very first frame.
            if (!hasBricks) return;

            if (world.Grid.BreakableAlive <= 0)
            {
                StartFinish(true);
                return;
            }

            if (world.Grid.BreakableAlive > 1 || attached)
            {
                lastBrickTimer = 0f;
                return;
            }

            lastBrickTimer += dt;

            var settings = Cfg.bricks;
            float extra = Mathf.Max(0, world.Grid.CellCount - 40) * Mathf.Max(0f, settings.lastBrickTimeoutPerBrick);
            float limit = Mathf.Max(1f, settings.lastBrickTimeout) + extra;

            if (lastBrickTimer < limit) return;

            CrushLastBrick();
        }

        /// <summary>The last brick crumbles by itself: the level always has an end.</summary>
        void CrushLastBrick()
        {
            for (int i = 0; i < world.Grid.CellCount; i++)
            {
                if (!world.Grid.IsAlive(i) || world.Grid.IsStable(i)) continue;

                world.Grid.KillCell(i);

                var brick = field != null ? field.BrickAt(i) : null;
                if (brick != null) brick.Blast();

                return;
            }
        }

        /// <summary>
        /// Level is over, by win or by losing the last life. The ball and the paddle leave the field
        /// at once, then the finish waits for the falling pickups, and only then calls the briefing.
        /// Stable bricks never hold the level: on a win they leave the field with the rest of the wall.
        /// </summary>
        void StartFinish(bool won)
        {
            if (levelCleared) return;

            levelCleared = true;
            finishedWon = won;

            // The finish owns the field now: a ball still waiting on the paddle (sticky, or a bullet
            // finishing the wall) must not hold the finish sequence back.
            attached = false;

            // The run time is frozen here, before anything on screen reads it.
            levelTimeAtFinish = levelTimerRunning ? Mathf.Max(0f, Time.time - levelStartTime) : 0f;

            finishWait = 0f;
            briefingShown = false;
            briefingDone = false;
            briefingPlayTime = 0f;
            resultTimer = 0f;

            if (!won)
            {
                var sound = SoundPlayer.Current;
                if (sound != null) sound.PlayLose();
            }

            HideBallAndPaddle();

            // A cleared level leaves no wall behind the briefing: what the win did not break goes too.
            if (won) ClearBricks();
        }

        /// <summary>
        /// Takes every brick still standing off the field once the level is won. No points and no pickups:
        /// the score is already counted, and a buff falling after the finish would only hang in the air.
        /// </summary>
        void ClearBricks()
        {
            if (world == null) return;

            for (int i = 0; i < world.Grid.CellCount; i++)
            {
                if (!world.Grid.IsAlive(i)) continue;

                world.Grid.KillCell(i);

                var brick = field != null ? field.BrickAt(i) : null;
                if (brick != null) brick.Vanish();
            }
        }

        /// <summary>Takes the ball and the paddle off the field, so only the field and the falling pickups stay.</summary>
        void HideBallAndPaddle()
        {
            var main = MainView;

            for (int i = units.Count - 1; i >= 0; i--)
            {
                var unit = units[i];

                if (unit.View != null && unit.View == main)
                {
                    main.SetVisible(false);
                    continue;
                }

                if (unit.Visual == null) continue;

                Destroy(unit.Visual.gameObject);
            }

            units.Clear();

            if (paddle != null) paddle.gameObject.SetActive(false);
        }

        /// <summary>
        /// Finish sequence: wait out the falling pickups, call the briefing, let the report play out,
        /// then hold it for <see cref="RatingSettings.resultDelay"/> and only then move on.
        /// The win loads the next level, the loss restarts the same one.
        /// </summary>
        void StepFinish(float dt)
        {
            finishWait += dt;

            if (!briefingShown)
            {
                // The drop of the last brick is spawned only after its break wobble, one or two frames
                // after the cell died. Without this grace the finish sees no falling pickup at all and
                // opens the report while the buff is still about to appear.
                if (finishWait < Mathf.Max(0f, Cfg.rating.buffSpawnGrace)) return;

                bool pickupsFalling = PickupsLeft() > 0;
                bool timedOut = finishWait >= Mathf.Max(0f, Cfg.rating.buffWaitTimeout);

                if (pickupsFalling && !timedOut) return;

                ShowBriefing();
                return;
            }

            // The report (stars, then the score rows) runs at its own pace; the result stays on screen
            // only after it has finished.
            if (!briefingDone)
            {
                // A report that waits for the test button holds the level as long as it needs.
                if (report != null && report.WaitsForPress) return;

                briefingPlayTime += dt;
                if (briefingPlayTime < MaxBriefingPlayTime) return;

                briefingDone = true;
            }

            resultTimer += dt;
            if (resultTimer < Mathf.Max(0f, Cfg.rating.resultDelay)) return;

            if (finishedWon) LoadNextLevel();
            else RestartLevel();
        }

        /// <summary>The brief report has played out. Called by whoever shows it; nothing else moves the level on.</summary>
        public void ReportBriefingFinished()
        {
            briefingDone = true;
        }

        /// <summary>Leave the report right now: the next level after a win, the same one after a loss.</summary>
        public void ContinueAfterBriefing()
        {
            if (!briefingShown) return;

            briefingDone = true;

            if (finishedWon) LoadNextLevel();
            else RestartLevel();
        }

        /// <summary>Pickups still on the field, caught or fallen ones are already gone.</summary>
        static int PickupsLeft()
        {
            return FindObjectsByType<Pickup>(FindObjectsInactive.Exclude).Length;
        }

        /// <summary>The briefing itself. Today it is the star result, later it grows into a real report.</summary>
        void ShowBriefing()
        {
            briefingShown = true;
            resultTimer = 0f;

            var grid = world != null ? world.Grid : null;
            var lives = LifeTracker.Current;

            var result = new LevelResult
            {
                Time = levelTimeAtFinish,
                BallLosses = ballLosses,
                BreakableLeft = grid != null ? grid.BreakableAlive : 0,
                StableLeft = grid != null ? grid.AliveCount - grid.BreakableAlive : 0,
                Lives = lives != null ? lives.Lives : 0,
                Score = field != null && field.score != null ? field.score.levelScore : 0
            };

            // Without a report in the scene there is nothing to wait for.
            briefingPlayTime = 0f;
            report = FindAnyObjectByType<ResultHud>();
            briefingDone = report == null;

            // A lost level gets no stars: the rating needs a finished level.
            lastStars = finishedWon && Cfg.rating.enabled
                ? LevelRating.Stars(result, ParTime, Cfg.rating.starForNoBallLoss)
                : 0;

            LevelCompleted?.Invoke(lastStars, result);
        }

        /// <summary>Next level of the campaign, or the same one when the list is empty.</summary>
        void LoadNextLevel()
        {
            var cfg = Cfg;
            var levels = cfg.bricks.levels;

            if (levels == null || levels.Length == 0)
            {
                ResetToPaddle();
                return;
            }

            LevelFlow.Next(cfg);
            ReloadScene();
        }

        void ReloadScene()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            if (scene.buildIndex >= 0) UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
            else UnityEngine.SceneManagement.SceneManager.LoadScene(scene.name);
        }

        /// <summary>The sprite is scaled so that the visual diameter matches the config.</summary>
        void ApplyVisualSize()
        {
            var view = MainView;
            var sprite = view != null ? view.Sprite : null;
            if (sprite == null || sprite.sprite == null) return;

            float diameter = Cfg.ball.radius * 2f * SizeMultiplier;
            if (Mathf.Abs(diameter - lastVisualDiameter) <= 0.0001f) return;

            lastVisualDiameter = diameter;

            for (int i = 0; i < units.Count; i++)
                if (units[i].View != null) units[i].View.SetDiameter(diameter);

            // The extra balls are inactive outside Play; their scale is set when they are created.
            if (units.Count == 0) view.SetDiameter(diameter);
        }

        /// <summary>Fallback look for an extra ball when no ball prefab is assigned: copies the main sprite.</summary>
        void CopySprite(SpriteRenderer target)
        {
            var main = MainView;
            var own = main != null ? main.Sprite : null;
            if (own == null) return;

            target.sprite = own.sprite;
            target.sortingOrder = own.sortingOrder;
            target.sortingLayerID = own.sortingLayerID;
            target.sharedMaterial = own.sharedMaterial;
        }

        /// <summary>Scale that makes a ball sprite match the wanted diameter, size buffs included.</summary>
        Vector3 SpriteScale(Sprite sprite, float diameter)
        {
            if (sprite == null) return Vector3.one;

            var bounds = sprite.bounds.size;
            if (bounds.x <= 0f || bounds.y <= 0f) return Vector3.one;

            return new Vector3(diameter / bounds.x, diameter / bounds.y, 1f);
        }

        bool LaunchRequested()
        {
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;

            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) return true;

            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) return true;

            return false;
        }

        void FollowPaddle()
        {
            if (paddle == null || units.Count == 0) return;

            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                unit.Sim.Position = new Vec2(paddle.transform.position.x, paddle.TopEdgeY + Cfg.ball.radius + 0.01f);
                unit.Sim.Direction = Vec2.Up;
                if (unit.Visual != null)
                    unit.Visual.position = new Vector3(unit.Sim.Position.X, unit.Sim.Position.Y, unit.Visual.position.z);
            }
        }

        void Launch()
        {
            if (levelCleared || world == null || units.Count == 0) return;

            attached = false;
            idleTimer = 0f;
            StartLevelClock();

            for (int i = 0; i < units.Count; i++) units[i].Sim.Launch(world);
            ApplyPositions();
        }

        /// <summary>Starts the level clock on the first launch only: later launches after a lost ball keep it running.</summary>
        void StartLevelClock()
        {
            if (levelTimerRunning) return;

            levelTimerRunning = true;
            levelStartTime = Time.time;
        }

        void Move(float dt)
        {
            if (world == null || units.Count == 0) return;

            bool paddleHit = false;
            bool wallHit = false;
            bool steelHit = false;
            bool lostAny = false;
            int lostCount = 0;
            bool comet = Comet;
            bool fireball = Fireball;
            bool explosionSpawned = false;

            for (int i = units.Count - 1; i >= 0; i--)
            {
                var unit = units[i];
                unit.Sim.Comet = comet;
                unit.Sim.Fireball = fireball;
                unit.Sim.Step(world, dt);

                // The grid is already updated inside the step; the bricks only need their own hit reaction.
                for (int h = 0; h < unit.Sim.BrickHitCount; h++)
                {
                    BrickHit hit = unit.Sim.GetBrickHit(h);
                    BrickTouched?.Invoke(hit.Index, hit.Broke);

                    Brick brick = field != null ? field.BrickAt(hit.Index) : null;

                    if (fireball && brick != null && !explosionSpawned)
                    {
                        SpawnExplosion(brick.transform.position);
                        explosionSpawned = true;
                    }

                    if (brick == null) continue;

                    // The grid already decided the outcome, so the picture has to follow it.
                    // A comet ball removes a four-hit brick in a single touch: counting that
                    // as one hit would leave the brick standing over a dead cell, and every later
                    // ball would fly through it without touching anything.
                    if (fireball) brick.Blast();
                    else if (hit.Broke) brick.Blast(true);   // killing hit: break at once, but with its hit sound
                    else brick.Hit();
                }

                if (unit.Sim.PaddleHits > 0) paddleHit = true;
                if (unit.Sim.WallHits > 0) wallHit = true;
                if (unit.Sim.SteelHits > 0) steelHit = true;

                if (unit.Sim.Lost)
                {
                    RemoveUnit(unit);
                    lostAny = true;
                    lostCount++;
                    continue;
                }

                if (unit.Visual != null)
                    unit.Visual.position = new Vector3(unit.Sim.Position.X, unit.Sim.Position.Y, unit.Visual.position.z);
            }

            // Ball losses are booked first: nothing below may return before this, otherwise a ball that
            // fell in the same step as another one stuck to the paddle would never be counted.
            if (lostAny) BallLost?.Invoke();

            ballLosses += lostCount;

            // Every ball is gone: a new one goes on the paddle, or the level is lost with the last life.
            if (units.Count == 0)
            {
                HandleAllBallsLost();
                return;
            }

            if (paddleHit)
            {
                var sound = SoundPlayer.Current;
                if (sound != null) sound.PlayPaddleHit();

                if (paddle != null) paddle.Kick();

                PaddleBounced?.Invoke();

                // Sticky paddle: the balls wait on the paddle until the player launches again.
                if (Sticky)
                {
                    attached = true;
                    idleTimer = 0f;
                    FollowPaddle();
                    return;
                }
            }

            if (steelHit)
            {
                var steelSound = SoundPlayer.Current;
                if (steelSound != null) steelSound.PlaySteelBlockHit();
            }

            if (wallHit) WallBounced?.Invoke();
        }

        /// <summary>
        /// Every ball is gone: spend a life and put a new one on the paddle.
        /// With the last life gone the level restarts.
        /// </summary>
        void HandleAllBallsLost()
        {
            var lives = LifeTracker.Current;

            if (lives == null || lives.Spend())
            {
                // A new ball only: the level clock, the loss counter and the stars keep their values.
                RespawnBall();
                return;
            }

            // The last life is gone: the level is lost, the finish sequence takes it from here.
            StartFinish(false);
        }

        void RestartLevel()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            if (scene.buildIndex >= 0) UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
            else UnityEngine.SceneManagement.SceneManager.LoadScene(scene.name);
        }

        /// <summary>Fireball blast: one explosion per step, and the brick goes at once.</summary>
        void SpawnExplosion(Vector3 position)
        {
            // The sound does not depend on the particle prefab: it plays even when no effect is set.
            var sound = SoundPlayer.Current;
            if (sound != null) sound.PlayExplosion();

            if (explosionPrefab == null) return;

            var effect = Instantiate(explosionPrefab, position, Quaternion.identity);
            effect.Play();
        }

        void ApplyPositions()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit.Visual == null) continue;

                unit.Visual.position = new Vector3(unit.Sim.Position.X, unit.Sim.Position.Y, unit.Visual.position.z);
            }
        }

        /// <summary>
        /// Spawns extra balls from the first ball: the multiball buff.
        /// The new balls fan out around the current direction, so they do not overlap.
        /// Nothing is spawned after the level finish: the finish already took every ball off the field.
        /// </summary>
        public void SpawnExtraBalls(int count)
        {
            if (levelCleared || count <= 0 || world == null) return;

            EnsureWorld();

            Vec2 origin;
            Vec2 baseDirection;

            if (units.Count == 0)
            {
                origin = new Vec2(paddle != null ? paddle.transform.position.x : 0f, paddle != null ? paddle.TopEdgeY + Cfg.ball.radius : 0f);
                baseDirection = Vec2.Up;
            }
            else
            {
                origin = units[0].Sim.Position;
                baseDirection = units[0].Sim.Direction;
            }

            if (baseDirection.SqrMagnitude < 1e-6f) baseDirection = Vec2.Up;

            bool wasAttached = attached;
            if (wasAttached)
            {
                attached = false;
                idleTimer = 0f;
                StartLevelClock();
                if (units.Count > 0) units[0].Sim.Launch(world);
            }

            const float spread = 25f;

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : (i + 1f) / (count + 1f);
                float angle = Mathf.Lerp(-spread, spread, t);

                Vec2 direction = baseDirection.Rotate(angle);
                if (direction.Y < 0.15f) direction = new Vec2(direction.X, 0.15f).Normalized;

                AddUnit(origin, direction);
            }
        }

        BallUnit AddUnit(Vec2 position, Vec2 direction)
        {
            var sim = new BallSim(new Rng(UnityEngine.Random.Range(1, int.MaxValue)))
            {
                Position = position,
                Direction = direction.Normalized
            };

            GameObject go;
            BallVisual view = ballPrefab != null ? Instantiate(ballPrefab, transform.parent) : null;

            if (view != null)
            {
                go = view.gameObject;
                go.name = "Ball_extra";
            }
            else
            {
                go = new GameObject("Ball_extra");
                go.transform.SetParent(transform.parent, false);
                CopySprite(go.AddComponent<SpriteRenderer>());
            }

            // The size buff applies to every ball, not just the one the player launched with.
            float diameter = Cfg.ball.radius * 2f * SizeMultiplier;
            var sprite = view != null ? view.Sprite : go.GetComponent<SpriteRenderer>();
            if (view != null) view.SetDiameter(diameter);
            else if (sprite != null && sprite.sprite != null) go.transform.localScale = SpriteScale(sprite.sprite, diameter);

            var unit = new BallUnit
            {
                Sim = sim,
                Visual = go.transform,
                View = view
            };

            units.Add(unit);

            go.transform.position = new Vector3(position.X, position.Y, transform.position.z);

            return unit;
        }

        void RemoveUnit(BallUnit unit)
        {
            units.Remove(unit);

            if (unit.Visual == null) return;

            if (unit.View != null && unit.View == MainView)
            {
                // The first ball lives on this object: hide it instead of destroying the view.
                unit.View.SetVisible(false);
                return;
            }

            Destroy(unit.Visual.gameObject);
        }

        /// <summary>Rebuilds the simulated world when the brick layout changed.</summary>
        void EnsureWorld()
        {
            int version = field != null ? field.LayoutVersion : 0;
            if (world != null && version == worldLayoutVersion) return;

            worldLayoutVersion = version;

            FieldParams parameters = CurrentFieldParams();
            LevelGrid grid = BuildGrid(parameters);

            // An empty grid means a sandbox scene or a level whose mask gave no bricks at all:
            // both have no win condition, and the second one is a data problem worth a word in the log.
            hasBricks = grid.AliveCount > 0;
            if (!hasBricks)
                Debug.LogWarning("[level] the brick grid is empty: no win condition, the scene plays as a sandbox.");

            world = new SimWorld
            {
                Field = parameters,
                Grid = grid,
                Paddle = PaddleState.Create(parameters)
            };

            ResetLevel();
        }

        /// <summary>Fresh level: the state is cleared, a single ball waits on the paddle.</summary>
        void ResetLevel()
        {
            ResetLevelState();
            RespawnBall();
        }

        /// <summary>
        /// Drops every flying ball and puts a single one back on the paddle.
        /// Only the ball state changes: the level clock, the loss counter and the finish flags are
        /// left alone, so a lost ball does not reset the level that is still running.
        /// </summary>
        void RespawnBall()
        {
            var view = MainView;

            for (int i = units.Count - 1; i >= 0; i--)
            {
                var unit = units[i];
                if (unit.View != null && unit.View == view) continue;
                if (unit.Visual != null) Destroy(unit.Visual.gameObject);
            }

            units.Clear();

            if (view != null) view.SetVisible(true);

            var sim = new BallSim(new Rng(UnityEngine.Random.Range(1, int.MaxValue)));
            sim.AttachToPaddle(world);

            units.Add(new BallUnit
            {
                Sim = sim,
                Visual = view != null ? view.transform : transform,
                View = view
            });

            attached = true;
            idleTimer = 0f;

            // The paddle was hidden by the finish sequence; a fresh level needs it back.
            if (paddle != null) paddle.gameObject.SetActive(true);

            ApplyPositions();
        }

        /// <summary>
        /// Full reset of the level state: clock, losses, stars, finish sequence. Called once per level,
        /// when the world is built — never on a lost ball.
        /// </summary>
        void ResetLevelState()
        {
            levelCleared = false;
            finishedWon = false;
            briefingShown = false;
            briefingDone = false;
            briefingPlayTime = 0f;
            finishWait = 0f;
            lastBrickTimer = 0f;
            levelStartTime = Time.time;
            levelTimerRunning = false;
            timeBonusSeconds = 0f;
            ballLosses = 0;
            lastStars = 0;
            resultTimer = 0f;
        }

        LevelGrid BuildGrid(in FieldParams parameters)
        {
            if (field == null || field.Columns <= 0 || field.Rows <= 0)
                return new LevelGrid(1, 1, 1f, 1f, 0f, 0f, new int[1], null);

            int count = field.Columns * field.Rows;
            var hits = new int[count];
            var stable = new bool[count];
            var cometProof = new bool[count];

            for (int i = 0; i < count; i++)
            {
                hits[i] = field.CellHits(i);
                stable[i] = field.CellStable(i);
                cometProof[i] = field.CellCometProof(i);
            }

            return new LevelGrid(
                field.Columns, field.Rows,
                field.CellWidth, field.CellHeight,
                field.Left, field.Top,
                hits, null, stable, cometProof);
        }

        /// <summary>
        /// Core parameters from the config, with the active pickup multipliers on top. The field geometry
        /// (width, height, brick size and offset) comes in as-is: it is the grid's business, not a buff's.
        /// </summary>
        FieldParams CurrentFieldParams()
        {
            FieldParams parameters = Cfg.ToFieldParams();

            parameters.BallRadius = Cfg.ball.radius * SizeMultiplier;
            parameters.BallSpeed = Cfg.ball.speed * SpeedMultiplier;

            return parameters;
        }

        /// <summary>
        /// Copies the live paddle pose and the config scalars into the simulated world every frame.
        /// Ball speed and radius carry their pickup multipliers; the rest is read as it is, so every
        /// tuning value can be changed live in Play mode.
        /// </summary>
        void SyncPaddle()
        {
            if (world == null || paddle == null) return;

            var position = paddle.transform.position;

            world.Paddle.X = position.x;
            world.Paddle.Y = position.y;

            // The paddle collider already carries the buff width; fall back to the config when there is none.
            world.Paddle.Width = paddle.HalfWidth > 0.001f ? paddle.HalfWidth * 2f : Cfg.paddle.width;
            world.Paddle.Height = paddle.HalfHeight > 0.001f ? paddle.HalfHeight * 2f : Cfg.paddle.height;

            world.Field.BallSpeed = Cfg.ball.speed * SpeedMultiplier;
            world.Field.BallRadius = Cfg.ball.radius * SizeMultiplier;

            var cfg = Cfg;
            world.Field.MaxDeviation = cfg.ball.maxDeviation;
            world.Field.RandomDeviation = cfg.ball.randomDeviation;
            world.Field.StartAngleSpread = cfg.ball.startAngleSpread;

            world.Field.PaddleBoundAngle = cfg.paddle.boundDirection;
            world.Field.FixedPaddleAngle = ModifierService.Current != null ? ModifierService.Current.PaddleFixedAngle : 0f;
            world.Field.PaddleFollowTime = cfg.paddle.followTime;
            world.Field.PaddleMaxCatchUpSpeed = cfg.paddle.maxCatchUpSpeed;
            world.Field.FireballExtraBlocks = cfg.fireball.extraBlocks;
        }

        /// <summary>Puts a single ball back on the paddle and resets the level state: a full restart.</summary>
        public void ResetToPaddle()
        {
            if (world == null) return;

            ResetLevel();
        }
    }
}
