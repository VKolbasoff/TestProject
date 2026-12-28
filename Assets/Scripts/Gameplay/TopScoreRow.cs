using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// One level line of the statistics screen: the level tile (the same numbered level icon as on the
    /// block select), the briefing stars — an empty frame with the earned star on top — and the
    /// six-digit best score. A level not passed yet is dimmed and keeps empty frames and a zero score.
    /// </summary>
    public class TopScoreRow : MonoBehaviour
    {
        [Tooltip("Earned stars of the briefing look, left to right: each one is a star drawn over its empty frame. A star not earned stays off, so only the frame shows.")]
        public Image[] stars = new Image[0];

        [Tooltip("Six-digit best score of the level, zero padded.")]
        public TMP_Text score;

        [Tooltip("Group that dims the whole row of a level that has not been passed yet.")]
        public CanvasGroup group;

        [Header("Look")]
        [Tooltip("Row opacity for a level that has not been passed yet.")]
        [Range(0f, 1f)]
        public float notPassedAlpha = 0.4f;

        /// <summary>Shows one level: whether it is passed, its stars and its best score.</summary>
        public void Apply(bool passed, int earnedStars, int bestScore)
        {
            int starCount = stars != null ? stars.Length : 0;
            int earned = passed ? Mathf.Clamp(earnedStars, 0, starCount) : 0;
            for (int i = 0; i < starCount; i++)
            {
                if (stars[i] == null) continue;

                bool on = i < earned;
                if (stars[i].gameObject.activeSelf != on) stars[i].gameObject.SetActive(on);
            }

            if (score != null) score.text = string.Format("{0:000000}", passed ? Mathf.Max(0, bestScore) : 0);
            if (group != null) group.alpha = passed ? 1f : notPassedAlpha;
        }
    }
}
