using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstraBricks.SlideTest.EditorTools
{
    /// <summary>
    /// Builds the slide test sandbox from code, so the scene can be recreated after any change:
    /// the scene asset with a camera, the test roots (sliding field, falling wall, stub) and the
    /// top test switch button. The test is opened from the Astra Bricks menu (Open Slide Test Scene);
    /// the title screen has no entry button and the scene is not in the build settings.
    /// Scenes are opened additively, so the scene already open in the editor stays untouched.
    /// </summary>
    public static class SlideTestSceneBuilder
    {
        const string ScenePath = "Assets/SlideTest/SlideTest.unity";
        const string LiberationPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        [MenuItem("Astra Bricks/Tests/Open Slide Test Scene")]
        public static void OpenTestScene()
        {
            if (System.IO.File.Exists(ScenePath))
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else
                Debug.LogError("[slide-test] scene not found: " + ScenePath + " — run Astra Bricks/Tests/Build Slide Test Scene first.");
        }

        [MenuItem("Astra Bricks/Tests/Build Slide Test Scene")]
        public static void BuildAll()
        {
            BuildScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[slide-test] scene is up to date.");
        }

        static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

            // Camera: dark solid background, orthographic, fits the 100 x 170 playfield to the screen.
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            SceneManager.MoveGameObjectToScene(camGo, scene);

            var camera = camGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.04f, 0.10f, 1f);
            camera.orthographic = true;
            camera.orthographicSize = 85f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camGo.AddComponent<AudioListener>();

            var fit = camGo.AddComponent<SlideTestCamera>();
            fit.fieldWidth = 100f;
            fit.fieldHeight = 170f;

            var fieldGo = new GameObject("SlideField");
            SceneManager.MoveGameObjectToScene(fieldGo, scene);
            var slideField = fieldGo.AddComponent<SlideField>();

            // Test 1 also gets a paddle and a ball: bricks can be knocked out while the field slides.
            var slideBall = fieldGo.AddComponent<SlideBall>();
            slideBall.field = slideField;

            // Test 2: standing wall whose bricks shake loose and fall. Test 3: brick drift, a hit brick
            // is pushed one cell up instead of breaking. Both start switched off; the switcher turns
            // on the one that is running.
            var wallGo = new GameObject("SlideWallFall");
            SceneManager.MoveGameObjectToScene(wallGo, scene);
            wallGo.AddComponent<SlideWallFall>();
            wallGo.SetActive(false);

            var driftGo = new GameObject("SlideDrift");
            SceneManager.MoveGameObjectToScene(driftGo, scene);
            driftGo.AddComponent<SlideDrift>();
            driftGo.SetActive(false);

            BuildTestSwitch(scene, fieldGo, wallGo, driftGo);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);
        }

        /// <summary>Top-of-screen button that cycles the tests; its label shows the running test number.</summary>
        static void BuildTestSwitch(Scene scene, GameObject test1, GameObject test2, GameObject test3)
        {
            var canvasGo = new GameObject("TestUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasGo, scene);

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            var switcher = canvasGo.AddComponent<SlideTestSwitcher>();
            switcher.tests = new[] { test1, test2, test3 };

            var buttonGo = new GameObject("TestSwitchButton", typeof(RectTransform));
            buttonGo.transform.SetParent(canvasGo.transform, false);

            var rt = (RectTransform)buttonGo.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -24f);
            rt.sizeDelta = new Vector2(170f, 120f);

            var image = buttonGo.AddComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.color = new Color(1f, 1f, 1f, 0.16f);
            image.raycastTarget = true;

            var cycle = buttonGo.AddComponent<SlideTestCycleButton>();
            cycle.switcher = switcher;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(buttonGo.transform, false);

            var labelRt = (RectTransform)labelGo.transform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;

            var label = labelGo.AddComponent<TextMeshProUGUI>();
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LiberationPath);
            label.text = "1";
            label.fontSize = 56f;
            label.color = new Color(1f, 1f, 1f, 0.85f);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;

            switcher.label = label;
        }
    }
}
