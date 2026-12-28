using UnityEngine;
using UnityEngine.SceneManagement;

namespace AstraBricks
{
    /// <summary>
    /// Title screen: a black screen with the game name, the Play button in the center and two smaller
    /// round switches beside it: music on the left and sound effects on the right. The Play button shows
    /// its own pressed state and reports the click; the screen opens the block select. The switches flip
    /// the same saved options as the settings screen and take effect at once: the music is muted and the
    /// sound player silences right away, and the choice is written into the progress file.
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        [Tooltip("Game parameters asset: the launch reset option and the testing start override are read from it.")]
        public GameConfig config;

        [Tooltip("Play button: its click opens the block select screen.")]
        public PressButton playButton;

        [Tooltip("Music on/off switch to the left of Play. Its state is saved in the progress file.")]
        public ToggleButton musicToggle;

        [Tooltip("Sound effects on/off switch to the right of Play. Its state is saved in the progress file.")]
        public ToggleButton soundToggle;

        void Awake()
        {
            var cfg = GameConfig.Resolve(config);

            if (Application.isPlaying)
            {
                // The title is the first scene of a launch, so the once-per-launch wipe runs here.
                ProgressStore.PrepareLaunch(cfg.rating.resetProgressOnLaunch);
            }

            if (playButton != null) playButton.Clicked += OpenLevelSelect;
            if (musicToggle != null) musicToggle.Changed += OnMusicChanged;
            if (soundToggle != null) soundToggle.Changed += OnSoundChanged;

            // Testing override: skip the screens and go straight into the game.
            if (Application.isPlaying && cfg.startLevel.useLevelNumber)
                SceneManager.LoadScene(Campaign.MainScene);
        }

        // Runs after all Awake calls, so the saved switches land on buttons that are already set up.
        void Start()
        {
            if (musicToggle != null) musicToggle.Set(ProgressStore.MusicOn);
            if (soundToggle != null) soundToggle.Set(ProgressStore.SoundOn);
            SoundPlayer.SoundEnabled = ProgressStore.SoundOn;
            MusicPlayer.MusicEnabled = ProgressStore.MusicOn;
        }

        void OnDestroy()
        {
            if (playButton != null) playButton.Clicked -= OpenLevelSelect;
            if (musicToggle != null) musicToggle.Changed -= OnMusicChanged;
            if (soundToggle != null) soundToggle.Changed -= OnSoundChanged;
        }

        void OnMusicChanged(bool on)
        {
            ProgressStore.SetMusicOn(on);
            MusicPlayer.MusicEnabled = on;
        }

        void OnSoundChanged(bool on)
        {
            ProgressStore.SetSoundOn(on);
            SoundPlayer.SoundEnabled = on;
        }

        /// <summary>Play: the block select screen.</summary>
        public void OpenLevelSelect()
        {
            SceneManager.LoadScene(Campaign.LevelSelectScene);
        }
    }
}
