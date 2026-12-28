using System.Collections.Generic;

namespace AstraBricks.Core
{
    /// <summary>
    /// Blast of an explosive brick: kills every breakable brick in the eight cells around it.
    /// Stable (and comet proof) bricks survive. Concrete is dragged down to its third picture and
    /// is finished off when the blast finds it already more damaged. An explosive brick caught by
    /// the blast goes off too, so the explosion travels in a chain.
    /// </summary>
    public static class BrickExplosion
    {
        /// <summary>Hits left at the third concrete picture: four hits, four stages, stage index 2.</summary>
        public const int ConcreteStage3Hits = 2;

        /// <summary>
        /// Resolves the blast started by the explosive brick in <paramref name="origin"/>: its cell
        /// is already dead when the blast is called. One hit per affected cell is appended to
        /// <paramref name="hits"/>: Broke = true for a destroyed brick, Broke = false with Damage
        /// for concrete that only dropped a stage.
        /// </summary>
        public static void Resolve(LevelGrid grid, int origin, List<BrickHit> hits)
        {
            if (grid == null || origin < 0 || origin >= grid.CellCount || hits == null) return;

            var queue = new Queue<int>();
            queue.Enqueue(origin);

            while (queue.Count > 0)
            {
                int cell = queue.Dequeue();
                int col = grid.ColOf(cell);
                int row = grid.RowOf(cell);

                for (int dr = -1; dr <= 1; dr++)
                {
                    for (int dc = -1; dc <= 1; dc++)
                    {
                        if (dr == 0 && dc == 0) continue;

                        int c = col + dc;
                        int r = row + dr;
                        if (c < 0 || c >= grid.Cols || r < 0 || r >= grid.Rows) continue;

                        int index = grid.IndexOf(c, r);
                        if (!grid.IsAlive(index)) continue;

                        // The blast does not touch stable bricks (only the comet ball opens them).
                        if (grid.IsStable(index) || grid.IsCometProof(index)) continue;

                        if (grid.IsConcrete(index))
                        {
                            int left = grid.HitsLeft(index);

                            if (left > ConcreteStage3Hits)
                            {
                                grid.LowerHits(index, ConcreteStage3Hits);
                                hits.Add(new BrickHit { Index = index, Broke = false, Damage = left - ConcreteStage3Hits, Blast = true });
                            }
                            else if (left < ConcreteStage3Hits)
                            {
                                // Already past the third picture: the blast finishes it off.
                                grid.KillCell(index);
                                hits.Add(new BrickHit { Index = index, Broke = true, Damage = left, Blast = true });
                            }

                            // Already on the third picture: the blast leaves it as it is.
                            continue;
                        }

                        bool explosive = grid.IsExplosive(index);
                        int damage = grid.HitsLeft(index);
                        grid.KillCell(index);
                        hits.Add(new BrickHit { Index = index, Broke = true, Damage = damage, Blast = true });

                        if (explosive) queue.Enqueue(index);
                    }
                }
            }
        }
    }
}
