using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Floating points where a pickup is caught: the number appears at the catch point, rises while
    /// it fades in and fades out over its life. Every number gets its own clone of the hidden
    /// template text in the HUD, so two catches close together do not share a label. The look comes
    /// from the template (font, material, alignment); the numbers come from PickupScoreSettings
    /// in GameConfig.
    /// </summary>
    public class PickupScorePopup : MonoBehaviour
    {
        static PickupScorePopup current;

        [Tooltip("Game parameters asset with the PickupScoreSettings section.")]
        public GameConfig config;

        [Tooltip("Hidden HUD text cloned for every number. Its font, material and alignment are the look.")]
        public TMP_Text template;

        class Label
        {
            public TMP_Text text;
            public RectTransform rect;
            public Vector2 start;
            public float time;
            public Color color;
        }

        readonly List<Label> labels = new List<Label>();

        /// <summary>Popup holder in the scene, or null when the scene has none.</summary>
        public static PickupScorePopup Current
        {
            get
            {
                // A static reference can survive as a destroyed object after a domain reload,
                // so it is re-found when needed instead of staying dead for the whole session.
                if (current == null) current = FindAnyObjectByType<PickupScorePopup>();
                return current;
            }
        }

        GameConfig Cfg => GameConfig.Resolve(config);

        void Awake()
        {
            current = this;
        }

        void OnEnable()
        {
            current = this;
        }

        void OnDisable()
        {
            // Clones still on screen belong to this holder: drop them with it.
            for (int i = 0; i < labels.Count; i++)
                if (labels[i].text != null) Destroy(labels[i].text.gameObject);
            labels.Clear();

            if (current == this) current = null;
        }

        /// <summary>
        /// Shows the points at the world point: rises, fades in, then fades out. The number is always passed
        /// positive: a point of a debuff is a penalty and is told apart by the red colour, not by a sign.
        /// </summary>
        public void Show(Vector3 worldPoint, int points, bool debuff)
        {
            if (!Application.isPlaying) return;

            var settings = Cfg.pickupScore;
            if (!settings.enabled || points <= 0 || template == null) return;

            var canvas = template.canvas;
            if (canvas == null) return;

            var cam = canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
            if (cam == null) return;

            Vector3 screen = cam.WorldToScreenPoint(worldPoint);
            if (screen.z < 0f) return;

            var parent = template.transform.parent as RectTransform;
            if (parent == null) return;

            var uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out local)) return;

            var go = Instantiate(template.gameObject, template.transform.parent);
            go.name = "ScorePopup";
            go.SetActive(true);

            var label = go.GetComponent<TMP_Text>();
            if (label == null)
            {
                Destroy(go);
                return;
            }

            label.text = string.Format(settings.format, points);
            label.fontSize = settings.fontSize;
            label.raycastTarget = false;

            Color color = debuff ? settings.debuffColor : settings.buffColor;
            label.color = new Color(color.r, color.g, color.b, 0f);

            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = local;

            labels.Add(new Label { text = label, rect = rect, start = local, time = 0f, color = color });
        }

        void Update()
        {
            if (labels.Count == 0) return;

            var settings = Cfg.pickupScore;
            float duration = Mathf.Max(0.05f, settings.duration);
            float fadeIn = Mathf.Clamp(settings.fadeIn / duration, 0f, 1f);
            float fadeOut = Mathf.Clamp(settings.fadeOut / duration, 0f, 1f);
            float dt = Time.deltaTime;

            for (int i = labels.Count - 1; i >= 0; i--)
            {
                var l = labels[i];
                l.time += dt;

                float t = l.time / duration;
                if (t >= 1f)
                {
                    if (l.text != null) Destroy(l.text.gameObject);
                    labels.RemoveAt(i);
                    continue;
                }

                float alpha = 1f;
                if (fadeIn > 0f && t < fadeIn) alpha = t / fadeIn;
                if (fadeOut > 0f && t > 1f - fadeOut) alpha = Mathf.Min(alpha, (1f - t) / fadeOut);

                // Ease-out rise: shoots up at once and coasts into the top.
                float ease = 1f - (1f - t) * (1f - t);

                if (l.rect != null) l.rect.anchoredPosition = l.start + Vector2.up * (settings.riseDistance * ease);
                if (l.text != null) l.text.color = new Color(l.color.r, l.color.g, l.color.b, l.color.a * Mathf.Clamp01(alpha));
            }
        }
    }
}
