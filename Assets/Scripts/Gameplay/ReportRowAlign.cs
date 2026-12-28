using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// Puts every piece of a report row on one horizontal line — the centre of its block.
    /// The layout group of the row centres the boxes the pieces are drawn in, but a 150 pt number and a
    /// 56 pt label still land at different heights inside their boxes, so the row reads as scattered.
    /// This component centres what is actually drawn instead: the glyph box of a text, the frame of a
    /// picture. It works in edit mode as well, so a row can be tuned without entering play mode.
    /// The strip that belongs to the row is left alone: it is placed by hand with its own offset.
    /// </summary>
    [ExecuteAlways]
    public class ReportRowAlign : MonoBehaviour
    {
        [Tooltip("Line every piece of this row is centred on, in units from the middle of the row. Move it to lift or lower the whole row content.")]
        public float centreY;

        [Tooltip("Centre the pieces themselves. Off = the layout group of the row keeps them where it puts them.")]
        public bool alignPieces = true;

        void OnEnable()
        {
            Apply();
        }

        void OnValidate()
        {
            Apply();
        }

        void LateUpdate()
        {
            Apply();
        }

        /// <summary>Moves every piece of the row so its drawn centre sits on the centre line.</summary>
        public void Apply()
        {
            if (!alignPieces) return;

            var row = transform as RectTransform;
            if (row == null) return;

            // A shifted text re-measures itself and the layout group may nudge it again, so the pass is
            // repeated until every piece sits on the line.
            for (int pass = 0; pass < 3; pass++)
            {
                bool moved = false;

                for (int i = 0; i < row.childCount; i++)
                {
                    var piece = row.GetChild(i) as RectTransform;
                    if (piece == null || !piece.gameObject.activeInHierarchy) continue;

                    // The strip is placed by hand with its own offset from the same centre line.
                    var layout = piece.GetComponent<LayoutElement>();
                    if (layout != null && layout.ignoreLayout) continue;

                    float drawn = DrawnCentre(piece, row);
                    if (float.IsNaN(drawn)) continue;

                    float shift = centreY - drawn;

                    // Nothing to do once the piece sits on the line: no writes, no dirty scene, no drift.
                    if (Mathf.Abs(shift) < 0.01f) continue;

                    piece.anchoredPosition = piece.anchoredPosition + new Vector2(0f, shift);
                    moved = true;
                }

                if (!moved) break;
            }
        }

        /// <summary>Where the middle of what is drawn sits, in the space of the row.</summary>
        static float DrawnCentre(RectTransform piece, RectTransform row)
        {
            var text = piece.GetComponent<TMP_Text>();
            if (text != null)
            {
                if (string.IsNullOrEmpty(text.text)) return float.NaN;

                // The ink of the letters, not the text box: the box reserves room for ascenders and
                // descenders nobody drew, and that room grows with the font size.
                if (!InkCentre(text, out float ink)) return float.NaN;

                Vector3 world = text.transform.TransformPoint(new Vector3(0f, ink, 0f));
                return row.InverseTransformPoint(world).y;
            }

            var graphic = piece.GetComponent<Graphic>();
            if (graphic != null && graphic.enabled)
            {
                Vector3 world = piece.TransformPoint(piece.rect.center);
                return row.InverseTransformPoint(world).y;
            }

            return float.NaN;
        }

        /// <summary>Middle of the drawn letters, in the local space of the text.</summary>
        static bool InkCentre(TMP_Text text, out float centre)
        {
            centre = 0f;

            // Rebuild the mesh only when TMP says the text changed: a plain ForceMeshUpdate on every
            // text of the report every frame is the heaviest per-frame work of the screen.
            if (text.havePropertiesChanged) text.ForceMeshUpdate();

            var info = text.textInfo;
            if (info == null) return false;

            float low = float.MaxValue;
            float high = float.MinValue;

            for (int i = 0; i < info.characterCount; i++)
            {
                var glyph = info.characterInfo[i];
                if (!glyph.isVisible) continue;

                float bottom = Mathf.Min(glyph.bottomLeft.y, glyph.bottomRight.y);
                float top = Mathf.Max(glyph.topLeft.y, glyph.topRight.y);

                if (bottom < low) low = bottom;
                if (top > high) high = top;
            }

            if (high <= low) return false;

            centre = (low + high) * 0.5f;
            return true;
        }
    }
}
