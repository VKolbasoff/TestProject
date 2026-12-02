using System.Collections.Generic;
using System.Text;

namespace AstraBricks.Core
{
    /// <summary>
    /// Brick layout stored as text: one line per row, one character per cell.
    /// Symbols: '.' or ' ' empty, '1'..'5' glass (one hit), '#' steel (two hits), '@' reinforced (three hits).
    /// Lines starting with ';' are comments. This is the storage format of the level masks.
    /// </summary>
    public sealed class LevelMask
    {
        public const char Empty = '.';
        public const char Steel = '#';
        public const char Reinforced = '@';

        public const int SymbolEmpty = 0;
        public const int SymbolGlass1 = 1;
        public const int SymbolSteel = 6;
        public const int SymbolReinforced = 7;

        public string Name { get; }

        public int Cols { get; }

        public int Rows { get; }

        /// <summary>Symbol per cell, row 0 is the top row.</summary>
        public int[] Symbols { get; }

        public LevelMask(string name, int cols, int rows, int[] symbols)
        {
            Name = name;
            Cols = cols;
            Rows = rows;
            Symbols = symbols;
        }

        public int CellCount => Cols * Rows;

        public int SymbolAt(int col, int row) => Symbols[row * Cols + col];

        /// <summary>Ball hits this brick needs, 0 when the cell is empty.</summary>
        public static int HitsOfSymbol(int symbol)
        {
            switch (symbol)
            {
                case 0: return 0;
                case SymbolReinforced: return 3;
                case SymbolSteel: return 2;
                default: return 1;
            }
        }

        public static char CharOfSymbol(int symbol)
        {
            switch (symbol)
            {
                case 0: return Empty;
                case SymbolReinforced: return Reinforced;
                case SymbolSteel: return Steel;
                default: return (char)('0' + symbol);
            }
        }

        public static int SymbolOfChar(char c)
        {
            switch (c)
            {
                case '.': case ' ': case '_': return SymbolEmpty;
                case Steel: return SymbolSteel;
                case Reinforced: return SymbolReinforced;
            }

            if (c >= '1' && c <= '5') return c - '0';
            return SymbolEmpty;
        }

        /// <summary>Parses a text mask. Row count comes from the lines, column count from the longest line.</summary>
        public static LevelMask Parse(string name, string text)
        {
            var rows = new List<string>();

            if (!string.IsNullOrEmpty(text))
            {
                string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
                string[] lines = normalized.Split('\n');

                foreach (string line in lines)
                {
                    string trimmed = line.TrimEnd();
                    if (trimmed.Length == 0) continue;
                    if (trimmed[0] == ';' || trimmed[0] == '/') continue;
                    rows.Add(trimmed);
                }
            }

            int rowCount = rows.Count;
            int colCount = 0;
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Length > colCount) colCount = rows[i].Length;

            var symbols = new int[colCount * rowCount];

            for (int row = 0; row < rowCount; row++)
            {
                string line = rows[row];
                for (int col = 0; col < colCount; col++)
                {
                    char c = col < line.Length ? line[col] : Empty;
                    symbols[row * colCount + col] = SymbolOfChar(c);
                }
            }

            return new LevelMask(name, colCount, rowCount, symbols);
        }

        /// <summary>Exact text form of the mask, one line per row.</summary>
        public string ToText()
        {
            var builder = new StringBuilder(Rows * (Cols + 1));

            for (int row = 0; row < Rows; row++)
            {
                for (int col = 0; col < Cols; col++)
                    builder.Append(CharOfSymbol(Symbols[row * Cols + col]));

                if (row < Rows - 1) builder.Append('\n');
            }

            return builder.ToString();
        }

        /// <summary>How many cells hold a brick.</summary>
        public int BrickCount()
        {
            int count = 0;
            for (int i = 0; i < Symbols.Length; i++)
                if (HitsOfSymbol(Symbols[i]) > 0) count++;

            return count;
        }

        /// <summary>Total ball hits needed to clear the whole mask.</summary>
        public int TotalHits()
        {
            int hits = 0;
            for (int i = 0; i < Symbols.Length; i++)
                hits += HitsOfSymbol(Symbols[i]);

            return hits;
        }
    }
}
