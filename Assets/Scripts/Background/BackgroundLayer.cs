using UnityEngine;

namespace AstraBricks
{
    /// <summary>Which GameConfig slot drives a background layer.</summary>
    public enum BackgroundSlot
    {
        /// <summary>Far layer: nebula.</summary>
        Far = 0,
        /// <summary>Near layer: planets.</summary>
        Near = 1,
        /// <summary>Second near layer: another strip over the first one (for example a second asteroid belt) with its own drift.</summary>
        Near2 = 2,
        /// <summary>Third near layer: one more strip with its own drift.</summary>
        Near3 = 3
    }

    /// <summary>
    /// Endless background layer that scrolls texture UVs instead of moving the object.
    /// The quad covers the camera view, the material tiles the texture with wrap Repeat,
    /// so the pattern slides across the whole screen and never jumps at a tile seam.
    /// Requires a sprite material with the AstraBricks/Sprite Tiled Scroll shader. Every layer that has
    /// its own drift or its own sprite slice (a band out of a sheet) keeps its own material asset;
    /// tiling, offset, sprite UV rectangle and texel size live on that material (in Play the renderer
    /// works on its own material instance, as before).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public class BackgroundLayer : MonoBehaviour
    {
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int SpriteUvId = Shader.PropertyToID("_SpriteUV");
        static readonly int SpriteTexelId = Shader.PropertyToID("_SpriteTexel");

        [Tooltip("Camera the layer is fitted to. Empty = Camera.main.")]
        public Camera targetCamera;

        [Tooltip("Sprite material with the AstraBricks/Sprite Tiled Scroll shader. Assigned to the renderer automatically.")]
        public Material material;

        [Tooltip("Game parameters asset. When assigned, the drift speed is taken from its Background section.")]
        public GameConfig config;

        [Tooltip("Which config slot drives this layer.")]
        public BackgroundSlot slot = BackgroundSlot.Far;

        [Tooltip("Fallback drift speed in world units per second, used when no GameConfig is assigned (block background prefabs keep their own speed here).")]
        public Vector2 scrollSpeed = new Vector2(0.6f, 0.2f);

        [Tooltip("Scale of one texture tile. 1 = sprite size as is, 2 = tile twice as large.")]
        public float tileScale = 1f;

        [Tooltip("Extra coverage in tiles around the view, so the quad always fills the screen.")]
        public float overscanTiles = 1f;

        [Tooltip("Cover the whole view with the tiled picture (on). Off = strip mode: the sprite keeps its own height " +
                 "and tiles only sideways, so one band (for example one asteroid belt sliced out of a sheet) crosses " +
                 "the screen as a single strip. Place the strip with this object's Y position.")]
        public bool fillView = true;

        [Tooltip("Texture zoom used by effects: 1 = as set, above 1 = the picture grows, below 1 = shrinks. Driven by BackgroundFocus.")]
        public float textureZoom = 1f;

        [Tooltip("Report zoom of this layer, used when no GameConfig is assigned (block background prefabs): picture size multiplier while the report runs. Above 1 the picture grows, below 1 shrinks, 1 = the layer does not zoom.")]
        public float reportZoom = 1f;

        SpriteRenderer sr;
        Material runtimeMaterial;
        Sprite metricsSprite;
        Rect metricsRect;
        int metricsTexW;
        int metricsTexH;
        Camera cachedCamera;
        float spriteW = 1f;
        float spriteH = 1f;
        Vector3 lastScale = Vector3.zero;
        Vector4 spriteUv = new Vector4(0f, 0f, 1f, 1f);
        Vector4 spriteTexel = new Vector4(0f, 0f, 0f, 0f);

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
            metricsSprite = null;
            ApplyMaterial();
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

            // The size is read once per sprite: Apply runs every frame for live tuning. A reimported sheet
            // keeps the same Sprite object, so the slice rectangle and the texture size are compared too:
            // after a slice was edited in the Sprite Editor the rectangle moves while the object stays.
            var rect = sr.sprite.textureRect;
            var texture = sr.sprite.texture;
            int texW = texture != null ? texture.width : 0;
            int texH = texture != null ? texture.height : 0;
            if (sr.sprite == metricsSprite && rect == metricsRect && texW == metricsTexW && texH == metricsTexH) return;

            metricsSprite = sr.sprite;
            metricsRect = rect;
            metricsTexW = texW;
            metricsTexH = texH;
            spriteW = sr.sprite.bounds.size.x;
            spriteH = sr.sprite.bounds.size.y;

            // UV rectangle of the sprite inside its texture: a sprite sliced out of a sheet (an atlas part)
            // tells the shader to tile only its own rectangle instead of the whole texture.
            if (texW > 0 && texH > 0)
            {
                spriteUv = new Vector4(rect.x / texW, rect.y / texH, rect.width / texW, rect.height / texH);
                spriteTexel = new Vector4(1f / texW, 1f / texH, texW, texH);
            }
        }

        /// <summary>Writes the sprite UV rectangle and texel size into the material the renderer draws with.</summary>
        void ApplySpriteRect(Material target)
        {
            if (target == null || !target.HasProperty(SpriteUvId)) return;
            if ((target.GetVector(SpriteUvId) - spriteUv).sqrMagnitude > 0.000001f ||
                (target.GetVector(SpriteTexelId) - spriteTexel).sqrMagnitude > 0.000001f)
            {
                target.SetVector(SpriteUvId, spriteUv);
                target.SetVector(SpriteTexelId, spriteTexel);
                MarkDirty(target);
            }
        }

        /// <summary>Assigned camera, or Camera.main looked up once and re-found only when it is gone.</summary>
        Camera ViewCamera
        {
            get
            {
                if (targetCamera != null) return targetCamera;
                if (cachedCamera == null) cachedCamera = Camera.main;
                return cachedCamera;
            }
        }

        void Scroll()
        {
            if (!Application.isPlaying) return;

            Vector2 speed = Speed;
            // A strip tiles sideways only: vertical drift would slide the strip out of its band.
            if (!fillView) speed.y = 0f;
            if (speed == Vector2.zero) return;

            var target = RenderMaterial;
            if (target == null) return;

            // One repeat of the texture covers TileW * zoom world units, so the zoom slows the drift down.
            float zoom = Mathf.Max(0.01f, textureZoom);
            float tileW = Mathf.Max(0.0001f, TileW * zoom);
            float tileH = Mathf.Max(0.0001f, TileH * zoom);

            // Travel accumulates instead of being read off the clock: the day the zoom changes,
            // the picture keeps its place instead of jumping to another phase. It is kept in the shared
            // BackgroundClock, so a scene reload (next level, restart) does not reset the drift.
            float dt = Time.unscaledDeltaTime;
            BackgroundClock.Advance(slot, new Vector2(speed.x * dt / tileW, speed.y * dt / tileH));
            var phase = BackgroundClock.Read(slot);

            // Minus: with a positive speed the picture drifts right, as it did when the object moved.
            // The half-of-the-change correction keeps the zoom growing out of the middle of the quad:
            // without it the picture would crawl towards the top right, because UV space starts
            // in the bottom left corner, not in the centre.
            var tiling = target.GetTextureScale(MainTexId);
            var centre = new Vector2(
                tiling.x * (zoom - 1f) * 0.5f,
                tiling.y * (zoom - 1f) * 0.5f);

            // A strip has no vertical travel: its own phase would leave the band rectangle.
            float phaseY = fillView ? phase.y : 0f;
            var offset = new Vector2(-phase.x + centre.x, -phaseY + centre.y);

            var current = target.GetTextureOffset(MainTexId);
            if (Mathf.Abs(current.x - offset.x) < 0.0000005f &&
                Mathf.Abs(current.y - offset.y) < 0.0000005f) return;

            target.SetTextureOffset(MainTexId, offset);
        }

        public void Apply()
        {
            RefreshSpriteMetrics();
            if (spriteW <= 0f || spriteH <= 0f) return;

            var cam = ViewCamera;
            if (cam == null || !cam.orthographic) return;

            float viewH = 2f * cam.orthographicSize;
            float viewW = viewH * cam.aspect;

            float tileW = Mathf.Max(0.0001f, TileW);
            float tileH = Mathf.Max(0.0001f, TileH);

            // The quad is one sprite stretched to cover the view plus a margin in tiles. A strip keeps one
            // picture height (scaled by the texture zoom) instead and lets the picture tile sideways only.
            float zoom = Mathf.Max(0.01f, textureZoom);
            float worldW = viewW + tileW * overscanTiles * 2f;
            float worldH = fillView ? viewH + tileH * overscanTiles * 2f : tileH * zoom;

            var scale = new Vector3(worldW / spriteW, worldH / spriteH, 1f);
            // Compares with the scale the object actually has: a prefab can arrive with a scale of its own
            // (saved while the editor was previewing it), so the cached value alone would leave the quad unfitted.
            if ((transform.localScale - scale).sqrMagnitude > 0.000001f || (scale - lastScale).sqrMagnitude > 0.000001f)
            {
                lastScale = scale;
                if (sr.drawMode != SpriteDrawMode.Simple) sr.drawMode = SpriteDrawMode.Simple;
                transform.localScale = scale;
            }

            // How many texture repeats fit into the quad: each repeat stays one tile wide.
            // The zoom is a UV multiplier, so the quad itself is left alone. A strip keeps exactly
            // one picture height vertically, so only the chosen band is shown.
            var tiling = new Vector2(worldW / (tileW * zoom), fillView ? worldH / (tileH * zoom) : 1f);

            var target = RenderMaterial;
            if (target == null || !target.HasProperty(MainTexId)) return;

            ApplySpriteRect(target);

            if ((target.GetTextureScale(MainTexId) - tiling).sqrMagnitude > 0.000001f)
            {
                target.SetTextureScale(MainTexId, tiling);
                MarkDirty(target);
            }
        }

        /// <summary>In the editor, marks the material so the values written into it are not lost.</summary>
        void MarkDirty(Material target)
        {
#if UNITY_EDITOR
            if (Application.isPlaying || target == null) return;
            UnityEditor.EditorUtility.SetDirty(target);
#endif
        }
    }
}
