using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Orthographic camera that fits a fixed-size playfield (field width x height in world units)
    /// to the screen by the tighter side. Extra space around the field goes to the background,
    /// the field itself is centered on the origin.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public class PlayfieldCamera : MonoBehaviour
    {
        [Tooltip("Game parameters asset. When assigned, the field size is taken from it.")]
        public GameConfig config;

        [Tooltip("Playfield width in world units. 100 units = 100% of the field width.")]
        public float fieldWidth = 100f;

        [Tooltip("Playfield height in world units.")]
        public float fieldHeight = 170f;

        Camera cam;

        static PlayfieldCamera current;

        float shakeAmount;
        float shakeDuration;
        float shakeElapsed;
        float shakeFrequency;
        Vector2 shakeOffset;

        /// <summary>Camera in the scene, or null when the scene has none.</summary>
        public static PlayfieldCamera Current
        {
            get
            {
                if (current == null) current = FindAnyObjectByType<PlayfieldCamera>();
                return current;
            }
        }

        /// <summary>How far the camera is kicked away from its rest position, units.</summary>
        public Vector2 ShakeOffset => shakeOffset;

        public Camera Camera => cam != null ? cam : (cam = GetComponent<Camera>());

        /// <summary>Visible width in world units at the current aspect ratio.</summary>
        public float ViewWidth => 2f * Camera.orthographicSize * Camera.aspect;

        /// <summary>Visible height in world units.</summary>
        public float ViewHeight => 2f * Camera.orthographicSize;

        void OnEnable()
        {
            current = this;
            Apply();
        }

        void OnDisable()
        {
            if (current == this) current = null;
        }

        void LateUpdate()
        {
            UpdateShake(Application.isPlaying ? Time.deltaTime : 0f);
            Apply();
        }

        /// <summary>
        /// Kicks the camera away from its rest position and lets it settle.
        /// Used for debuff feedback; the shake is purely visual, the field itself never moves.
        /// </summary>
        public void Shake(float amount, float duration, float frequency)
        {
            if (amount <= 0f || duration <= 0f) return;

            shakeAmount = amount;
            shakeDuration = duration;
            shakeFrequency = Mathf.Max(1f, frequency);
            shakeElapsed = 0f;
        }

        void UpdateShake(float dt)
        {
            if (shakeElapsed >= shakeDuration)
            {
                shakeOffset = Vector2.zero;
                return;
            }

            if (dt > 0f) shakeElapsed += dt;
            float t = Mathf.Clamp01(shakeElapsed / Mathf.Max(0.01f, shakeDuration));

            if (t >= 1f)
            {
                shakeElapsed = shakeDuration;
                shakeOffset = Vector2.zero;
                return;
            }

            // Decaying jolt: strongest on the first frames, then quickly settles.
            float decay = (1f - t) * (1f - t);
            float phase = shakeElapsed * Mathf.PI * 2f * shakeFrequency;
            shakeOffset = new Vector2(Mathf.Sin(phase), Mathf.Cos(phase * 1.37f)) * shakeAmount * decay;
        }

        float Width => config != null ? config.field.width : fieldWidth;
        float Height => config != null ? config.field.height : fieldHeight;

        public void Apply()
        {
            var c = Camera;
            float width = Width;
            float height = Height;
            if (c == null || width <= 0f || height <= 0f) return;

            float aspect = c.aspect > 0f ? c.aspect : 9f / 16f;

            c.orthographic = true;
            c.orthographicSize = Mathf.Max(height * 0.5f, (width * 0.5f) / aspect);

            var t = c.transform;
            var p = t.position;
            t.position = new Vector3(shakeOffset.x, shakeOffset.y, p.z);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0f, 1f, 1f, 0.8f);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(Width, Height, 0.01f));
        }
    }
}
