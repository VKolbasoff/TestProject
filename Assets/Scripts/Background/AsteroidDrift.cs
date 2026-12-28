using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Moves a decor object across the camera view and brings it back from the opposite side once it has
    /// completely left the screen (a drifting asteroid, planet-like prop, or a whole composed group such as
    /// the black hole with its sphere and particle systems), with optional spin. Runs on unscaled game time,
    /// the same as the background layers, so it keeps moving while the game is paused. The position and the
    /// spin are read from the absolute game clock, not accumulated from the moment the object wakes up: a
    /// level reload or a restart continues the drift where it was instead of snapping the picture back to
    /// its authored spot. The wrap edges follow the renderers of this object and its children, so a group
    /// leaves and re-enters the screen as one piece.
    /// </summary>
    public class AsteroidDrift : MonoBehaviour
    {
        [Tooltip("Camera the wrap edges follow. Empty = Camera.main.")]
        public Camera targetCamera;

        [Tooltip("Drift speed in world units per second (x right, y up). Block 1 planets drift sideways at about 0.3.")]
        public Vector2 speed = new Vector2(0.3f, 0f);

        [Tooltip("Spin around Z in degrees per second. Positive = counterclockwise, negative = clockwise. 0 = no spin. Ignored when the same object has SpinAndGrow: that component owns the spin of the group.")]
        public float spinSpeed = -6f;

        [Tooltip("Bring the object back from the opposite side once it has left the view.")]
        public bool wrap = true;

        Camera cachedCamera;
        Vector3 basePosition;
        Quaternion baseRotation;
        SpinAndGrow groupSpin;
        bool cached;

        /// <summary>Spin is skipped when SpinAndGrow drives this object (the black hole group): one owner per transform.</summary>
        float OwnSpin => groupSpin != null ? 0f : spinSpeed;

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
            basePosition = transform.position;
            baseRotation = transform.rotation;
            groupSpin = GetComponent<SpinAndGrow>();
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

            // Half size of everything drawn here and below, measured before this frame's move.
            Vector2 extents = wrap ? LocalExtents() : Vector2.zero;

            if (OwnSpin != 0f)
                transform.rotation = Quaternion.AngleAxis(OwnSpin * now, Vector3.forward) * baseRotation;

            if (wrap) p = Wrap(p, extents);
            transform.position = p;
        }

        /// <summary>
        /// Half extents of the drawn content around this transform: its own sprite and every renderer in
        /// children (a composed group leaves the screen only when its farthest part is out). Rotation is
        /// ignored on purpose: the spin must not make the wrap edge breathe.
        /// </summary>
        Vector2 LocalExtents()
        {
            Vector3 origin = transform.position;
            Vector2 half = Vector2.zero;
            bool any = false;

            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;

                Vector2 h;
                Vector3 centre;
                var s = r.transform.lossyScale;
                var spriteRenderer = r as SpriteRenderer;
                if (spriteRenderer != null && spriteRenderer.sprite != null)
                {
                    var b = spriteRenderer.sprite.bounds;
                    h = new Vector2(b.extents.x * Mathf.Abs(s.x), b.extents.y * Mathf.Abs(s.y));
                    centre = spriteRenderer.transform.TransformPoint(b.center);
                }
                else
                {
                    var b = r.localBounds;
                    if (b.size.sqrMagnitude <= 0f) continue;
                    h = new Vector2(b.extents.x * Mathf.Abs(s.x), b.extents.y * Mathf.Abs(s.y));
                    centre = r.transform.TransformPoint(b.center);
                }

                var d = new Vector2(Mathf.Abs(centre.x - origin.x) + h.x, Mathf.Abs(centre.y - origin.y) + h.y);
                half = any ? Vector2.Max(half, d) : d;
                any = true;
            }

            return any ? half : Vector2.zero;
        }

        /// <summary>Keeps the object in a band around the view: crossing one edge brings it back through the opposite one.</summary>
        Vector3 Wrap(Vector3 p, Vector2 extents)
        {
            var cam = ViewCamera;
            if (cam == null || !cam.orthographic) return p;

            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            Vector3 centre = cam.transform.position;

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
