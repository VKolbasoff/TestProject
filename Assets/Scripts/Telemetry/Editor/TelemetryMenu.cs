using System.IO;
using UnityEditor;
using UnityEngine;

namespace AstraBricks.EditorTools
{
    /// <summary>Handy access to the recorded sessions: open the folder, switch recording on or off.</summary>
    public static class TelemetryMenu
    {
        const string ConfigPath = "Assets/Config/GameConfig.asset";

        [MenuItem("Astra Bricks/Telemetry/Open Folder", false, 20)]
        static void OpenFolder()
        {
            string folder = Folder();
            Directory.CreateDirectory(folder);
            EditorUtility.RevealInFinder(folder);
        }

        [MenuItem("Astra Bricks/Telemetry/Open Folder", true)]
        static bool OpenFolderValidate() => true;

        [MenuItem("Astra Bricks/Telemetry/Toggle Recording", false, 21)]
        static void ToggleRecording()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (config == null)
            {
                Debug.LogError("Telemetry: config not found at " + ConfigPath);
                return;
            }

            config.telemetry.enabled = !config.telemetry.enabled;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            Debug.Log("Telemetry recording " + (config.telemetry.enabled ? "enabled" : "disabled"));
        }

        [MenuItem("Astra Bricks/Telemetry/Toggle Recording", true)]
        static bool ToggleRecordingValidate() => File.Exists(ConfigPath);

        static string Folder()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);

            if (config != null && !string.IsNullOrEmpty(config.telemetry.directory))
                return config.telemetry.directory;

            return Path.Combine(Application.persistentDataPath, "Telemetry");
        }
    }
}
