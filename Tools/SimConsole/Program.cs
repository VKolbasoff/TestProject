using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using AstraBricks.Core;
using AstraBricks.Simulation;

namespace AstraBricks.SimConsole
{
    /// <summary>
    /// Headless simulator runner: loads level masks from text files, runs every agent profile
    /// many times each and prints the statistics. No Unity, no graphics, no editor.
    ///
    ///   SimConsole run   [levelsFolder] [runsPerAgent] [levelNameFilter]
    ///   SimConsole trace [levelsFolder] [levelName] [agent] [frames]
    /// </summary>
    internal static class Program
    {
        static int Main(string[] args)
        {
            string command = args.Length > 0 ? args[0] : "run";

            if (command == "trace") return Trace(args);

            string levelsFolder = args.Length > 1 ? args[1] : FindLevelsFolder();
            int runs = args.Length > 2 ? int.Parse(args[2]) : 100;
            string filter = args.Length > 3 ? args[3] : null;

            return Run(levelsFolder, runs, filter);
        }

        static int Run(string levelsFolder, int runs, string filter)
        {
            if (levelsFolder == null || !Directory.Exists(levelsFolder))
            {
                Console.WriteLine("Levels folder not found. Pass it as the second argument.");
                return 1;
            }

            List<LevelMask> levels = LevelLibrary.LoadFolder(levelsFolder);
            if (levels.Count == 0)
            {
                Console.WriteLine("No level masks in " + levelsFolder);
                return 1;
            }

            FieldParams field = FieldParams.CreateDefault();
            AgentProfile[] profiles = AgentProfile.All();
            string reportFolder = ReportFolder(levelsFolder);
            Directory.CreateDirectory(reportFolder);

            Console.WriteLine("Levels: " + levels.Count + "   runs per agent: " + runs);
            Console.WriteLine("Reports: " + reportFolder);
            Console.WriteLine();

            var runner = new SimRunner
            {
                Dt = 1f / 60f,
                MaxSeconds = 600f,
                LivesLimit = 50,
                UseParallel = true
            };

            var watch = Stopwatch.StartNew();
            int totalRuns = 0;

            foreach (LevelMask mask in levels)
            {
                if (filter != null && mask.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                foreach (AgentProfile profile in profiles)
                {
                    int seed = 1 + mask.Name.Length * 131;
                    LevelStats stats = runner.Run(mask, field, profile, runs, seed);
                    totalRuns += runs;

                    Console.WriteLine(LevelReport.Summary(stats));

                    string fileName = mask.Name + "_" + profile.Name + ".txt";
                    File.WriteAllText(Path.Combine(reportFolder, fileName), LevelReport.Format(stats, mask));
                }

                Console.WriteLine();
            }

            watch.Stop();

            if (totalRuns == 0)
            {
                Console.WriteLine("Nothing matched the filter.");
                return 2;
            }

            double perRun = (double)watch.ElapsedMilliseconds / totalRuns;
            Console.WriteLine(totalRuns + " runs in " + watch.ElapsedMilliseconds + " ms  (" +
                              perRun.ToString("0.000") + " ms per run, " +
                              (1000.0 / Math.Max(0.0001, perRun)).ToString("0") + " runs per second)");

            return 0;
        }

        /// <summary>Prints a single run frame by frame: the fastest way to see why a ball loops.</summary>
        static int Trace(string[] args)
        {
            string levelsFolder = args.Length > 1 ? args[1] : FindLevelsFolder();
            string levelName = args.Length > 2 ? args[2] : "01_fill";
            string agentName = args.Length > 3 ? args[3] : "robot";
            int frames = args.Length > 4 ? int.Parse(args[4]) : 600;

            LevelMask mask = null;
            foreach (LevelMask candidate in LevelLibrary.LoadFolder(levelsFolder))
                if (candidate.Name.IndexOf(levelName, StringComparison.OrdinalIgnoreCase) >= 0) { mask = candidate; break; }

            if (mask == null)
            {
                Console.WriteLine("Level not found: " + levelName);
                return 1;
            }

            FieldParams field = FieldParams.CreateDefault();
            var agentProfile = AgentProfile.Robot();
            foreach (AgentProfile profile in AgentProfile.All())
                if (profile.Name == agentName) agentProfile = profile;

            var rng = new Rng(1);
            var world = SimWorld.Create(field, mask);
            var ball = new BallSim(rng);
            IAgent agent = agentProfile.BrickAim || !agentProfile.Rigid
                ? (IAgent)new ReactiveAgent(agentProfile)
                : new IdealAgent(agentProfile.Rigid, agentProfile.AimJitter, agentProfile.JitterPeriod);
            var balls = new List<BallSim> { ball };

            world.Reset();
            agent.Reset(world, rng);
            ball.Launch(world);

            Console.WriteLine("Level " + mask.Name + "  agent " + agentName + "  bricks " + world.Grid.AliveCount);

            for (int frame = 0; frame < frames; frame++)
            {
                agent.Update(world, balls, 1f / 60f);
                ball.Step(world, 1f / 60f);

                if (frame % 10 == 0 || ball.Lost || ball.BrickHitCount > 0)
                {
                    Console.WriteLine(
                        "f" + frame.ToString("0000") +
                        "  ball " + ball.Position +
                        "  dir " + ball.Direction +
                        "  paddle " + world.Paddle.X.ToString("0.0") +
                        "  alive " + world.Grid.AliveCount +
                        (ball.BrickHitCount > 0 ? "  HIT " + ball.BrickHitCount : "") +
                        (ball.Lost ? "  LOST" : ""));
                }

                if (world.Grid.AliveCount == 0)
                {
                    Console.WriteLine("cleared at frame " + frame);
                    break;
                }

                if (ball.Lost)
                {
                    ball.AttachToPaddle(world);
                    ball.Launch(world);
                }
            }

            return 0;
        }

        static string ReportFolder(string levelsFolder)
        {
            return Path.GetFullPath(Path.Combine(levelsFolder, "..", "..", "..", "Logs", "Sim"));
        }

        /// <summary>Walks up from the working directory until it finds the Assets folder.</summary>
        static string FindLevelsFolder()
        {
            var directory = new DirectoryInfo(Directory.GetCurrentDirectory());

            while (directory != null)
            {
                string candidate = Path.Combine(directory.FullName, "Assets", "Simulation", "Levels");
                if (Directory.Exists(candidate)) return candidate;

                directory = directory.Parent;
            }

            return null;
        }
    }
}
