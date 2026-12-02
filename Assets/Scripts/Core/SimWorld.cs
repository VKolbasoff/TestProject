namespace AstraBricks.Core
{
    /// <summary>Everything a simulated ball needs: the brick grid, the field numbers and the paddle.</summary>
    public sealed class SimWorld
    {
        public LevelGrid Grid;
        public FieldParams Field;
        public PaddleState Paddle;

        public static SimWorld Create(in FieldParams field, LevelMask mask)
        {
            float cellWidth = field.Width / mask.Cols;
            float left = -field.HalfWidth;
            float top = field.HalfHeight - field.BrickTopOffset;

            return new SimWorld
            {
                Field = field,
                Grid = new LevelGrid(mask, cellWidth, field.BrickHeight, left, top),
                Paddle = PaddleState.Create(field)
            };
        }

        /// <summary>Puts the grid and the paddle back to their initial state for another run.</summary>
        public void Reset()
        {
            Grid.Reset();
            Paddle.X = 0f;
        }

        /// <summary>Field bottom in world units (the paddle and the ball loss line are measured from it).</summary>
        public float Bottom => -Field.HalfHeight;
    }
}
