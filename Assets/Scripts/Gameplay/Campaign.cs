using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Campaign layout: four blocks of twenty levels each. A slot is the campaign-wide level number
    /// counting from zero (0..79); the block and the level number inside the block follow from it.
    /// </summary>
    public static class Campaign
    {
        /// <summary>Number of blocks on the level select screen.</summary>
        public const int Blocks = 4;

        /// <summary>Levels in one block.</summary>
        public const int LevelsPerBlock = 20;

        /// <summary>Every slot of the campaign: Blocks * LevelsPerBlock.</summary>
        public const int Slots = Blocks * LevelsPerBlock;

        /// <summary>Scene names of the screen flow.</summary>
        public const string TitleScene = "Title";
        public const string LevelSelectScene = "LevelSelect";
        public const string MainScene = "Main";
        public const string TopScoresScene = "TopScores";

        /// <summary>Block index (0..Blocks-1) of a campaign slot.</summary>
        public static int BlockOf(int slot)
        {
            return Mathf.Clamp(slot, 0, Slots - 1) / LevelsPerBlock;
        }

        /// <summary>Level number inside its block, counting from 1.</summary>
        public static int NumberOf(int slot)
        {
            return Mathf.Clamp(slot, 0, Slots - 1) % LevelsPerBlock + 1;
        }

        /// <summary>Campaign slot of a block index (0..Blocks-1) and a level number inside it (1..LevelsPerBlock).</summary>
        public static int SlotOf(int block, int number)
        {
            return Mathf.Clamp(block, 0, Blocks - 1) * LevelsPerBlock + Mathf.Clamp(number, 1, LevelsPerBlock) - 1;
        }

        /// <summary>True for the last level of a block (level 20 of each block).</summary>
        public static bool IsBlockEnd(int slot)
        {
            return Mathf.Clamp(slot, 0, Slots - 1) % LevelsPerBlock == LevelsPerBlock - 1;
        }

        /// <summary>
        /// Mask index for a campaign slot: the real level list is still a few masks played in a loop,
        /// so the slot wraps around the list until the full set of levels is there.
        /// </summary>
        public static int MaskIndex(GameConfig cfg, int slot)
        {
            var levels = cfg != null ? cfg.bricks.levels : null;
            int count = levels != null ? levels.Length : 0;

            if (count <= 0) return 0;

            int wrapped = slot % count;
            return wrapped < 0 ? wrapped + count : wrapped;
        }
    }
}
