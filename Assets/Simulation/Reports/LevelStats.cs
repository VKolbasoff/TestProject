using System;
using System.Collections.Generic;

namespace AstraBricks.Simulation
{
    /// <summary>Aggregated result of many simulated runs of one level by one agent profile.</summary>
    public sealed class LevelStats
    {
        readonly List<float> clearTimes = new List<float>();
        readonly List<int> livesCost = new List<int>();

        public string LevelName { get; }
        public string AgentName { get; }
        public int Runs { get; }

        public int Wins { get; private set; }
        public int Timeouts { get; private set; }
        public int OutOfLives { get; private set; }

        public float TimeP50 { get; private set; }
        public float TimeP90 { get; private set; }
        public float LivesP50 { get; private set; }
        public float LivesP90 { get; private set; }
        public float WorstStall { get; private set; }
        public float AvgRemaining { get; private set; }
        public int TotalHits { get; private set; }
        public float HitsPerSecond { get; private set; }
        public float TotalRunTime { get; private set; }

        public int BricksTotal { get; }
        public int[] Heat { get; }
        public int[] LastBrick { get; }

        public int CellCount { get; }

        public LevelStats(string levelName, string agentName, int runs, int cellCount, int bricksTotal)
        {
            LevelName = levelName;
            AgentName = agentName;
            Runs = runs;
            CellCount = cellCount;
            BricksTotal = bricksTotal;
            Heat = new int[cellCount];
            LastBrick = new int[cellCount];
        }

        public void Add(RunResult result)
        {
            if (result.Win)
            {
                Wins++;
                clearTimes.Add(result.Time);
            }
            else if (result.TimedOut) Timeouts++;
            else OutOfLives++;

            livesCost.Add(result.Lives);
            TotalHits += result.Hits;
            TotalRunTime += result.Time;

            if (result.MaxStall > WorstStall) WorstStall = result.MaxStall;

            for (int i = 0; i < Heat.Length; i++)
            {
                Heat[i] += result.Heat[i];
                LastBrick[i] += result.LastBricks[i];
            }
        }

        public void Complete()
        {
            float[] times = clearTimes.ToArray();
            Array.Sort(times);
            TimeP50 = Percentile(times, 0.5f);
            TimeP90 = Percentile(times, 0.9f);

            int[] lives = livesCost.ToArray();
            Array.Sort(lives);
            LivesP50 = Percentile(lives, 0.5f);
            LivesP90 = Percentile(lives, 0.9f);

            float remaining = 0f;
            for (int i = 0; i < LastBrick.Length; i++) remaining += LastBrick[i];
            AvgRemaining = Runs > 0 ? remaining / Runs : 0f;

            HitsPerSecond = TotalRunTime > 0f ? TotalHits / TotalRunTime : 0f;
        }

        static float Percentile(float[] sorted, float p)
        {
            if (sorted.Length == 0) return 0f;
            if (sorted.Length == 1) return sorted[0];

            float position = p * (sorted.Length - 1);
            int low = (int)position;
            int high = Math.Min(low + 1, sorted.Length - 1);
            float frac = position - low;

            return sorted[low] * (1f - frac) + sorted[high] * frac;
        }

        static float Percentile(int[] sorted, float p)
        {
            if (sorted.Length == 0) return 0f;
            if (sorted.Length == 1) return sorted[0];

            float position = p * (sorted.Length - 1);
            int low = (int)position;
            int high = Math.Min(low + 1, sorted.Length - 1);
            float frac = position - low;

            return sorted[low] * (1f - frac) + sorted[high] * frac;
        }
    }
}
