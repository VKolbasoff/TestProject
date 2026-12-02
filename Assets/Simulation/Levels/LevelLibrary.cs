using System;
using System.Collections.Generic;
using System.IO;
using AstraBricks.Core;

namespace AstraBricks.Simulation
{
    /// <summary>Loads level masks from plain-text files: one file per level, one line per row.</summary>
    public static class LevelLibrary
    {
        public const string Extension = ".txt";

        public static List<LevelMask> LoadFolder(string folder)
        {
            var levels = new List<LevelMask>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return levels;

            string[] files = Directory.GetFiles(folder, "*" + Extension);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            foreach (string path in files)
            {
                var mask = LoadFile(path);
                if (mask != null && mask.BrickCount() > 0) levels.Add(mask);
            }

            return levels;
        }

        public static LevelMask LoadFile(string path)
        {
            if (!File.Exists(path)) return null;

            string text = File.ReadAllText(path);
            string name = Path.GetFileNameWithoutExtension(path);
            var mask = LevelMask.Parse(name, text);

            return mask.Rows > 0 && mask.Cols > 0 ? mask : null;
        }

        public static void SaveFile(string path, LevelMask mask)
        {
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder)) Directory.CreateDirectory(folder);

            File.WriteAllText(path, mask.ToText());
        }
    }
}
