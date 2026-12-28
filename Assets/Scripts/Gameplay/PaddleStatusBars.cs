using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Timer bars on the paddle: buffs above, debuffs below. In Play a bar shows the effect of its own
    /// sign that expires last and shrinks as that time runs out. Outside Play both bars are drawn full,
    /// so size and placement can be tuned right in the editor.
    /// </summary>
    [ExecuteAlways]
    public class PaddleStatusBars : MonoBehaviour
    {
        [Tooltip("Game parameters asset.")]
        public GameConfig config;

        [Tooltip("Paddle the bars belong to. Empty = the paddle on this object.")]
        public PaddleController paddle;

        SpriteRenderer buffBar;
        SpriteRenderer debuffBar;

        GameConfig Cfg => GameConfig.Resolve(config);

        void Awake()
        {
            EnsureBars();
        }

        void OnEnable()
        {
            EnsureBars();
        }

        /// <summary>Finds the bars or builds them once. Safe to call in the editor as well.</summary>
        void EnsureBars()
        {
            if (paddle == null) paddle = GetComponent<PaddleController>();
            if (paddle == null) return;

            var cfg = Cfg;
            buffBar = FindOrCreate("Bar_Buff", cfg.paddle.buffBarSprite, 12, buffBar);
            debuffBar = FindOrCreate("Bar_Debuff", cfg.paddle.debuffBarSprite, 13, debuffBar);
        }

        SpriteRenderer FindOrCreate(string barName, Sprite sprite, int order, SpriteRenderer known)
        {
            if (known != null) return known;
            if (sprite == null) return null;

            var existing = transform.Find(barName);
            var sr = existing != null ? existing.GetComponent<SpriteRenderer>() : null;

            if (sr == null)
            {
                var go = existing != null ? existing.gameObject : new GameObject(barName);
                go.transform.SetParent(transform, false);
                sr = go.GetComponent<SpriteRenderer>();
                if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            }

            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.sortingOrder = order;

            return sr;
        }

        void Update()
        {
            // A bar whose sprite was empty at Awake is picked up as soon as the config gets its sprite.
            if (buffBar == null || debuffBar == null) EnsureBars();

            var cfg = Cfg.paddle;

            if (!Application.isPlaying)
            {
                // Full bars outside Play: this is what gets tuned by eye.
                ApplyBar(buffBar, false, 1f, cfg);
                ApplyBar(debuffBar, true, 1f, cfg);
                return;
            }

            float buffFill = 0f;
            float debuffFill = 0f;
            var modifiers = ModifierService.Current;
            if (modifiers != null)
            {
                modifiers.TryGetFill(false, out buffFill);
                modifiers.TryGetFill(true, out debuffFill);
            }

            ApplyBar(buffBar, false, buffFill, cfg);
            ApplyBar(debuffBar, true, debuffFill, cfg);
        }

        /// <summary>Shows the bar filled up to the given share and keeps its left end in place.</summary>
        void ApplyBar(SpriteRenderer bar, bool debuff, float fill, PaddleSettings cfg)
        {
            if (bar == null) return;

            if (fill <= 0.01f)
            {
                bar.enabled = false;
                return;
            }

            float share = debuff ? cfg.debuffBarWidthShare : cfg.buffBarWidthShare;
            float inset = debuff ? cfg.debuffBarInset : cfg.buffBarInset;
            float fullWidth = Mathf.Max(0.2f, paddle.HalfWidth * 2f * share - inset * 2f);
            float height = Mathf.Max(0.05f, cfg.barHeight);
            float width = fullWidth * Mathf.Clamp01(fill);

            bar.enabled = true;
            bar.size = new Vector2(width, height);

            float y = paddle.HalfHeight + cfg.barSpacing + height * 0.5f;
            if (debuff) y = -y;

            // Centred on the paddle: the bar shrinks towards the middle from both ends,
            // so the gap to the left and right edge stays the same at any fill and any width.
            bar.transform.localPosition = new Vector3(0f, y, 0f);
        }
    }
}