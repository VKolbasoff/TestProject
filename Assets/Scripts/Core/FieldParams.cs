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

        public float BrickHeight;
        public float BrickTopOffset;

        /// <summary>
        /// Mirror of Assets/Config/GameConfig.asset, so the simulator measures the real game and not stale code defaults.
        /// Keep in sync when the asset changes.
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

                PaddleWidth = 25f,
                PaddleHeight = 5f,
                PaddleHeightAboveBottom = 12f,
                PaddleBoundAngle = 65f,
                PaddleFollowTime = 0.03f,
                PaddleMaxCatchUpSpeed = 300f,

                BrickHeight = 5f,
                BrickTopOffset = 15f
            };
        }

        public float HalfWidth => Width * 0.5f;

        public float HalfHeight => Height * 0.5f;
    }
}
