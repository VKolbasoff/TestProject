using TMPro;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Level countdown in the middle of the top edge. The time itself is GameConfig.rating.levelTimeSeconds
    /// and the clock starts with the first launch of the ball, so the countdown reads the full time while
    /// the player is still getting ready. Running out changes nothing in play: the level keeps going,
    /// it just earns no time bonus and BallController plays the time-off sound once. The look comes
    /// from GameConfig.clock and stays live in the inspector.
    /// </summary>
    [ExecuteAlways]
    public class TimeHud : MonoBehaviour
    {
        /// <summary>Name of the clock text: an earlier preview or Play session may have left one in the scene.</summary>
        const string ClockName = "TimeClock";

        [Tooltip("Game parameters asset. When empty, default values are used.")]
        public GameConfig config;

        [Tooltip("Who holds the level clock. Empty = found in the scene.")]
        public BallController ball;

        [Tooltip("Clock text. Empty = one is created on the HUD canvas at runtime.")]
        public TMP_Text label;

        TMP_Text createdLabel;
        string shownText;
        int shownSeconds = int.MinValue;

        // Last visibility the clock itself asked of its label: the label is toggled only when this
        // changes, so a hide from outside (the level briefing, the settings) is not undone every frame.
        bool appliedActive;
        bool hasAppliedActive;

        GameConfig Cfg => GameConfig.Resolve(config);

        void Update()
        {
            Refresh();
        }

        void OnEnable()
        {
            shownText = null;
            shownSeconds = int.MinValue;
            Refresh();
        }

        void OnValidate()
        {
            shownText = null;
            shownSeconds = int.MinValue;
            Refresh();
        }

        /// <summary>Writes the time left on the clock into the label. Cheap: the text changes once a second.</summary>
        public void Refresh()
        {
            var clock = Cfg.clock;

            var text = ResolveLabel();
            if (text == null) return;

            // Only the clock in use may draw: older previews left copies that keep their frozen time.
            HideOtherClocks(text);

            ApplyVisibility(text, clock.show);
            if (!clock.show) return;

            ApplyLayout(text, clock);
            ApplyStyle(text, clock);

            // The level limit can grow in play when the Extra time pickup is caught.
            float limit = Mathf.Max(0f, Cfg.rating.levelTimeSeconds);
            if (Application.isPlaying)
            {
                var source = ResolveBall();
                if (source != null) limit = source.LevelTimeLimit;
            }

            float left = TimeLeft(limit);

            // Format the clock only when the shown second changes: the text is built once per second,
            // not every frame (SafeFormat allocates on every call).
            int total = Mathf.CeilToInt(Mathf.Max(0f, left));
            if (total != shownSeconds)
            {
                shownSeconds = total;
                shownText = Format(total, clock.format);
                text.text = shownText;
            }

            bool warning = clock.warningSeconds > 0f && left <= clock.warningSeconds;
            var tint = warning ? clock.warningColor : ClockColor();
            if (text.color != tint) text.color = tint;
        }

        /// <summary>
        /// Turns the label on and off only when the clock setting itself changes. A screen on top of
        /// the HUD (the level briefing, the settings) hides the clock for as long as it is up, and the
        /// clock must not bring its label back while that screen is there.
        /// </summary>
        void ApplyVisibility(TMP_Text text, bool show)
        {
            if (hasAppliedActive && appliedActive == show) return;

            hasAppliedActive = true;
            appliedActive = show;

            if (text.gameObject.activeSelf != show) text.gameObject.SetActive(show);
        }

        /// <summary>Colour of the running clock: the score colour, so both HUD numbers read as one family.</summary>
        Color ClockColor()
        {
            var style = Cfg.score.style;
            return style != null ? style.color : Color.white;
        }

        /// <summary>Seconds still on the clock. Outside play mode the clock shows the full level time.</summary>
        float TimeLeft(float limit)
        {
            if (!Application.isPlaying) return limit;

            var source = ResolveBall();

            // The level is over: the clock stays where the run left it.
            if (source != null && source.LevelCleared)
                return Mathf.Clamp(limit - source.LevelTimeAtFinish, 0f, limit);

            float elapsed = source != null ? source.LevelTimeElapsed : 0f;
            return Mathf.Clamp(limit - elapsed, 0f, limit);
        }

        BallController ResolveBall()
        {
            if (ball == null) ball = FindAnyObjectByType<BallController>();
            return ball;
        }

        /// <summary>Minutes and seconds rounded up, so the clock starts at the full time and ends at 0:00.</summary>
        static string Format(float seconds, string pattern)
        {
            int total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            int minutes = total / 60;
            int rest = total % 60;

            return SafeFormat.Format(pattern, "{0}:{1:00}", minutes, rest);
        }

        /// <summary>Top edge of the canvas, middle column: only the offset is tuned in the config.</summary>
        void ApplyLayout(TMP_Text text, ClockSettings clock)
        {
            var rect = text.rectTransform;
            if (rect == null) return;

            if (rect.anchorMin != new Vector2(0.5f, 1f) || rect.anchorMax != new Vector2(0.5f, 1f))
            {
                rect.anchorMin = new Vector2(0.5f, 1f);
                rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
            }

            // Write only when the value changes: in edit mode an unconditional write keeps the scene dirty.
            if (rect.anchoredPosition != clock.offset) rect.anchoredPosition = clock.offset;

            float height = Mathf.Max(1f, clock.fontSize) * 1.4f;
            if (!Mathf.Approximately(rect.sizeDelta.y, height))
                rect.sizeDelta = new Vector2(Mathf.Max(rect.sizeDelta.x, 10f), height);
        }

        void ApplyStyle(TMP_Text text, ClockSettings clock)
        {
            // The clock borrows the score font unless it is given one of its own: the digits must match.
            var style = Cfg.score.style;
            var font = clock.font != null ? clock.font : (style != null ? style.font : null);

            // Changing the font replaces the material, so it goes first and the outline after it.
            if (font != null && text.font != font) text.font = font;

            float size = Mathf.Max(1f, clock.fontSize);
            if (!Mathf.Approximately(text.fontSize, size)) text.fontSize = size;

            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;

            ApplyOutline(text, style);
        }

        /// <summary>
        /// Outline of the clock, taken from the score style and written the same way ScoreHud does it:
        /// into the shared material in the editor, into the instance in Play mode.
        /// </summary>
        void ApplyOutline(TMP_Text text, TextStyle style)
        {
            if (style == null) return;

            var material = Application.isPlaying ? text.fontMaterial : text.fontSharedMaterial;
            if (material == null) return;

            if (material.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                float width = Mathf.Clamp01(style.outlineWidth);
                material.SetFloat(ShaderUtilities.ID_OutlineWidth, width);

                // Without this keyword the TMP mobile shader ignores the outline thickness.
                if (width > 0f) material.EnableKeyword("OUTLINE_ON");
                else material.DisableKeyword("OUTLINE_ON");
            }

            if (material.HasProperty(ShaderUtilities.ID_OutlineColor))
                material.SetColor(ShaderUtilities.ID_OutlineColor, style.outlineColor);

            if (material.HasProperty(ShaderUtilities.ID_OutlineSoftness))
                material.SetFloat(ShaderUtilities.ID_OutlineSoftness, Mathf.Clamp01(style.outlineSoftness));

            if (material.HasProperty(ShaderUtilities.ID_FaceDilate))
                material.SetFloat(ShaderUtilities.ID_FaceDilate, Mathf.Clamp(style.faceDilate, -1f, 1f));
        }

        TMP_Text ResolveLabel()
        {
            if (label != null) return label;
            if (createdLabel != null) return createdLabel;

            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null) return null;

            // A clock left by an earlier preview or Play session is reused: a second one would draw
            // its frozen time over the running one, which reads as a clock that does not tick.
            createdLabel = FindClock(canvas.transform);
            if (createdLabel != null) return createdLabel;

            var go = new GameObject(ClockName, typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);

            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, Cfg.clock.fontSize) * 6f, Mathf.Max(1f, Cfg.clock.fontSize) * 1.4f);

            createdLabel = go.AddComponent<TextMeshProUGUI>();
            createdLabel.alignment = TextAlignmentOptions.Center;
            createdLabel.textWrappingMode = TextWrappingModes.NoWrap;
            createdLabel.overflowMode = TextOverflowModes.Overflow;
            createdLabel.raycastTarget = false;
            createdLabel.text = string.Empty;

            return createdLabel;
        }

        /// <summary>Switches off every other clock on the same canvas, so no stale time draws over this one.</summary>
        void HideOtherClocks(TMP_Text keep)
        {
            var parent = keep != null ? keep.transform.parent : null;
            if (parent == null) return;

            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child.name != ClockName || child == keep.transform) continue;
                if (child.gameObject.activeSelf) child.gameObject.SetActive(false);
            }
        }

        /// <summary>First clock on the canvas; any further copies left by older builds are switched off.</summary>
        TMP_Text FindClock(Transform root)
        {
            TMP_Text found = null;

            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child.name != ClockName) continue;

                var text = child.GetComponent<TMP_Text>();
                if (text == null) continue;

                if (found == null)
                {
                    found = text;
                    continue;
                }

                if (child.gameObject.activeSelf) child.gameObject.SetActive(false);
            }

            return found;
        }
    }
}
