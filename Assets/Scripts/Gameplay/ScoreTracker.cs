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

        /// <summary>Award points. The score multiplier from active pickups is applied here.</summary>
        public void Add(int points)
        {
            Apply(points, true);
        }

        /// <summary>
        /// Award points that are already a final result, like the life bonus of the level report:
        /// no pickup multiplier is applied, the number says what it says.
        /// </summary>
        public void AddReport(int points)
        {
            Apply(points, false);
        }

        void Apply(int points, bool useMultiplier)
        {
            if (points == 0) return;

            if (useMultiplier)
            {
                var modifiers = ModifierService.Current;
                if (modifiers != null) points = Mathf.RoundToInt(points * modifiers.ScoreMultiplier);
            }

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
