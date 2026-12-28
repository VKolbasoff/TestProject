using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Makes the background step back while the level report runs: the planets grow and the nebula
    /// shrinks, so the report reads as a separate layer over a pushed-away field.
    /// The zoom is a UV multiplier on the layer material, so the quad, its transform scale and the
    /// tiling maths of <see cref="BackgroundLayer"/> stay untouched. The numbers live in
    /// GameConfig.background, everything runs on unscaled time.
    /// </summary>
    public class BackgroundFocus : MonoBehaviour
    {
        static BackgroundFocus current;

        [Tooltip("Layer with the planets: it grows while the report runs. Empty = the layer with the Near slot.")]
        public BackgroundLayer nearLayer;

        [Tooltip("Layer with the nebula: it shrinks while the report runs. Empty = the layer with the Far slot.")]
        public BackgroundLayer farLayer;

        float nearBase = 1f;
        float farBase = 1f;
        float weight;
        float target;
        float moveTime = 0.5f;
        BackgroundReportScale[] scalers;

        /// <summary>Focus of the scene, or null when there is none: the background then stays as it is.</summary>
        public static BackgroundFocus Current
        {
            get
            {
                // A static reference can survive as a destroyed object after a domain reload,
                // so it is re-found when needed instead of staying dead for the whole session.
                if (current == null) current = FindAnyObjectByType<BackgroundFocus>();
                return current;
            }
        }

        /// <summary>Zoom numbers come from the config the layers already carry.</summary>
        GameConfig Cfg
        {
            get
            {
                var layer = nearLayer != null ? nearLayer : farLayer;
                return GameConfig.Resolve(layer != null ? layer.config : null);
            }
        }

        void Awake()
        {
            current = this;
            ReadLayers();
        }

        void OnEnable()
        {
            current = this;
            ReadLayers();
        }

        void OnDestroy()
        {
            if (current == this) current = null;
        }

        /// <summary>
        /// Steps the background back for the report. The zoom starts from nothing and reaches the configured
        /// value over the given time, which is the length of the report itself.
        /// </summary>
        public void Focus(float duration)
        {
            moveTime = Mathf.Max(0.01f, duration);
            target = 1f;
        }

        /// <summary>Puts the background back where it was: the report is over.</summary>
        public void Release()
        {
            moveTime = Mathf.Max(0.01f, Cfg.background.reportZoomTime);
            target = 0f;
        }

        /// <summary>Finds the layers by their config slot and remembers their own texture zoom.</summary>
        void ReadLayers()
        {
            if (nearLayer == null || farLayer == null)
            {
                foreach (var layer in FindObjectsByType<BackgroundLayer>(FindObjectsInactive.Exclude))
                {
                    if (layer == null) continue;

                    if (layer.slot == BackgroundSlot.Near && nearLayer == null) nearLayer = layer;
                    else if (layer.slot == BackgroundSlot.Far && farLayer == null) farLayer = layer;
                }
            }

            if (nearLayer != null) nearBase = nearLayer.textureZoom;
            if (farLayer != null) farBase = farLayer.textureZoom;
        }

        void Update()
        {
            if (Mathf.Approximately(weight, target)) return;

            weight = Mathf.MoveTowards(weight, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, moveTime));
            Apply(weight);
        }

        /// <summary>Writes the current zoom into the layers, with a soft start and end.</summary>
        void Apply(float k)
        {
            float eased = k * k * (3f - 2f * k);
            var settings = Cfg.background;

            if (nearLayer != null)
                nearLayer.textureZoom = nearBase * Mathf.Lerp(1f, Mathf.Max(0.01f, ReportZoom(nearLayer, settings.reportNearZoom)), eased);

            if (farLayer != null)
                farLayer.textureZoom = farBase * Mathf.Lerp(1f, Mathf.Max(0.01f, ReportZoom(farLayer, settings.reportFarZoom)), eased);

            ApplyScalers(eased);
        }

        /// <summary>
        /// Composed background pieces (for example the black hole of the fourth block) grow and shrink with
        /// the same weight as the layers. Found on demand: block backgrounds are spawned after this object wakes up.
        /// </summary>
        void ApplyScalers(float eased)
        {
            bool any = false;
            if (scalers != null)
            {
                for (int i = 0; i < scalers.Length; i++)
                {
                    if (scalers[i] != null) { any = true; break; }
                }
            }
            if (!any) scalers = FindObjectsByType<BackgroundReportScale>(FindObjectsInactive.Include);
            if (scalers == null) return;

            for (int i = 0; i < scalers.Length; i++)
            {
                var scaler = scalers[i];
                if (scaler != null) scaler.Apply(eased);
            }
        }

        /// <summary>Report zoom of a layer: its own value when it carries no config (block background prefabs), otherwise the config one.</summary>
        static float ReportZoom(BackgroundLayer layer, float fromConfig)
        {
            return layer.config != null ? fromConfig : layer.reportZoom;
        }
    }
}
