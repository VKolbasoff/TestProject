namespace AstraBricks.Core
{
    /// <summary>
    /// Playfield and control parameters the simulation needs. A plain struct so the core stays
    /// free of UnityEngine and can be filled either from GameConfig or from a console runner.
    /// </summary>
    public struct FieldParams
    {
        public float Width;
        public float Height;
        public float WallThickness;

        public float BallRadius;
        public float BallSpeed;
        public float MaxDeviation;
        public float RandomDeviation;
        public float StartAngleSpread;

        public float PaddleWidth;
        public float PaddleHeight;
        public float PaddleHeightAboveBottom;
        public float PaddleBoundAngle;
        public float PaddleFollowTime;
        public float PaddleMaxCatchUpSpeed;

        /// <summary>
        /// Fixed bounce angle off the paddle, degrees from vertical. Above zero the contact point only
        /// picks the side; 0 = the regular contact-point angle from PaddleBoundAngle.
        /// </summary>
        public float FixedPaddleAngle;

        public float BrickHeight;
        public float BrickTopOffset;

        /// <summary>Neighbouring bricks the fireball blast takes out in addition to the touched one.</summary>
        public int FireballExtraBlocks;

        /// <summary>
        /// Fallback parameters for runners that cannot read GameConfig: the console simulator
        /// (Tools/SimConsole) and the editor menu. The numbers mirror Assets/Config/GameConfig.asset —
        /// keep them in sync when the asset changes. The game itself builds its parameters from the
        /// live config every frame (BallController.CurrentFieldParams), never from this method.
        /// </summary>
        public static FieldParams CreateDefault()
        {
            return new FieldParams
            {
                Width = 100f,
                Height = 170f,
                WallThickness = 2f,

                BallRadius = 2.5f,
                BallSpeed = 100f,
                MaxDeviation = 0.9f,
                RandomDeviation = 0.1f,
                StartAngleSpread = 5f,

                PaddleWidth = 30f,
                PaddleHeight = 5f,
                PaddleHeightAboveBottom = 12f,
                PaddleBoundAngle = 65f,
                PaddleFollowTime = 0.02f,
                PaddleMaxCatchUpSpeed = 500f,
                FixedPaddleAngle = 0f,

                BrickHeight = 5f,
                BrickTopOffset = 20f,

                FireballExtraBlocks = 1
            };
        }

        public float HalfWidth => Width * 0.5f;

        public float HalfHeight => Height * 0.5f;
    }
}
