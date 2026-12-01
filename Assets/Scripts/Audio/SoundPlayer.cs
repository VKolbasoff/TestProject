using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Plays game sounds on a single AudioSource.
    /// The sounds themselves (clip, volume, pitch jitter) live in GameConfig, so tuning never needs a code change.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SoundPlayer : MonoBehaviour
    {
        static SoundPlayer current;

        [Tooltip("Game parameters asset. When empty, default values are used and the game is silent.")]
        public GameConfig config;

        AudioSource source;

        /// <summary>Player in the scene, or null when the scene has none.</summary>
        public static SoundPlayer Current
        {
            get
            {
                if (current == null) current = FindAnyObjectByType<SoundPlayer>();
                return current;
            }
        }

        GameConfig Cfg => GameConfig.Resolve(config);

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;

            current = this;
        }

        void OnEnable()
        {
            current = this;
        }

        void OnDestroy()
        {
            if (current == this) current = null;
        }

        /// <summary>Ball bounces off the paddle.</summary>
        public void PlayPaddleHit()
        {
            Play(Cfg.sounds.paddleHit);
        }

        /// <summary>Ball hits a glass brick.</summary>
        public void PlayBrickGlassHit()
        {
            Play(Cfg.sounds.brickGlassHit);
        }

        /// <summary>A debuff token pops out of a brick.</summary>
        public void PlayDebuffDrop()
        {
            Play(Cfg.sounds.debuffDrop);
        }

        /// <summary>A debuff is caught by the paddle.</summary>
        public void PlayDebuffPickup()
        {
            Play(Cfg.sounds.debuffPickup);
        }

        /// <summary>Plays one random clip of the set with a small random pitch, so repeats do not sound mechanical.</summary>
        public void Play(Sound sound)
        {
            if (sound == null || sound.clips == null || sound.clips.Length == 0 || source == null) return;

            var clip = sound.clips[Random.Range(0, sound.clips.Length)];
            if (clip == null) return;

            float spread = Mathf.Max(0f, sound.pitchRandom);
            source.pitch = 1f + Random.Range(-spread, spread);
            source.PlayOneShot(clip, Mathf.Clamp01(sound.volume));
        }
    }
}
