using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Moves a decor object across the camera view and brings it back from the opposite side once it has
    /// completely left the screen (a drifting asteroid or planet-like prop, no tiling), with optional spin.
    /// Runs on unscaled game time, the same as the background layers, so it keeps moving while the game is
    /// paused. The position and the spin are read from the absolute game clock, not accumulated from the
    /// moment the object wakes up: a level reload or a restart continues the drift where it was instead of
    /// snapping the picture back to its authored spot.
    /// </summary>
    public class AsteroidDrift : MonoBehaviour
    {
        [Tooltip("Camera the wrap edges follow. Empty = Camera.main.")]
        public Camera targetCamera;

        [Tooltip("Drift speed in world units per second (x right, y up). Block 1 planets drift sideways at about 0.3.")]
        public Vector2 speed = new Vector2(0.3f, 0f);

        [Tooltip("Spin around Z in degrees per second. Positive = counterclockwise, negative = clockwise. 0 = no spin.")]
        public float spinSpeed = -6f;

        [Tooltip("Bring the object back from the opposite side once it has left the view.")]
        public bool wrap = true;

        SpriteRenderer sr;
        Camera cachedCamera;
        Vector3 basePosition;
        Quaternion baseRotation;
        bool cached;

        Camera ViewCamera
        {
            get
            {
                if (targetCamera != null) return targetCamera;
                if (cachedCamera == null) cachedCamera = Camera.main;
                return cachedCamera;
            }
        }

        /// <summary>Game clock: absolute unscaled time since the play session started, the same for every level.</summary>
        static float Now => Time.unscaledTime;

        void Awake()
        {
            Cache();
        }

        void OnEnable()
        {
            Cache();
            if (Application.isPlaying) Apply();
        }

        /// <summary>Remembers the authored pose once, so the drift is always computed from the prefab values.</summary>
        void Cache()
        {
            if (cached) return;
            sr = GetComponent<SpriteRenderer>();
            basePosition = transform.position;
            baseRotation = transform.rotation;
            cached = true;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            Apply();
        }

        void Apply()
        {
            float now = Now;
            Vector3 p = basePosition + (Vector3)(speed * now);

            if (spinSpeed != 0f)
                transform.rotation = Quaternion.AngleAxis(spinSpeed * now, Vector3.forward) * baseRotation;

            if (wrap) p = Wrap(p);
            transform.position = p;
        }

        /// <summary>Keeps the sprite in a band around the view: crossing one edge brings it back through the opposite one.</summary>
        Vector3 Wrap(Vector3 p)
        {
            var cam = ViewCamera;
            if (cam == null || !cam.orthographic) return p;
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return p;

            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            Vector3 centre = cam.transform.position;

            // Unrotated sprite size in world units: the wrap happens when the picture itself has left the view.
            var scale = transform.lossyScale;
            var extents = new Vector2(
                sr.sprite.bounds.extents.x * Mathf.Abs(scale.x),
                sr.sprite.bounds.extents.y * Mathf.Abs(scale.y));

            float spanX = 2f * (halfW + extents.x);
            float spanY = 2f * (halfH + extents.y);
            float left = centre.x - halfW - extents.x;
            float bottom = centre.y - halfH - extents.y;

            if (spanX > 0.0001f) p.x = left + Mathf.Repeat(p.x - left, spanX);
            if (spanY > 0.0001f) p.y = bottom + Mathf.Repeat(p.y - bottom, spanY);
            return p;
        }
    }
}
