using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// Lives in the top right corner, left of the gear button: one paddle icon, a multiplication sign and the number of lives left.
    /// The row is right aligned from the corner, so the number always ends at the same place no matter how
    /// many digits it has. The scene may still hold one icon per life: only the first is used and the rest
    /// are switched off, so the old row disappears without touching the scene.
    /// The number wears the score look — same font, colour and outline.
    /// </summary>
    [ExecuteAlways]
    public class LivesHud : MonoBehaviour
    {
        /// <summary>
        /// Glyph between the icon and the number. The letter x, not the multiplication sign: the HUD font
        /// carries no '×', and the report uses the same letter for its own sign.
        /// </summary>
        const string SignGlyph = "x";

        [Tooltip("Game parameters asset, used for the look of the number. When empty, default values are used.")]
        public GameConfig config;

        [Tooltip("Who holds the lives. Empty = found in the scene.")]
        public LifeTracker tracker;

        [Tooltip("Paddle icon of the row. Only the first entry is used, the rest are switched off.")]
        public Image[] icons = new Image[0];

        [Tooltip("Multiplication sign. Empty = created at runtime.")]
        public TMP_Text sign;

        [Tooltip("Lives left. Empty = created at runtime.")]
        public TMP_Text count;

        [Header("Look")]
        [Tooltip("Font of the sign and the number. Empty = the score font.")]
        public TMP_FontAsset font;

        [Tooltip("Font size of the sign and the number, canvas units.")]
        public float fontSize = 50f;

        [Header("Layout")]
        [Tooltip("Distance from the top right corner of the canvas.")]
        public Vector2 cornerOffset = new Vector2(-40f, -40f);

        [Tooltip("Size of the icon, canvas units.")]
        public Vector2 iconSize = new Vector2(100f, 28f);

        [Tooltip("Gap between the icon, the sign and the number, canvas units.")]
        public float gap = 24f;

        [Tooltip("Lay the row out from these numbers. Off = move the parts by hand in the scene.")]
        public bool autoLayout = true;

        TMP_Text createdSign;
        TMP_Text createdCount;
        int shownSignature = int.MinValue;

        GameConfig Cfg => GameConfig.Resolve(config);

        void Update()
        {
            Refresh();
        }

        void OnEnable()
        {
            shownSignature = int.MinValue;
            Refresh();
        }

        void OnValidate()
        {
            shownSignature = int.MinValue;
            Refresh();
        }

        /// <summary>Writes the lives into the row. Cheap: it only reacts to a change.</summary>
        public void Refresh()
        {
            var source = tracker != null ? tracker : LifeTracker.Current;

            int max = source != null ? source.MaxLives : 1;
            int lives = source != null ? source.Lives : max;

            int signature = Signature(lives, max);
            if (signature == shownSignature) return;
            shownSignature = signature;

            var icon = FirstIcon();
            var sign = ResolveSign();
            var count = ResolveCount();

            // The number is the truth: a run with no lives left reads "x 0" instead of an empty corner.
            if (icon != null)
            {
                icon.enabled = true;
                icon.color = Color.white;
                icon.transform.localScale = Vector3.one;
            }

            if (sign != null) sign.gameObject.SetActive(true);

            if (count != null)
            {
                count.gameObject.SetActive(true);
                count.text = Mathf.Clamp(lives, 0, 99).ToString();
            }

            // The old row drew one icon per life: the number replaces those.
            for (int i = 1; i < icons.Length; i++)
            {
                if (icons[i] == null) continue;
                if (icons[i].enabled) icons[i].enabled = false;
            }

            ApplyLook(sign);
            ApplyLook(count);

            if (autoLayout) LayoutRow(icon, sign, count);
        }

        Image FirstIcon()
        {
            for (int i = 0; i < icons.Length; i++)
                if (icons[i] != null) return icons[i];

            return null;
        }

        /// <summary>Font, colour and outline of the row: the score look, unless a font of its own is set.</summary>
        TMP_FontAsset RowFont()
        {
            if (font != null) return font;

            var style = Cfg.score.style;
            return style != null ? style.font : null;
        }

        void ApplyLook(TMP_Text text)
        {
            if (text == null) return;

            // The sign needs a font that carries the glyph; the score font is digits only.
            // Checked by the field as well: a sign assigned in the inspector is not createdSign.
            bool isSign = text == sign || text == createdSign;
            var font = isSign ? SignFont() : RowFont();
            HudTextStyle.Apply(text, Cfg.score.style, font, fontSize);
        }

        /// <summary>Font of the sign: the one the report uses for its own multiplication sign, else a TMP default.</summary>
        TMP_FontAsset SignFont()
        {
            var report = FindAnyObjectByType<ResultHud>();
            if (report != null && report.style != null && report.style.lifeBonus.signFont != null)
                return report.style.lifeBonus.signFont;

            return TMP_Settings.defaultFontAsset;
        }

        /// <summary>Right aligned from the corner: the number, the sign and the icon, in that order from the right.</summary>
        void LayoutRow(Image icon, TMP_Text sign, TMP_Text count)
        {
            var self = transform as RectTransform;
            float line = Mathf.Max(fontSize * 1.4f, iconSize.y);

            if (self != null)
            {
                self.anchorMin = new Vector2(1f, 1f);
                self.anchorMax = new Vector2(1f, 1f);
                self.pivot = new Vector2(1f, 1f);
                self.anchoredPosition = cornerOffset;
                self.sizeDelta = new Vector2(0f, line);
            }

            float x = 0f;

            float countWidth = Measure(count, line);
            PlacePart(count, x, countWidth, line);
            x -= countWidth + gap;

            float signWidth = Measure(sign, line);
            PlacePart(sign, x, signWidth, line);
            x -= signWidth + gap;

            if (icon == null) return;

            var rect = icon.transform as RectTransform;
            if (rect == null) return;

            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = iconSize;
            rect.anchoredPosition = new Vector2(x, 0f);
        }

        /// <summary>Width the text actually needs, so the parts never overlap whatever the number is.</summary>
        static float Measure(TMP_Text text, float line)
        {
            if (text == null) return 0f;

            var rect = text.rectTransform;
            if (rect != null) rect.sizeDelta = new Vector2(line, line);

            text.ForceMeshUpdate();
            return Mathf.Max(1f, text.preferredWidth);
        }

        static void PlacePart(TMP_Text text, float x, float width, float line)
        {
            if (text == null) return;

            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, width), line);
            rect.anchoredPosition = new Vector2(x, 0f);
        }

        TMP_Text ResolveSign()
        {
            if (sign != null) return sign;

            if (createdSign == null) createdSign = CreateText("Sign");

            // Written on every resolve: a sign left by an earlier build may carry another glyph.
            createdSign.text = SignGlyph;
            return createdSign;
        }

        TMP_Text ResolveCount()
        {
            if (count != null) return count;
            if (createdCount != null) return createdCount;

            createdCount = CreateText("Count");
            createdCount.text = "0";

            return createdCount;
        }

        /// <summary>A text of the row, reused by name: an earlier preview may have left one behind.</summary>
        TMP_Text CreateText(string partName)
        {
            var existing = transform.Find(partName);
            if (existing != null)
            {
                var reused = existing.GetComponent<TMP_Text>();
                if (reused != null) return reused;
            }

            var go = new GameObject(partName, typeof(RectTransform));
            go.transform.SetParent(transform, false);

            var text = go.AddComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            text.text = string.Empty;

            return text;
        }

        int Signature(int lives, int max)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + lives;
                h = h * 31 + max;
                h = h * 31 + Mathf.RoundToInt(cornerOffset.x * 10f);
                h = h * 31 + Mathf.RoundToInt(cornerOffset.y * 10f);
                h = h * 31 + Mathf.RoundToInt(iconSize.x * 10f);
                h = h * 31 + Mathf.RoundToInt(iconSize.y * 10f);
                h = h * 31 + Mathf.RoundToInt(gap * 10f);
                h = h * 31 + Mathf.RoundToInt(fontSize * 10f);
                h = h * 31 + (autoLayout ? 1 : 0);
                h = h * 31 + (font != null ? font.name.GetHashCode() : 0);
                return h;
            }
        }
    }

#if UNITY_EDITOR
    /// <summary>
    /// In the editor an [ExecuteAlways] Update does not tick unless the window repaints,
    /// so the row is refreshed by this ticker: layout tweaks show up without Play.
    /// </summary>
    [UnityEditor.InitializeOnLoad]
    static class LivesHudEditorTicker
    {
        const double Interval = 0.25;
        static double next;

        static LivesHudEditorTicker()
        {
            UnityEditor.EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;

            double now = UnityEditor.EditorApplication.timeSinceStartup;
            if (now < next) return;
            next = now + Interval;

            foreach (var hud in UnityEngine.Object.FindObjectsByType<LivesHud>(UnityEngine.FindObjectsInactive.Include))
                hud.Refresh();
        }
    }
#endif
}
