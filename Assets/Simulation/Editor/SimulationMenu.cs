using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using AstraBricks.Core;
using AstraBricks.Simulation;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace AstraBricks.Simulation.EditorTools
{
    /// <summary>
    /// Editor entry point for the level simulator. Lives in an Editor-only assembly, so none of this
    /// code can reach a player build.
    /// </summary>
    public static class SimulationMenu
    {
        const string LevelsFolder = "Assets/Simulation/Levels";
        const string ReportsFolder = "Logs/Sim";

        [MenuItem("Astra Bricks/Simulation/Run All Levels - quick (20 runs per agent)", false, 10)]
        static void RunQuick()
        {
            RunAll(20);
        }

        [MenuItem("Astra Bricks/Simulation/Run All Levels (100 runs per agent)", false, 11)]
        static void RunAll100()
        {
            RunAll(100);
        }

        [MenuItem("Astra Bricks/Simulation/Open Reports Folder", false, 30)]
        static void OpenReports()
        {
            string folder = Path.GetFullPath(ReportsFolder);
            Directory.CreateDirectory(folder);
            EditorUtility.RevealInFinder(folder);
        }

        static void RunAll(int runs)
        {
            if (!Directory.Exists(LevelsFolder))
            {
                Debug.LogError("Simulation: level folder not found: " + LevelsFolder);
                return;
            }

            List<LevelMask> levels = LevelLibrary.LoadFolder(LevelsFolder);
            if (levels.Count == 0)
            {
                Debug.LogError("Simulation: no level masks in " + LevelsFolder);
                return;
            }

            // The parameter set mirrors Assets/Config/GameConfig.asset.
            FieldParams field = FieldParams.CreateDefault();
            AgentProfile[] profiles = AgentProfile.All();

            string reportFolder = Path.GetFullPath(ReportsFolder);
            Directory.CreateDirectory(reportFolder);

            var runner = new SimRunner
            {
                Dt = 1f / 60f,
                MaxSeconds = 600f,
                // LivesLimit is left at the runner default, so the life budget lives in one place only.
                UseParallel = true
            };

            var watch = Stopwatch.StartNew();
            int total = levels.Count * profiles.Length;

            try
            {
                int done = 0;

                foreach (LevelMask mask in levels)
                {
                    foreach (AgentProfile profile in profiles)
                    {
                        EditorUtility.DisplayProgressBar(
                            "Astra Bricks simulator",
                            mask.Name + " / " + profile.Name,
                            (float)done / total);

                        LevelStats stats = runner.Run(mask, field, profile, runs, 1 + mask.Name.Length * 131);
                        string fileName = mask.Name + "_" + profile.Name + ".txt";
                        File.WriteAllText(Path.Combine(reportFolder, fileName), LevelReport.Format(stats, mask));

                        Debug.Log("[Sim] " + LevelReport.Summary(stats));
                        done++;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            watch.Stop();
            Debug.Log("Simulation finished: " + levels.Count + " levels x " + profiles.Length +
                      " agents x " + runs + " runs in " + watch.ElapsedMilliseconds + " ms. Reports: " + reportFolder);

            EditorUtility.RevealInFinder(reportFolder);
        }
    }
}
