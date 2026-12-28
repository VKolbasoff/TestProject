using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Which slot of the campaign is being played right now. The slot lives in memory: it is picked on
    /// the level select screen (or forced by the testing override in the config) and saved to progress
    /// when it changes. The value is dropped when Play starts (the project runs without a domain reload)
    /// and whenever the testing override in the config changes.
    /// </summary>
    public static class LevelFlow
    {
        static int slot = -1;
        static bool chosen;

        /// <summary>Level number the testing override was applied for, -1 when the override is off.</summary>
        static int overrideNumber = -1;

        /// <summary>True when a slot was picked on the level select screen or forced by the override.</summary>
        public static bool HasSlotSelected => chosen && slot >= 0;

        /// <summary>Current campaign slot (0..79).</summary>
        public static int Index(GameConfig cfg)
        {
            bool useNumber = cfg != null && cfg.startLevel.useLevelNumber;

            if (useNumber)
            {
                int number = cfg.startLevel.levelNumber;

                // A changed level number in the config rebuilds the flow, so the slot picked for
                // testing can be swapped without leaving Play.
                if (!chosen || overrideNumber != number)
                {
                    overrideNumber = number;
                    slot = Mathf.Clamp(number - 1, 0, Campaign.Slots - 1);
                    chosen = true;
                }

                return Mathf.Clamp(slot, 0, Campaign.Slots - 1);
            }

            overrideNumber = -1;

            if (!chosen || slot < 0)
            {
                chosen = false;
                slot = Mathf.Clamp(ProgressStore.Exists ? ProgressStore.Level : 0, 0, Campaign.Slots - 1);
            }

            return Mathf.Clamp(slot, 0, Campaign.Slots - 1);
        }

        /// <summary>Picks the slot to play from the level select screen and remembers it on disk.</summary>
        public static int Select(int selectedSlot)
        {
            slot = Mathf.Clamp(selectedSlot, 0, Campaign.Slots - 1);
            chosen = true;

            ProgressStore.SetLevel(slot);
            return slot;
        }

        /// <summary>
        /// Play mode runs with the domain reload disabled in this project, so statics survive from the
        /// previous run. Without this reset the cached slot hides a freshly picked level.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearOnPlay()
        {
            Reset();
        }

        /// <summary>
        /// Moves to the next slot of the same block. Returns false when the block is over (the finished
        /// slot was its 20th): the flow goes back to the level select screen then.
        /// </summary>
        public static bool Next(GameConfig cfg)
        {
            int current = Index(cfg);
            if (Campaign.IsBlockEnd(current)) return false;

            slot = Mathf.Clamp(current + 1, 0, Campaign.Slots - 1);
            chosen = true;

            ProgressStore.SetLevel(slot);
            return true;
        }

        /// <summary>Forgets the picked slot: the next lookup falls back to the saved progress or the override.</summary>
        public static void Reset()
        {
            slot = -1;
            chosen = false;
            overrideNumber = -1;
        }
    }
}
