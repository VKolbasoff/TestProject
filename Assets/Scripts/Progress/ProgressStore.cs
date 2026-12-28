using System;
using System.IO;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Progress that survives leaving Play and restarting the game: the all-time score, the last slot
    /// and which campaign slots have been won at least once. Kept in a small JSON next to the player's
    /// other data, so a build continues where the player left off instead of starting the campaign over.
    /// The slot itself stays in <see cref="LevelFlow"/>; this store is only its memory on disk.
    /// </summary>
    public static class ProgressStore
    {
        [Serializable]
        public class Data
        {
            [Tooltip("Points earned across every finished level.")]
            public int totalScore;

            [Tooltip("Campaign slot (0..79) the player has reached.")]
            public int level;

            [Tooltip("Won at least once, one flag per campaign slot from block 1 level 1 to block 4 level 20.")]
            public bool[] passed = new bool[Campaign.Slots];

            [Tooltip("Best star rating earned on the slot (0..3), one entry per campaign slot. 0 until rated.")]
            public int[] stars = new int[Campaign.Slots];

            [Tooltip("Best finished-level score per campaign slot. 0 until the level is won at least once.")]
            public int[] bestScores = new int[Campaign.Slots];

            [Tooltip("Sound effects are on. An old save without the field starts with sound on.")]
            public bool soundOn = true;

            [Tooltip("Music is on. An old save without the field starts with music on.")]
            public bool musicOn = true;

            [Tooltip("When the file was written, ISO 8601. Handy when a save looks wrong.")]
            public string savedAt;
        }

        const string FileName = "progress.json";

        static Data data;
        static bool loaded;

        /// <summary>Whether the save file exists, checked once when the progress is read and updated on every write.
        /// Exists sits on a per-frame path (LevelFlow.Index feeds the brick layout signature), so it must not
        /// hit the file system every time it is asked.</summary>
        static bool fileExists;

        /// <summary>The launch check has already run: scene loads inside one session never wipe progress again.</summary>
        static bool launchPrepared;

        /// <summary>Where the progress lives. Printed in the console on a failed read or write.</summary>
        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>True when a save is already on disk: the campaign can continue from it.</summary>
        public static bool Exists
        {
            get
            {
                if (!loaded) Load();
                return fileExists;
            }
        }

        /// <summary>Loaded progress; read from disk on first use.</summary>
        public static Data Current
        {
            get
            {
                if (!loaded) Load();
                if (data.passed == null || data.passed.Length != Campaign.Slots)
                    data.passed = Fitted(data.passed);
                if (data.stars == null || data.stars.Length != Campaign.Slots)
                    data.stars = FittedStars(data.stars);
                if (data.bestScores == null || data.bestScores.Length != Campaign.Slots)
                    data.bestScores = FittedScores(data.bestScores);
                return data;
            }
        }

        public static int TotalScore => Current.totalScore;

        public static int Level => Current.level;

        /// <summary>Sound effects are on. Saved with the rest of the progress so a toggle survives a restart.</summary>
        public static bool SoundOn => Current.soundOn;

        /// <summary>Music is on. Saved with the rest of the progress so a toggle survives a restart.</summary>
        public static bool MusicOn => Current.musicOn;

        /// <summary>Remembers the sound effects switch and writes the file.</summary>
        public static void SetSoundOn(bool on)
        {
            if (Current.soundOn == on) return;

            Current.soundOn = on;
            Save();
        }

        /// <summary>Remembers the music switch and writes the file.</summary>
        public static void SetMusicOn(bool on)
        {
            if (Current.musicOn == on) return;

            Current.musicOn = on;
            Save();
        }

        /// <summary>True when the slot has been won at least once.</summary>
        public static bool IsPassed(int slot)
        {
            if (slot < 0 || slot >= Campaign.Slots) return false;

            var passed = Current.passed;
            return passed != null && slot < passed.Length && passed[slot];
        }

        /// <summary>Best star rating earned on the slot (0..3). 0 when the level was never finished.</summary>
        public static int Stars(int slot)
        {
            if (slot < 0 || slot >= Campaign.Slots) return 0;

            var stars = Current.stars;
            return stars != null && slot < stars.Length ? Mathf.Clamp(stars[slot], 0, LevelRating.MaxStars) : 0;
        }

        /// <summary>
        /// Marks the slot as won and keeps the best star rating earned on it, then writes the file.
        /// A repeated win never lowers the stars already earned.
        /// </summary>
        public static void MarkPassed(int slot, int earnedStars)
        {
            if (slot < 0 || slot >= Campaign.Slots) return;

            var passed = Current.passed;
            var stars = Current.stars;
            int best = Mathf.Clamp(earnedStars, 0, LevelRating.MaxStars);

            bool newFlag = !passed[slot];
            bool betterStars = stars[slot] < best;
            if (!newFlag && !betterStars) return;

            passed[slot] = true;
            if (betterStars) stars[slot] = best;
            Save();
        }

        /// <summary>Best finished-level score on the slot, 0 when the level was never won.</summary>
        public static int BestScore(int slot)
        {
            if (slot < 0 || slot >= Campaign.Slots) return 0;

            var best = Current.bestScores;
            return best != null && slot < best.Length ? Mathf.Max(0, best[slot]) : 0;
        }

        /// <summary>
        /// Remembers the best finished-level score of the slot for the statistics screen and writes
        /// the file when the score is a new best. A weaker run never lowers the record.
        /// </summary>
        public static void RecordBestScore(int slot, int score)
        {
            if (slot < 0 || slot >= Campaign.Slots || score <= 0) return;

            var best = Current.bestScores;
            if (best == null || slot >= best.Length) return;
            if (best[slot] >= score) return;

            best[slot] = score;
            Save();
        }

        /// <summary>Adds a finished level's score to the all-time total and writes the file.</summary>
        public static void AddScore(int points)
        {
            if (points <= 0) return;

            Current.totalScore += points;
            Save();
        }

        /// <summary>Remembers the slot the campaign is on now.</summary>
        public static void SetLevel(int index)
        {
            Current.level = Mathf.Max(0, index);
            Save();
        }

        /// <summary>
        /// Called by the gameplay on start. With resetProgress on, the saved campaign is wiped once per
        /// launch: the first scene of the run starts from zero, while every next level keeps its progress.
        /// Safe to call on every scene load: the work happens only on the first one.
        /// </summary>
        public static void PrepareLaunch(bool resetProgress)
        {
            if (launchPrepared) return;
            launchPrepared = true;

            if (!resetProgress) return;

            Reset();
            LevelFlow.Reset();
        }

        /// <summary>
        /// Play mode runs with the domain reload disabled in this project, so statics survive from the
        /// previous run. Launch flags are cleared so every Play reads the save from disk again and the
        /// wipe option of the config runs again.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearOnPlay()
        {
            data = null;
            loaded = false;
            fileExists = false;
            launchPrepared = false;
        }

        /// <summary>Wipes the progress: a fresh campaign.</summary>
        public static void Reset()
        {
            data = new Data();
            data.passed = new bool[Campaign.Slots];
            data.stars = new int[Campaign.Slots];
            data.bestScores = new int[Campaign.Slots];
            loaded = true;
            Save();
        }

        static void Load()
        {
            loaded = true;
            data = new Data();
            fileExists = File.Exists(FilePath);

            try
            {
                if (!fileExists) return;

                string json = File.ReadAllText(FilePath);
                if (string.IsNullOrEmpty(json)) return;

                var read = JsonUtility.FromJson<Data>(json);
                if (read != null)
                {
                    // A hand-edited or damaged file must not put the campaign in a nonsense state.
                    read.totalScore = Mathf.Max(0, read.totalScore);
                    read.level = Mathf.Max(0, read.level);
                    read.passed = Fitted(read.passed);
                    read.stars = FittedStars(read.stars);
                    read.bestScores = FittedScores(read.bestScores);
                    data = read;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("[progress] could not read " + FilePath + ": " + error.Message);
            }
        }

        /// <summary>One flag per campaign slot: an old save has no flags at all, a shorter or longer list is cut or padded.</summary>
        static bool[] Fitted(bool[] source)
        {
            if (source != null && source.Length == Campaign.Slots) return source;

            var fitted = new bool[Campaign.Slots];
            if (source != null) Array.Copy(source, fitted, Mathf.Min(source.Length, fitted.Length));
            return fitted;
        }

        /// <summary>One rating per campaign slot: an old save has none, a shorter or longer list is cut, padded and clamped to 0..3.</summary>
        static int[] FittedStars(int[] source)
        {
            if (source != null && source.Length == Campaign.Slots) return source;

            var fitted = new int[Campaign.Slots];
            if (source == null) return fitted;

            int count = Mathf.Min(source.Length, fitted.Length);
            for (int i = 0; i < count; i++) fitted[i] = Mathf.Clamp(source[i], 0, LevelRating.MaxStars);
            return fitted;
        }

        /// <summary>One best score per campaign slot: an old save has none, a shorter or longer list is cut, padded and clamped at zero.</summary>
        static int[] FittedScores(int[] source)
        {
            if (source != null && source.Length == Campaign.Slots) return source;

            var fitted = new int[Campaign.Slots];
            if (source == null) return fitted;

            int count = Mathf.Min(source.Length, fitted.Length);
            for (int i = 0; i < count; i++) fitted[i] = Mathf.Max(0, source[i]);
            return fitted;
        }

        static void Save()
        {
            string temp = FilePath + ".tmp";

            try
            {
                data.savedAt = DateTime.UtcNow.ToString("o");
                data.passed = Fitted(data.passed);
                data.stars = FittedStars(data.stars);
                data.bestScores = FittedScores(data.bestScores);

                string folder = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

                // Write a temp file and swap it in: a crash mid-write leaves the previous save whole
                // instead of a half-written JSON that reads back as an empty campaign.
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));

                if (File.Exists(FilePath))
                {
                    try
                    {
                        File.Replace(temp, FilePath, null);
                    }
                    catch (PlatformNotSupportedException) { SwapByHand(temp); }
                    catch (NotSupportedException) { SwapByHand(temp); }
                    catch (IOException) { SwapByHand(temp); }
                    catch (UnauthorizedAccessException) { SwapByHand(temp); }
                }
                else File.Move(temp, FilePath);

                fileExists = true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[progress] could not write " + FilePath + ": " + error.Message);

                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception) { }
            }
        }

        /// <summary>Replaces the save by hand when the file system cannot swap files atomically (WebGL,
        /// some mobile file systems, or a locked target): delete and move is the only way there.</summary>
        static void SwapByHand(string temp)
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(temp, FilePath);
        }
    }
}
