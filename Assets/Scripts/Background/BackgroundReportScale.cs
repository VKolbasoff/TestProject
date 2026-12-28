using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Scales a group of background objects around one pivot while the level report runs, so a composed
    /// backdrop piece (for example the black hole of the fourth block) grows with the report the same way
    /// the tiled layers zoom through <see cref="BackgroundLayer.textureZoom"/>.
    /// Driven by <see cref="BackgroundFocus"/>: weight 0 = authored layout, 1 = report scale.
    /// Only x and y are scaled: depth stays where the composition put it, so the layered parts keep cutting
    /// each other and the field in front the same way. Particle systems follow their own transform, so their
    /// settings (scaling mode, simulation space, sizes) are left untouched.
    /// </summary>
    public class BackgroundReportScale : MonoBehaviour
    {
        [Tooltip("Scale multiplier of the group while the report runs. 1 = the group stays as it is.")]
        public float reportScale = 1.3f;

        [Tooltip("Objects scaled around the pivot: sprites, meshes, particle systems. Their z position and z scale are kept.")]
        public Transform[] parts = new Transform[0];

        [Tooltip("Scaling centre. Empty = this object.")]
        public Transform pivot;

        Vector3[] basePositions = new Vector3[0];
        Vector3[] baseScales = new Vector3[0];

        void OnEnable()
        {
            Cache();
        }

        /// <summary>Remembers the authored layout; the report only multiplies it.</summary>
        void Cache()
        {
            int count = parts != null ? parts.Length : 0;
            basePositions = new Vector3[count];
            baseScales = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                var part = parts[i];
                if (part == null) continue;
                basePositions[i] = part.localPosition;
                baseScales[i] = part.localScale;
            }
        }

        /// <summary>0 = authored layout, 1 = report scale; anything between is a smooth step driven by the report.</summary>
        public void Apply(float weight)
        {
            if (parts == null) return;
            if (basePositions == null || basePositions.Length != parts.Length) Cache();

            float factor = Mathf.LerpUnclamped(1f, reportScale, Mathf.Clamp01(weight));
            float centreX = pivot != null ? pivot.localPosition.x : transform.localPosition.x;
            float centreY = pivot != null ? pivot.localPosition.y : transform.localPosition.y;

            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (part == null) continue;

                var position = basePositions[i];
                position.x = centreX + (basePositions[i].x - centreX) * factor;
                position.y = centreY + (basePositions[i].y - centreY) * factor;
                part.localPosition = position;

                var scale = baseScales[i];
                scale.x *= factor;
                scale.y *= factor;
                part.localScale = scale;
            }
        }
    }
}
