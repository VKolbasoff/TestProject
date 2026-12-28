using UnityEngine;
using UnityEngine.SceneManagement;

namespace AstraBricks
{
    /// <summary>
    /// Entry guard of the game scene: the level runs only when a slot was picked on the block select
    /// screen, or when the testing override in the config starts the level directly. Playing the game
    /// scene on its own (no slot picked) goes back to the title screen instead of guessing a level.
    /// </summary>
    public class LevelGate : MonoBehaviour
    {
        [Tooltip("Game parameters asset.")]
        public GameConfig config;

        void Awake()
        {
            if (!Application.isPlaying) return;

            var cfg = GameConfig.Resolve(config);
            ProgressStore.PrepareLaunch(cfg.rating.resetProgressOnLaunch);

            if (cfg.startLevel.useLevelNumber) return;
            if (LevelFlow.HasSlotSelected) return;

            SceneManager.LoadScene(Campaign.TitleScene);
        }
    }
}
