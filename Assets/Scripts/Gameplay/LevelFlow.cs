using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Which level of the campaign is being played right now.
    /// Kept in memory on purpose: the start level lives in GameConfig, but advancing through the list
    /// must not rewrite the asset, otherwise a test run changes the project defaults.
    /// The value is dropped when Play starts (the project runs without a domain reload) and whenever the
    /// start level in the config changes.
    /// </summary>
    public static class LevelFlow
    {
        static int index = -1;

        /// <summary>
        /// Start settings the cached index was computed from. A changed level number in the config
        /// rebuilds the flow, so the level picked for testing can be swapped without leaving Play.
        /// </summary>
        static int startSignature = int.MinValue;

        /// <summary>Current level index. First call takes the saved progress, else the start value from the config.</summary>
        public static int Index(GameConfig cfg)
        {
            var levels = cfg != null ? cfg.bricks.levels : null;
            int count = levels != null ? levels.Length : 0;

            // Testing the level list beats the save: the level number picked in the config wins over it.
            bool useNumber = cfg != null && cfg.startLevel.useLevelNumber;
            int signature = StartSignature(useNumber, cfg);

            if (index < 0 || signature != startSignature)
            {
                // A saved campaign continues where it stopped, the config decides only without a save.
                int start = useNumber
                    ? cfg.startLevel.levelNumber - 1
                    : ProgressStore.Exists ? ProgressStore.Level : 0;

                index = count > 0 ? Mathf.Clamp(start, 0, count - 1) : 0;
                startSignature = signature;
            }

            return count > 0 ? Mathf.Clamp(index, 0, count - 1) : index;
        }

        /// <summary>Fingerprint of the start settings: changing either of them drops the cached index.</summary>
        static int StartSignature(bool useNumber, GameConfig cfg)
        {
            if (!useNumber) return 0;
            unchecked { return 31 * (cfg.startLevel.levelNumber + 1) + 1; }
        }

        /// <summary>
        /// Play mode runs with the domain reload disabled in this project, so statics survive from the
        /// previous run. Without this reset the cached index hides a freshly picked start level.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearOnPlay()
        {
            Reset();
        }

        /// <summary>Moves to the next level, wrapping around to the first one.</summary>
        public static int Next(GameConfig cfg)
        {
            var levels = cfg != null ? cfg.bricks.levels : null;
            int count = levels != null ? levels.Length : 0;

            int current = Index(cfg);
            index = count > 0 ? (current + 1) % count : 0;

            ProgressStore.SetLevel(index);
            return index;
        }

        /// <summary>Back to the start level from the config.</summary>
        public static void Reset()
        {
            index = -1;
            startSignature = int.MinValue;
        }
    }
}
