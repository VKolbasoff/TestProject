using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Development helper for the effects scene: repeats the level-result star reveal on a loop,
    /// so the animation can be watched and tuned without playing a whole level.
    /// Lives on its own object next to the HUD, never in the game scene.
    /// </summary>
    public class ResultPreview : MonoBehaviour
    {
        [Tooltip("HUD that runs the reveal. Empty = found in the scene.")]
        public ResultHud hud;

        [Range(0, 3)]
        [Tooltip("How many stars to award in the preview.")]
        public int stars = 3;

        [Tooltip("Pause between two reveals, seconds. 0 = show once on start.")]
        [Min(0f)]
        public float interval = 3.5f;

        [Tooltip("Show right after entering Play mode.")]
        public bool playOnStart = true;

        [Header("Preview numbers")]
        [Tooltip("Points shown in the time bonus row. 999 = the longest number the row must hold.")]
        public int timePoints = 999;

        [Tooltip("Points shown in the life bonus row. 999 = the longest number the row must hold.")]
        public int lifePoints = 999;

        [Tooltip("Lives left shown in the life row: they run down to zero while the points count up.")]
        public int lives = 3;

        [Tooltip("Level total shown in the report. 9999 = the longest number the row must hold.")]
        public int levelTotal = 9999;

        [Tooltip("All-time total shown in the report. 999999 = the longest number the row must hold.")]
        public int careerTotal = 999999;

        [Header("Preview run")]
        [Tooltip("Level time spent in the preview, seconds: the time row starts its countdown with what is left of the level limit.")]
        public float time = 61.3f;

        [Tooltip("Lost balls of the preview run.")]
        public int ballLosses;

        [Tooltip("Stable bricks left in the preview run.")]
        public int stableLeft = 2;

        float timer;

        void Awake()
        {
            if (hud == null) hud = FindAnyObjectByType<ResultHud>();
        }

        void Start()
        {
            timer = 0f;
            if (playOnStart) Show();
        }

        void Update()
        {
            if (interval <= 0f) return;

            // A report still on screen holds the loop: a new show would cut it in the middle,
            // and the totals and the stars of the running one would never be seen.
            if (hud != null && hud.IsPlaying) return;

            timer += Time.unscaledDeltaTime;
            if (timer < interval) return;

            timer = 0f;
            Show();
        }

        /// <summary>Runs one reveal with the preview numbers.</summary>
        [ContextMenu("Show now")]
        public void Show()
        {
            if (hud == null)
            {
                hud = FindAnyObjectByType<ResultHud>();
                if (hud == null) return;
            }

            var result = new LevelResult
            {
                Time = time,
                BallLosses = ballLosses,
                BreakableLeft = 0,
                StableLeft = stableLeft,
                Lives = lives,
                Score = 0
            };

            hud.ShowPreview(stars, result, timePoints, lifePoints, levelTotal, careerTotal);
        }
    }
}
