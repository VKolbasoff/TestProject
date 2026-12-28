using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Ambient motion for a decorative picture (VFX / background prop): a constant spin in the screen
    /// plane plus a slow grow pulse of the object. Runs on unscaled game time, the same as the background
    /// layers, so it keeps moving while the game is paused. The phase is read from the absolute game clock
    /// (not an accumulator that starts when the object wakes up): a level reload or a restart continues the
    /// motion where it was instead of snapping the picture back to its first frame.
    /// The scale fields are multipliers over the scale authored in the transform, so the picture keeps
    /// its size from the scene.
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

        [Tooltip("Spin around the view axis (world Z) in degrees per second. Positive = counterclockwise, negative = clockwise, 0 = no spin. On the black hole group leave 0 and spin through AsteroidDrift.spinSpeed there: this component only breathes the group scale.")]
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
        Quaternion baseRotation;
        bool cached;

        /// <summary>Game clock: absolute unscaled (or scaled) time since the play session started, the same for every level.</summary>
        float Now => unscaledTime ? Time.unscaledTime : Time.time;

        void Awake()
        {
            Cache();
        }

        void OnEnable()
        {
            Cache();
            if (Application.isPlaying) Apply();
        }

        /// <summary>Remembers the authored pose once, so the motion is always computed from the prefab values.</summary>
        void Cache()
        {
            if (cached) return;
            baseScale = transform.localScale;
            baseRotation = transform.rotation;
            cached = true;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            Apply();
        }

        /// <summary>Applies spin and grow at the current game time.</summary>
        void Apply()
        {
            if (baseScale == Vector3.zero) return;

            float now = Now;

            if (spinSpeed != 0f)
                transform.rotation = Quaternion.AngleAxis(spinSpeed * now, Vector3.forward) * baseRotation;

            float t;
            bool solo = growMode == GrowMode.Once;
            if (growDuration <= 0f) t = solo ? 1f : 0f;
            else
            {
                float phase = now / growDuration;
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
