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
        AudioSource loop;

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

            // A second source for sounds that run until they are stopped, like the score counter.
            loop = gameObject.AddComponent<AudioSource>();
            loop.playOnAwake = false;
            loop.loop = true;
            loop.spatialBlend = 0f;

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

        /// <summary>A debuff is caught by the paddle.</summary>
        public void PlayDebuffPickup()
        {
            Play(Cfg.sounds.debuffPickup);
        }

        /// <summary>Ball bounces off a steel brick. The hit does not damage it.</summary>
        public void PlaySteelBlockHit()
        {
            Play(Cfg.sounds.steelBlockHit);
        }

        /// <summary>First hit on an invisible brick: it becomes visible.</summary>
        public void PlayInvisibleReveal()
        {
            Play(Cfg.sounds.invisibleBlockReveal);
        }

        /// <summary>Fireball blast. Played once per explosion, not once per brick inside it.</summary>
        public void PlayExplosion()
        {
            Play(Cfg.sounds.explosion);
        }

        /// <summary>Paddle guns shoot a volley: one sound for both guns.</summary>
        public void PlayGunShot()
        {
            Play(Cfg.sounds.gunShot);
        }

        /// <summary>Level lost. Returns the clip length, so the caller can let it play out before a reload.</summary>
        public float PlayLose()
        {
            return Play(Cfg.sounds.lose);
        }

        /// <summary>Score counter of the level report: ticks until <see cref="StopLoop"/> is called.</summary>
        public void PlayCounterLoop()
        {
            PlayLoop(Cfg.sounds.scoreCounter);
        }

        /// <summary>Silences the counter loop.</summary>
        public void StopCounterLoop()
        {
            StopLoop();
        }

        /// <summary>
        /// Starts a sound that keeps going until <see cref="StopLoop"/>: a loop needs its own source,
        /// one-shot sounds must not be cut short by it. A sound without clips is a no-op.
        /// </summary>
        public void PlayLoop(Sound sound)
        {
            if (loop == null) return;

            loop.Stop();

            if (sound == null || sound.clips == null || sound.clips.Length == 0) return;

            var clip = sound.clips[Random.Range(0, sound.clips.Length)];
            if (clip == null) return;

            loop.clip = clip;
            loop.volume = Mathf.Clamp01(sound.volume);
            loop.pitch = 1f;
            loop.Play();
        }

        /// <summary>Silences the looping sound. Safe to call when nothing is playing.</summary>
        public void StopLoop()
        {
            if (loop != null) loop.Stop();
        }

        /// <summary>
        /// Plays one random clip of the set with a small random pitch, so repeats do not sound mechanical.
        /// Returns the length of the clip that started, 0 when nothing was played.
        /// </summary>
        public float Play(Sound sound)
        {
            if (sound == null || sound.clips == null || sound.clips.Length == 0 || source == null) return 0f;

            var clip = sound.clips[Random.Range(0, sound.clips.Length)];
            if (clip == null) return 0f;

            float spread = Mathf.Max(0f, sound.pitchRandom);
            source.pitch = 1f + Random.Range(-spread, spread);
            source.PlayOneShot(clip, Mathf.Clamp01(sound.volume));

            return clip.length;
        }
    }
}
