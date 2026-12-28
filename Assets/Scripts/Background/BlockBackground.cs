using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Spawns the background prefab of the running campaign block under this object when the level
    /// scene starts. Every block prefab is self-contained: its layers, drift speeds, report zooms and
    /// effects are tuned right in the prefab; the list of prefabs lives in GameConfig.background.blockPrefabs.
    /// </summary>
    public class BlockBackground : MonoBehaviour
    {
        [Tooltip("Game parameters asset holding the background prefab of every block.")]
        public GameConfig config;

        void Start()
        {
            var cfg = GameConfig.Resolve(config);
            var prefabs = cfg.background != null ? cfg.background.blockPrefabs : null;
            if (prefabs == null || prefabs.Length == 0) return;

            int block = Mathf.Clamp(Campaign.BlockOf(LevelFlow.Index(cfg)), 0, prefabs.Length - 1);
            var prefab = prefabs[block];
            if (prefab == null) return;

            var spawned = Instantiate(prefab, transform);
            spawned.name = prefab.name;
        }
    }
}
