using System;
using TMPro;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Rhythm and behaviour of the level report, kept on the report prefab itself.
    /// The look — where every part sits, how big it is, which sprite and font it uses, what colour it has —
    /// is authored in the prefab hierarchy and is never touched by code. This asset only says how the
    /// parts move: fade in, count up, shrink, pause.
    /// Rules that are gameplay (par time, points per life, points per second left) stay in GameConfig.rating.
    /// </summary>
    public class ReportStyle : MonoBehaviour
    {
        [Tooltip("Result line under the stars.")]
        public ReportLineStyle line = new ReportLineStyle();

        [Tooltip("Dark plate behind the report.")]
        public ReportBackdropStyle backdrop = new ReportBackdropStyle();

        [Tooltip("The three star frames and the stars that drop into them.")]
        public ReportStarsStyle stars = new ReportStarsStyle();

        [Tooltip("Time bonus row.")]
        public ReportTimeRow timeBonus = new ReportTimeRow();

        [Tooltip("Life bonus row.")]
        public ReportLifeRow lifeBonus = new ReportLifeRow();

        [Tooltip("Level total row.")]
        public ReportLevelRow levelTotal = new ReportLevelRow();

        [Tooltip("All-time total row: every point of the campaign.")]
        public ReportLevelRow allTimeTotal = new ReportLevelRow();

        [Tooltip("Strip that marks the row counting right now.")]
        public ReportBarStyle bar = new ReportBarStyle();

        [Tooltip("Leaving the report.")]
        public ReportLeaveStyle leave = new ReportLeaveStyle();
    }

    /// <summary>Result line under the stars.</summary>
    [Serializable]
    public class ReportLineStyle
    {
        [Header("Result line")]
        [Tooltip("Show the result line. Off = only the rows, the stars and the plate are drawn.")]
        public bool showText = false;

        [Tooltip("Text when the stars are written as glyphs: {0} = star row, {1} = seconds, {2} = lost balls, {3} = frame bricks left.")]
        public string format = "{0}\n{1:0.0}s";

        [Tooltip("Text when the stars are drawn as pictures: {1} = seconds, {3} = frame bricks left.")]
        public string noStarsFormat = "LEVEL CLEAR\n{1:0.0}s";

        [Tooltip("Extra line for frame bricks left standing. Empty = no such line. {0} = how many.")]
        public string stableLeftFormat = "{0} frame bricks left";
    }

    /// <summary>Dark plate behind the report.</summary>
    [Serializable]
    public class ReportBackdropStyle
    {
        [Header("Backdrop")]
        [Tooltip("Show the plate while the report runs. Its colour and transparency come from the prefab.")]
        public bool show = true;
    }

    /// <summary>Star frames and the stars that drop into them.</summary>
    [Serializable]
    public class ReportStarsStyle
    {
        [Header("Stars: frames")]
        [Tooltip("Time all three frames take to fade in, seconds.")]
        public float frameFadeTime = 0.18f;

        [Tooltip("Scale the frames start at, relative to their own size in the prefab.")]
        public float frameStartScale = 0.85f;

        [Header("Stars: drop-in")]
        [Tooltip("Order the stars land in: 0 = left, 1 = middle, 2 = right.")]
        public int[] order = { 0, 2, 1 };

        [Tooltip("Where a star flies in from, relative to its own place in the prefab.")]
        public Vector2 flyFrom = new Vector2(0f, 220f);

        [Tooltip("Scale a star starts at, relative to its own size in the prefab.")]
        public float startScale = 1.8f;

        [Tooltip("Drop-in time of one star, seconds.")]
        public float flyTime = 0.12f;

        [Tooltip("Spring-back time after the drop-in, seconds.")]
        public float popTime = 0.07f;

        [Tooltip("How far past its own size a star springs before settling.")]
        public float popScale = 1.19f;

        [Tooltip("Gap between two stars, seconds. Counted from the start of one drop to the start of the next.")]
        public float gap = 0.5f;

        [Header("Stars: shake")]
        [Tooltip("Shake the camera when a star lands. Same jolt as a caught debuff.")]
        public bool shakeOnStar = true;

        [Tooltip("Per-slot shake multiplier: left, middle, right. 1 = exactly the debuff jolt.")]
        public float[] shakeScale = { 1f, 1f, 1f };

        [Header("Stars: sound")]
        [Tooltip("Star sounds: one clip per star, or one clip repeated for every star.")]
        public AudioClip[] sounds = new AudioClip[0];

        [Range(0f, 1f)]
        [Tooltip("Star sound volume.")]
        public float volume = 0.8f;
    }

    /// <summary>Rhythm every counting row shares.</summary>
    [Serializable]
    public class ReportRowTiming
    {
        [Tooltip("Show this row in the report.")]
        public bool show = true;

        [Tooltip("Fade-in of the row, seconds.")]
        public float fadeTime = 0.12f;

        [Tooltip("Time the counter runs from its start value to the final one, seconds.")]
        public float countTime = 0.5f;

        [Tooltip("How far the row shrinks once it has counted, relative to its own size in the prefab. 1 = no shrink.")]
        public float endScale = 0.9f;

        [Tooltip("Time of the shrink, seconds.")]
        public float shrinkTime = 0.12f;

        [Tooltip("Pause after the row has landed, before the next one starts, seconds.")]
        public float pause = 0.3f;
    }

    /// <summary>Time bonus row: the clock left at the finish and the points it is worth.</summary>
    [Serializable]
    public class ReportTimeRow : ReportRowTiming
    {
        [Tooltip("Format of the clock in the row: {0} = minutes, {1} = seconds.")]
        public string clockFormat = "{0}:{1:00}";
    }

    /// <summary>Life bonus row: the lives left and the points they earn.</summary>
    [Serializable]
    public class ReportLifeRow : ReportRowTiming
    {
        [Tooltip("Font that carries the multiplication sign. Shared with the lives HUD, so both read alike.")]
        public TMP_FontAsset signFont;
    }

    /// <summary>Row that states one big number: the level total and the all-time total.</summary>
    [Serializable]
    public class ReportLevelRow : ReportRowTiming
    {
        [Tooltip("Output format of the number: {0} = points.")]
        public string format = "{0}";
    }

    /// <summary>Strip under the row that counts right now.</summary>
    [Serializable]
    public class ReportBarStyle
    {
        [Header("Activity bar")]
        [Tooltip("Show the strip. Its colour and height come from the prefab.")]
        public bool show = true;

        [Tooltip("Time the strip unfolds from zero height around its middle, seconds.")]
        public float unfoldTime = 0.12f;

        [Tooltip("Time the strip fades out when its row has stopped counting, seconds.")]
        public float fadeTime = 0.25f;
    }

    /// <summary>Ending of the report.</summary>
    [Serializable]
    public class ReportLeaveStyle
    {
        [Header("Leave the report")]
        [Tooltip("Hold the report until the player taps anywhere; then the level moves on. Off = the report closes by itself.")]
        public bool waitForTap = true;

        [Tooltip("Breath after the tap before the report closes, seconds.")]
        public float tapReleaseDelay = 0.25f;
    }
}
