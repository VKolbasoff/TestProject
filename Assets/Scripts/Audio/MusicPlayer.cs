using UnityEngine;
using UnityEngine.SceneManagement;

namespace AstraBricks
{
    /// <summary>
    /// Background music from GameConfig.music. Two loop sets share one player: calm plays in the menus
    /// and during regular play, aggressive takes over while the paddle guns are out, the fireball or the
    /// comet ball is active, or more than one ball is on the field. The aggressive set stays for
    /// aggressiveHold seconds after the last trigger is gone, so a flickering state does not twitch the
    /// music. The player is created once per Play and survives scene loads, so the loop keeps running
    /// through menus, levels and restarts. The settings music switch mutes both sources without
    /// stopping them, the same way SoundPlayer mutes effects.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        enum Mood
        {
            Calm = 0,
            Aggressive = 1
        }

        /// <summary>One mood set: two sources take turns, so consecutive loops join without a gap.</summary>
        class Playlist
        {
            public AudioSource[] sources;
            public AudioClip[] clips;
            public int side;
            public int nextClip;
            public double nextStart;
            public bool running;
            public float gain;
            public float baseVolume;
        }

        /// <summary>How far ahead the next loop is queued on the other source, seconds.</summary>
        const double QueueAhead = 0.4;

        /// <summary>Seconds between checks for the gameplay objects of the loaded scene.</summary>
        const float PollInterval = 0.1f;

        static MusicPlayer instance;
        static bool musicEnabled = true;

        Playlist calm;
        Playlist aggressive;
        GameConfig config;
        ModifierService modifiers;
        BallController balls;
        Mood mood = Mood.Calm;
        float holdLeft;
        float pollTimer;

        /// <summary>Music switch from the settings screen. Off mutes both sets instead of stopping them.</summary>
        public static bool MusicEnabled
        {
            get => musicEnabled;
            set
            {
                musicEnabled = value;
                if (instance != null) instance.ApplyMute();
            }
        }

        MusicSettings Settings => GameConfig.Resolve(config).music;

        /// <summary>Play mode runs with domain reload disabled: statics are reset so every run starts clean.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            instance = null;
            musicEnabled = true;
            SceneManager.sceneLoaded -= BootOnSceneLoaded;
        }

        /// <summary>Creates the persistent player once the first scene is loaded and its config is in memory.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Application.isPlaying || instance != null) return;

            // The level editor is a tool scene: it runs without any sound. The player is created
            // on the first real scene loaded after it, so a Play started from the level editor still gets its music.
            if (SceneManager.GetActiveScene().name == "LevelEditor")
            {
                SceneManager.sceneLoaded -= BootOnSceneLoaded;
                SceneManager.sceneLoaded += BootOnSceneLoaded;
                return;
            }

            CreatePlayer();
        }

        static void BootOnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (instance != null)
            {
                SceneManager.sceneLoaded -= BootOnSceneLoaded;
                return;
            }

            if (scene.name == "LevelEditor") return;

            SceneManager.sceneLoaded -= BootOnSceneLoaded;
            CreatePlayer();
        }

        static void CreatePlayer()
        {
            var go = new GameObject("MusicPlayer");
            DontDestroyOnLoad(go);
            go.AddComponent<MusicPlayer>();
        }

        /// <summary>
        /// The config asset referenced by the loaded scene. The player is not placed in any scene, so it
        /// looks for the asset the scene components point at.
        /// </summary>
        static GameConfig FindConfig()
        {
            var all = Resources.FindObjectsOfTypeAll<GameConfig>();
            for (int i = 0; i < all.Length; i++)
            {
                // A temporary resolve fallback has no asset name, the real asset is GameConfig.
                if (all[i] != null && !string.IsNullOrEmpty(all[i].name)) return all[i];
            }

            return all.Length > 0 ? all[0] : null;
        }

        void Awake()
        {
            instance = this;
            config = FindConfig();
            musicEnabled = ProgressStore.MusicOn;

            var music = Settings;
            calm = CreatePlaylist("MusicCalm", music.calmClips);
            aggressive = CreatePlaylist("MusicAggressive", music.aggressiveClips);
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        Playlist CreatePlaylist(string sourceName, AudioClip[] clips)
        {
            var playlist = new Playlist
            {
                clips = clips ?? new AudioClip[0],
                sources = new AudioSource[2]
            };

            for (int i = 0; i < playlist.sources.Length; i++)
                playlist.sources[i] = CreateSource(sourceName + "_" + i);

            return playlist;
        }

        AudioSource CreateSource(string sourceName)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);

            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.volume = 0f;

            return src;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            modifiers = null;
            balls = null;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            pollTimer -= dt;
            if (pollTimer <= 0f)
            {
                pollTimer = PollInterval;
                RefreshRefs();
            }

            UpdateMood(dt);
            UpdatePlaylists(dt);
        }

        void RefreshRefs()
        {
            if (modifiers == null) modifiers = FindAnyObjectByType<ModifierService>();
            if (balls == null) balls = FindAnyObjectByType<BallController>();
        }

        /// <summary>True while guns are out, the fireball or comet ball runs, or more than one ball is alive.</summary>
        bool Triggered()
        {
            if (modifiers != null)
            {
                if (modifiers.GunLevel > 0) return true;
                if (modifiers.IsActive(PickupTarget.Fireball)) return true;
                if (modifiers.IsActive(PickupTarget.CometBall)) return true;
            }

            return balls != null && balls.BallCount > 1;
        }

        void UpdateMood(float dt)
        {
            bool trigger = Triggered();

            if (trigger) holdLeft = Mathf.Max(0f, Settings.aggressiveHold);
            else holdLeft = Mathf.Max(0f, holdLeft - dt);

            mood = trigger || holdLeft > 0f ? Mood.Aggressive : Mood.Calm;
        }

        void UpdatePlaylists(float dt)
        {
            var music = Settings;
            float fadeSpeed = music.crossFade > 0.001f ? 1f / music.crossFade : 1000f;

            UpdatePlaylist(calm, mood == Mood.Calm ? 1f : 0f, music.volume, fadeSpeed, dt);
            UpdatePlaylist(aggressive, mood == Mood.Aggressive ? 1f : 0f,
                music.volume * music.aggressiveGain, fadeSpeed, dt);
        }

        void UpdatePlaylist(Playlist p, float target, float baseVolume, float fadeSpeed, float dt)
        {
            p.baseVolume = Mathf.Clamp01(baseVolume);

            if (target > 0f && !p.running) StartPlaylist(p);
            if (!p.running) return;

            p.gain = Mathf.MoveTowards(p.gain, target, fadeSpeed * dt);

            if (target <= 0f && p.gain <= 0f)
            {
                StopPlaylist(p);
                return;
            }

            TickPlaylist(p);
            ApplyVolume(p);
        }

        void StartPlaylist(Playlist p)
        {
            if (p.clips == null || p.clips.Length == 0) return;

            StopSources(p);
            p.running = true;
            p.gain = 0f;
            p.side = 1;
            p.nextClip = 0;
            p.nextStart = AudioSettings.dspTime + 0.05;
        }

        void TickPlaylist(Playlist p)
        {
            double now = AudioSettings.dspTime;

            // The audio clock ran past the queue (app was suspended, audio device changed): start over
            // from the next free moment instead of trying to catch up with a burst of loops.
            if (p.nextStart < now - 1.0)
            {
                StopSources(p);
                p.nextStart = now + 0.05;
            }

            int guard = p.clips.Length + 1;
            while (p.nextStart < now + QueueAhead && guard-- > 0)
            {
                var clip = p.clips[p.nextClip];
                p.nextClip = (p.nextClip + 1) % p.clips.Length;

                if (clip == null || clip.length <= 0.01f)
                {
                    p.nextStart += 0.05;
                    continue;
                }

                // The other source takes the next loop, so both loops meet at the dsp time of the seam
                // and do not depend on frame rate.
                p.side = 1 - p.side;
                var src = p.sources[p.side];
                src.clip = clip;
                src.volume = p.baseVolume * p.gain;
                src.mute = !musicEnabled;
                src.PlayScheduled(p.nextStart);
                p.nextStart += clip.length;
            }
        }

        void StopPlaylist(Playlist p)
        {
            p.running = false;
            p.gain = 0f;
            StopSources(p);
        }

        static void StopSources(Playlist p)
        {
            for (int i = 0; i < p.sources.Length; i++)
            {
                var src = p.sources[i];
                if (src == null) continue;

                src.Stop();
                src.clip = null;
            }
        }

        void ApplyVolume(Playlist p)
        {
            float volume = p.baseVolume * p.gain;
            bool mute = !musicEnabled;
            for (int i = 0; i < p.sources.Length; i++)
            {
                var src = p.sources[i];
                if (src == null) continue;

                // Write only what changed: the sources are touched every frame while a playlist runs.
                if (src.volume != volume) src.volume = volume;
                if (src.mute != mute) src.mute = mute;
            }
        }

        void ApplyMute()
        {
            if (calm != null) ApplyVolume(calm);
            if (aggressive != null) ApplyVolume(aggressive);
        }
    }
}
