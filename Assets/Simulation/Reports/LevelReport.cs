using System.Collections.Generic;
using System.Text;
using AstraBricks.Core;

namespace AstraBricks.Simulation
{
    /// <summary>Turns statistics into a plain-text report that can be read without the editor.</summary>
    public static class LevelReport
    {
        public static string Format(LevelStats stats, LevelMask mask)
        {
            var builder = new StringBuilder(2048);

            builder.AppendLine(new string('=', 62));
            builder.Append("Level: ").Append(stats.LevelName.PadRight(18));
            builder.Append("Agent: ").Append(stats.AgentName.PadRight(10));
            builder.Append("Runs: ").Append(stats.Runs);
            builder.AppendLine();
            builder.AppendLine(new string('-', 62));

            builder.Append("Result    : ").Append(stats.Wins).Append(" cleared, ")
                .Append(stats.OutOfLives).Append(" out of lives, ")
                .Append(stats.Timeouts).AppendLine(" hit the time limit");

            builder.Append("Clear time: p50 ").Append(stats.TimeP50.ToString("0.0")).Append("s   p90 ")
                .Append(stats.TimeP90.ToString("0.0")).AppendLine("s");

            builder.Append("Lives cost: p50 ").Append(stats.LivesP50.ToString("0.00")).Append("     p90 ")
                .Append(stats.LivesP90.ToString("0.00")).AppendLine();

            builder.Append("Worst stall: ").Append(stats.WorstStall.ToString("0.0")).Append("s    Hits total ")
                .Append(stats.TotalHits).Append(" (").Append(stats.HitsPerSecond.ToString("0.0")).AppendLine("/s)");

            builder.Append("Left over  : avg ").Append(stats.AvgRemaining.ToString("0.0")).Append(" of ")
                .Append(stats.BricksTotal).AppendLine(" bricks");

            builder.AppendLine();
            builder.AppendLine("Hit heat (ball hits per cell)");
            AsciiHeat.Append(builder, stats.Heat, mask.Cols, mask.Rows, true);

            builder.AppendLine();
            builder.AppendLine("Still standing when the run ended");
            AppendTopLeft(builder, stats, mask);

            builder.AppendLine();
            builder.AppendLine("Layout");
            builder.AppendLine(mask.ToText());

            return builder.ToString();
        }

        static void AppendTopLeft(StringBuilder builder, LevelStats stats, LevelMask mask)
        {
            var entries = new List<KeyValuePair<int, int>>();

            for (int i = 0; i < stats.LastBrick.Length; i++)
            {
                if (stats.LastBrick[i] <= 0) continue;
                int percent = stats.Runs > 0 ? stats.LastBrick[i] * 100 / stats.Runs : 0;
                if (percent < 5) continue;
                entries.Add(new KeyValuePair<int, int>(i, percent));
            }

            entries.Sort((a, b) => b.Value.CompareTo(a.Value));

            if (entries.Count == 0)
            {
                builder.AppendLine("  (nothing: every run cleared the level)");
                return;
            }

            int shown = 0;
            foreach (var entry in entries)
            {
                if (shown >= 6) break;

                int col = entry.Key % mask.Cols;
                int row = entry.Key / mask.Cols;

                builder.Append("  col ").Append(col).Append(" row ").Append(row)
                    .Append("  -> ").Append(entry.Value).AppendLine("% of runs");

                shown++;
            }
        }

        /// <summary>One-line summary for lists of many levels.</summary>
        public static string Summary(LevelStats stats)
        {
            return string.Format(
                "{0,-20} {1,-8} cleared {2,3}/{3,-3}  time p50 {4,5:0.0}s  lives p50 {5,4:0.00} p90 {6,4:0.00}  stall {7,4:0.0}s",
                stats.LevelName, stats.AgentName, stats.Wins, stats.Runs, stats.TimeP50, stats.LivesP50, stats.LivesP90, stats.WorstStall);
        }
    }
}
