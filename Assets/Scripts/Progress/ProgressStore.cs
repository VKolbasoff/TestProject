using System;
using System.IO;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Progress that survives leaving Play and restarting the game: the all-time score and the level
    /// the campaign has reached. Kept in a small JSON next to the player's other data, so a build
    /// continues where the player left off instead of starting the campaign over.
    /// The level itself stays in <see cref="LevelFlow"/>; this store is only its memory on disk.
    /// </summary>
    public static class ProgressStore
    {
        [Serializable]
        public class Data
        {
            [Tooltip("Points earned across every finished level.")]
            public int totalScore;

            [Tooltip("Level of the campaign the player has reached.")]
            public int level;

            [Tooltip("When the file was written, ISO 8601. Handy when a save looks wrong.")]
            public string savedAt;
        }

        const string FileName = "progress.json";

        static Data data;
        static bool loaded;

        /// <summary>The launch check has already run: scene loads inside one session never wipe progress again.</summary>
        static bool launchPrepared;

        /// <summary>Where the progress lives. Printed in the console on a failed read or write.</summary>
        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>True when a save is already on disk: the campaign can continue from it.</summary>
        public static bool Exists => File.Exists(FilePath);

        /// <summary>Loaded progress; read from disk on first use.</summary>
        public static Data Current
        {
            get
            {
                if (!loaded) Load();
                return data;
            }
        }

        public static int TotalScore => Current.totalScore;

        public static int Level => Current.level;

        /// <summary>Adds a finished level's score to the all-time total and writes the file.</summary>
        public static void AddScore(int points)
        {
            if (points <= 0) return;

            Current.totalScore += points;
            Save();
        }

        /// <summary>Remembers the level the campaign is on now.</summary>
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
            launchPrepared = false;
        }

        /// <summary>Wipes the progress: a fresh campaign.</summary>
        public static void Reset()
        {
            data = new Data();
            loaded = true;
            Save();
        }

        static void Load()
        {
            loaded = true;
            data = new Data();

            try
            {
                if (!File.Exists(FilePath)) return;

                string json = File.ReadAllText(FilePath);
                if (string.IsNullOrEmpty(json)) return;

                var read = JsonUtility.FromJson<Data>(json);
                if (read != null) data = read;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[progress] could not read " + FilePath + ": " + error.Message);
            }
        }

        static void Save()
        {
            try
            {
                data.savedAt = DateTime.UtcNow.ToString("o");

                string folder = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

                File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
            }
            catch (Exception error)
            {
                Debug.LogWarning("[progress] could not write " + FilePath + ": " + error.Message);
            }
        }
    }
}
