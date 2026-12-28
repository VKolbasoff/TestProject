using UnityEngine;

namespace AstraBricks
{
    /// <summary>What the player did in one level. Filled at the finish and handed to the rating.</summary>
    public struct LevelResult
    {
        /// <summary>Seconds from the first launch of the level to the finish.</summary>
        public float Time;

        /// <summary>Balls that fell below the field during the level.</summary>
        public int BallLosses;

        /// <summary>Breakable bricks still standing. Above zero means the level is not finished.</summary>
        public int BreakableLeft;

        /// <summary>Stable bricks still standing. They never hold the level, they are a bonus target.</summary>
        public int StableLeft;

        /// <summary>Lives left at the finish. They are worth bonus points in the brief report.</summary>
        public int Lives;

        /// <summary>Level score at the finish.</summary>
        public int Score;
    }

    /// <summary>
    /// Stars for a finished level. One for finishing, one for finishing without losing a ball (only when
    /// the rating asks for it), one for finishing inside the par time. Kept free of scene state, so the
    /// level simulator can rate a run too, with its own choice about the ball-loss star.
    /// </summary>
    public static class LevelRating
    {
        public const int MaxStars = 3;

        /// <summary>
        /// Stars for a finished level, 0 when it was not finished at all.
        /// <paramref name="starForNoBallLoss"/> comes from the rating settings: with it off, losing a ball
        /// costs the player nothing.
        /// </summary>
        public static int Stars(in LevelResult result, float parTimeSeconds, bool starForNoBallLoss)
        {
            if (result.BreakableLeft > 0) return 0;

            int stars = 1;

            if (starForNoBallLoss && result.BallLosses <= 0) stars++;

            if (parTimeSeconds > 0f && result.Time <= parTimeSeconds) stars++;

            return Mathf.Clamp(stars, 0, MaxStars);
        }

        /// <summary>
        /// Bonus for the time left on the clock: whole seconds left times the rate per second,
        /// nothing once the clock is gone.
        /// </summary>
        public static int TimeBonus(float secondsLeft, int pointsPerSecondLeft)
        {
            return Mathf.FloorToInt(Mathf.Max(0f, secondsLeft)) * Mathf.Max(0, pointsPerSecondLeft);
        }

        /// <summary>Bonus for the lives left at the finish: lives times the rate per life.</summary>
        public static int LifeBonus(int lives, int pointsPerLife)
        {
            return Mathf.Clamp(lives, 0, 999) * Mathf.Max(0, pointsPerLife);
        }

        /// <summary>Star row like "★★☆" for a HUD label.</summary>
        public static string Row(int stars, string filled, string empty)
        {
            int earned = Mathf.Clamp(stars, 0, MaxStars);

            var builder = new System.Text.StringBuilder(MaxStars * 2);
            for (int i = 0; i < MaxStars; i++) builder.Append(i < earned ? filled : empty);

            return builder.ToString();
        }
    }
}
