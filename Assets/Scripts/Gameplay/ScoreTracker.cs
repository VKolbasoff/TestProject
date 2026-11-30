using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Score holder: points for the current level and for the whole run.
    /// Any score source (brick, life bonus, whatever comes next) calls Add().
    /// </summary>
    public class ScoreTracker : MonoBehaviour
    {
        [Tooltip("Points earned on the current level.")]
        public int levelScore;

        [Tooltip("Points earned across all levels.")]
        public int totalScore;

        /// <summary>How many points were added last time — for the HUD and effects.</summary>
        public int LastDelta { get; private set; }

        /// <summary>Award points.</summary>
        public void Add(int points)
        {
            if (points == 0) return;
            levelScore += points;
            totalScore += points;
            LastDelta = points;
        }

        /// <summary>Restart the level: level points reset, total points are kept.</summary>
        public void ResetLevel()
        {
            levelScore = 0;
            LastDelta = 0;
        }
    }
}
