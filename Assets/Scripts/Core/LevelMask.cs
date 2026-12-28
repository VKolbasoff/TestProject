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
        public const char Explosive = 'X';

        public const int SymbolEmpty = 0;
        public const int SymbolGlass1 = 1;
        public const int SymbolSteel = 6;
        public const int SymbolReinforced = 7;
        public const int SymbolHard = 8;
        public const int SymbolStable = 9;
        public const int SymbolInvisible = 10;
        public const int SymbolInvisible2 = 11;
        public const int SymbolExplosive = 12;

        /// <summary>Steel bricks by colour: 20 + (int)BrickColor, so 'b' is the blue steel brick.</summary>
        public const int SymbolSteelRed = 20;
        public const int SymbolSteelGold = 21;
        public const int SymbolSteelGreen = 22;
        public const int SymbolSteelBlue = 23;
        public const int SymbolSteelPurple = 24;

        public string Name { get; }

        public int Cols { get; }

        public int Rows { get; }

        /// <summary>
        /// Par time of the level in seconds, taken from a '; par 90' comment line. 0 when the level
        /// does not set one, so the config value is used.
        /// </summary>
        public float ParTime { get; }

        /// <summary>Symbol per cell, row 0 is the top row.</summary>
        public int[] Symbols { get; }

        public LevelMask(string name, int cols, int rows, int[] symbols)
            : this(name, cols, rows, symbols, 0f)
        {
        }

        public LevelMask(string name, int cols, int rows, int[] symbols, float parTime)
        {
            Name = name;
            Cols = cols;
            Rows = rows;
            Symbols = symbols;
            ParTime = parTime;
        }

        public int CellCount => Cols * Rows;

        public int SymbolAt(int col, int row)
        {
            if (Symbols == null || Cols <= 0 || Rows <= 0) return SymbolEmpty;
            if (col < 0 || col >= Cols || row < 0 || row >= Rows) return SymbolEmpty;

            int index = row * Cols + col;
            return index < Symbols.Length ? Symbols[index] : SymbolEmpty;
        }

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
            // Every symbol round-trips through SymbolOfChar: the text written by ToText parses back
            // into the same bricks (hard, stable, both invisibles and the coloured steel included).
            switch (symbol)
            {
                case 0: return Empty;
                case SymbolReinforced: return Reinforced;
                case SymbolSteel: return Steel;
                case SymbolHard: return 'H';
                case SymbolStable: return 'S';
                case SymbolInvisible: return 'I';
                case SymbolInvisible2: return 'J';
                case SymbolExplosive: return Explosive;
                case SymbolSteelRed: return 'r';
                case SymbolSteelGold: return 'y';
                case SymbolSteelGreen: return 'g';
                case SymbolSteelBlue: return 'b';
                case SymbolSteelPurple: return 'p';
                default: return symbol >= 1 && symbol <= 5 ? (char)('0' + symbol) : Empty;
            }
        }

        public static int SymbolOfChar(char c)
        {
            switch (c)
            {
                case '.': case ' ': case '_': return SymbolEmpty;
                case Steel: return SymbolSteel;
                case Reinforced: return SymbolReinforced;
                case 'H': return SymbolHard;
                case 'S': return SymbolStable;
                case 'I': return SymbolInvisible;
                case 'J': return SymbolInvisible2;
                case Explosive: return SymbolExplosive;
                case 'r': return SymbolSteelRed;
                case 'y': return SymbolSteelGold;
                case 'g': return SymbolSteelGreen;
                case 'b': return SymbolSteelBlue;
                case 'p': return SymbolSteelPurple;
            }

            if (c >= '1' && c <= '5') return c - '0';
            return SymbolEmpty;
        }

        /// <summary>Parses a text mask. Row count comes from the lines, column count from the longest line.</summary>
        public static LevelMask Parse(string name, string text)
        {
            var rows = new List<string>();
            float parTime = 0f;

            if (!string.IsNullOrEmpty(text))
            {
                string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
                string[] lines = normalized.Split('\n');

                foreach (string line in lines)
                {
                    string trimmed = line.TrimEnd();
                    if (trimmed.Length == 0) continue;

                    if (trimmed[0] == ';' || trimmed[0] == '/')
                    {
                        if (parTime <= 0f) parTime = ParseParTime(trimmed);
                        continue;
                    }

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

            return new LevelMask(name, colCount, rowCount, symbols, parTime);
        }

        /// <summary>Seconds from a comment line like '; par 90' or '; par=90'. 0 means "not set".</summary>
        static float ParseParTime(string comment)
        {
            const string key = "par";

            int at = comment.IndexOf(key, System.StringComparison.OrdinalIgnoreCase);

            // Only a standalone word counts: "separate" or "appear" must not be read as a par time.
            while (at > 0 && char.IsLetter(comment[at - 1]))
                at = comment.IndexOf(key, at + 1, System.StringComparison.OrdinalIgnoreCase);

            if (at < 0) return 0f;

            int i = at + key.Length;
            while (i < comment.Length && (comment[i] == ' ' || comment[i] == '=' || comment[i] == ':' || comment[i] == '\t')) i++;

            int start = i;
            while (i < comment.Length && (char.IsDigit(comment[i]) || comment[i] == '.' || comment[i] == ',')) i++;
            if (i <= start) return 0f;

            string number = comment.Substring(start, i - start).Replace(',', '.');
            return float.TryParse(number, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float seconds)
                ? seconds
                : 0f;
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
