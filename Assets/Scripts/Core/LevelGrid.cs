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

        public int CellCount => Cols * Rows;

        public LevelGrid(LevelMask mask, float cellWidth, float cellHeight, float left, float top)
            : this(mask.Cols, mask.Rows, cellWidth, cellHeight, left, top, StartHitsOf(mask), mask.Symbols)
        {
        }

        /// <summary>Grid built from an explicit hits table, for a field that already knows its bricks.</summary>
        public LevelGrid(int cols, int rows, float cellWidth, float cellHeight, float left, float top, int[] hitsPerCell, int[] symbolPerCell)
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

            if (symbolPerCell != null) Array.Copy(symbolPerCell, symbols, Math.Min(count, symbolPerCell.Length));

            for (int i = 0; i < count; i++)
            {
                startHits[i] = hitsPerCell != null && i < hitsPerCell.Length ? hitsPerCell[i] : 0;
                hits[i] = startHits[i];
                if (hits[i] > 0) AliveCount++;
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

        public bool IsAlive(int index) => hits[index] > 0;

        /// <summary>Restores the grid to its initial state, so one instance can serve many runs.</summary>
        public void Reset()
        {
            AliveCount = 0;
            for (int i = 0; i < hits.Length; i++)
            {
                hits[i] = startHits[i];
                if (hits[i] > 0) AliveCount++;
            }
        }

        /// <summary>Applies one ball hit. Returns true when the brick broke.</summary>
        public bool HitCell(int index)
        {
            if (hits[index] <= 0) return false;

            hits[index]--;
            if (hits[index] > 0) return false;

            AliveCount--;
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
