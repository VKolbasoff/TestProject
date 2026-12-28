using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Moves a decor object across the camera view and brings it back from the opposite side once it has
    /// completely left the screen (a drifting asteroid or planet-like prop, no tiling), with optional spin.
    /// Drift runs on unscaled time, the same as the background layers, so it keeps moving while the game is paused.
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

        Camera ViewCamera
        {
            get
            {
                if (targetCamera != null) return targetCamera;
                if (cachedCamera == null) cachedCamera = Camera.main;
                return cachedCamera;
            }
        }

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            float dt = Time.unscaledDeltaTime;
            transform.position += (Vector3)(speed * dt);
            if (spinSpeed != 0f) transform.Rotate(0f, 0f, spinSpeed * dt, Space.Self);
            if (wrap) Wrap();
        }

        /// <summary>Once the sprite is fully outside the view, puts it just outside the opposite edge.</summary>
        void Wrap()
        {
            var cam = ViewCamera;
            if (cam == null || !cam.orthographic) return;
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return;

            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            Vector3 centre = cam.transform.position;

            // Unrotated sprite size in world units: the wrap happens when the picture itself has left the view.
            var scale = transform.lossyScale;
            var extents = new Vector2(
                sr.sprite.bounds.extents.x * Mathf.Abs(scale.x),
                sr.sprite.bounds.extents.y * Mathf.Abs(scale.y));

            Vector3 p = transform.position;
            if (p.x - extents.x > centre.x + halfW) p.x = centre.x - halfW - extents.x;
            else if (p.x + extents.x < centre.x - halfW) p.x = centre.x + halfW + extents.x;

            if (p.y - extents.y > centre.y + halfH) p.y = centre.y - halfH - extents.y;
            else if (p.y + extents.y < centre.y - halfH) p.y = centre.y + halfH + extents.y;

            transform.position = p;
        }
    }
}
