using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstraBricks.LevelEditor.EditorTools
{
    /// <summary>
    /// Builds the level editor scene from code: a camera, a portrait canvas and the
    /// <see cref="LevelEditorScreen"/> that draws the pools and cards at runtime.
    /// When the editor scene is already open in the editor it is rebuilt in place; otherwise a new
    /// scene is created additively, saved and closed, so the scene the editor has open stays untouched.
    /// </summary>
    public static class LevelEditorSceneBuilder
    {
        const string ScenePath = "Assets/LevelEditor/LevelEditor.unity";
        const string ConfigPath = "Assets/Config/GameConfig.asset";
        const string BackgroundPath = "Assets/Art/Backgrounds/back_01.png";
        const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        const string LevelsFolder = "Assets/Config/Levels";

        /// <summary>
        /// Reimports the level masks and the config from disk and redraws the cards of the level editor
        /// that is running in Play mode. Edits made outside the editor (a mask trimmed in a text editor,
        /// the config rewritten by a script) show up without restarting Play.
        /// </summary>
        [MenuItem("Astra Bricks/Levels/Refresh Level Previews")]
        public static void RefreshLevelPreviews()
        {
            AssetDatabase.Refresh();

            int masks = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:TextAsset", new[] { LevelsFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".txt", System.StringComparison.OrdinalIgnoreCase)) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                masks++;
            }

            AssetDatabase.ImportAsset(ConfigPath, ImportAssetOptions.ForceUpdate);

            if (!EditorApplication.isPlaying)
            {
                Debug.Log("[level-editor] reimported " + masks + " level masks and the config; press Play in the level editor to see the previews.");
                return;
            }

            var screen = Object.FindAnyObjectByType<LevelEditorScreen>();
            if (screen == null)
            {
                Debug.LogWarning("[level-editor] reimported " + masks + " level masks and the config; no LevelEditorScreen is running — open the level editor scene to redraw the previews.");
                return;
            }

            screen.RefreshPreviews();
            Debug.Log("[level-editor] previews refreshed from " + masks + " level masks.");
        }

        [MenuItem("Astra Bricks/Levels/Open Level Editor")]
        public static void OpenLevelEditor()
        {
            if (System.IO.File.Exists(ScenePath))
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else
                Debug.LogError("[level-editor] scene not found: " + ScenePath + " — run Astra Bricks/Levels/Build Level Editor Scene first.");
        }

        [MenuItem("Astra Bricks/Levels/Build Level Editor Scene")]
        public static void BuildScene()
        {
            // The editor scene is open right now: rebuild it in place. A second scene with the same
            // path cannot be saved over it ("overwriting the same path as another open scene is not allowed").
            var open = SceneManager.GetSceneByPath(ScenePath);
            if (open.IsValid() && open.isLoaded)
            {
                FillScene(open);
                EditorSceneManager.MarkSceneDirty(open);
                EditorSceneManager.SaveScene(open);
                AssetDatabase.SaveAssets();
                Debug.Log("[level-editor] scene rebuilt in place at " + ScenePath);
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            FillScene(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.SaveAssets();
            Debug.Log("[level-editor] scene rebuilt at " + ScenePath);
        }

        /// <summary>Wipes the scene and fills it with the camera and the editor canvas.</summary>
        static void FillScene(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                UnityEngine.Object.DestroyImmediate(root);

            // Camera: plain solid colour; the background picture is drawn by the screen itself.
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            if (camGo.scene != scene) SceneManager.MoveGameObjectToScene(camGo, scene);

            var camera = camGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.04f, 0.10f, 1f);
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camGo.AddComponent<AudioListener>();

            var canvasGo = new GameObject("LevelEditor", typeof(RectTransform));
            if (canvasGo.scene != scene) SceneManager.MoveGameObjectToScene(canvasGo, scene);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 2400f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var screen = canvasGo.AddComponent<LevelEditorScreen>();
            screen.config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            screen.backgroundTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(BackgroundPath);
            screen.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            screen.frameSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            if (screen.config == null) Debug.LogError("[level-editor] GameConfig not found at " + ConfigPath);
            if (screen.font == null) Debug.LogError("[level-editor] font not found at " + FontPath);
        }
    }
}
