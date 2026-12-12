using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// One row of the level report, authored in the report prefab: a picture, a sign, a value and a counter,
    /// plus the strip that marks this row while it counts.
    /// The row is laid out by Unity itself — a layout group in the prefab decides where the pieces stand,
    /// so nothing has to be centred by code. This component only remembers the look the prefab gave it
    /// (scale, colours, strip height) and lets the report animate from there: fade, count, shrink.
    /// It never writes a position or a size of its own.
    /// </summary>
    public class ReportActivity : MonoBehaviour
    {
        [Header("Pieces")]
        [Tooltip("Row content that carries the pieces. Empty = this object.")]
        public RectTransform row;

        [Tooltip("Strip of this row. It stretches with the row and sits under it.")]
        public Image bar;

        [Tooltip("Picture at the left of the row. Only the life bonus has one.")]
        public Image icon;

        [Tooltip("Sign between the picture and the value. Only the life bonus has one.")]
        public TMP_Text sign;

        [Tooltip("Value the row states: the clock of the time bonus, the lives left of the life bonus.")]
        public TMP_Text value;

        [Tooltip("Counter the row earns.")]
        public TMP_Text points;

        [Tooltip("Big number of the row: the level total and the all-time total.")]
        public TMP_Text total;

        [Tooltip("Object that shrinks when the row settles: the counter of this row. Empty = the whole row.")]
        public RectTransform settleTarget;

        bool captured;
        Vector3 settleScale = Vector3.one;

        Color iconColor = Color.white;
        Color signColor = Color.white;
        Color valueColor = Color.white;
        Color pointsColor = Color.white;
        Color totalColor = Color.white;
        Color barColor = Color.white;

        float barHeight;

        /// <summary>The object the pieces live under.</summary>
        public RectTransform Content
        {
            get
            {
                if (row == null) row = transform as RectTransform;
                return row;
            }
        }

        /// <summary>The object that shrinks when the row settles: the counter when one is set, the whole row otherwise.</summary>
        public RectTransform SettleTarget
        {
            get { return settleTarget != null ? settleTarget : Content; }
        }

        /// <summary>
        /// Remembers the look the prefab gave this row. Called once, before the report touches anything,
        /// so every animation is a factor on top of the authored values instead of a replacement of them.
        /// </summary>
        public void Capture()
        {
            if (captured) return;
            captured = true;

            var target = SettleTarget;
            if (target != null) settleScale = target.localScale;

            iconColor = ColorOf(icon);
            signColor = ColorOf(sign);
            valueColor = ColorOf(value);
            pointsColor = ColorOf(points);
            totalColor = ColorOf(total);

            if (bar == null) return;

            barColor = bar.color;
            barHeight = bar.rectTransform.sizeDelta.y;
        }

        /// <summary>Shows or hides the whole row with its strip.</summary>
        public void Show(bool show)
        {
            var content = Content;
            if (content != null) content.gameObject.SetActive(show);

            if (!show) HideBar();
        }

        /// <summary>Puts the row back to its authored scale and colours: a new report starts clean.</summary>
        public void ResetRow()
        {
            Capture();

            var target = SettleTarget;
            if (target != null) target.localScale = settleScale;

            SetAlpha(1f);
            HideBar();
        }

        /// <summary>Multiplies the authored alpha of every piece: 0 = invisible, 1 = as drawn in the prefab.</summary>
        public void SetAlpha(float factor)
        {
            Capture();

            float k = Mathf.Clamp01(factor);

            SetAlpha(icon, iconColor, k);
            SetAlpha(sign, signColor, k);
            SetAlpha(value, valueColor, k);
            SetAlpha(points, pointsColor, k);
            SetAlpha(total, totalColor, k);
        }

        /// <summary>Shrinks the counter of the row around itself. 1 = exactly the size authored in the prefab.</summary>
        public void SetSettle(float settle)
        {
            Capture();

            var target = SettleTarget;
            if (target != null) target.localScale = settleScale * Mathf.Max(0.01f, settle);
        }

        /// <summary>
        /// Strip of the row: it unfolds from zero height around its own middle and fades on its own.
        /// Height and colour come from the prefab, so only the factors are set here.
        /// </summary>
        public void SetBar(float open, float alpha)
        {
            Capture();

            if (bar == null) return;

            float visible = Mathf.Clamp01(open) * Mathf.Clamp01(alpha);
            if (visible <= 0f)
            {
                HideBar();
                return;
            }

            if (!bar.gameObject.activeSelf) bar.gameObject.SetActive(true);

            var rect = bar.rectTransform;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, barHeight * Mathf.Clamp01(open));

            var tint = barColor;
            tint.a = barColor.a * Mathf.Clamp01(alpha);
            bar.color = tint;
        }

        /// <summary>Drops the strip at once.</summary>
        public void HideBar()
        {
            if (bar == null) return;

            if (bar.gameObject.activeSelf) bar.gameObject.SetActive(false);
        }

        static Color ColorOf(Graphic graphic)
        {
            return graphic != null ? graphic.color : Color.white;
        }

        static void SetAlpha(Graphic graphic, Color authored, float factor)
        {
            if (graphic == null) return;

            var tint = authored;
            tint.a = authored.a * factor;
            graphic.color = tint;
        }
    }
}
