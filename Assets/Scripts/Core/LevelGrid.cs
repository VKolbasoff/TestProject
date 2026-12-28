using System;

namespace AstraBricks.Core
{
    /// <summary>
    /// One brick grid in world units, with hits left per cell.
    /// Row 0 is the top row, column 0 is the left column; cells are laid out from the top-left corner.
    /// </summary>
    public sealed class LevelGrid
    {
        readonly int[] hits;
        readonly int[] startHits;
        readonly int[] symbols;
        readonly int[] kinds;
        readonly int[] startKinds;
        readonly bool[] stable;
        readonly bool[] cometProof;
        readonly bool[] startStable;
        readonly bool[] startCometProof;
        readonly bool[] explosive;
        readonly bool[] concrete;
        readonly bool[] startExplosive;
        readonly bool[] startConcrete;

        public int Cols { get; }

        public int Rows { get; }

        public float CellWidth { get; }

        public float CellHeight { get; }

        /// <summary>World X of the left edge of column 0.</summary>
        public float Left { get; }

        /// <summary>World Y of the top edge of row 0.</summary>
        public float Top { get; }

        /// <summary>Cells that still hold a brick.</summary>
        public int AliveCount { get; private set; }

        /// <summary>Bricks that still have to be broken to clear the level. Stable bricks are not counted.</summary>
        public int BreakableAlive { get; private set; }

        public int CellCount => Cols * Rows;

        public LevelGrid(LevelMask mask, float cellWidth, float cellHeight, float left, float top)
            : this(mask.Cols, mask.Rows, cellWidth, cellHeight, left, top, StartHitsOf(mask), mask.Symbols, null)
        {
        }

        /// <summary>Grid built from an explicit hits table, for a field that already knows its bricks.</summary>
        public LevelGrid(int cols, int rows, float cellWidth, float cellHeight, float left, float top, int[] hitsPerCell, int[] symbolPerCell)
            : this(cols, rows, cellWidth, cellHeight, left, top, hitsPerCell, symbolPerCell, null)
        {
        }

        public LevelGrid(int cols, int rows, float cellWidth, float cellHeight, float left, float top, int[] hitsPerCell, int[] symbolPerCell, bool[] stablePerCell, bool[] cometProofPerCell = null, int[] kindsPerCell = null, bool[] explosivePerCell = null, bool[] concretePerCell = null)
        {
            Cols = cols;
            Rows = rows;
            CellWidth = cellWidth;
            CellHeight = cellHeight;
            Left = left;
            Top = top;

            int count = cols * rows;
            symbols = new int[count];
            hits = new int[count];
            startHits = new int[count];
            kinds = new int[count];
            startKinds = new int[count];
            stable = new bool[count];
            cometProof = new bool[count];
            startStable = new bool[count];
            startCometProof = new bool[count];
            explosive = new bool[count];
            concrete = new bool[count];
            startExplosive = new bool[count];
            startConcrete = new bool[count];

            if (symbolPerCell != null) Array.Copy(symbolPerCell, symbols, Math.Min(count, symbolPerCell.Length));

            for (int i = 0; i < count; i++)
            {
                startHits[i] = hitsPerCell != null && i < hitsPerCell.Length ? hitsPerCell[i] : 0;
                hits[i] = startHits[i];
                startKinds[i] = kindsPerCell != null && i < kindsPerCell.Length ? kindsPerCell[i] : -1;
                kinds[i] = startKinds[i];
                if (stablePerCell != null && i < stablePerCell.Length) stable[i] = stablePerCell[i];
                if (cometProofPerCell != null && i < cometProofPerCell.Length) cometProof[i] = cometProofPerCell[i];
                if (explosivePerCell != null && i < explosivePerCell.Length) explosive[i] = explosivePerCell[i];
                if (concretePerCell != null && i < concretePerCell.Length) concrete[i] = concretePerCell[i];
                startStable[i] = stable[i];
                startCometProof[i] = cometProof[i];
                startExplosive[i] = explosive[i];
                startConcrete[i] = concrete[i];

                if (hits[i] > 0)
                {
                    AliveCount++;
                    if (!stable[i]) BreakableAlive++;
                }
            }
        }

        static int[] StartHitsOf(LevelMask mask)
        {
            var result = new int[mask.CellCount];
            for (int i = 0; i < result.Length; i++) result[i] = LevelMask.HitsOfSymbol(mask.Symbols[i]);

            return result;
        }

        public int IndexOf(int col, int row) => row * Cols + col;

        public int ColOf(int index) => index % Cols;

        public int RowOf(int index) => index / Cols;

        public int HitsLeft(int index) => hits[index];

        public int StartHits(int index) => startHits[index];

        public int Symbol(int index) => symbols[index];

        /// <summary>Brick catalogue index of the cell, -1 when the cell was never given a type.</summary>
        public int Kind(int index) => kinds != null && index >= 0 && index < kinds.Length ? kinds[index] : -1;

        /// <summary>Remembers the catalogue type of a cell, so a break can use its break shake duration.</summary>
        public void SetKind(int index, int kindIndex)
        {
            if (kinds == null || index < 0 || index >= kinds.Length) return;
            kinds[index] = kindIndex;
        }

        public bool IsAlive(int index) => hits[index] > 0;

        /// <summary>Stable brick: only the comet ball can break it.</summary>
        public bool IsStable(int index) => stable[index];

        /// <summary>Comet proof brick: the comet ball bounces off it instead of breaking it.</summary>
        public bool IsCometProof(int index) => cometProof[index];

        /// <summary>Explosive brick: breaking it blasts the eight cells around it (BrickExplosion).</summary>
        public bool IsExplosive(int index) => explosive[index];

        /// <summary>Concrete (steady on hit) brick: the blast only cracks it down to its third picture.</summary>
        public bool IsConcrete(int index) => concrete[index];

        /// <summary>Restores the grid to its initial state, so one instance can serve many runs.</summary>
        public void Reset()
        {
            AliveCount = 0;
            BreakableAlive = 0;

            for (int i = 0; i < hits.Length; i++)
            {
                hits[i] = startHits[i];
                if (kinds != null && startKinds != null) kinds[i] = startKinds[i];
                stable[i] = startStable[i];
                cometProof[i] = startCometProof[i];
                explosive[i] = startExplosive[i];
                concrete[i] = startConcrete[i];

                if (hits[i] <= 0) continue;

                AliveCount++;
                if (!stable[i]) BreakableAlive++;
            }
        }

        /// <summary>Applies one ball hit. Returns true when the brick broke.</summary>
        public bool HitCell(int index)
        {
            if (hits[index] <= 0) return false;

            hits[index]--;
            if (hits[index] > 0) return false;

            AliveCount--;
            if (!stable[index]) BreakableAlive--;
            return true;
        }

        /// <summary>
        /// Replaces the brick in a live cell with another kind: full hits of the new kind and new flags.
        /// Keeps the alive and breakable counters in step. Empty cells stay empty.
        /// </summary>
        public void SetCell(int index, int hitsLeft, bool stableCell, bool cometProofCell, bool explosiveCell = false, bool concreteCell = false)
        {
            if (index < 0 || index >= hits.Length || hitsLeft <= 0) return;

            bool wasAlive = hits[index] > 0;
            bool wasBreakable = wasAlive && !stable[index];
            bool nowBreakable = !stableCell;

            if (!wasAlive) AliveCount++;

            if (wasBreakable && !nowBreakable) BreakableAlive--;
            else if (!wasBreakable && nowBreakable) BreakableAlive++;

            hits[index] = hitsLeft;
            startHits[index] = hitsLeft;
            stable[index] = stableCell;
            startStable[index] = stableCell;
            cometProof[index] = cometProofCell;
            startCometProof[index] = cometProofCell;
            explosive[index] = explosiveCell;
            startExplosive[index] = explosiveCell;
            concrete[index] = concreteCell;
            startConcrete[index] = concreteCell;
        }

        /// <summary>
        /// Takes hits off a living cell without killing it: used by an explosion blast that only
        /// cracks concrete down a stage or two. Alive counters stay as they are.
        /// </summary>
        public void LowerHits(int index, int hitsLeft)
        {
            if (index < 0 || index >= hits.Length || hits[index] <= 0) return;
            if (hitsLeft < 1 || hitsLeft >= hits[index]) return;

            hits[index] = hitsLeft;
        }

        /// <summary>Removes the brick outright, whatever hits it had left. Used by the comet ball.</summary>
        public bool KillCell(int index)
        {
            if (hits[index] <= 0) return false;

            hits[index] = 0;
            AliveCount--;
            if (!stable[index]) BreakableAlive--;
            return true;
        }

        /// <summary>Cell rectangle in world units.</summary>
        public void CellBounds(int index, out float minX, out float minY, out float maxX, out float maxY)
        {
            int col = index % Cols;
            int row = index / Cols;

            minX = Left + col * CellWidth;
            maxX = minX + CellWidth;
            maxY = Top - row * CellHeight;
            minY = maxY - CellHeight;
        }

        public Vec2 CellCenter(int index)
        {
            CellBounds(index, out float minX, out float minY, out float maxX, out float maxY);
            return new Vec2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        }
    }
}
