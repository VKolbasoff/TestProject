namespace AstraBricks.Core
{
    /// <summary>Everything a simulated ball needs: the brick grid, the field numbers and the paddle.</summary>
    public sealed class SimWorld
    {
        public LevelGrid Grid;
        public FieldParams Field;
        public PaddleState Paddle;

        /// <summary>Pickup tokens and active effects of the current run. Null when the run has no pickups.</summary>
        public PickupState Pickups;

        /// <summary>World with the code-default rules: the fallback when no catalogue is around.</summary>
        public static SimWorld Create(in FieldParams field, LevelMask mask)
        {
            return Create(field, mask, SimRules.CreateDefault());
        }

        /// <summary>
        /// World built the same way the game builds it: every mask symbol is mapped to a brick type of
        /// the catalogue, so hits, stable and comet proof flags match BrickField and BrickDatabase.
        /// </summary>
        public static SimWorld Create(in FieldParams field, LevelMask mask, SimRules rules)
        {
            float cellWidth = field.Width / mask.Cols;
            float left = -field.HalfWidth;
            float top = field.HalfHeight - field.BrickTopOffset;

            int count = mask.Cols * mask.Rows;
            var hits = new int[count];
            var kinds = new int[count];
            var stable = new bool[count];
            var cometProof = new bool[count];
            var explosive = new bool[count];
            var concrete = new bool[count];

            for (int i = 0; i < count; i++) kinds[i] = -1;

            var catalog = rules != null ? rules.Bricks : null;

            if (catalog != null && catalog.Types != null && catalog.Types.Length > 0)
            {
                for (int i = 0; i < count; i++)
                {
                    int symbol = mask.Symbols != null && i < mask.Symbols.Length ? mask.Symbols[i] : LevelMask.SymbolEmpty;
                    if (symbol == LevelMask.SymbolEmpty) continue;

                    int kindIndex = catalog.IndexForSymbol(symbol);
                    var kind = catalog.Kind(kindIndex);
                    if (kind == null) continue;

                    hits[i] = kind.Hits > 0 ? kind.Hits : 1;
                    stable[i] = kind.Stable;
                    cometProof[i] = kind.CometProof;
                    explosive[i] = kind.Explosive;
                    concrete[i] = kind.SteadyOnHit;
                    kinds[i] = kindIndex;
                }
            }
            else
            {
                // No catalogue: fall back to the old symbol-only hits.
                for (int i = 0; i < count; i++)
                {
                    int symbol = mask.Symbols != null && i < mask.Symbols.Length ? mask.Symbols[i] : LevelMask.SymbolEmpty;
                    hits[i] = LevelMask.HitsOfSymbol(symbol);
                }
            }

            return new SimWorld
            {
                Field = field,
                Grid = new LevelGrid(mask.Cols, mask.Rows, cellWidth, field.BrickHeight, left, top, hits, mask.Symbols, stable, cometProof, kinds, explosive, concrete),
                Paddle = PaddleState.Create(field)
            };
        }

        /// <summary>Puts the grid and the paddle back to their initial state for another run.</summary>
        public void Reset()
        {
            Grid.Reset();
            Paddle.X = 0f;
            Paddle.Width = Field.PaddleWidth;
            if (Pickups != null) Pickups.Reset();
        }

        /// <summary>Field bottom in world units (the paddle and the ball loss line are measured from it).</summary>
        public float Bottom => -Field.HalfHeight;
    }
}
