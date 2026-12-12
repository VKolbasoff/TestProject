using UnityEngine;

namespace AstraBricks
{
    /// <summary>Which GameConfig slot drives a background layer.</summary>
    public enum BackgroundSlot
    {
        /// <summary>Far layer: nebula.</summary>
        Far = 0,
        /// <summary>Near layer: planets.</summary>
        Near = 1
    }

    /// <summary>
    /// Endless background layer that scrolls texture UVs instead of moving the object.
    /// The quad covers the camera view, the material tiles the texture with wrap Repeat,
    /// so the pattern slides across the whole screen and never jumps at a tile seam.
    /// Requires a sprite material with the AstraBricks/Sprite Tiled Scroll shader.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public class BackgroundLayer : MonoBehaviour
    {
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        [Tooltip("Camera the layer is fitted to. Empty = Camera.main.")]
        public Camera targetCamera;

        [Tooltip("Sprite material with the AstraBricks/Sprite Tiled Scroll shader. Assigned to the renderer automatically.")]
        public Material material;

        [Tooltip("Game parameters asset. When assigned, the drift speed is taken from its Background section.")]
        public GameConfig config;

        [Tooltip("Which config slot drives this layer.")]
        public BackgroundSlot slot = BackgroundSlot.Far;

        [Tooltip("Fallback drift speed in world units per second, used when no GameConfig is assigned.")]
        public Vector2 scrollSpeed = new Vector2(0.6f, 0.2f);

        [Tooltip("Scale of one texture tile. 1 = sprite size as is, 2 = tile twice as large.")]
        public float tileScale = 1f;

        [Tooltip("Extra coverage in tiles around the view, so the quad always fills the screen.")]
        public float overscanTiles = 1f;

        [Tooltip("Texture zoom used by effects: 1 = as set, above 1 = the picture grows, below 1 = shrinks. Driven by BackgroundFocus.")]
        public float textureZoom = 1f;

        SpriteRenderer sr;
        Material runtimeMaterial;
        float spriteW = 1f;
        float spriteH = 1f;
        Vector2 lastTiling = new Vector2(-1f, -1f);
        Vector3 lastScale = Vector3.zero;

        /// <summary>Accumulated texture travel, so a zoom change never shifts the picture.</summary>
        Vector2 phase;

        float TileW => spriteW * Mathf.Max(0.0001f, tileScale);
        float TileH => spriteH * Mathf.Max(0.0001f, tileScale);

        /// <summary>Drift speed: from GameConfig when assigned, otherwise the local fallback.</summary>
        public Vector2 Speed
        {
            get
            {
                var cfg = config;
                if (cfg == null || cfg.background == null) return scrollSpeed;
                return slot == BackgroundSlot.Near ? cfg.background.nearSpeed : cfg.background.farSpeed;
            }
        }

        /// <summary>Tiling and offset live on a material instance in Play, on the shared asset in the editor.</summary>
        Material RenderMaterial
        {
            get
            {
                if (sr == null) return null;
                if (Application.isPlaying)
                {
                    if (runtimeMaterial == null) runtimeMaterial = sr.material;
                    return runtimeMaterial;
                }

                runtimeMaterial = null;
                return sr.sharedMaterial;
            }
        }

        void OnEnable()
        {
            sr = GetComponent<SpriteRenderer>();
            runtimeMaterial = null;
            ApplyMaterial();
            RefreshSpriteMetrics();
            Apply();
        }

        /// <summary>Puts the scrolling material on the renderer, so the scene always uses it.</summary>
        void ApplyMaterial()
        {
            if (sr == null || material == null) return;
            if (sr.sharedMaterial == material) return;

            sr.sharedMaterial = material;
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(sr);
#endif
        }

        void Update()
        {
            Apply();
            Scroll();
        }

        void RefreshSpriteMetrics()
        {
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return;
            spriteW = sr.sprite.bounds.size.x;
            spriteH = sr.sprite.bounds.size.y;
        }

        void Scroll()
        {
            if (!Application.isPlaying) return;

            Vector2 speed = Speed;
            if (speed == Vector2.zero) return;

            var material = RenderMaterial;
            if (material == null) return;

            // One repeat of the texture covers TileW * zoom world units, so the zoom slows the drift down.
            float zoom = Mathf.Max(0.01f, textureZoom);
            float tileW = Mathf.Max(0.0001f, TileW * zoom);
            float tileH = Mathf.Max(0.0001f, TileH * zoom);

            // Travel accumulates instead of being read off the clock: the day the zoom changes,
            // the picture keeps its place instead of jumping to another phase.
            float dt = Time.unscaledDeltaTime;
            phase.x = Mathf.Repeat(phase.x + speed.x * dt / tileW, 1f);
            phase.y = Mathf.Repeat(phase.y + speed.y * dt / tileH, 1f);

            // Minus: with a positive speed the picture drifts right, as it did when the object moved.
            // The half-of-the-change correction keeps the zoom growing out of the middle of the quad:
            // without it the picture would crawl towards the top right, because UV space starts
            // in the bottom left corner, not in the centre.
            var tiling = material.GetTextureScale(MainTexId);
            var centre = new Vector2(
                tiling.x * (zoom - 1f) * 0.5f,
                tiling.y * (zoom - 1f) * 0.5f);

            var offset = new Vector2(-phase.x + centre.x, -phase.y + centre.y);

            var current = material.GetTextureOffset(MainTexId);
            if (Mathf.Abs(current.x - offset.x) < 0.0000005f &&
                Mathf.Abs(current.y - offset.y) < 0.0000005f) return;

            material.SetTextureOffset(MainTexId, offset);
        }

        public void Apply()
        {
            RefreshSpriteMetrics();
            if (spriteW <= 0f || spriteH <= 0f) return;

            var cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null || !cam.orthographic) return;

            float viewH = 2f * cam.orthographicSize;
            float viewW = viewH * cam.aspect;

            float tileW = Mathf.Max(0.0001f, TileW);
            float tileH = Mathf.Max(0.0001f, TileH);

            // The quad is one sprite stretched to cover the view plus a margin in tiles.
            float worldW = viewW + tileW * overscanTiles * 2f;
            float worldH = viewH + tileH * overscanTiles * 2f;

            var scale = new Vector3(worldW / spriteW, worldH / spriteH, 1f);
            if ((scale - lastScale).sqrMagnitude > 0.000001f)
            {
                lastScale = scale;
                if (sr.drawMode != SpriteDrawMode.Simple) sr.drawMode = SpriteDrawMode.Simple;
                transform.localScale = scale;
            }

            // How many texture repeats fit into the quad: each repeat stays one tile wide.
            // The zoom is a UV multiplier, so the quad itself is left alone.
            float zoom = Mathf.Max(0.01f, textureZoom);
            var tiling = new Vector2(worldW / (tileW * zoom), worldH / (tileH * zoom));

            var material = RenderMaterial;
            if (material == null) return;

            if ((material.GetTextureScale(MainTexId) - tiling).sqrMagnitude > 0.000001f)
            {
                material.SetTextureScale(MainTexId, tiling);
                MarkDirty(material);
            }
        }

        /// <summary>In the editor, marks the material so the tiling is not lost.</summary>
        void MarkDirty(Material material)
        {
#if UNITY_EDITOR
            if (Application.isPlaying || material == null) return;
            UnityEditor.EditorUtility.SetDirty(material);
#endif
        }
    }
}
