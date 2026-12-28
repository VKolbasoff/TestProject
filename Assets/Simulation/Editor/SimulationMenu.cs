using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using AstraBricks.Core;
using AstraBricks.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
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

            // The numbers come from the same assets the game reads, so the simulator measures the real game.
            FieldParams field = LoadFieldParams();
            SimRules rules = LoadRules();
            AgentProfile[] profiles = AgentProfile.All();

            string reportFolder = Path.GetFullPath(ReportsFolder);
            Directory.CreateDirectory(reportFolder);

            var runner = new SimRunner
            {
                Dt = 1f / 60f,
                MaxSeconds = 600f,
                // Lives come from SimRules (the LifeTracker of the Main scene), the whole run lives there.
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

                        LevelStats stats = runner.Run(mask, field, rules, profile, runs, 1 + mask.Name.Length * 131);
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
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(ConfigPath);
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
                    & TryRead(config, "bricks.topOffset", out parameters.BrickTopOffset)
                    & TryReadInt(config, "fireball.extraBlocks", out parameters.FireballExtraBlocks);

            if (!ok)
            {
                Debug.LogError("Simulation: the game config could not be read completely. " +
                               "The run uses the code defaults and may not match the game.");
                return FieldParams.CreateDefault();
            }

            return parameters;
        }

        /// <summary>
        /// Rules beyond FieldParams: the pickups, the guns, the life budget, the last brick timeout and the
        /// brick catalogue. Read from GameConfig, PickupDatabase, BrickDatabase and the LifeTracker of the
        /// loaded Main scene, so the simulator plays with the very numbers the game plays with.
        /// </summary>
        static SimRules LoadRules()
        {
            var rules = SimRules.CreateDefault();

            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(ConfigPath);
            if (asset == null)
            {
                Debug.LogError("Simulation: game config not found at " + ConfigPath +
                               ". The pickup rules fall back to the code defaults.");
                return rules;
            }

            var config = new SerializedObject(asset);

            rules.LastBrickTimeout = ReadFloat(config, "bricks.lastBrickTimeout", rules.LastBrickTimeout);
            rules.LastBrickTimeoutPerBrick = ReadFloat(config, "bricks.lastBrickTimeoutPerBrick", rules.LastBrickTimeoutPerBrick);

            if (TryReadLivesFromScene(out int startLives, out int maxLives))
            {
                rules.StartLives = startLives;
                rules.MaxLives = maxLives;
            }
            else
            {
                Debug.LogWarning("Simulation: no LifeTracker in the loaded scenes, using " +
                                 rules.StartLives + " start lives and " + rules.MaxLives + " as the cap.");
            }

            var brickDatabase = ObjectOf(config, "bricks.database");
            if (brickDatabase != null) rules.Bricks = LoadBrickCatalog(brickDatabase);
            else Debug.LogError("Simulation: GameConfig has no brick database. The run uses the code default catalogue.");

            var pickups = rules.Pickups;
            pickups.LaunchSpeedMin = ReadFloat(config, "pickups.launchSpeedMin", pickups.LaunchSpeedMin);
            pickups.LaunchSpeedMax = ReadFloat(config, "pickups.launchSpeedMax", pickups.LaunchSpeedMax);
            pickups.LaunchAngle = ReadFloat(config, "pickups.launchAngle", pickups.LaunchAngle);
            pickups.Gravity = ReadFloat(config, "pickups.gravity", pickups.Gravity);
            pickups.WallBounce = ReadFloat(config, "pickups.wallBounce", pickups.WallBounce);
            pickups.Size = ReadFloat(config, "pickups.size", pickups.Size);
            pickups.ConvertWaveColumnDelay = ReadFloat(config, "pickups.convertWaveColumnDelay", pickups.ConvertWaveColumnDelay);
            pickups.SecondsBetweenMin = ReadFloat(config, "pickups.secondsBetweenMin", pickups.SecondsBetweenMin);
            pickups.SecondsBetweenMax = ReadFloat(config, "pickups.secondsBetweenMax", pickups.SecondsBetweenMax);
            pickups.DebuffSecondsBetweenMin = ReadFloat(config, "pickups.debuffSecondsBetweenMin", pickups.DebuffSecondsBetweenMin);
            pickups.DebuffSecondsBetweenMax = ReadFloat(config, "pickups.debuffSecondsBetweenMax", pickups.DebuffSecondsBetweenMax);

            var pickupDatabase = ObjectOf(config, "pickups.database");
            if (pickupDatabase != null) pickups.Pickups = LoadPickupSpecs(pickupDatabase);
            else Debug.LogError("Simulation: GameConfig has no pickup database. The run drops no pickups.");

            var guns = rules.Guns;
            guns.FireInterval = ReadFloat(config, "guns.fireInterval", guns.FireInterval);
            guns.BulletSpeed = ReadFloat(config, "guns.bulletSpeed", guns.BulletSpeed);
            guns.Damage = ReadInt(config, "guns.damage", guns.Damage);
            guns.MountInset = ReadFloat(config, "guns.mountInset", guns.MountInset);
            guns.MountHeight = ReadFloat(config, "guns.mountHeight", guns.MountHeight);
            guns.SlideTime = ReadFloat(config, "guns.slideTime", guns.SlideTime);
            guns.RotateTime = ReadFloat(config, "guns.rotateTime", guns.RotateTime);
            guns.DropTime = ReadFloat(config, "guns.dropTime", guns.DropTime);

            float gunScale = ReadFloat(config, "guns.gunScale", 1f);
            float bulletScale = ReadFloat(config, "guns.bulletScale", 1f);
            guns.GunHeight = SpriteHeight(config, "guns.levels", 0, gunScale, guns.GunHeight);
            guns.BulletHeight = SpriteHeight(config, "guns.bulletSprites", 0, bulletScale, guns.BulletHeight);

            return rules;
        }

        /// <summary>Brick catalogue read from BrickDatabase.asset, sorted by number like BrickDatabase.Ordered.</summary>
        static BrickCatalog LoadBrickCatalog(Object asset)
        {
            var source = new SerializedObject(asset);
            var types = source.FindProperty("types");
            var kinds = new List<BrickKind>();

            if (types != null && types.isArray)
            {
                for (int i = 0; i < types.arraySize; i++)
                {
                    var t = types.GetArrayElementAtIndex(i);
                    var kind = new BrickKind
                    {
                        Number = Int(t.FindPropertyRelative("number")),
                        Material = EnumInt(t.FindPropertyRelative("material")),
                        Color = EnumInt(t.FindPropertyRelative("color")),
                        Hits = Int(t.FindPropertyRelative("hits")),
                        BreakShakeDuration = Float(t.FindPropertyRelative("breakShakeDuration"), 0.12f),
                        Points = Int(t.FindPropertyRelative("points")),
                        Stable = Bool(t.FindPropertyRelative("stable")),
                        CometProof = Bool(t.FindPropertyRelative("cometProof")),
                        SteadyOnHit = Bool(t.FindPropertyRelative("steadyOnHit")),
                        Explosive = Bool(t.FindPropertyRelative("explosive"))
                    };

                    var stages = t.FindPropertyRelative("stages");
                    kind.StartsHidden = stages != null && stages.isArray && stages.arraySize > 0 &&
                                        stages.GetArrayElementAtIndex(0).objectReferenceValue == null;

                    kinds.Add(kind);
                }
            }

            kinds.Sort((a, b) => a.Number.CompareTo(b.Number));

            return new BrickCatalog { Types = kinds.ToArray() };
        }

        /// <summary>Pickup catalogue read from PickupDatabase.asset.</summary>
        static PickupSpec[] LoadPickupSpecs(Object asset)
        {
            var source = new SerializedObject(asset);
            var pickups = source.FindProperty("pickups");
            var specs = new List<PickupSpec>();

            if (pickups != null && pickups.isArray)
            {
                for (int i = 0; i < pickups.arraySize; i++)
                {
                    var p = pickups.GetArrayElementAtIndex(i);

                    var cancels = p.FindPropertyRelative("cancels");
                    int[] cancelCodes = new int[0];
                    if (cancels != null && cancels.isArray && cancels.arraySize > 0)
                    {
                        cancelCodes = new int[cancels.arraySize];
                        for (int k = 0; k < cancels.arraySize; k++)
                            cancelCodes[k] = EnumInt(cancels.GetArrayElementAtIndex(k));
                    }

                    var targetBricks = p.FindPropertyRelative("targetBricks");
                    int[] targetBrickCodes = new int[0];
                    if (targetBricks != null && targetBricks.isArray && targetBricks.arraySize > 0)
                    {
                        targetBrickCodes = new int[targetBricks.arraySize];
                        for (int k = 0; k < targetBricks.arraySize; k++)
                            targetBrickCodes[k] = targetBricks.GetArrayElementAtIndex(k).intValue;
                    }

                    specs.Add(new PickupSpec
                    {
                        Number = Int(p.FindPropertyRelative("number")),
                        Target = EnumInt(p.FindPropertyRelative("target")),
                        Cancels = cancelCodes,
                        Multiplier = Float(p.FindPropertyRelative("multiplier"), 1f),
                        Amount = Int(p.FindPropertyRelative("amount")),
                        Duration = Float(p.FindPropertyRelative("duration"), 0f),
                        Weight = Float(p.FindPropertyRelative("weight"), 0f),
                        IsDebuff = Bool(p.FindPropertyRelative("isDebuff")),
                        TargetBrick = Int(p.FindPropertyRelative("targetBrick")),
                        TargetBricks = targetBrickCodes,
                        WaveLeftToRight = Bool(p.FindPropertyRelative("waveLeftToRight"))
                    });
                }
            }

            return specs.ToArray();
        }

        /// <summary>Start and cap lives from the LifeTracker of a loaded scene (the Main scene holds it).</summary>
        static bool TryReadLivesFromScene(out int startLives, out int maxLives)
        {
            startLives = 0;
            maxLives = 0;

            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;

                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var component in root.GetComponentsInChildren<Component>(true))
                    {
                        if (component == null || component.GetType().Name != "LifeTracker") continue;

                        var source = new SerializedObject(component);
                        var start = source.FindProperty("startLives");
                        var max = source.FindProperty("maxLives");
                        if (start == null || max == null) continue;

                        startLives = start.intValue;
                        maxLives = max.intValue;
                        return true;
                    }
                }
            }

            return false;
        }

        static Object ObjectOf(SerializedObject source, string path)
        {
            var property = source.FindProperty(path);
            return property != null ? property.objectReferenceValue : null;
        }

        static float SpriteHeight(SerializedObject config, string arrayPath, int index, float scale, float fallback)
        {
            var property = config.FindProperty(arrayPath);
            if (property == null || !property.isArray || property.arraySize <= index)
            {
                Debug.LogError("Simulation: game config has no sprite at " + arrayPath + "[" + index + "]");
                return fallback;
            }

            var sprite = property.GetArrayElementAtIndex(index).objectReferenceValue as Sprite;
            if (sprite == null)
            {
                Debug.LogError("Simulation: sprite at " + arrayPath + "[" + index + "] is empty");
                return fallback;
            }

            return sprite.bounds.size.y * scale;
        }

        static float ReadFloat(SerializedObject source, string path, float fallback)
        {
            var property = source.FindProperty(path);
            if (property == null)
            {
                Debug.LogError("Simulation: game config has no float field " + path);
                return fallback;
            }

            return property.propertyType == SerializedPropertyType.Integer ? property.intValue : property.floatValue;
        }

        static int ReadInt(SerializedObject source, string path, int fallback)
        {
            var property = source.FindProperty(path);
            if (property == null)
            {
                Debug.LogError("Simulation: game config has no int field " + path);
                return fallback;
            }

            return property.propertyType == SerializedPropertyType.Enum ? property.enumValueIndex : property.intValue;
        }

        static int Int(SerializedProperty property)
        {
            return property != null ? property.intValue : 0;
        }

        static int EnumInt(SerializedProperty property)
        {
            if (property == null) return 0;
            return property.propertyType == SerializedPropertyType.Enum ? property.enumValueIndex : property.intValue;
        }

        static float Float(SerializedProperty property, float fallback)
        {
            return property != null ? property.floatValue : fallback;
        }

        static bool Bool(SerializedProperty property)
        {
            return property != null && property.boolValue;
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

        /// <summary>Reads one serialized int by its inspector path, for example "fireball.extraBlocks".</summary>
        static bool TryReadInt(SerializedObject config, string path, out int value)
        {
            var property = config.FindProperty(path);
            if (property == null || property.propertyType != SerializedPropertyType.Integer)
            {
                Debug.LogError("Simulation: game config has no int field " + path);
                value = 0;
                return false;
            }

            value = property.intValue;
            return true;
        }
    }
}
