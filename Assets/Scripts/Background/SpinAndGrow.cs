using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Ambient motion for a decorative picture (VFX / background prop): a constant spin in the screen
    /// plane plus a slow grow pulse of the object. Runs on unscaled time, the same as the background
    /// layers, so it keeps moving while the game is paused. The scale fields are multipliers over the
    /// scale authored in the transform, so the picture keeps its size from the scene.
    /// </summary>
    public class SpinAndGrow : MonoBehaviour
    {
        public enum GrowMode
        {
            /// <summary>Grow from Start Scale to End Scale, then jump back to Start Scale and repeat.</summary>
            Loop = 0,
            /// <summary>Grow to End Scale, then shrink back to Start Scale, and repeat (breathing zoom).</summary>
            PingPong = 1,
            /// <summary>Grow once and stay at End Scale.</summary>
            Once = 2
        }

        [Tooltip("Spin around the view axis (world Z) in degrees per second. Positive = counterclockwise, negative = clockwise, 0 = no spin.")]
        public float spinSpeed = 3f;

        [Tooltip("How the grow animation repeats.")]
        public GrowMode growMode = GrowMode.PingPong;

        [Tooltip("Scale multiplier at the start of the grow cycle. 1 = the scale set in the transform.")]
        public float startScale = 1f;

        [Tooltip("Scale multiplier at the end of the grow cycle. Above 1 the picture grows, below 1 shrinks.")]
        public float endScale = 1.2f;

        [Tooltip("Seconds for one pass from Start Scale to End Scale.")]
        public float growDuration = 12f;

        [Tooltip("Keep moving while the game is paused (unscaled time), the same as the background layers.")]
        public bool unscaledTime = true;

        Vector3 baseScale;
        float elapsed;

        void Awake()
        {
            baseScale = transform.localScale;
        }

        void OnEnable()
        {
            elapsed = 0f;
            if (baseScale == Vector3.zero) baseScale = transform.localScale;
            ApplyScale();
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            float dt = unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (spinSpeed != 0f) transform.Rotate(0f, 0f, spinSpeed * dt, Space.World);

            if (growDuration > 0f) elapsed += dt;
            ApplyScale();
        }

        /// <summary>Applies the grow cycle at the current elapsed time.</summary>
        void ApplyScale()
        {
            if (baseScale == Vector3.zero) return;

            float t;
            bool solo = growMode == GrowMode.Once;
            if (growDuration <= 0f) t = solo ? 1f : 0f;
            else
            {
                float phase = elapsed / growDuration;
                if (solo) t = Mathf.Clamp01(phase);
                else if (growMode == GrowMode.Loop) t = Mathf.Repeat(phase, 1f);
                else
                {
                    // PingPong: smooth triangle so the zoom slows down at both ends of the cycle.
                    float p = Mathf.Repeat(phase, 2f);
                    t = p <= 1f ? p : 2f - p;
                    t = t * t * (3f - 2f * t);
                }
            }

            transform.localScale = baseScale * Mathf.Lerp(startScale, endScale, t);
        }
    }
}
