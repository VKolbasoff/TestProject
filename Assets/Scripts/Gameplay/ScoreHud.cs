using TMPro;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Score in the top left corner. The look (font, size, color, outline) comes from GameConfig.
    /// Works outside Play mode too, so config tweaks are visible right in the editor:
    /// in the editor the style is written into the shared material, in Play mode into its instance.
    /// </summary>
    [ExecuteAlways]
    public class ScoreHud : MonoBehaviour
    {
        [Tooltip("Game parameters asset. When empty, default values are used.")]
        public GameConfig config;

        [Tooltip("Who holds the score.")]
        public ScoreTracker tracker;

        [Tooltip("Score text.")]
        public TMP_Text label;

        [Tooltip("Output format: {0} = level score, {0:000000} = always six digits.")]
        public string format = "{0:000000}";

        [Tooltip("How many digits the text width is sized for.")]
        public int digitsCapacity = 6;

        int shown = int.MinValue;
        int styleSignature = int.MinValue;

        // Rolling: displayed chases the target, the rounded value goes into the label.
        float displayed;
        int target;
        float rollFrom;
        float rollTo;
        float rollTime;
        float rollDuration;
        bool rolling;

        GameConfig Cfg => GameConfig.Resolve(config);

        void Update()
        {
            if (label == null) return;

            ApplyStyle();

            if (tracker == null) return;

            // Outside Play mode nothing rolls — show the final value right away.
            StepRoll(tracker.levelScore, Application.isPlaying ? Time.unscaledDeltaTime : 0f);
        }

        /// <summary>Show the score without animation: editor, startup, reset.</summary>
        public void Snap()
        {
            if (label == null || tracker == null) return;
            StepRoll(tracker.levelScore, 0f);
        }

        /// <summary>One score step. dt = 0 means show the final value right away.</summary>
        void StepRoll(int score, float dt)
        {
            if (score != target) BeginRoll(score);

            if (rolling)
            {
                if (dt <= 0f)
                {
                    displayed = rollTo;
                    rolling = false;
                }
                else
                {
                    rollTime += dt;
                    float t = Mathf.Clamp01(rollTime / rollDuration);

                    // Ease-out: the digits shoot forward at once and coast into the target.
                    float eased = 1f - (1f - t) * (1f - t);
                    displayed = Mathf.Lerp(rollFrom, rollTo, eased);

                    if (t >= 1f)
                    {
                        displayed = rollTo;
                        rolling = false;
                    }
                }
            }

            int value = Mathf.RoundToInt(displayed);
            if (value == shown) return;

            shown = value;
            // SafeFormat: a stray brace in the inspector pattern must not throw from a per-frame roll.
            label.text = SafeFormat.Format(format, "{0}", value);
        }

        /// <summary>New target: decide whether to roll the digits or set them at once.</summary>
        void BeginRoll(int score)
        {
            target = score;
            rolling = false;

            var roll = Cfg.score.roll;
            float distance = Mathf.Abs(score - displayed);

            bool instant = roll == null
                || !roll.enabled
                || !Application.isPlaying
                || (roll.snapOnDecrease && score < displayed)
                || distance < 0.5f;

            if (instant)
            {
                displayed = score;
                return;
            }

            rollFrom = displayed;
            rollTo = score;
            rollTime = 0f;

            // Duration follows the distance: a small gain is a short tick, a big one is capped by maxDuration.
            float min = Mathf.Max(0.01f, roll.minDuration);
            float max = Mathf.Max(min, roll.maxDuration);
            rollDuration = Mathf.Clamp(distance / Mathf.Max(1f, roll.pointsPerSecond), min, max);

            rolling = true;
        }

        /// <summary>Fits the text look to GameConfig.score.style.</summary>
        public void ApplyStyle()
        {
            var style = Cfg.score.style;
            if (style == null) return;

            // Changing the font replaces the material, so the style is applied again after it.
            if (style.font != null && label.font != style.font)
            {
                label.font = style.font;
                styleSignature = int.MinValue;
            }

            int signature = Signature(style);
            if (signature == styleSignature) return;
            styleSignature = signature;

            label.fontSize = style.fontSize;
            label.color = style.color;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;

            FitWidthForDigits(digitsCapacity);

            // In Play mode use a material instance so the font asset is not modified.
            // In the editor use the shared material, otherwise look tweaks are not saved in the scene.
            var material = Application.isPlaying ? label.fontMaterial : label.fontSharedMaterial;
            if (material == null) return;

            if (material.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                float outlineWidth = Mathf.Clamp01(style.outlineWidth);
                material.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);

                // Without this keyword the TMP mobile shader ignores the outline thickness.
                if (outlineWidth > 0f) material.EnableKeyword("OUTLINE_ON");
                else material.DisableKeyword("OUTLINE_ON");
            }

            if (material.HasProperty(ShaderUtilities.ID_OutlineColor))
                material.SetColor(ShaderUtilities.ID_OutlineColor, style.outlineColor);

            // Softness of the outline edge.
            if (material.HasProperty(ShaderUtilities.ID_OutlineSoftness))
                material.SetFloat(ShaderUtilities.ID_OutlineSoftness, Mathf.Clamp01(style.outlineSoftness));

            // Glyph dilation: without it the outline grows inwards and the letters get thinner.
            if (material.HasProperty(ShaderUtilities.ID_FaceDilate))
                material.SetFloat(ShaderUtilities.ID_FaceDilate, Mathf.Clamp(style.faceDilate, -1f, 1f));

            MarkDirty(material);
        }

        /// <summary>In the editor, marks the changed objects so the look tweaks are not lost.</summary>
        void MarkDirty(Material material)
        {
#if UNITY_EDITOR
            if (Application.isPlaying) return;

            UnityEditor.EditorUtility.SetDirty(material);
            UnityEditor.EditorUtility.SetDirty(label);
            if (gameObject.scene.IsValid())
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
        }

        /// <summary>Width exactly for N digits, so the score never wraps or clips.</summary>
        void FitWidthForDigits(int digits)
        {
            var rect = label.rectTransform;
            if (rect == null) return;

            string keep = label.text;
            label.text = new string('0', Mathf.Max(1, digits));
            label.ForceMeshUpdate();
            float width = label.preferredWidth;
            label.text = keep;

            rect.sizeDelta = new Vector2(Mathf.Ceil(width) + 8f, rect.sizeDelta.y);

            // The width changed — let the score text be rewritten in this same frame.
            shown = int.MinValue;
        }

        /// <summary>Style fingerprint: when it changes, the style is applied again.</summary>
        static int Signature(TextStyle style)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + Mathf.RoundToInt(style.fontSize * 100f);
                h = h * 31 + Pack(style.color);
                h = h * 31 + Mathf.RoundToInt(style.outlineWidth * 1000f);
                h = h * 31 + Pack(style.outlineColor);
                h = h * 31 + Mathf.RoundToInt(style.outlineSoftness * 1000f);
                h = h * 31 + Mathf.RoundToInt(style.faceDilate * 1000f);
                return h;
            }
        }

        static int Pack(Color c)
        {
            return ((int)(Mathf.Clamp01(c.r) * 255f) << 24)
                | ((int)(Mathf.Clamp01(c.g) * 255f) << 16)
                | ((int)(Mathf.Clamp01(c.b) * 255f) << 8)
                | (int)(Mathf.Clamp01(c.a) * 255f);
        }
    }

#if UNITY_EDITOR
    /// <summary>
    /// In the editor, Update of an [ExecuteAlways] component does not tick unless the window repaints,
    /// so the style is refreshed by this ticker: config tweaks show up without entering Play mode.
    /// </summary>
    [UnityEditor.InitializeOnLoad]
    static class ScoreHudEditorTicker
    {
        const double Interval = 0.25;
        static double next;

        static ScoreHudEditorTicker()
        {
            UnityEditor.EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;

            double now = UnityEditor.EditorApplication.timeSinceStartup;
            if (now < next) return;
            next = now + Interval;

            foreach (var hud in UnityEngine.Object.FindObjectsByType<ScoreHud>(UnityEngine.FindObjectsInactive.Include))
            {
                hud.ApplyStyle();
                hud.Snap();
            }
        }
    }
#endif
}
