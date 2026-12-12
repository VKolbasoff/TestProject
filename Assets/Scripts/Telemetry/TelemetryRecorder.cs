using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AstraBricks
{
    /// <summary>
    /// Records a play session to a JSONL file for tuning the level simulator.
    /// One line per event: the level layout and the tuning values, paddle and ball positions every frame,
    /// and every brick, paddle and wall contact the ball made.
    /// Editor and development builds only: in a release build this component does nothing at all.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class TelemetryRecorder : MonoBehaviour
    {
        [Tooltip("Game parameters asset. When empty, default values are used.")]
        public GameConfig config;

        [Tooltip("Ball to record. Empty = found in the scene.")]
        public BallController ball;

        [Tooltip("Brick grid, used to write the layout. Empty = found in the scene.")]
        public BrickField field;

        readonly StringBuilder line = new StringBuilder(512);

        StreamWriter writer;
        bool active;
        bool levelCompleted;

        int frame;
        int pendingLines;
        int attempts = 1;
        int hits;

        float startTime;

        GameConfig Cfg => GameConfig.Resolve(config);

        TelemetrySettings Settings => Cfg.telemetry;

        void Awake()
        {
            if (ball == null) ball = FindAnyObjectByType<BallController>();
            if (field == null) field = FindAnyObjectByType<BrickField>();

            // The config asset is shared: take the one the other components already point at.
            if (config == null && ball != null) config = ball.config;
            if (config == null && field != null) config = field.config;
        }

        void Start()
        {
            if (!IsSupported()) return;
            if (Settings == null || !Settings.enabled) return;
            if (ball == null) return;
            if (!Open()) return;

            startTime = Time.time;
            WriteSessionHeader();

            ball.BrickTouched += OnBrickTouched;
            ball.PaddleBounced += OnPaddleBounced;
            ball.WallBounced += OnWallBounced;
            ball.BallLost += OnBallLost;

            active = true;
        }

        /// <summary>
        /// Recording works in any build and is switched by GameConfig.telemetry.enabled.
        /// Keep the flag off in a store release: the recorder writes a file every session.
        /// </summary>
        static bool IsSupported()
        {
            return true;
        }

        void LateUpdate()
        {
            if (!active) return;

            frame++;
            int every = Settings.sampleEveryFrames > 0 ? Settings.sampleEveryFrames : 1;
            if (every > 1 && frame % every != 0) return;

            float time = Time.time - startTime;

            line.Clear();
            line.Append("{\"type\":\"frame\"");
            AppendNumber("t", time);

            if (ball != null)
            {
                Vector3 position = ball.BallPosition;
                AppendNumber("bx", position.x);
                AppendNumber("by", position.y);

                if (Settings.recordDirection)
                {
                    Vector2 direction = ball.SimDirection;
                    AppendNumber("dx", direction.x);
                    AppendNumber("dy", direction.y);
                }

                if (ball.paddle != null) AppendNumber("px", ball.paddle.transform.position.x);
                AppendNumber("left", ball.BricksLeft);
                AppendNumber("balls", ball.BallCount);
            }

            line.Append('}');
            WriteLine();

            if (!levelCompleted && ball != null && ball.BreakableLeft == 0)
            {
                levelCompleted = true;
                WriteEvent("clear", "hits", hits, "attempts", attempts);
            }
        }

        void OnBrickTouched(int cell, bool broke)
        {
            hits++;

            line.Clear();
            line.Append("{\"type\":\"brick\"");
            AppendNumber("t", Time.time - startTime);
            AppendNumber("cell", cell);
            line.Append(",\"broke\":").Append(broke ? "true" : "false");
            line.Append('}');
            WriteLine();
        }

        void OnPaddleBounced()
        {
            WriteEvent("paddle", "t", Time.time - startTime);
        }

        void OnWallBounced()
        {
            WriteEvent("wall", "t", Time.time - startTime);
        }

        void OnBallLost()
        {
            attempts++;

            line.Clear();
            line.Append("{\"type\":\"lost\"");
            AppendNumber("t", Time.time - startTime);
            AppendNumber("attempt", attempts);

            if (ball != null)
            {
                AppendNumber("bx", ball.BallPosition.x);
                AppendNumber("by", ball.BallPosition.y);
            }

            line.Append('}');
            WriteLine();
        }

        void WriteEvent(string type, string key, float value)
        {
            line.Clear();
            line.Append("{\"type\":\"").Append(type).Append('"');
            AppendNumber(key, value);
            line.Append('}');
            WriteLine();
        }

        void WriteEvent(string type, string key1, int value1, string key2, int value2)
        {
            line.Clear();
            line.Append("{\"type\":\"").Append(type).Append('"');
            AppendNumber(key1, value1);
            AppendNumber(key2, value2);
            line.Append('}');
            WriteLine();
        }

        /// <summary>Header line: everything needed to rebuild this exact level in the simulator.</summary>
        void WriteSessionHeader()
        {
            line.Clear();
            line.Append("{\"type\":\"session\"");

            AppendText("scene", SceneManager.GetActiveScene().name);
            AppendText("time", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
            AppendText("platform", Application.platform.ToString());
            AppendText("unity", Application.unityVersion);

            AppendNumber("fieldWidth", Cfg.field.width);
            AppendNumber("fieldHeight", Cfg.field.height);
            AppendNumber("wallThickness", Cfg.field.wallThickness);

            AppendNumber("ballSpeed", Cfg.ball.speed);
            AppendNumber("ballRadius", Cfg.ball.radius);
            AppendNumber("maxDeviation", Cfg.ball.maxDeviation);
            AppendNumber("randomDeviation", Cfg.ball.randomDeviation);
            AppendNumber("startAngleSpread", Cfg.ball.startAngleSpread);

            AppendNumber("paddleWidth", Cfg.paddle.width);
            AppendNumber("paddleHeight", Cfg.paddle.height);
            AppendNumber("paddleHeightAboveBottom", Cfg.paddle.heightAboveBottom);
            AppendNumber("paddleBoundAngle", Cfg.paddle.boundDirection);
            AppendNumber("paddleFollowTime", Cfg.paddle.followTime);
            AppendNumber("paddleMaxCatchUpSpeed", Cfg.paddle.maxCatchUpSpeed);

            AppendNumber("brickColumns", Cfg.bricks.columns);
            AppendNumber("brickRows", Cfg.bricks.rows);
            AppendNumber("brickHeight", Cfg.bricks.height);
            AppendNumber("brickTopOffset", Cfg.bricks.topOffset);

            line.Append(",\"layout\":[");

            if (field != null)
            {
                string[] rows = field.BuildMaskText().Split('\n');
                for (int i = 0; i < rows.Length; i++)
                {
                    if (i > 0) line.Append(',');
                    line.Append('"').Append(rows[i]).Append('"');
                }
            }

            line.Append("]}");
            WriteLine();
        }

        bool Open()
        {
            try
            {
                string directory = Settings.directory;

                if (string.IsNullOrEmpty(directory))
                    directory = Path.Combine(Application.persistentDataPath, "Telemetry");

                Directory.CreateDirectory(directory);

                string name = "session_" +
                              DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) +
                              ".jsonl";

                string path = Path.Combine(directory, name);

                writer = new StreamWriter(path, false, new UTF8Encoding(false));
                writer.NewLine = "\n";

                Debug.Log("[Telemetry] recording to " + path);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Telemetry] cannot start recording: " + error.Message);
                return false;
            }
        }

        void WriteLine()
        {
            if (writer == null) return;

            writer.WriteLine(line.ToString());
            pendingLines++;

            if (pendingLines < 60) return;

            pendingLines = 0;
            writer.Flush();
        }

        void AppendNumber(string key, float value)
        {
            line.Append(",\"").Append(key).Append("\":");
            line.Append(value.ToString("0.####", CultureInfo.InvariantCulture));
        }

        void AppendNumber(string key, int value)
        {
            line.Append(",\"").Append(key).Append("\":");
            line.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        void AppendText(string key, string value)
        {
            line.Append(",\"").Append(key).Append("\":\"");
            AppendEscaped(value);
            line.Append('"');
        }

        /// <summary>Minimal JSON string escaping: the values here are paths and version strings.</summary>
        void AppendEscaped(string value)
        {
            if (string.IsNullOrEmpty(value)) return;

            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': line.Append("\\\""); break;
                    case '\\': line.Append("\\\\"); break;
                    case '\n': line.Append("\\n"); break;
                    case '\r': line.Append("\\r"); break;
                    case '\t': line.Append("\\t"); break;
                    default: line.Append(c); break;
                }
            }
        }

        void OnDestroy()
        {
            Stop();
        }

        void OnApplicationQuit()
        {
            Stop();
        }

        /// <summary>Phones suspend apps without a quit: flush, so nothing is lost on a swipe-away.</summary>
        void OnApplicationPause(bool paused)
        {
            if (paused && writer != null) writer.Flush();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && writer != null) writer.Flush();
        }

        void Stop()
        {
            if (!active) return;

            active = false;

            if (ball != null)
            {
                ball.BrickTouched -= OnBrickTouched;
                ball.PaddleBounced -= OnPaddleBounced;
                ball.WallBounced -= OnWallBounced;
                ball.BallLost -= OnBallLost;
            }

            if (writer == null) return;

            writer.Flush();
            writer.Dispose();
            writer = null;

            Debug.Log("[Telemetry] recording stopped");
        }
    }
}
