using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// Level briefing: the time bonus, the life bonus, the level total, the all-time total, then the star
    /// frames and the stars that drop into them.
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

        ReportStyle fallbackStyle;
        PictureHome[] frameHomes = new PictureHome[0];
        PictureHome[] starHomes = new PictureHome[0];
        Color backdropColor = Color.white;
        AudioSource audio;

        Coroutine reveal;
        LevelResult shown = new LevelResult();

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

        /// <summary>The finished level has already been added to the saved progress.</summary>
        bool careerCommitted;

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

            CaptureHomes();
        }

        void OnEnable()
        {
            if (ball != null) ball.LevelCompleted += Show;

            HideEverything();
        }

        void OnDisable()
        {
            if (ball != null) ball.LevelCompleted -= Show;

            if (reveal != null)
            {
                StopCoroutine(reveal);
                reveal = null;
            }

            waitingForPress = false;

            StopCounterSound();
            FreeBackground();
            HideEverything();
            SetHudHidden(false);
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
            careerCommitted = false;
            waitingForPress = false;

            if (reveal != null) StopCoroutine(reveal);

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
        /// The show in the order it is read, top to bottom: the time bonus, the life bonus, the level total,
        /// the all-time total, then the frames and the stars. The report then waits for a tap.
        /// </summary>
        IEnumerator Reveal(int earned)
        {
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
                PlayStarSound(k);

                yield return DropIn(slot);

                float gap = Mathf.Max(0f, S.stars.gap - S.stars.flyTime - S.stars.popTime);
                if (k < count - 1 && gap > 0f) yield return new WaitForSecondsRealtime(gap);
            }

            yield return new WaitForSecondsRealtime(0.15f);

            if (S.leave.waitForTap) yield return WaitForTap();

            CloseReport();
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
            yield return Count(activity, rhythm, 0, points, null, k => WriteClock(activity, left * (1f - k)));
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
            yield return Count(activity, rhythm, 0, points, null, k => WriteLives(activity, lives * (1f - k)));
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

            yield return Count(activity, rhythm, from, to, null);
        }

        /// <summary>All-time total: counts from the saved total up by the finished level, then saves it.</summary>
        IEnumerator CountCareerScore()
        {
            var activity = careerActivity;
            var rhythm = S.allTimeTotal;

            int earned = Mathf.Max(0, levelFinal);
            int from = preview ? 0 : ProgressStore.TotalScore;
            int to = preview ? previewCareer : from + earned;

            // A hidden row still saves the run: the progress must not depend on the report being visible.
            if (activity == null || rhythm == null || !rhythm.show)
            {
                if (!preview) CommitCareerScore();
                yield break;
            }

            yield return Count(activity, rhythm, from, to, preview ? null : (System.Action)CommitCareerScore);
        }

        /// <summary>The level is over and its score is final: only now does it go into the saved progress.</summary>
        void CommitCareerScore()
        {
            if (careerCommitted) return;

            careerCommitted = true;
            ProgressStore.AddScore(Mathf.Max(0, levelFinal));
        }

        /// <summary>
        /// One counting row: the row fades in with its strip, the counter runs from one value to the other,
        /// then the row shrinks a touch and the strip fades away. Nothing here decides where the row sits.
        /// <paramref name="onProgress"/> is told how far the counter has run, 0 to 1: the time and life rows use it
        /// to let their clock and lives run down while the points count up.
        /// </summary>
        IEnumerator Count(ReportActivity activity, ReportRowTiming rhythm, int from, int to, System.Action onCounted,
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
            while (t < fade)
            {
                t += Time.unscaledDeltaTime;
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
            while (t < countTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / countTime);

                WriteNumber(activity, rhythm, Mathf.RoundToInt(Mathf.Lerp(from, to, k)));
                if (onProgress != null) onProgress(k);
                yield return null;
            }

            WriteNumber(activity, rhythm, to);
            if (onProgress != null) onProgress(1f);
            StopCounterSound();

            if (onCounted != null) onCounted();

            float endScale = Mathf.Clamp(rhythm.endScale, 0.2f, 1f);
            float shrink = Mathf.Max(0.01f, rhythm.shrinkTime);

            // A row that keeps its size has nothing to settle into: the step is left out, not waited through.
            if (endScale < 0.999f)
            {
                t = 0f;
                while (t < shrink)
                {
                    t += Time.unscaledDeltaTime;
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
            if (pause > 0f) yield return new WaitForSecondsRealtime(pause);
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
            while (t < fade)
            {
                t += Time.unscaledDeltaTime;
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
            while (t < flyTime)
            {
                t += Time.unscaledDeltaTime;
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

            ShakeCamera(slot);

            float popTime = Mathf.Max(0.01f, S.stars.popTime);

            t = 0f;
            while (t < popTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / popTime);
                float scale = k < 0.5f
                    ? Mathf.Lerp(1f, S.stars.popScale, k * 2f)
                    : Mathf.Lerp(S.stars.popScale, 1f, (k - 0.5f) * 2f);

                rect.localScale = home.scale * scale;
                yield return null;
            }

            rect.localScale = home.scale;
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

        /// <summary>Points the finish earns for the time left on the clock: nothing once the limit is gone.</summary>
        int TimeBonusPoints()
        {
            if (S.timeBonus == null || !S.timeBonus.show) return 0;
            if (preview) return previewTime;

            return Mathf.FloorToInt(TimeLeftAtFinish()) * Mathf.Max(0, Cfg.rating.pointsPerSecondLeft);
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

            return Mathf.Clamp(shown.Lives, 0, 999) * Mathf.Max(0, Cfg.rating.pointsPerLife);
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
        }

        static void HideRow(ReportActivity activity)
        {
            if (activity != null) activity.Show(false);
        }

        /// <summary>Any tap anywhere leaves the report: no button, the whole screen counts.</summary>
        IEnumerator WaitForTap()
        {
            waitingForPress = true;

            // The tap that is already down when the report opens must not skip it.
            yield return null;

            while (true)
            {
                if (PointerPressed(out var _)) break;
                yield return null;
            }

            waitingForPress = false;

            // The report takes a breath after the tap, so the screen does not change under the finger.
            // The plate fades out over that time, so the pause reads as a transition, not as a freeze.
            float delay = Mathf.Max(0f, S.leave.tapReleaseDelay);

            if (delay > 0f && backdrop != null)
            {
                float start = backdropColor.a;
                float t = 0f;

                while (t < delay)
                {
                    t += Time.unscaledDeltaTime;

                    var tint = backdropColor;
                    tint.a = start * (1f - Mathf.Clamp01(t / delay));
                    backdrop.color = tint;

                    yield return null;
                }
            }

            if (ball != null) ball.ContinueAfterBriefing();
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

            total += RowDuration(S.timeBonus, timeActivity, TimeBonusPoints());
            total += RowDuration(S.lifeBonus, lifeActivity, LifeBonusPoints());
            total += RowDuration(S.levelTotal, levelActivity, 1);
            total += RowDuration(S.allTimeTotal, careerActivity, 1);

            float drop = Mathf.Max(0f, S.stars.flyTime) + Mathf.Max(0f, S.stars.popTime);
            float gap = Mathf.Max(0f, S.stars.gap - S.stars.flyTime - S.stars.popTime);
            int count = Mathf.Clamp(stars, 0, Mathf.Min(MaxStars, Mathf.Max(starHomes.Length, 1)));

            total += drop * count + gap * Mathf.Max(0, count - 1) + 0.15f;

            return Mathf.Max(0.01f, total);
        }

        /// <summary>How long one row keeps the show. A row that is not in the report takes no time.</summary>
        static float RowDuration(ReportRowTiming rhythm, ReportActivity activity, int points)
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

        /// <summary>Where the pointer went down this frame. Same devices the paddle reads.</summary>
        static bool PointerPressed(out Vector2 screen)
        {
            screen = Vector2.zero;

            var touch = UnityEngine.InputSystem.Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                screen = touch.primaryTouch.position.ReadValue();
                return true;
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                screen = mouse.position.ReadValue();
                return true;
            }

            return false;
        }
    }
}
