using TMPro;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Look of a HUD text, taken from the score style: font, colour and the whole outline set.
    /// Written the same way the score itself does it — into the shared material in the editor, so the
    /// tweaks are saved in the scene, and into the material instance in Play mode, so the font asset
    /// is never modified while the game runs.
    /// </summary>
    public static class HudTextStyle
    {
        /// <summary>Applies font, size, colour and outline of the given style. Null style leaves the text as is.</summary>
        public static void Apply(TMP_Text text, TextStyle style, TMP_FontAsset font, float fontSize)
        {
            if (text == null) return;

            // Changing the font replaces the material, so the font goes first and the outline after it.
            if (font != null && text.font != font) text.font = font;

            if (fontSize > 0f) text.fontSize = fontSize;

            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;

            if (style == null) return;

            text.color = style.color;

            var material = Application.isPlaying ? text.fontMaterial : text.fontSharedMaterial;
            if (material == null) return;

            if (material.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                float width = Mathf.Clamp01(style.outlineWidth);
                material.SetFloat(ShaderUtilities.ID_OutlineWidth, width);

                // Without this keyword the TMP mobile shader ignores the outline thickness.
                if (width > 0f) material.EnableKeyword("OUTLINE_ON");
                else material.DisableKeyword("OUTLINE_ON");
            }

            if (material.HasProperty(ShaderUtilities.ID_OutlineColor))
                material.SetColor(ShaderUtilities.ID_OutlineColor, style.outlineColor);

            if (material.HasProperty(ShaderUtilities.ID_OutlineSoftness))
                material.SetFloat(ShaderUtilities.ID_OutlineSoftness, Mathf.Clamp01(style.outlineSoftness));

            if (material.HasProperty(ShaderUtilities.ID_FaceDilate))
                material.SetFloat(ShaderUtilities.ID_FaceDilate, Mathf.Clamp(style.faceDilate, -1f, 1f));
        }
    }
}
