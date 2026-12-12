using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Development helper for the effects scene: replays an effect over and over in Play mode,
    /// so a short puff can be watched without restarting the game every time.
    /// Lives on its own object next to the effect, never on the effect prefab itself, so the
    /// preview never leaks into the game.
    /// </summary>
    public class EffectPreview : MonoBehaviour
    {
        [Tooltip("Effects to replay. Empty = every ParticleSystem in the children of this object.")]
        public ParticleSystem[] effects = new ParticleSystem[0];

        [Tooltip("Pause between two replays, seconds. 0 = play once on start.")]
        [Min(0f)]
        public float interval = 1.2f;

        [Tooltip("Replay on entering Play mode.")]
        public bool playOnStart = true;

        float timer;

        void Start()
        {
            if (effects == null || effects.Length == 0) effects = GetComponentsInChildren<ParticleSystem>(true);

            timer = 0f;
            if (playOnStart) Replay();
        }

        void Update()
        {
            if (interval <= 0f) return;

            timer += Time.deltaTime;
            if (timer < interval) return;

            timer = 0f;
            Replay();
        }

        /// <summary>Restarts every listed effect from the first frame.</summary>
        [ContextMenu("Replay now")]
        public void Replay()
        {
            if (effects == null) return;

            for (int i = 0; i < effects.Length; i++)
            {
                var effect = effects[i];
                if (effect == null) continue;

                effect.Clear();
                effect.Play();
            }
        }
    }
}
