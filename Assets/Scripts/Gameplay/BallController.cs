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

            /// <summary>Waiting on the paddle (level start or sticky paddle): not simulated until launched.</summary>
            public bool Stuck;

            /// <summary>X offset from the paddle centre while stuck: the spot where the ball touched the paddle.</summary>
            public float StuckOffset;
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

        /// <summary>Scratch list for the hits of an explosive brick chain (bullet blasts).</summary>
        readonly List<BrickHit> blastHits = new List<BrickHit>(16);
        readonly List<int> fallCandidates = new List<int>();

        /// <summary>Visual of the first ball: the child view that lives on this object.</summary>
        BallVisual mainView;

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

        /// <summary>The sound of running out of time was already played: re-armed while there is time left again.</summary>
        bool timeRanOut;
        int ballLosses;
        int lastStars;
        float resultTimer;

        /// <summary>True when the level actually holds bricks. An empty grid has no win condition.</summary>
        bool hasBricks;

        SimWorld world;
        int worldLayoutVersion = int.MinValue;

        float lastBrickTimer;

        /// <summary>Fireball explosions counted since the last falling block.</summary>
        int explosionDropCounter;

        /// <summary>Explosions needed for the next falling block, rolled from the config. 0 = not rolled yet.</summary>
        int nextExplosionDrop;

        /// <summary>The level is over: ball and paddle are gone, the finish sequence is running.</summary>
        bool levelCleared;

        /// <summary>Stable bricks still standing when the level was won: counted before the win clears the wall.</summary>
        int stableAtFinish;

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

        public bool Attached => HasStuckBalls;

        /// <summary>True while at least one ball waits on the paddle (level start or sticky paddle).</summary>
        bool HasStuckBalls
        {
            get
            {
                for (int i = 0; i < units.Count; i++)
                    if (units[i].Stuck) return true;
                return false;
            }
        }

        public float Radius => Cfg.ball.radius;

        /// <summary>
        /// A falling block reached the paddle: it spends a life exactly like a lost ball,
        /// plays the same loss feedback and puts a fresh ball on the paddle.
        /// </summary>
        public void PaddleStruckByFallingBlock()
        {
            if (levelCleared) return;

            // Losing a life this way also costs the no-ball-loss star.
            ballLosses++;
            LoseLife();
        }

        /// <summary>
        /// Every life loss in the game goes through here: a lost ball, a falling block on the paddle and
        /// the Lose life pickup. A life is spent; while there is one left a fresh ball waits on the paddle,
        /// with the last one gone the level is lost at once.
        /// </summary>
        public void LoseLife()
        {
            if (levelCleared) return;

            var lives = LifeTracker.Current;
            if (lives == null || lives.Spend())
            {
                var sound = SoundPlayer.Current;
                if (sound != null) sound.PlayLifeLost();

                var effect = ScreenEffect.Current;
                if (effect != null) effect.PlayLifeLost();

                // A new ball only: the level clock, the loss counter and the stars keep their values.
                RespawnBall();
                return;
            }

            LoseLastLife();
        }

        /// <summary>The last life is gone: the defeat feedback plays and the finish sequence takes from here.</summary>
        public void LoseLastLife()
        {
            if (levelCleared) return;

            var defeat = ScreenEffect.Current;
            if (defeat != null) defeat.PlayDefeat();

            StartFinish(false);
        }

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

            grid.SetCell(index, Mathf.Max(1, type.hits), type.stable, type.cometProof, type.explosive, type.steadyOnHit);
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
                if (brick.Explosive) SpawnBrickExplosion(brick.transform.position);
                if (brick.Concrete) SpawnConcreteHit(brick.transform.position);

                // The brick's own hit counter follows the grid hit for hit, so its damage stage matches.
                if (broke) brick.Blast(true);
                else if (applied > 0) brick.Hit(applied);
            }

            // An explosive brick takes its neighbours with it, chained through other explosive bricks.
            if (broke && grid.IsExplosive(cell))
            {
                blastHits.Clear();
                BrickExplosion.Resolve(grid, cell, blastHits);

                for (int i = 0; i < blastHits.Count; i++)
                {
                    BrickHit hit = blastHits[i];
                    var other = field != null ? field.BrickAt(hit.Index) : null;
                    if (other == null) continue;

                    if (other.Explosive) SpawnBrickExplosion(other.transform.position);
                    if (other.Concrete) SpawnConcreteHit(other.transform.position);
                    if (hit.Broke) other.Blast();
                    else other.Hit(hit.Damage > 0 ? hit.Damage : 1);
                }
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
            // Checked before the stuck branch: a finish must never leave a ball waiting on the paddle.
            if (levelCleared)
            {
                StepFinish(Time.deltaTime);
                return;
            }

            CheckTimeRanOut();

            // The stuck balls ride the paddle; a click or the auto start timer sends them up.
            // Flying balls keep moving while others wait (sticky paddle with multiball).
            if (HasStuckBalls)
            {
                FollowPaddle();
                idleTimer += Time.deltaTime;
                if (idleTimer >= Cfg.ball.autoStartDelay || LaunchRequested())
                {
                    Launch();
                }
            }

            // Stuck balls are skipped inside Move, so flying ones keep going while others wait.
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

            if (world.Grid.BreakableAlive > 1 || HasStuckBalls)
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

            // Falling blocks belong to the running level only: the finish takes them off the field.
            FallingBlock.DestroyAll();

            // A cleared level leaves no wall behind the briefing: what the win did not break goes too.
            // The stable bricks are counted first: the wall is about to be gone and the report still
            // states how many of them were left.
            if (won)
            {
                if (world != null) stableAtFinish = Mathf.Max(0, world.Grid.AliveCount - world.Grid.BreakableAlive);
                ClearBricks();
            }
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
                // A report that is still showing its rows or waits for the test button holds the level as
                // long as it needs: that is normal play, never a timeout. The safety clock runs only when
                // the report exists and answers neither.
                if (report != null && (report.IsPlaying || report.WaitsForPress))
                {
                    briefingPlayTime = 0f;
                    return;
                }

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
                StableLeft = finishedWon ? stableAtFinish : (grid != null ? grid.AliveCount - grid.BreakableAlive : 0),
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

            // The score of the finished level is booked right here, at the moment the level ends: the report
            // below only shows the numbers. A report cut short (app closed mid-show, no report in the scene)
            // can no longer lose the run, and the all-time row reads the saved total.
            int total = Mathf.Max(0, result.Score) + FinishBonus(result);

            if (Application.isPlaying)
            {
                ProgressStore.AddScore(total);

                // A won level marks the slot as passed for the level select screen and keeps the best star
                // rating; the best finished-level score goes to the statistics screen for a won level only.
                if (finishedWon)
                {
                    ProgressStore.MarkPassed(LevelFlow.Index(Cfg), lastStars);
                    ProgressStore.RecordBestScore(LevelFlow.Index(Cfg), total);
                }
            }

            LevelCompleted?.Invoke(lastStars, result);
        }

        /// <summary>
        /// Bonus of the finish: time left on the clock plus lives left. Counted from the grown time limit,
        /// the same way the report rows count it.
        /// </summary>
        int FinishBonus(LevelResult result)
        {
            float limit = LevelTimeLimit;
            float secondsLeft = Mathf.Clamp(limit - Mathf.Max(0f, result.Time), 0f, limit);

            return LevelRating.TimeBonus(secondsLeft, Cfg.rating.pointsPerSecondLeft)
                 + LevelRating.LifeBonus(result.Lives, Cfg.rating.pointsPerLife);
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

            // The last level of a block goes back to the block select; the rest load the next slot.
            if (LevelFlow.Next(cfg)) ReloadScene();
            else UnityEngine.SceneManagement.SceneManager.LoadScene(Campaign.LevelSelectScene);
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
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !BlockedByUi(mouse.position.ReadValue())) return true;

            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame && !BlockedByUi(touch.primaryTouch.position.ReadValue())) return true;

            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) return true;

            return false;
        }

        /// <summary>True when a tap at the screen point belongs to the settings screen: the screen is open,
        /// or the tap lands on the settings gear. Such a tap must not launch the ball.</summary>
        static bool BlockedByUi(Vector2 screen)
        {
            var settings = SettingsHud.Active;
            return settings != null && settings.BlocksPointer(screen);
        }

        void FollowPaddle()
        {
            if (paddle == null || units.Count == 0) return;

            float paddleX = paddle.transform.position.x;
            float radius = Cfg.ball.radius * SizeMultiplier;

            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (!unit.Stuck) continue;

                unit.Sim.Position = new Vec2(paddleX + unit.StuckOffset, paddle.TopEdgeY + radius + 0.01f);
                unit.Sim.Direction = Vec2.Up;
                if (unit.Visual != null)
                    unit.Visual.position = new Vector3(unit.Sim.Position.X, unit.Sim.Position.Y, unit.Visual.position.z);
            }
        }

        /// <summary>Sticks a ball to the paddle where it touched: the offset from the paddle centre rides along.</summary>
        void StickUnit(BallUnit unit, float contactX)
        {
            float paddleX = paddle != null ? paddle.transform.position.x : 0f;
            float halfWidth = paddle != null && paddle.HalfWidth > 0.001f ? paddle.HalfWidth : Cfg.paddle.width * 0.5f;

            unit.Stuck = true;
            unit.StuckOffset = Mathf.Clamp(contactX - paddleX, -halfWidth, halfWidth);
        }

        void Launch()
        {
            if (levelCleared || world == null || units.Count == 0) return;

            idleTimer = 0f;
            StartLevelClock();

            float paddleX = paddle != null ? paddle.transform.position.x : 0f;

            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (!unit.Stuck) continue;

                unit.Stuck = false;
                unit.Sim.LaunchFrom(paddleX + unit.StuckOffset, world);
            }

            ApplyPositions();
        }

        /// <summary>Starts the level clock on the first launch only: later launches after a lost ball keep it running.</summary>
        void StartLevelClock()
        {
            if (levelTimerRunning) return;

            levelTimerRunning = true;
            levelStartTime = Time.time;
            timeRanOut = false;
        }

        /// <summary>
        /// Plays the time-off sound the moment the level clock reaches zero. Running out does not end the
        /// level, so the sound plays once; extra time or a fresh level arms it again.
        /// </summary>
        void CheckTimeRanOut()
        {
            if (!levelTimerRunning) return;

            float left = LevelTimeLimit - LevelTimeElapsed;

            if (left > 0f)
            {
                timeRanOut = false;
                return;
            }

            if (timeRanOut) return;
            timeRanOut = true;

            var sound = SoundPlayer.Current;
            if (sound != null) sound.PlayTimeOff();
        }

        void Move(float dt)
        {
            if (world == null || units.Count == 0) return;

            bool paddleHit = false;
            bool wallHit = false;
            bool steelHit = false;
            bool stuckAny = false;
            int lostCount = 0;
            bool comet = Comet;
            bool fireball = Fireball;
            bool explosionSpawned = false;
            var shake = Cfg.camera;

            for (int i = units.Count - 1; i >= 0; i--)
            {
                // A step must never keep working on the field once the finish sequence took it over.
                if (levelCleared) return;

                var unit = units[i];
                if (unit.Stuck) continue;

                unit.Sim.Comet = comet;
                unit.Sim.Fireball = fireball;
                unit.Sim.Step(world, dt);

                // Falling blocks are outside the grid: the ball kills any block it touches on its own.
                FallingBlock.HitByBall(unit.Sim.Position, world.Field.BallRadius);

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

                    // An explosive brick goes off: its own blast effect and sound at its place.
                    if (brick.Explosive) SpawnBrickExplosion(brick.transform.position);
                    if (brick.Concrete) SpawnConcreteHit(brick.transform.position);

                    // The grid already decided the outcome, so the picture has to follow it.
                    // A comet ball removes a four-hit brick in a single touch: counting that
                    // as one hit would leave the brick standing over a dead cell, and every later
                    // ball would fly through it without touching anything.
                    if (fireball) brick.Blast();
                    else if (hit.Broke)
                    {
                        // A brick killed by a blast stays quiet: the explosion itself is the sound.
                        brick.Blast(!hit.Blast);

                        // The comet ball ploughs through bricks: each one it breaks kicks the camera.
                        if (comet && !hit.Blast) ShakeCamera(shake.cometShakeAmount, shake.cometShakeDuration, shake.cometShakeFrequency);
                    }
                    else brick.Hit(hit.Damage > 0 ? hit.Damage : 1);
                }

                if (unit.Sim.PaddleHits > 0)
                {
                    paddleHit = true;

                    // Sticky paddle: the ball stays right where it touched, every ball on its own spot.
                    if (Sticky)
                    {
                        StickUnit(unit, unit.Sim.PaddleContactX);
                        stuckAny = true;
                    }
                }
                if (unit.Sim.WallHits > 0) wallHit = true;
                if (unit.Sim.SteelHits > 0) steelHit = true;

                if (unit.Sim.Lost)
                {
                    RemoveUnit(unit);
                    lostCount++;
                    continue;
                }

                if (unit.Visual != null)
                    unit.Visual.position = new Vector3(unit.Sim.Position.X, unit.Sim.Position.Y, unit.Visual.position.z);
            }

            // Ball losses are booked first: nothing below may return before this, otherwise a ball that
            // fell in the same step as another one stuck to the paddle would never be counted.
            // One event per lost ball: a listener (telemetry) counts attempts by it.
            for (int i = 0; i < lostCount; i++) BallLost?.Invoke();

            ballLosses += lostCount;

            // The finish sequence may have cleared the field inside the loop: nothing more to do then.
            if (levelCleared) return;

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
            }

            if (stuckAny)
            {
                idleTimer = 0f;
                FollowPaddle();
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
            LoseLife();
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

            var shake = Cfg.camera;
            ShakeCamera(shake.fireballShakeAmount, shake.fireballShakeDuration, shake.fireballShakeFrequency);

            CountExplosionForFallingBlock();

            if (explosionPrefab == null) return;

            var effect = Instantiate(explosionPrefab, position, Quaternion.identity);
            effect.Play();
        }

        /// <summary>
        /// Explosive brick blast: the brick explosion effect (its own prefab copy, so the fireball look can be
        /// changed separately), the blast sound and the same camera kick as the fireball. One call per brick.
        /// </summary>
        void SpawnBrickExplosion(Vector3 position)
        {
            var sound = SoundPlayer.Current;
            if (sound != null) sound.PlayExplosion();

            var shake = Cfg.camera;
            ShakeCamera(shake.fireballShakeAmount, shake.fireballShakeDuration, shake.fireballShakeFrequency);

            var prefab = Cfg.brickExplosion.explosionPrefab;
            if (prefab == null) return;

            var effect = Instantiate(prefab, position, Quaternion.identity);
            effect.Play();
        }

        /// <summary>Dust puff where a concrete brick just took a hit: the brick looks immovable, dust sells the touch.</summary>
        void SpawnConcreteHit(Vector3 position)
        {
            var prefab = Cfg.concreteHit != null ? Cfg.concreteHit.hitPrefab : null;
            if (prefab == null) return;

            var effect = Instantiate(prefab, position, Quaternion.identity);
            effect.Play();
        }

        /// <summary>
        /// Counts a fireball explosion towards the falling block: after a random number of explosions
        /// (explosionsMin..explosionsMax) one brick shakes and drops. The threshold is rolled again after
        /// every drop and on level start.
        /// </summary>
        void CountExplosionForFallingBlock()
        {
            var settings = Cfg.fallingBlocks;
            if (settings == null || !settings.enabled) return;

            int min = Mathf.Max(1, Mathf.Min(settings.explosionsMin, settings.explosionsMax));
            int max = Mathf.Max(min, settings.explosionsMax);

            if (nextExplosionDrop <= 0) nextExplosionDrop = UnityEngine.Random.Range(min, max + 1);

            explosionDropCounter++;
            if (explosionDropCounter < nextExplosionDrop) return;

            explosionDropCounter = 0;
            nextExplosionDrop = UnityEngine.Random.Range(min, max + 1);

            DropRandomFallingBlock();
        }

        /// <summary>
        /// Picks a random brick that can fall and starts its fall. Stable and concrete bricks are never picked.
        /// A hidden invisible brick does not fall: it reveals instead and may fall another time.
        /// A dropped brick awards its points at once, even if it later reaches the paddle.
        /// </summary>
        void DropRandomFallingBlock()
        {
            if (field == null || world == null) return;

            var grid = world.Grid;
            var candidates = fallCandidates;
            candidates.Clear();

            for (int i = 0; i < grid.CellCount; i++)
            {
                if (!grid.IsAlive(i)) continue;

                var brick = field.BrickAt(i);
                if (brick == null || !brick.CanFall) continue;

                candidates.Add(i);
            }

            if (candidates.Count == 0) return;

            int index = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            var chosen = field.BrickAt(index);
            if (chosen == null) return;

            if (chosen.IsHidden)
            {
                var reveal = SoundPlayer.Current;
                if (reveal != null) reveal.PlayInvisibleReveal();
                chosen.Reveal();
                return;
            }

            // A brick with no picture cannot fall as a block: the cell stays as it is.
            if (chosen.CurrentSprite == null) return;

            int points = chosen.Points;
            var block = FallingBlock.Spawn(Cfg, field, this, chosen);

            grid.KillCell(index);
            field.NotifyDetached(index, chosen);
            chosen.Vanish();

            // Points for the dropped brick are awarded right away: they stay even if the block kills the paddle.
            if (block != null && field.score != null) field.score.Add(points);

            // The finish is not started here: this method runs inside Move's ball loop, and starting the
            // finish (units.Clear) mid-loop would break the iteration. Update checks the level right after Move.
        }

        /// <summary>Camera jolt with the numbers from the camera section of the config.</summary>
        void ShakeCamera(float amount, float duration, float frequency)
        {
            var camera = PlayfieldCamera.Current;
            if (camera != null) camera.Shake(amount, duration, frequency);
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

            if (HasStuckBalls)
            {
                // Release the balls waiting on the paddle first: the extras fan out around the first one.
                Launch();
                if (units.Count > 0)
                {
                    origin = units[0].Sim.Position;
                    baseDirection = units[0].Sim.Direction;
                }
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
                View = view,
                Stuck = true,
                StuckOffset = 0f
            });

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
            explosionDropCounter = 0;
            nextExplosionDrop = 0;
            stableAtFinish = 0;
            FallingBlock.DestroyAll();
        }

        LevelGrid BuildGrid(in FieldParams parameters)
        {
            if (field == null || field.Columns <= 0 || field.Rows <= 0)
                return new LevelGrid(1, 1, 1f, 1f, 0f, 0f, new int[1], null);

            int count = field.Columns * field.Rows;
            var hits = new int[count];
            var stable = new bool[count];
            var cometProof = new bool[count];
            var explosive = new bool[count];
            var concrete = new bool[count];

            for (int i = 0; i < count; i++)
            {
                hits[i] = field.CellHits(i);
                stable[i] = field.CellStable(i);
                cometProof[i] = field.CellCometProof(i);
                explosive[i] = field.CellExplosive(i);
                concrete[i] = field.CellConcrete(i);
            }

            return new LevelGrid(
                field.Columns, field.Rows,
                field.CellWidth, field.CellHeight,
                field.Left, field.Top,
                hits, null, stable, cometProof, null, explosive, concrete);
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

        /// <summary>
        /// Puts a single ball back on the paddle and rebuilds the level: a full restart. The simulated
        /// world is rebuilt from the field, not just reset: a won level left every cell dead, and a bare
        /// state reset would announce the same win again on the very next frame.
        /// </summary>
        public void ResetToPaddle()
        {
            world = null;
            worldLayoutVersion = int.MinValue;
            EnsureWorld();
        }
    }
}
