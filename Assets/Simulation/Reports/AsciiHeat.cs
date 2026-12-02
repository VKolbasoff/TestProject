using System.Text;

namespace AstraBricks.Simulation
{
    /// <summary>Prints a numeric grid as characters, so the shape of a problem is visible in plain text.</summary>
    public static class AsciiHeat
    {
        const string Ramp = " .:-=+*#%@";

        public static char For(int value, int max)
        {
            if (value <= 0 || max <= 0) return Ramp[0];

            float normalized = (float)value / max;
            int index = (int)(normalized * (Ramp.Length - 1) + 0.5f);
            if (index < 1) index = 1;
            if (index > Ramp.Length - 1) index = Ramp.Length - 1;

            return Ramp[index];
        }

        /// <summary>Writes the grid with row numbers and a column header.</summary>
        public static void Append(StringBuilder builder, int[] values, int cols, int rows, bool showHeader)
        {
            if (showHeader)
            {
                builder.Append("    ");
                for (int col = 0; col < cols; col++) builder.Append((char)('0' + col % 10));
                builder.AppendLine();
            }

            int max = 0;
            for (int i = 0; i < values.Length; i++)
                if (values[i] > max) max = values[i];

            for (int row = 0; row < rows; row++)
            {
                builder.Append("r");
                builder.Append(row.ToString("00"));
                builder.Append(' ');

                for (int col = 0; col < cols; col++)
                    builder.Append(For(values[row * cols + col], max));

                builder.AppendLine();
            }
        }
    }
}
