using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// Level briefing: the buttons under the stars first, then the time bonus, the life bonus, the level total,
    /// the all-time total, then the star frames and the stars that drop into them. A button pressed while the
    /// show is still playing ends it at once: every row and star jumps to its final look.
    /// Everything the report shows is authored in the report prefab: this component never places a part,
    /// never sets a size and never creates an object. It writes numbers into the authored texts and
    /// animates from the look the prefab gave each part — fade, count, shrink, drop.
    /// What moves at which pace lives in <see cref="ReportStyle"/> on the same prefab.
    /// </summary>
    public class ResultHud : MonoBehaviour
    {
        const int MaxStars = 3;

        /// <summary>Place and look authored in the prefab: every animation is a factor on top of these.</summary>
        struct PictureHome
        {
            public RectTransform rect;
            public Vector2 position;
            public Vector3 scale;
            public Color color;
        }

        [Header("Wiring")]
        [Tooltip("Who reports the finish. Empty = found in the scene.")]
        public BallController ball;

        [Tooltip("Game parameters asset, used for the camera jolt. Empty = taken from the ball controller.")]
        public GameConfig config;

        [Tooltip("Who holds the level score. Empty = found in the scene.")]
        public ScoreTracker score;

        [Tooltip("Rhythm and behaviour of this report. Empty = the defaults of the component.")]
        public ReportStyle style;

        [Header("Parts")]
        [Tooltip("Dark plate behind the report.")]
        public Image backdrop;

        [Tooltip("Empty star slots, left to right.")]
        public Image[] frames = new Image[0];

        [Tooltip("Earned stars, left to right.")]
        public Image[] stars = new Image[0];

        [Tooltip("Time bonus row: the clock left and the points it is worth.")]
        public ReportActivity timeActivity;

        [Tooltip("Life bonus row: the lives left and the points they earn.")]
        public ReportActivity lifeActivity;

        [Tooltip("Level total row: the score of the finished level with every bonus.")]
        public ReportActivity levelActivity;

        [Tooltip("All-time total row: every point of the campaign.")]
        public ReportActivity careerActivity;

        [Header("Buttons under the stars")]
        [Tooltip("Group of the buttons under the stars: Start, Home and Restart. Hidden while the report plays.")]
        public RectTransform buttonsRoot;

        [Tooltip("Start button in the middle: leaves the report and moves on, the next level after a win and the same level after a loss.")]
        public PressButton startButton;

        [Tooltip("Home button: leaves the report and goes back to the level select.")]
        public PressButton homeButton;

        [Tooltip("Restart button: leaves the report and restarts the current level.")]
        public PressButton restartButton;

        [Tooltip("Top score button: leaves the report and opens the statistics screen.")]
        public PressButton topScoreButton;

        /// <summary>Which button leaves the report.</summary>
        enum ReportChoice
        {
            None,
            Start,
            Home,
            Restart,
            TopScore
        }

        ReportStyle fallbackStyle;
        PictureHome[] frameHomes = new PictureHome[0];
        PictureHome[] starHomes = new PictureHome[0];
        Color backdropColor = Color.white;
        Vector2 buttonsHome;
        CanvasGroup buttonsGroup;
        AudioSource audio;

        Coroutine reveal;
        LevelResult shown = new LevelResult();

        /// <summary>A button was pressed while the rows or stars were still playing: every running step jumps to its final look.</summary>
        bool skipRequested;

        ReportChoice choice = ReportChoice.None;
        bool choiceMade;

        /// <summary>Pace of the show: 1 = as authored, 4 after an impatient tap on the dark plate.</summary>
        float showSpeed = 1f;

        /// <summary>
        /// The report runs on numbers handed in by a scene test: the saved progress is neither read nor written,
        /// so a preview can show the longest number of every row without touching the real score.
        /// </summary>
        bool preview;
        int previewTime;
        int previewLife;
        int previewLevel;
        int previewCareer;

        /// <summary>Points of the finished level, kept for the all-time row.</summary>
        int levelFinal;

        /// <summary>Report has played out and waits for a tap on the screen.</summary>
        bool waitingForPress;

        bool homesCaptured;

        /// <summary>Rhythm of the report, with a safe default when the prefab has no style assigned.</summary>
        ReportStyle S
        {
            get
            {
                if (style != null) return style;

                if (fallbackStyle == null)
                {
                    // Never placed in the hierarchy: the report still plays, with the default numbers.
                    var host = new GameObject("ReportStyleDefaults");
                    host.hideFlags = HideFlags.HideAndDontSave;
                    fallbackStyle = host.AddComponent<ReportStyle>();
                }

                return fallbackStyle;
            }
        }

        GameConfig Cfg => GameConfig.Resolve(config);

        /// <summary>True while the report sits on a tap: the level must not move on by itself.</summary>
        public bool WaitsForPress => waitingForPress;

        /// <summary>True from the moment the report appears until the tap closes it: nobody may start a new one.</summary>
        public bool IsPlaying => reveal != null;

        void Awake()
        {
            if (ball == null) ball = FindAnyObjectByType<BallController>();
            if (config == null && ball != null) config = ball.config;
            if (score == null) score = FindAnyObjectByType<ScoreTracker>();
            if (buttonsRoot == null)
            {
                var child = transform.Find("Buttons");
                if (child != null) buttonsRoot = child as RectTransform;
            }

            CaptureHomes();
        }

        void OnEnable()
        {
            if (ball != null) ball.LevelCompleted += Show;
            if (startButton != null) startButton.Clicked += OnStartPressed;
            if (homeButton != null) homeButton.Clicked += OnHomePressed;
            if (restartButton != null) restartButton.Clicked += OnRestartPressed;
            if (topScoreButton != null) topScoreButton.Clicked += OnTopScorePressed;

            HideEverything();
        }

        void OnDisable()
        {
            if (ball != null) ball.LevelCompleted -= Show;
            if (startButton != null) startButton.Clicked -= OnStartPressed;
            if (homeButton != null) homeButton.Clicked -= OnHomePressed;
            if (restartButton != null) restartButton.Clicked -= OnRestartPressed;
            if (topScoreButton != null) topScoreButton.Clicked -= OnTopScorePressed;

            bool wasPlaying = reveal != null;
            if (reveal != null)
            {
                StopCoroutine(reveal);
                reveal = null;
            }

            waitingForPress = false;
            skipRequested = false;
            choice = ReportChoice.None;
            choiceMade = false;

            StopCounterSound();
            FreeBackground();
            HideEverything();
            SetHudHidden(false);

            // A report that is switched off while it shows must not leave the level waiting for it:
            // tell the ball controller the report is over, exactly like CloseReport does.
            if (wasPlaying) ReportFinished();
        }

        void OnDestroy()
        {
            // The fallback style host is created at runtime and hidden: it goes away with the report.
            if (fallbackStyle != null)
            {
                if (Application.isPlaying) Destroy(fallbackStyle.gameObject);
                else DestroyImmediate(fallbackStyle.gameObject);
            }
        }

        /// <summary>
        /// Impatient tap: a tap on the dark plate while the show is still playing speeds everything up
        /// (rows, stars, sounds) instead of skipping it. A tap on a button is left to the button.
        /// </summary>
        void Update()
        {
            if (!Application.isPlaying) return;
            if (reveal == null || choiceMade) return;

            float target = Mathf.Max(1f, S.leave.impatientSpeed);
            if (showSpeed >= target - 0.001f) return;

            if (!TapDown(out Vector2 screen)) return;
            if (ButtonUnder(screen)) return;

            showSpeed = target;
        }

        /// <summary>Screen point of a fresh press on touch or mouse, false when nothing was pressed this frame.</summary>
        static bool TapDown(out Vector2 screen)
        {
            screen = Vector2.zero;

            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                screen = touch.primaryTouch.position.ReadValue();
                return true;
            }

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                screen = mouse.position.ReadValue();
                return true;
            }

            return false;
        }

        /// <summary>True when the screen point falls on one of the buttons under the stars.</summary>
        bool ButtonUnder(Vector2 screen)
        {
            return ButtonContains(startButton, screen)
                || ButtonContains(homeButton, screen)
                || ButtonContains(restartButton, screen);
        }

        static bool ButtonContains(PressButton button, Vector2 screen)
        {
            if (button == null || !button.isActiveAndEnabled) return false;

            var rect = button.area != null ? button.area : button.transform as RectTransform;
            if (rect == null || !rect.gameObject.activeInHierarchy) return false;

            var canvas = rect.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;

            return RectTransformUtility.RectangleContainsScreenPoint(rect, screen, camera);
        }

        /// <summary>Hides the level HUD under the report, or gives it back when the report closes.</summary>
        void SetHudHidden(bool hidden)
        {
            var hud = LevelHud.Current;
            if (hud != null) hud.SetHidden(this, hidden);
        }

        /// <summary>Runs the report for a finished level.</summary>
        public void Show(int starsEarned, LevelResult result)
        {
            ShowReport(starsEarned, result, false);
        }

        /// <summary>
        /// Runs the report on numbers handed in from a scene test, not on a finished level: no progress is read,
        /// nothing is saved. Used to see how the rows hold the longest numbers of every kind.
        /// </summary>
        public void ShowPreview(int starsEarned, LevelResult result,
            int timePoints, int lifePoints, int levelTotal, int careerTotal)
        {
            previewTime = Mathf.Max(0, timePoints);
            previewLife = Mathf.Max(0, lifePoints);
            previewLevel = Mathf.Max(0, levelTotal);
            previewCareer = Mathf.Max(0, careerTotal);

            ShowReport(starsEarned, result, true);
        }

        void ShowReport(int starsEarned, LevelResult result, bool isPreview)
        {
            preview = isPreview;
            shown = result;
            waitingForPress = false;
            skipRequested = false;
            choice = ReportChoice.None;
            choiceMade = false;
            showSpeed = 1f;

            if (reveal != null) StopCoroutine(reveal);
            reveal = null;

            CaptureHomes();
            StopCounterSound();
            HideEverything();
            FocusBackground(ReportDuration(starsEarned));

            // The plate goes up first, so the report reads over a calm background. The level HUD goes
            // away with it: the score, the clock and the lives must not show through the dark plate.
            SetHudHidden(true);

            if (S.backdrop.show && backdrop != null)
            {
                backdrop.color = backdropColor;
                backdrop.gameObject.SetActive(true);
            }

            // No star slots in the prefab: the show is the rows only. Reveal copes with
            // zero stars on its own, so the rows still count and the score is still booked.
            reveal = StartCoroutine(Reveal(starsEarned));
        }

        /// <summary>
        /// The show: the buttons under the stars come first, then the time bonus, the life bonus, the level total,
        /// the all-time total, and the frames and the stars. The report then waits for a button.
        /// A button pressed while the show is playing ends it at once: every step jumps to its final look.
        /// </summary>
        IEnumerator Reveal(int earned)
        {
            if (S.leave.waitForTap) yield return ShowButtons();

            yield return CountTimeBonus();
            yield return CountLifeBonus();
            yield return CountLevelScore();
            yield return CountCareerScore();

            // Frames and stars come last: the briefing reads top to bottom, the stars close the show.
            yield return FadeFrames();

            int count = Mathf.Clamp(earned, 0, Mathf.Min(MaxStars, starHomes.Length));

            for (int k = 0; k < count; k++)
            {
                int slot = SlotOfOrder(k);

                if (skipRequested)
                {
                    ShowStarInstantly(slot);
                    continue;
                }

                PlayStarSound(k);

                yield return DropIn(slot);

                float gap = Mathf.Max(0f, S.stars.gap - S.stars.flyTime - S.stars.popTime);
                if (k < count - 1 && gap > 0f) yield return Pause(gap);
            }

            yield return Pause(0.15f);

            skipRequested = false;

            if (S.leave.waitForTap) yield return WaitForPress();

            CloseReport();
            PerformChoice();
        }

        /// <summary>Waits out a pause of the show, cut short when a button ends the report.</summary>
        IEnumerator Pause(float seconds)
        {
            float t = 0f;
            while (t < seconds && !skipRequested)
            {
                t += Time.unscaledDeltaTime * showSpeed;
                yield return null;
            }
        }

        // ------------------------------------------------------------------ buttons

        CanvasGroup ButtonsGroup
        {
            get
            {
                if (buttonsGroup == null && buttonsRoot != null)
                {
                    buttonsGroup = buttonsRoot.GetComponent<CanvasGroup>();
                    if (buttonsGroup == null) buttonsGroup = buttonsRoot.gameObject.AddComponent<CanvasGroup>();
                }

                return buttonsGroup;
            }
        }

        void OnStartPressed()
        {
            Choose(ReportChoice.Start);
        }

        void OnHomePressed()
        {
            Choose(ReportChoice.Home);
        }

        void OnRestartPressed()
        {
            Choose(ReportChoice.Restart);
        }

        void OnTopScorePressed()
        {
            Choose(ReportChoice.TopScore);
        }

        void Choose(ReportChoice pressed)
        {
            // A press during the show ends it at once: the running rows and stars jump to their final look.
            // Only the first press counts: the buttons still read the pointer while the report fades out.
            if (reveal == null || choiceMade) return;

            choice = pressed;
            choiceMade = true;
            skipRequested = true;
        }

        /// <summary>Buttons under the stars fade in and rise a touch before the rows start.</summary>
        IEnumerator ShowButtons()
        {
            if (buttonsRoot == null) yield break;

            buttonsRoot.anchoredPosition = buttonsHome + Vector2.down * Mathf.Max(0f, S.buttons.riseDistance);
            buttonsRoot.gameObject.SetActive(true);
            ApplyButtons(0f, 0f);

            float fade = Mathf.Max(0f, S.buttons.fadeTime);
            float rise = Mathf.Max(0f, S.buttons.riseTime);
            float duration = Mathf.Max(fade, rise);

            if (duration <= 0f)
            {
                ApplyButtons(1f, 1f);
                yield break;
            }

            float t = 0f;
            while (t < duration && !skipRequested)
            {
                t += Time.unscaledDeltaTime * showSpeed;
                ApplyButtons(fade > 0f ? Mathf.Clamp01(t / fade) : 1f, rise > 0f ? Mathf.Clamp01(t / rise) : 1f);
                yield return null;
            }

            ApplyButtons(1f, 1f);
        }

        /// <summary>Buttons in place: <paramref name="fade"/> is the transparency, <paramref name="rise"/> how far they have risen.</summary>
        void ApplyButtons(float fade, float rise)
        {
            var group = ButtonsGroup;
            if (group != null) group.alpha = Mathf.Clamp01(fade);

            if (buttonsRoot == null) return;

            float k = Mathf.Clamp01(rise);
            float eased = 1f - (1f - k) * (1f - k);
            float distance = Mathf.Max(0f, S.buttons.riseDistance);

            buttonsRoot.anchoredPosition = buttonsHome + Vector2.down * (distance * (1f - eased));
        }

        /// <summary>Waits for a button under the stars, then gives the press a breath before the report leaves.</summary>
        IEnumerator WaitForPress()
        {
            // A button pressed while the show was still playing has already chosen where to go.
            if (!choiceMade)
            {
                waitingForPress = true;

                while (!choiceMade) yield return null;

                waitingForPress = false;
            }

            // The report takes a breath after the press, so the screen does not change under the finger.
            // The plate and the buttons fade out over that time, so the pause reads as a transition, not as a freeze.
            float delay = Mathf.Max(0f, S.leave.tapReleaseDelay);
            if (delay <= 0f) yield break;

            float startBackdrop = backdrop != null ? backdropColor.a : 0f;
            float startButtons = ButtonsGroup != null ? ButtonsGroup.alpha : 0f;
            float t = 0f;

            while (t < delay)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / delay);

                if (backdrop != null)
                {
                    var tint = backdropColor;
                    tint.a = startBackdrop * (1f - k);
                    backdrop.color = tint;
                }

                if (ButtonsGroup != null) ButtonsGroup.alpha = startButtons * (1f - k);

                yield return null;
            }
        }

        /// <summary>Where the pressed button takes the game: Start moves on, Home opens the level select, Restart reloads the level, Top Score opens the statistics.</summary>
        void PerformChoice()
        {
            switch (choice)
            {
                case ReportChoice.Start:
                    // The ball chooses: the next level after a win, the same one after a loss.
                    if (ball != null) ball.ContinueAfterBriefing();
                    break;

                case ReportChoice.Home:
                    UnityEngine.SceneManagement.SceneManager.LoadScene(Campaign.LevelSelectScene);
                    break;

                case ReportChoice.Restart:
                    var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

                    if (scene.buildIndex >= 0) UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
                    else UnityEngine.SceneManagement.SceneManager.LoadScene(scene.name);
                    break;

                case ReportChoice.TopScore:
                    UnityEngine.SceneManagement.SceneManager.LoadScene(Campaign.TopScoresScene);
                    break;
            }
        }

        /// <summary>Takes the report off the screen; the level is free to move on.</summary>
        void CloseReport()
        {
            HideEverything();
            FreeBackground();
            SetHudHidden(false);

            reveal = null;
            ReportFinished();
        }

        // ------------------------------------------------------------------ rows

        /// <summary>Time bonus row: the clock left at the finish runs down to zero while the points it is worth count up.</summary>
        IEnumerator CountTimeBonus()
        {
            var activity = timeActivity;
            var rhythm = S.timeBonus;

            if (activity == null || rhythm == null || !rhythm.show) yield break;

            int points = TimeBonusPoints();
            float left = TimeLeftAtFinish();

            // The clock states the time left and gives it away as the counter earns: every step the clock
            // runs down to zero while the points of that time count up.
            yield return Count(activity, rhythm, 0, points, k => WriteClock(activity, left * (1f - k)));
        }

        /// <summary>Writes the clock of the time row: the time left runs down to zero while the points count up.</summary>
        void WriteClock(ReportActivity activity, float seconds)
        {
            if (activity == null || activity.value == null) return;

            activity.value.text = ClockText(seconds);
        }

        /// <summary>Life bonus row: the lives left run down to zero while the points they earn count up.</summary>
        IEnumerator CountLifeBonus()
        {
            var activity = lifeActivity;
            var rhythm = S.lifeBonus;

            if (activity == null || rhythm == null || !rhythm.show) yield break;

            int lives = Mathf.Clamp(shown.Lives, 0, 999);
            int points = LifeBonusPoints();

            // Every life given away turns into its points: the lives run down to zero as the counter earns.
            yield return Count(activity, rhythm, 0, points, k => WriteLives(activity, lives * (1f - k)));
        }

        /// <summary>Writes the lives of the life row: the lives left run down to zero while the points count up.</summary>
        void WriteLives(ReportActivity activity, float lives)
        {
            if (activity == null || activity.value == null) return;

            activity.value.text = Mathf.RoundToInt(Mathf.Max(0f, lives)).ToString();
        }

        /// <summary>Level total: counts from the score earned in play up to the score with every bonus.</summary>
        IEnumerator CountLevelScore()
        {
            var activity = levelActivity;
            var rhythm = S.levelTotal;

            int from = preview ? 0 : Mathf.Max(0, shown.Score);
            int bonus = LifeBonusPoints() + TimeBonusPoints();
            int to = preview ? previewLevel : from + bonus;

            // The all-time row counts the same value up, so both rows read as one story.
            levelFinal = to;

            // A bonus is a finished result, so no pickup multiplier is applied to it.
            // Booked even when the row is hidden: a hidden row must not drop the points of the run.
            if (!preview && bonus > 0 && score != null) score.AddReport(bonus);

            if (activity == null || rhythm == null || !rhythm.show) yield break;

            yield return Count(activity, rhythm, from, to);
        }

        /// <summary>
        /// All-time total: counts from the saved total one run below up to the saved total. The run is
        /// already booked into the saved progress by the finish (BallController.ShowBriefing), so this
        /// row only shows it.
        /// </summary>
        IEnumerator CountCareerScore()
        {
            var activity = careerActivity;
            var rhythm = S.allTimeTotal;

            int earned = Mathf.Max(0, levelFinal);
            int to = preview ? previewCareer : ProgressStore.TotalScore;
            int from = preview ? 0 : Mathf.Max(0, to - earned);

            // A hidden row still shows nothing, the run is saved either way.
            if (activity == null || rhythm == null || !rhythm.show) yield break;

            yield return Count(activity, rhythm, from, to);
        }

        /// <summary>
        /// One counting row: the row fades in with its strip, the counter runs from one value to the other,
        /// then the row shrinks a touch and the strip fades away. Nothing here decides where the row sits.
        /// <paramref name="onProgress"/> is told how far the counter has run, 0 to 1: the time and life rows use it
        /// to let their clock and lives run down while the points count up.
        /// </summary>
        IEnumerator Count(ReportActivity activity, ReportRowTiming rhythm, int from, int to,
            System.Action<float> onProgress = null)
        {
            activity.Show(true);
            activity.ResetRow();
            WriteNumber(activity, rhythm, from);
            if (onProgress != null) onProgress(0f);

            bool strip = S.bar.show;
            float unfold = Mathf.Max(0.01f, S.bar.unfoldTime);
            float fade = Mathf.Max(0.01f, rhythm.fadeTime);

            float t = 0f;
            while (t < fade && !skipRequested)
            {
                t += Time.unscaledDeltaTime * showSpeed;
                float k = Mathf.Clamp01(t / fade);

                activity.SetAlpha(k);
                if (strip) activity.SetBar(Mathf.Clamp01(t / unfold), 1f);

                yield return null;
            }

            activity.SetAlpha(1f);
            if (strip) activity.SetBar(1f, 1f);

            // The tick belongs to the digits: a row that earns nothing stays silent.
            if (to > from) StartCounterSound();

            float countTime = Mathf.Max(0.01f, rhythm.countTime);

            t = 0f;
            while (t < countTime && !skipRequested)
            {
                t += Time.unscaledDeltaTime * showSpeed;
                float k = Mathf.Clamp01(t / countTime);

                WriteNumber(activity, rhythm, Mathf.RoundToInt(Mathf.Lerp(from, to, k)));
                if (onProgress != null) onProgress(k);
                yield return null;
            }

            WriteNumber(activity, rhythm, to);
            if (onProgress != null) onProgress(1f);
            StopCounterSound();

            float endScale = Mathf.Clamp(rhythm.endScale, 0.2f, 1f);
            float shrink = Mathf.Max(0.01f, rhythm.shrinkTime);

            // A row that keeps its size has nothing to settle into: the step is left out, not waited through.
            if (endScale < 0.999f)
            {
                t = 0f;
                while (t < shrink && !skipRequested)
                {
                    t += Time.unscaledDeltaTime * showSpeed;
                    float k = Mathf.Clamp01(t / shrink);
                    float eased = 1f - (1f - k) * (1f - k);

                    activity.SetSettle(Mathf.Lerp(1f, endScale, eased));

                    // The strip stays on for the whole briefing: it marks the row and keeps marking it.
                    if (strip) activity.SetBar(1f, 1f);

                    yield return null;
                }

                activity.SetSettle(endScale);
                if (strip) activity.SetBar(1f, 1f);
            }

            float pause = Mathf.Max(0f, rhythm.pause);
            if (pause > 0f) yield return Pause(pause);
        }

        /// <summary>
        /// Writes a number into the counter of the row: the small counter for the bonuses, the big number
        /// for the totals. A label that belongs to the prefab is left alone; the clock of the time row and the
        /// lives of the life row are written by <see cref="WriteClock"/> and <see cref="WriteLives"/>.
        /// </summary>
        static void WriteNumber(ReportActivity activity, ReportRowTiming rhythm, int value)
        {
            if (activity == null) return;

            var big = activity.total != null ? activity.total : activity.points;
            if (big == null) return;

            var formatted = rhythm as ReportLevelRow;
            big.text = formatted != null
                ? SafeFormat.Format(formatted.format, "{0}", value)
                : value.ToString();
        }

        // ------------------------------------------------------------------ stars

        /// <summary>The empty slots appear together, then the stars drop in one by one.</summary>
        IEnumerator FadeFrames()
        {
            if (frameHomes.Length == 0) yield break;

            float startScale = Mathf.Max(0.01f, S.stars.frameStartScale);
            float fade = Mathf.Max(0.01f, S.stars.frameFadeTime);

            for (int i = 0; i < frameHomes.Length; i++)
            {
                var home = frameHomes[i];
                if (home.rect == null) continue;

                home.rect.gameObject.SetActive(true);
                home.rect.localScale = home.scale * startScale;
                SetAlpha(home.rect.GetComponent<Image>(), home.color, 0f);
            }

            float t = 0f;
            while (t < fade && !skipRequested)
            {
                t += Time.unscaledDeltaTime * showSpeed;
                float k = Mathf.Clamp01(t / fade);

                for (int i = 0; i < frameHomes.Length; i++)
                {
                    var home = frameHomes[i];
                    if (home.rect == null) continue;

                    home.rect.localScale = home.scale * Mathf.Lerp(startScale, 1f, k);
                    SetAlpha(home.rect.GetComponent<Image>(), home.color, k);
                }

                yield return null;
            }

            for (int i = 0; i < frameHomes.Length; i++)
            {
                var home = frameHomes[i];
                if (home.rect == null) continue;

                home.rect.localScale = home.scale;
                SetAlpha(home.rect.GetComponent<Image>(), home.color, 1f);
            }
        }

        /// <summary>Drop-in and spring of a single star onto its own place.</summary>
        IEnumerator DropIn(int slot)
        {
            if (slot < 0 || slot >= starHomes.Length) yield break;

            var home = starHomes[slot];
            if (home.rect == null) yield break;

            var icon = home.rect.GetComponent<Image>();
            var rect = home.rect;

            rect.gameObject.SetActive(true);

            Vector2 from = home.position + S.stars.flyFrom;
            float startScale = Mathf.Max(0.01f, S.stars.startScale);
            float flyTime = Mathf.Max(0.01f, S.stars.flyTime);

            float t = 0f;
            while (t < flyTime && !skipRequested)
            {
                t += Time.unscaledDeltaTime * showSpeed;
                float k = Mathf.Clamp01(t / flyTime);
                float eased = 1f - (1f - k) * (1f - k);

                rect.anchoredPosition = Vector2.Lerp(from, home.position, eased);
                rect.localScale = home.scale * Mathf.Lerp(startScale, 1f, eased);
                SetAlpha(icon, home.color, eased);

                yield return null;
            }

            rect.anchoredPosition = home.position;
            rect.localScale = home.scale;
            SetAlpha(icon, home.color, 1f);

            if (!skipRequested) ShakeCamera(slot);

            float popTime = Mathf.Max(0.01f, S.stars.popTime);

            t = 0f;
            while (t < popTime && !skipRequested)
            {
                t += Time.unscaledDeltaTime * showSpeed;
                float k = Mathf.Clamp01(t / popTime);
                float scale = k < 0.5f
                    ? Mathf.Lerp(1f, S.stars.popScale, k * 2f)
                    : Mathf.Lerp(S.stars.popScale, 1f, (k - 0.5f) * 2f);

                rect.localScale = home.scale * scale;
                yield return null;
            }

            rect.localScale = home.scale;
        }

        /// <summary>Places a star straight into its slot: the impatient skip shows every earned star at once.</summary>
        void ShowStarInstantly(int slot)
        {
            if (slot < 0 || slot >= starHomes.Length) return;

            var home = starHomes[slot];
            if (home.rect == null) return;

            home.rect.gameObject.SetActive(true);
            home.rect.anchoredPosition = home.position;
            home.rect.localScale = home.scale;
            SetAlpha(home.rect.GetComponent<Image>(), home.color, 1f);
        }

        /// <summary>Which slot the next star lands on: sides first, the middle one last.</summary>
        int SlotOfOrder(int orderIndex)
        {
            var order = S.stars.order;
            if (order == null || order.Length == 0) return Mathf.Clamp(orderIndex, 0, MaxStars - 1);

            return Mathf.Clamp(order[Mathf.Clamp(orderIndex, 0, order.Length - 1)], 0, MaxStars - 1);
        }

        /// <summary>Camera kick when a star lands. The middle slot hits the hardest.</summary>
        void ShakeCamera(int index)
        {
            if (!S.stars.shakeOnStar) return;

            var view = PlayfieldCamera.Current;
            if (view == null) return;

            float scale = S.stars.shakeScale != null && S.stars.shakeScale.Length > 0
                ? S.stars.shakeScale[Mathf.Clamp(index, 0, S.stars.shakeScale.Length - 1)]
                : 1f;

            // The same jolt the camera gets when a debuff is caught.
            var camera = Cfg.camera;
            view.Shake(camera.debuffShakeAmount * scale, camera.debuffShakeDuration, camera.debuffShakeFrequency);
        }

        void PlayStarSound(int index)
        {
            // The report has its own source, so the settings switch must be checked here: the SoundPlayer mute does not reach it.
            if (!SoundPlayer.SoundEnabled) return;

            var sounds = S.stars.sounds;
            if (sounds == null || sounds.Length == 0) return;

            // A single clip plays for every star; several clips play in turn.
            var clip = sounds[index % sounds.Length];
            if (clip == null) return;

            if (audio == null)
            {
                audio = gameObject.AddComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.spatialBlend = 0f;
            }

            audio.PlayOneShot(clip, S.stars.volume);
        }

        // ------------------------------------------------------------------ points

        /// <summary>Points the finish earns for the time left on the clock: nothing once the limit is gone.
        /// The row switch only hides the row; whether the row is drawn never changes the points. The same
        /// number is booked into the saved progress by the finish, so the row never depends on a prefab link.</summary>
        int TimeBonusPoints()
        {
            if (preview) return previewTime;

            return LevelRating.TimeBonus(TimeLeftAtFinish(), Cfg.rating.pointsPerSecondLeft);
        }

        /// <summary>Seconds the clock had left when the level finished.</summary>
        float TimeLeftAtFinish()
        {
            // The limit grows in play with the Extra time pickup, so the bonus counts from the grown limit.
            float limit = ball != null ? ball.LevelTimeLimit : Mathf.Max(0f, Cfg.rating.levelTimeSeconds);
            return Mathf.Clamp(limit - Mathf.Max(0f, shown.Time), 0f, limit);
        }

        /// <summary>Time left, formatted the same way as the HUD clock.</summary>
        string ClockText(float seconds)
        {
            int total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            string format = S.timeBonus != null ? S.timeBonus.clockFormat : null;

            return SafeFormat.Format(format, "{0}:{1:00}", total / 60, total % 60);
        }

        /// <summary>Points the life row earns: every life left is worth a fixed amount.</summary>
        int LifeBonusPoints()
        {
            if (preview) return previewLife;

            return LevelRating.LifeBonus(shown.Lives, Cfg.rating.pointsPerLife);
        }

        // ------------------------------------------------------------------ authored state

        /// <summary>
        /// Reads the place and the look every animated part got in the prefab. Done once, before the first
        /// frame of the report, so each animation starts from the authored values instead of guessing them.
        /// </summary>
        void CaptureHomes()
        {
            if (homesCaptured) return;
            homesCaptured = true;

            frameHomes = Capture(frames);
            starHomes = Capture(stars);

            if (backdrop != null) backdropColor = backdrop.color;
            if (buttonsRoot != null) buttonsHome = buttonsRoot.anchoredPosition;
        }

        static PictureHome[] Capture(Image[] pictures)
        {
            if (pictures == null || pictures.Length == 0) return new PictureHome[0];

            var homes = new PictureHome[pictures.Length];
            for (int i = 0; i < pictures.Length; i++)
            {
                var picture = pictures[i];
                if (picture == null) continue;

                homes[i] = new PictureHome
                {
                    rect = picture.rectTransform,
                    position = picture.rectTransform.anchoredPosition,
                    scale = picture.rectTransform.localScale,
                    color = picture.color
                };
            }

            return homes;
        }

        /// <summary>Puts every animated picture back where the prefab has it, invisible.</summary>
        void RestoreHomes(PictureHome[] homes, bool hide)
        {
            if (homes == null) return;

            for (int i = 0; i < homes.Length; i++)
            {
                var home = homes[i];
                if (home.rect == null) continue;

                home.rect.anchoredPosition = home.position;
                home.rect.localScale = home.scale;
                SetAlpha(home.rect.GetComponent<Image>(), home.color, hide ? 0f : 1f);

                if (hide) home.rect.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ show and hide

        void HideEverything()
        {
            RestoreHomes(frameHomes, true);
            RestoreHomes(starHomes, true);

            HideRow(timeActivity);
            HideRow(lifeActivity);
            HideRow(levelActivity);
            HideRow(careerActivity);

            if (backdrop != null) backdrop.gameObject.SetActive(false);

            if (buttonsRoot != null)
            {
                var group = ButtonsGroup;
                if (group != null) group.alpha = 0f;

                buttonsRoot.anchoredPosition = buttonsHome;
                buttonsRoot.gameObject.SetActive(false);
            }
        }

        static void HideRow(ReportActivity activity)
        {
            if (activity != null) activity.Show(false);
        }

        /// <summary>The report has played out: only now may the level start its result countdown.</summary>
        void ReportFinished()
        {
            if (ball != null) ball.ReportBriefingFinished();
        }

        void SetAlpha(Graphic graphic, Color authored, float factor)
        {
            if (graphic == null) return;

            var tint = authored;
            tint.a = authored.a * Mathf.Clamp01(factor);
            graphic.color = tint;
        }

        // ------------------------------------------------------------------ side effects

        /// <summary>Pushes the background away for the report: the planets grow, the nebula shrinks.</summary>
        void FocusBackground(float duration)
        {
            var focus = BackgroundFocus.Current;

            // The report owns the effect, so the driver appears even in a scene that was never set up for it.
            if (focus == null) focus = gameObject.AddComponent<BackgroundFocus>();

            focus.Focus(duration);
        }

        /// <summary>Puts the background back: the report animations are over.</summary>
        void FreeBackground()
        {
            var focus = BackgroundFocus.Current;
            if (focus != null) focus.Release();
        }

        /// <summary>
        /// Length of the report as it is set up right now. The background zoom is stretched over exactly
        /// this time, so it lands when the show ends.
        /// </summary>
        float ReportDuration(int stars)
        {
            float total = Mathf.Max(0f, S.stars.frameFadeTime);

            if (S.leave.waitForTap) total += Mathf.Max(Mathf.Max(0f, S.buttons.fadeTime), Mathf.Max(0f, S.buttons.riseTime));

            total += RowDuration(S.timeBonus, timeActivity);
            total += RowDuration(S.lifeBonus, lifeActivity);
            total += RowDuration(S.levelTotal, levelActivity);
            total += RowDuration(S.allTimeTotal, careerActivity);

            float drop = Mathf.Max(0f, S.stars.flyTime) + Mathf.Max(0f, S.stars.popTime);
            float gap = Mathf.Max(0f, S.stars.gap - S.stars.flyTime - S.stars.popTime);
            int count = Mathf.Clamp(stars, 0, Mathf.Min(MaxStars, Mathf.Max(starHomes.Length, 1)));

            total += drop * count + gap * Mathf.Max(0, count - 1) + 0.15f;

            return Mathf.Max(0.01f, total);
        }

        /// <summary>How long one row keeps the show. A row that is not in the report takes no time.</summary>
        static float RowDuration(ReportRowTiming rhythm, ReportActivity activity)
        {
            if (rhythm == null || activity == null || !rhythm.show) return 0f;

            // A row that keeps its size spends no time on the shrink step, exactly like Count.
            float shrink = rhythm.endScale < 0.999f ? Mathf.Max(0f, rhythm.shrinkTime) : 0f;

            return Mathf.Max(0f, rhythm.fadeTime) + Mathf.Max(0f, rhythm.countTime)
                + shrink + Mathf.Max(0f, rhythm.pause);
        }

        void StartCounterSound()
        {
            var player = SoundPlayer.Current;
            if (player != null) player.PlayCounterLoop();
        }

        void StopCounterSound()
        {
            var player = SoundPlayer.Current;
            if (player != null) player.StopCounterLoop();
        }
    }
}
