using UnityEngine;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// Settings stub: the gear button on the HUD opens a dark screen with one big continue button that
    /// closes it again. The button is its own prefab with a <see cref="PressButton"/> on it: it shows
    /// its pressed state by itself and reports the click. There are no settings inside yet — the screen
    /// only dims the game like the report does. Taps are read straight from the pointer devices, the
    /// same way the report waits for its tap: the HUD has no EventSystem.
    /// </summary>
    public class SettingsHud : MonoBehaviour
    {
        [Header("Wiring")]
        [Tooltip("Gear button on the HUD, between the clock and the lives: a tap opens the settings screen.")]
        public RectTransform gear;

        [Tooltip("Settings screen: dark plate with the back button. Hidden while closed.")]
        public GameObject panel;

        [Tooltip("Continue button on the settings screen: its click closes the screen.")]
        public PressButton backButton;

        [Tooltip("Who reports the level finish: no settings while the report is on screen. Empty = found in the scene.")]
        public ResultHud report;

        [Tooltip("Degrees per second the gear on the HUD turns. Counts on unscaled time so it keeps turning while the game is paused.")]
        public float gearSpinSpeed = 20f;

        [Header("Gear fade on level start")]
        [Range(0f, 1f)]
        [Tooltip("Alpha of the gear on the HUD right after the level starts.")]
        public float gearStartAlpha = 1f;

        [Range(0f, 1f)]
        [Tooltip("Alpha the gear fades down to and keeps for the rest of the level.")]
        public float gearIdleAlpha = 0.1f;

        [Tooltip("Time the gear takes to fade from the start alpha to the idle alpha, seconds.")]
        [Min(0f)]
        public float gearFadeSeconds = 5f;

        bool open;
        float gearAngle;
        float gearElapsed;
        float pausedTimeScale = 1f;
        Image gearImage;

        /// <summary>True while the settings screen is showing.</summary>
        public bool IsOpen => open;

        void Awake()
        {
            if (report == null) report = FindAnyObjectByType<ResultHud>();
            if (gear != null) gearImage = gear.GetComponent<Image>();

            gearElapsed = 0f;
            Close();
        }

        void OnEnable()
        {
            if (backButton != null) backButton.Clicked += Close;
        }

        void OnDisable()
        {
            if (backButton != null) backButton.Clicked -= Close;
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            SpinGear();
            FadeGear();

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

        /// <summary>Slow steady turn of the gear on the HUD. The screen behind it is dark, not the gear.</summary>
        void SpinGear()
        {
            if (gear == null) return;

            gearAngle = Mathf.Repeat(gearAngle + gearSpinSpeed * Time.unscaledDeltaTime, 360f);
            gear.localRotation = Quaternion.Euler(0f, 0f, gearAngle);
        }

        /// <summary>
        /// The gear starts the level fully visible and fades out to its idle transparency, so it reads
        /// on the first seconds and then stays out of the way.
        /// </summary>
        void FadeGear()
        {
            if (gearImage == null) return;

            gearElapsed += Time.unscaledDeltaTime;
            float t = gearFadeSeconds > 0f ? Mathf.Clamp01(gearElapsed / gearFadeSeconds) : 1f;
            float alpha = Mathf.Lerp(gearStartAlpha, gearIdleAlpha, t);

            var tint = gearImage.color;
            if (Mathf.Approximately(tint.a, alpha)) return;

            tint.a = alpha;
            gearImage.color = tint;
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

            if (panel != null) panel.SetActive(true);
        }

        /// <summary>Closes the settings screen and gives the game its time back.</summary>
        public void Close()
        {
            if (open) Time.timeScale = pausedTimeScale;
            open = false;

            var hud = LevelHud.Current;
            if (hud != null) hud.SetHidden(this, false);

            if (panel != null) panel.SetActive(false);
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
