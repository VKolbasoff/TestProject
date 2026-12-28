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

        /// <summary>
        /// Award points. Negative points take points off (a debuff pickup): the level score never drops
        /// below zero, a penalty takes only what the level has earned so far. The score multiplier from
        /// active pickups is applied here, to gains and penalties alike.
        /// </summary>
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

            // The level score never goes below zero: a penalty takes only what the level has earned so far.
            if (points < 0)
            {
                int taken = Mathf.Min(-points, Mathf.Max(0, levelScore));
                if (taken <= 0) return;
                points = -taken;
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
