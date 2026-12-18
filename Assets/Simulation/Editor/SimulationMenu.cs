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
        const string ConfigPath = "Assets/Config/GameConfig.asset";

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

            // The numbers come from the same asset the game reads, so the simulator measures the real game.
            FieldParams field = LoadFieldParams();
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

        /// <summary>
        /// Parameters of the real game, read straight from GameConfig.asset.
        /// This assembly cannot reference GameConfig (it lives in Assembly-CSharp, which an asmdef assembly
        /// cannot reach), so the asset is read through its serialized fields. The numbers still come from the
        /// one place that holds them, so the simulator cannot quietly drift away from the game it measures.
        /// A config that cannot be read falls back to the code defaults with a loud error: a wrong run is
        /// never a silent one.
        /// </summary>
        static FieldParams LoadFieldParams()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.ScriptableObject>(ConfigPath);
            if (asset == null)
            {
                Debug.LogError("Simulation: game config not found at " + ConfigPath +
                               ". The run uses the code defaults and may not match the game.");
                return FieldParams.CreateDefault();
            }

            var config = new SerializedObject(asset);
            var parameters = new FieldParams();

            // Every path is read even after a failure, so one run reports every missing field at once.
            bool ok = TryRead(config, "field.width", out parameters.Width)
                    & TryRead(config, "field.height", out parameters.Height)
                    & TryRead(config, "field.wallThickness", out parameters.WallThickness)
                    & TryRead(config, "ball.radius", out parameters.BallRadius)
                    & TryRead(config, "ball.speed", out parameters.BallSpeed)
                    & TryRead(config, "ball.maxDeviation", out parameters.MaxDeviation)
                    & TryRead(config, "ball.randomDeviation", out parameters.RandomDeviation)
                    & TryRead(config, "ball.startAngleSpread", out parameters.StartAngleSpread)
                    & TryRead(config, "paddle.width", out parameters.PaddleWidth)
                    & TryRead(config, "paddle.height", out parameters.PaddleHeight)
                    & TryRead(config, "paddle.heightAboveBottom", out parameters.PaddleHeightAboveBottom)
                    & TryRead(config, "paddle.boundDirection", out parameters.PaddleBoundAngle)
                    & TryRead(config, "paddle.followTime", out parameters.PaddleFollowTime)
                    & TryRead(config, "paddle.maxCatchUpSpeed", out parameters.PaddleMaxCatchUpSpeed)
                    & TryRead(config, "bricks.height", out parameters.BrickHeight)
                    & TryRead(config, "bricks.topOffset", out parameters.BrickTopOffset);

            if (!ok)
            {
                Debug.LogError("Simulation: the game config could not be read completely. " +
                               "The run uses the code defaults and may not match the game.");
                return FieldParams.CreateDefault();
            }

            return parameters;
        }

        /// <summary>Reads one serialized float by its inspector path, for example "ball.speed".</summary>
        static bool TryRead(SerializedObject config, string path, out float value)
        {
            var property = config.FindProperty(path);
            if (property == null || property.propertyType != SerializedPropertyType.Float)
            {
                Debug.LogError("Simulation: game config has no float field " + path);
                value = 0f;
                return false;
            }

            value = property.floatValue;
            return true;
        }
    }
}
