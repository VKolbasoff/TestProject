using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// Portrait window: on a screen wider than the configured portrait shape the game keeps a centred
    /// portrait column. The main camera renders inside the column only, the screen canvases render through
    /// that camera (so they follow the column), and the sides are filled with bars that fade into the
    /// picture. A tall screen (a phone in portrait) is filled edge to edge, so nothing changes there.
    /// The window is created once at start, lives across scene loads and picks up the camera and the
    /// canvases of every scene by itself; nothing is placed in the scenes.
    /// </summary>
    public class PortraitWindow : MonoBehaviour
    {
        /// <summary>Sorting order of the bars: above every screen canvas (the highest order is 32767).</summary>
        const int FrameSortingOrder = 30000;

        /// <summary>Distance of the canvas plane from the camera, the same the Main HUD uses.</summary>
        const float CanvasPlaneDistance = 8f;

        /// <summary>How often the loaded canvases are looked up again, seconds of unscaled time.</summary>
        const float CanvasScanInterval = 1f;

        static PortraitWindow instance;

        GameConfig config;

        Canvas frameCanvas;
        Image leftBar;
        Image leftFade;
        Image rightFade;
        Image rightBar;
        Sprite fadeLeft;
        Sprite fadeRight;

        readonly List<Canvas> canvases = new List<Canvas>();
        Camera fitCamera;
        float nextCanvasScan;

        bool frameShown;
        int shownLeft = -1;
        int shownRight = -1;
        int shownFeather = -1;
        Color shownBarColor;

        PortraitWindowSettings Settings => GameConfig.Resolve(config).portraitWindow;

        /// <summary>Side margin of the column: the fade band plus the clear gap between the fade and the field.</summary>
        static float Margin(PortraitWindowSettings settings)
        {
            return Mathf.Clamp(settings.feather, 0f, 0.45f) + Mathf.Clamp(settings.gap, 0f, 0.45f);
        }

        /// <summary>Play mode runs with domain reload disabled: statics are reset so every run starts clean.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            instance = null;
            SceneManager.sceneLoaded -= BootOnSceneLoaded;
        }

        /// <summary>Creates the persistent window once the first scene is loaded and its config is in memory.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Application.isPlaying || instance != null) return;

            // The level editor is a tool scene: it keeps its own layout. The window is created on the
            // first real scene loaded after it, so a Play started from the level editor still gets one.
            if (SceneManager.GetActiveScene().name == "LevelEditor")
            {
                SceneManager.sceneLoaded -= BootOnSceneLoaded;
                SceneManager.sceneLoaded += BootOnSceneLoaded;
                return;
            }

            CreateWindow();
        }

        static void BootOnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (instance != null)
            {
                SceneManager.sceneLoaded -= BootOnSceneLoaded;
                return;
            }

            if (scene.name == "LevelEditor") return;

            SceneManager.sceneLoaded -= BootOnSceneLoaded;
            CreateWindow();
        }

        static void CreateWindow()
        {
            var go = new GameObject("PortraitWindow", typeof(RectTransform));
            DontDestroyOnLoad(go);
            go.AddComponent<PortraitWindow>();
        }

        /// <summary>
        /// The config asset referenced by the loaded scene: the window is not placed in any scene, so it
        /// looks for the asset the scene components point at, the same way MusicPlayer does.
        /// </summary>
        static GameConfig FindConfig()
        {
            var all = Resources.FindObjectsOfTypeAll<GameConfig>();
            for (int i = 0; i < all.Length; i++)
            {
                // A temporary resolve fallback has no asset name, the real asset is GameConfig.
                if (all[i] != null && !string.IsNullOrEmpty(all[i].name)) return all[i];
            }

            return all.Length > 0 ? all[0] : null;
        }

        void Awake()
        {
            instance = this;
            config = FindConfig();
            fitCamera = Camera.main;
            BuildFrame();
            Apply();
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            DestroyFade(fadeLeft);
            DestroyFade(fadeRight);
        }

        static void DestroyFade(Sprite sprite)
        {
            if (sprite == null) return;
            if (sprite.texture != null) Destroy(sprite.texture);
            Destroy(sprite);
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            canvases.Clear();
            nextCanvasScan = 0f;
            fitCamera = Camera.main;

            // Applied at once, before the screen components reach Start: they must already see the
            // canvas sized to the portrait column.
            Apply();
        }

        // Update, not LateUpdate: PlayfieldCamera refits the field in LateUpdate and must already see
        // the new camera aspect of this frame when the window changes size.
        void Update()
        {
            Apply();
        }

        void Apply()
        {
            int width = Screen.width;
            int height = Screen.height;
            if (width <= 0 || height <= 0) return;

            var settings = Settings;
            var field = GameConfig.Resolve(config).field;
            if (fitCamera == null) fitCamera = Camera.main;

            // Portrait column in pixels: full height. Its shape is the playfield plus the side margins:
            // the fade band at the edge and the clear gap kept between the fade and the field, so the
            // fade never covers the field. PlayfieldCamera fits the field by the height inside it.
            float margin = Mathf.Clamp(Margin(settings), 0f, 0.45f);
            float fieldAspect = field.height > 0f ? field.width / field.height : 9f / 16f;
            float aspect = fieldAspect / (1f - 2f * margin);
            int column = settings.enabled ? Mathf.Min(width, Mathf.RoundToInt(height * aspect)) : width;
            int left = (width - column) / 2;
            int right = width - column - left;
            bool framed = settings.enabled && column < width;

            if (fitCamera != null)
            {
                var rect = framed
                    ? new Rect(left / (float)width, 0f, column / (float)width, 1f)
                    : new Rect(0f, 0f, 1f, 1f);
                if (fitCamera.rect != rect) fitCamera.rect = rect;
            }

            FitCanvases();
            UpdateFrame(framed, settings, column, left, right);
        }

        /// <summary>
        /// Screen space - Overlay canvases do not belong to a camera, so they would cover the whole screen.
        /// They are moved to the camera (Screen space - Camera): the camera draws the portrait column and
        /// its pixel rect sizes the canvas, so the layout and the Canvas Scaler count from the column
        /// exactly as they counted from the whole screen before. The project's screens already read the
        /// canvas camera for input, so presses land where they did.
        /// </summary>
        void FitCanvases()
        {
            if (fitCamera == null) return;

            if (Time.unscaledTime >= nextCanvasScan)
            {
                nextCanvasScan = Time.unscaledTime + CanvasScanInterval;
                canvases.Clear();
                var all = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
                for (int i = 0; i < all.Length; i++)
                    if (all[i].isRootCanvas) canvases.Add(all[i]);
            }

            bool changed = false;
            for (int i = 0; i < canvases.Count; i++)
            {
                var canvas = canvases[i];
                if (canvas == null || canvas == frameCanvas) continue;
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue; // already follows the camera

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = fitCamera;
                canvas.planeDistance = CanvasPlaneDistance;
                changed = true;
            }

            if (changed) Canvas.ForceUpdateCanvases();
        }

        void BuildFrame()
        {
            var go = new GameObject("Frame", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            frameCanvas = go.GetComponent<Canvas>();
            frameCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            frameCanvas.sortingOrder = FrameSortingOrder;
            frameCanvas.enabled = false;

            // No Canvas Scaler on purpose: one canvas unit is one screen pixel, so the bars are placed in
            // pixels whatever the screen density and the canvas scalers of the screens are.
            leftBar = CreateImage("LeftBar", null);
            fadeLeft = BuildFadeSprite(true);
            leftFade = CreateImage("LeftFade", fadeLeft);
            fadeRight = BuildFadeSprite(false);
            rightFade = CreateImage("RightFade", fadeRight);
            rightBar = CreateImage("RightBar", null);
        }

        Image CreateImage(string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(frameCanvas.transform, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// White strip with an alpha ramp for the fade next to a bar: one end is opaque (it matches the
        /// bar), the other end is clear (the picture shows through). The Image colour tints the strip.
        /// </summary>
        static Sprite BuildFadeSprite(bool opaqueAtLeft)
        {
            const int steps = 128;
            var texture = new Texture2D(steps, 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[steps];
            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)(steps - 1); // 0 at the left end, 1 at the right end
                float alpha = opaqueAtLeft ? 1f - t : t;
                pixels[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * alpha));
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, steps, 1f), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        void UpdateFrame(bool framed, PortraitWindowSettings settings, int column, int left, int right)
        {
            if (frameCanvas == null) return;

            if (frameCanvas.enabled != framed) frameCanvas.enabled = framed;
            if (!framed)
            {
                frameShown = false;
                return;
            }

            // Fade width in pixels, a share of the column; never wider than a bar, so the fade always
            // ends on the bar side instead of hanging past it.
            float share = Mathf.Clamp(settings.feather, 0f, 0.45f);
            int feather = Mathf.Min(Mathf.RoundToInt(column * share), Mathf.Min(left, right));

            Color color = settings.barColor;
            if (color != shownBarColor)
            {
                shownBarColor = color;
                leftBar.color = color;
                leftFade.color = color;
                rightFade.color = color;
                rightBar.color = color;
            }

            if (frameShown && left == shownLeft && right == shownRight && feather == shownFeather) return;
            frameShown = true;
            shownLeft = left;
            shownRight = right;
            shownFeather = feather;

            PlaceBar(leftBar.rectTransform, false, 0, left);
            PlaceBar(leftFade.rectTransform, false, left, feather);
            PlaceBar(rightBar.rectTransform, true, 0, right);
            PlaceBar(rightFade.rectTransform, true, right, feather);
        }

        /// <summary>
        /// Stretches a bar vertically along the left or right screen edge: <paramref name="edge"/> pixels
        /// away from that edge, <paramref name="width"/> pixels wide.
        /// </summary>
        static void PlaceBar(RectTransform rect, bool rightSide, int edge, int width)
        {
            float side = rightSide ? 1f : 0f;
            rect.anchorMin = new Vector2(side, 0f);
            rect.anchorMax = new Vector2(side, 1f);
            rect.pivot = new Vector2(side, 0.5f);
            rect.sizeDelta = new Vector2(width, 0f);
            rect.anchoredPosition = new Vector2(rightSide ? -edge : edge, 0f);
        }
    }
}
