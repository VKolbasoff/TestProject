using UnityEngine;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// The gear button in the top right corner of the HUD opens the settings screen: a dark plate with
    /// the continue button in the center and four round buttons evenly spread around it on a circle:
    /// home at the top, music on the left, sound on the right and level restart at the bottom. The gear keeps
    /// turning and slowly cross-fades into a pause icon on top of it (and back), so one button reads as
    /// both settings and pause while its click still only opens the screen. Taps are read straight from
    /// the pointer devices, the same way the report waits for its tap: the HUD has no EventSystem.
    /// </summary>
    public class SettingsHud : MonoBehaviour
    {
        [Header("Wiring")]
        [Tooltip("Gear button in the top right corner of the HUD: a tap opens the settings screen.")]
        public RectTransform gear;

        [Tooltip("Settings screen: dark plate with the back button. Hidden while closed.")]
        public GameObject panel;

        [Tooltip("Continue button on the settings screen: its click closes the screen.")]
        public PressButton backButton;

        [Tooltip("Home button on the settings screen: its click closes the screen and returns to the level select.")]
        public PressButton homeButton;

        [Tooltip("Restart button on the settings screen: its click closes the screen and reloads the current level.")]
        public PressButton restartButton;

        [Tooltip("Top score button on the settings screen: its click closes the screen and opens the statistics.")]
        public PressButton topScoreButton;

        [Tooltip("Music on/off button under the continue button. Its state is saved in the progress file.")]
        public ToggleButton musicToggle;

        [Tooltip("Sound effects on/off button under the continue button. Its state is saved in the progress file.")]
        public ToggleButton soundToggle;

        [Tooltip("Paddle with its bars and guns: hidden while the settings screen covers the level.")]
        public GameObject paddle;

        [Tooltip("Ball with its view and effects: hidden while the settings screen covers the level.")]
        public GameObject ball;

        [Tooltip("Who reports the level finish: no settings while the report is on screen. Empty = found in the scene.")]
        public ResultHud report;

        [Tooltip("Degrees per second the gear on the HUD turns. Counts on unscaled time so it keeps turning while the game is paused.")]
        public float gearSpinSpeed = 20f;

        [Header("Gear and pause icon")]
        [Tooltip("Pause icon drawn on top of the gear: the button slowly cross-fades between the gear and the pause, so it reads as both settings and pause. Empty = a child named Pause is used.")]
        public Image pause;

        [Tooltip("Seconds one swap takes: the gear fades out while the pause fades in, and back again.")]
        [Min(0.01f)]
        public float iconSwapSeconds = 3.33f;

        [Tooltip("Seconds each icon stays fully visible before the next swap, seconds.")]
        [Min(0f)]
        public float iconHoldSeconds = 5f;

        [Tooltip("Seconds of one swap where both icons fade at the same time through their transparency. The outgoing one fades out first and the incoming one fades in on the tail, so they only meet while both are nearly transparent. 0 = no overlap, equal to the swap time = plain full cross-fade.")]
        [Min(0f)]
        public float iconSwapOverlapSeconds = 0.5f;

        bool open;
        float gearAngle;
        float iconElapsed;
        float pausedTimeScale = 1f;
        Image gearImage;
        Image pauseImage;
        bool paddleWasActive;
        bool ballWasActive;

        static SettingsHud active;

        /// <summary>Settings screen in the scene, or null when the scene has none. Gameplay input asks
        /// here so a tap on the gear or on the open screen goes to the interface only.</summary>
        public static SettingsHud Active => active;

        /// <summary>True while the settings screen is showing.</summary>
        public bool IsOpen => open;

        void Awake()
        {
            active = this;
            if (report == null) report = FindAnyObjectByType<ResultHud>();
            if (gear != null) gearImage = gear.GetComponent<Image>();

            if (pause == null && gear != null)
            {
                var child = gear.Find("Pause");
                if (child != null) pause = child.GetComponent<Image>();
            }
            pauseImage = pause;

            iconElapsed = 0f;
            Close();
        }

        void OnEnable()
        {
            active = this;
            if (backButton != null) backButton.Clicked += Close;
            if (homeButton != null) homeButton.Clicked += GoToLevelSelect;
            if (restartButton != null) restartButton.Clicked += RestartLevel;
            if (topScoreButton != null) topScoreButton.Clicked += GoToTopScores;
            if (musicToggle != null) musicToggle.Changed += OnMusicChanged;
            if (soundToggle != null) soundToggle.Changed += OnSoundChanged;
        }

        void OnDisable()
        {
            // A screen that goes away with its panel open must not leave the game paused or the level HUD
            // hidden: Time.timeScale is static and survives the scene load.
            Close();
            if (active == this) active = null;

            if (backButton != null) backButton.Clicked -= Close;
            if (homeButton != null) homeButton.Clicked -= GoToLevelSelect;
            if (restartButton != null) restartButton.Clicked -= RestartLevel;
            if (topScoreButton != null) topScoreButton.Clicked -= GoToTopScores;
            if (musicToggle != null) musicToggle.Changed -= OnMusicChanged;
            if (soundToggle != null) soundToggle.Changed -= OnSoundChanged;
        }

        void OnDestroy()
        {
            if (active == this) active = null;
        }

        /// <summary>
        /// True while a pointer at the screen point belongs to the settings screen: it is open, or the
        /// point lands on the gear that opens it. Gameplay input (ball launch, paddle) must ignore such taps.
        /// </summary>
        public bool BlocksPointer(Vector2 screen)
        {
            if (open) return true;
            return gear != null && Contains(gear, screen);
        }

        // Runs after all Awake calls, so the saved switches are applied once every button and the sound player exist.
        void Start()
        {
            if (musicToggle != null) musicToggle.Set(ProgressStore.MusicOn);
            if (soundToggle != null) soundToggle.Set(ProgressStore.SoundOn);
            SoundPlayer.SoundEnabled = ProgressStore.SoundOn;
            MusicPlayer.MusicEnabled = ProgressStore.MusicOn;
        }

        void OnMusicChanged(bool on)
        {
            ProgressStore.SetMusicOn(on);
            MusicPlayer.MusicEnabled = on;
        }

        void OnSoundChanged(bool on)
        {
            ProgressStore.SetSoundOn(on);
            SoundPlayer.SoundEnabled = on;
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            SpinGear();
            AnimateIcon();

            // The report owns the screen while it runs: its tap must not open the settings.
            if (report != null && (report.IsPlaying || report.WaitsForPress))
            {
                if (open) Close();
                return;
            }

            // The continue button on the open screen reads its own presses and reports the click.
            if (!open && PointerPressed(out var screen) && Contains(gear, screen))
            {
                Show();
            }
        }

        /// <summary>
        /// Slow steady turn of the gear on the HUD. The gear carries the pause as a child, so the pause
        /// is turned back by the same angle and stays upright while the gear keeps spinning under it.
        /// </summary>
        void SpinGear()
        {
            if (gear == null) return;

            gearAngle = Mathf.Repeat(gearAngle + gearSpinSpeed * Time.unscaledDeltaTime, 360f);
            gear.localRotation = Quaternion.Euler(0f, 0f, gearAngle);

            if (pauseImage != null)
                pauseImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -gearAngle);
        }

        /// <summary>
        /// The button swaps the gear and the pause through their transparency: the icon in place fades
        /// out first, the next one fades in after it, so the two only overlap while both are nearly
        /// transparent. Both rest for the hold time between the swaps. Starts on the gear and loops for
        /// as long as the level runs.
        /// </summary>
        void AnimateIcon()
        {
            if (gearImage == null) return;

            if (pauseImage == null)
            {
                SetAlpha(gearImage, 1f);
                return;
            }

            float swap = Mathf.Max(0.01f, iconSwapSeconds);
            float hold = Mathf.Max(0f, iconHoldSeconds);
            float cycle = 2f * (swap + hold);

            iconElapsed = Mathf.Repeat(iconElapsed + Time.unscaledDeltaTime, cycle);

            float gearAlpha;
            float pauseAlpha;

            if (iconElapsed < hold)
            {
                gearAlpha = 1f;
                pauseAlpha = 0f;
            }
            else if (iconElapsed < hold + swap)
            {
                // Gear -> pause: 0 = swap start, 1 = swap end.
                float p = (iconElapsed - hold) / swap;
                gearAlpha = FadeOut(p);
                pauseAlpha = FadeIn(p);
            }
            else if (iconElapsed < 2f * hold + swap)
            {
                gearAlpha = 0f;
                pauseAlpha = 1f;
            }
            else
            {
                // Pause -> gear.
                float p = (iconElapsed - 2f * hold - swap) / swap;
                pauseAlpha = FadeOut(p);
                gearAlpha = FadeIn(p);
            }

            SetAlpha(gearImage, gearAlpha);
            SetAlpha(pauseImage, pauseAlpha);
        }

        /// <summary>Share of one swap both icons fade in and out at the same time: the overlap time divided by the swap time, capped by the swap itself.</summary>
        float SwapSpan
        {
            get
            {
                float swap = Mathf.Max(0.01f, iconSwapSeconds);
                float share = Mathf.Clamp01(Mathf.Max(0f, iconSwapOverlapSeconds) / swap);
                return (1f + share) * 0.5f;
            }
        }

        /// <summary>Alpha of the icon that is leaving: full at the start of the swap, gone by the end of its share.</summary>
        float FadeOut(float p)
        {
            return 1f - Ease(p / SwapSpan);
        }

        /// <summary>Alpha of the icon that is coming in: starts on the tail of the swap, full at its end.</summary>
        float FadeIn(float p)
        {
            float span = SwapSpan;
            return Ease((p - (1f - span)) / span);
        }

        /// <summary>Smooth start and end of the fade, so the swap does not read as a linear blink.</summary>
        static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static void SetAlpha(Image image, float alpha)
        {
            var tint = image.color;
            if (Mathf.Approximately(tint.a, alpha)) return;

            tint.a = alpha;
            image.color = tint;
        }

        /// <summary>Opens the settings screen and pauses the game under it.</summary>
        public void Show()
        {
            if (open) return;

            open = true;
            pausedTimeScale = Time.timeScale;
            Time.timeScale = 0f;

            // The screen owns the plate: the level HUD under it is not drawn while it is open.
            var hud = LevelHud.Current;
            if (hud != null) hud.SetHidden(this, true);
            HidePlayer();

            if (panel != null) panel.SetActive(true);
        }

        /// <summary>Closes the settings screen and gives the game its time back.</summary>
        public void Close()
        {
            if (open) Time.timeScale = pausedTimeScale;
            open = false;

            var hud = LevelHud.Current;
            if (hud != null) hud.SetHidden(this, false);
            RestorePlayer();

            if (panel != null) panel.SetActive(false);
        }

        /// <summary>Home: closes the settings screen and goes back to the block select.</summary>
        public void GoToLevelSelect()
        {
            Close();
            UnityEngine.SceneManagement.SceneManager.LoadScene(Campaign.LevelSelectScene);
        }

        /// <summary>Top score: closes the settings screen and opens the statistics screen.</summary>
        public void GoToTopScores()
        {
            Close();
            UnityEngine.SceneManagement.SceneManager.LoadScene(Campaign.TopScoresScene);
        }

        /// <summary>Restart: closes the settings screen and reloads the current level from scratch.</summary>
        public void RestartLevel()
        {
            Close();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }

        /// <summary>Paddle and ball sit on the play field, not on the HUD, so they would show through the dark plate.</summary>
        void HidePlayer()
        {
            if (paddle != null)
            {
                paddleWasActive = paddle.activeSelf;
                if (paddleWasActive) paddle.SetActive(false);
            }

            if (ball != null)
            {
                ballWasActive = ball.activeSelf;
                if (ballWasActive) ball.SetActive(false);
            }
        }

        /// <summary>Brings paddle and ball back only if they were on before the screen opened.</summary>
        void RestorePlayer()
        {
            if (paddle != null && paddleWasActive) paddle.SetActive(true);
            if (ball != null && ballWasActive) ball.SetActive(true);

            paddleWasActive = false;
            ballWasActive = false;
        }

        /// <summary>True when the screen point is inside the rect drawn on the canvas.</summary>
        bool Contains(RectTransform target, Vector2 screen)
        {
            if (target == null || !target.gameObject.activeInHierarchy) return false;

            var canvas = target.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;

            return RectTransformUtility.RectangleContainsScreenPoint(target, screen, camera);
        }

        /// <summary>Where the pointer went down this frame. Same devices the paddle and the report read.</summary>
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
