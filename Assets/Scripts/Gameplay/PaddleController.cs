using UnityEngine;
using UnityEngine.InputSystem;

namespace AstraBricks
{
    /// <summary>
    /// Paddle. Pointer control (Absolute — center under the pointer, Relative — swipe)
    /// plus arrow keys on PC; the mode is set in GameConfig.
    /// Size, speed, smoothing and bounce angle come from GameConfig;
    /// the collider and the child sprite are fitted to the config every frame.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(BoxCollider2D))]
    public class PaddleController : MonoBehaviour
    {
        [Tooltip("Game parameters asset. When empty, default values are used.")]
        public GameConfig config;

        [Tooltip("Camera used to convert pixels into units.")]
        public Camera targetCamera;

        [Tooltip("Child object holding the paddle sprite.")]
        public Transform visual;

        BoxCollider2D box;
        SpriteRenderer visualRenderer;
        float targetX;
        Vector2 lastPointerScreen;
        bool pointerHeld;

        float dipOffset;
        float dipAmount;
        float dipElapsed;
        bool dipping;

        GameConfig Cfg => GameConfig.Resolve(config);

        public float HalfWidth => box != null ? box.size.x * 0.5f : 0f;

        public float HalfHeight => box != null ? box.size.y * 0.5f : 0f;

        /// <summary>Top edge of the paddle: the ball starts and bounces there.</summary>
        public float TopEdgeY => transform.position.y + HalfHeight;

        float FieldBottom => -Cfg.field.height * 0.5f;

        void Awake()
        {
            box = GetComponent<BoxCollider2D>();
            if (targetCamera == null) targetCamera = Camera.main;
            if (visual == null) visual = transform.Find("Sprite");

            var p = transform.position;
            transform.position = new Vector3(p.x, FieldBottom + Cfg.paddle.heightAboveBottom, p.z);
            targetX = transform.position.x;
            ApplySize();
        }

        void Update()
        {
            var cfg = Cfg;
            float dt = Time.deltaTime;
            if (targetCamera == null) targetCamera = Camera.main;

            ApplySize();

            // Springiness is a Play-time feel only; in the editor the paddle sits at its rest height.
            if (Application.isPlaying) UpdateDip(dt);

            PlaceAtHeight();

            // Outside Play mode only the look matters: the paddle in the editor must show the size
            // and height from GameConfig, otherwise it snaps to a stale scene scale when Play stops.
            if (!Application.isPlaying) return;

            float axis = ReadKeyboardAxis();
            if (!Mathf.Approximately(axis, 0f)) targetX += axis * cfg.paddle.keyboardSpeed * dt;

            ReadPointer();

            float limit = Mathf.Max(0f, cfg.field.width * 0.5f - HalfWidth);
            targetX = Mathf.Clamp(targetX, -limit, limit);

            float x = transform.position.x;
            float step = targetX - x;
            if (cfg.paddle.followTime > 0.0001f)
                step *= 1f - Mathf.Exp(-dt / cfg.paddle.followTime);
            if (cfg.paddle.controlMode == PaddleControlMode.Absolute && cfg.paddle.maxCatchUpSpeed > 0.0001f)
                step = Mathf.Clamp(step, -cfg.paddle.maxCatchUpSpeed * dt, cfg.paddle.maxCatchUpSpeed * dt);
            x += step;

            var p = transform.position;
            transform.position = new Vector3(x, p.y, p.z);
        }

        /// <summary>Width multiplier from active buffs and debuffs: 1 = unchanged.</summary>
        float WidthMultiplier =>
            ModifierService.Current != null ? ModifierService.Current.PaddleWidthMultiplier : 1f;

        void PlaceAtHeight()
        {
            float y = FieldBottom + Cfg.paddle.heightAboveBottom + dipOffset;
            var p = transform.position;
            if (!Mathf.Approximately(p.y, y)) transform.position = new Vector3(p.x, y, p.z);
        }

        /// <summary>
        /// Ball hit: the paddle sags at once and springs back smoothly.
        /// The dip depth is picked at random inside the configured range, so hits do not feel cloned.
        /// </summary>
        public void Kick()
        {
            dipAmount = DipInUnits();
            dipOffset = -dipAmount;
            dipElapsed = 0f;
            dipping = true;
        }
        void UpdateDip(float dt)
        {
            if (!dipping) return;

            var cfg = Cfg;
            dipElapsed += dt;
            float t = Mathf.Clamp01(dipElapsed / Mathf.Max(0.01f, cfg.paddle.hitReturnTime));

            // Ease-out: the return starts fast and settles gently.
            float eased = 1f - (1f - t) * (1f - t);
            dipOffset = -dipAmount * (1f - eased);

            if (t >= 1f)
            {
                dipOffset = 0f;
                dipping = false;
            }
        }

        /// <summary>Random dip depth of one hit, in world units straight from the config.</summary>
        float DipInUnits()
        {
            var cfg = Cfg;
            float min = Mathf.Max(0f, cfg.paddle.hitDipMin);
            float max = Mathf.Max(min, cfg.paddle.hitDipMax);
            return Random.Range(min, max);
        }

        /// <summary>Fits the collider and the sprite to paddle width/height from the config.</summary>
        public void ApplySize()
        {
            var cfg = Cfg;
            float width = cfg.paddle.width * WidthMultiplier;
            if (cfg.paddle.maxWidth > 0f) width = Mathf.Min(width, cfg.paddle.maxWidth);

            if (box == null) box = GetComponent<BoxCollider2D>();
            if (box != null)
            {
                var size = new Vector2(width, cfg.paddle.height);
                if (box.size != size) box.size = size;
            }

            if (visual == null) visual = transform.Find("Sprite");
            // Cached: ApplySize runs every frame for live tuning, there is no need to get the renderer each time.
            if (visualRenderer == null && visual != null) visualRenderer = visual.GetComponent<SpriteRenderer>();
            var sr = visualRenderer;
            if (sr == null || sr.sprite == null) return;

            var target = new Vector2(width, cfg.paddle.height);

            if (sr.drawMode == SpriteDrawMode.Sliced || sr.drawMode == SpriteDrawMode.Tiled)
            {
                // 9-slice: the end caps keep their pixel size, only the middle stretches.
                if (sr.size != target) sr.size = target;
                if (visual.localScale != Vector3.one) visual.localScale = Vector3.one;
                return;
            }

            var spriteSize = sr.sprite.bounds.size;
            if (spriteSize.x <= 0f || spriteSize.y <= 0f) return;

            var scale = new Vector3(
                target.x / spriteSize.x,
                target.y / spriteSize.y,
                1f);

            // Only touch the transform when the value really changes, so an edit-mode preview
            // does not keep the scene dirty.
            if (visual.localScale != scale) visual.localScale = scale;
        }

        float ReadKeyboardAxis()
        {
            var kb = Keyboard.current;
            if (kb == null) return 0f;

            float axis = 0f;
            if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) axis -= 1f;
            if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) axis += 1f;
            return axis;
        }

        void ReadPointer()
        {
            Vector2 pointer = Vector2.zero;
            bool held = false;

            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.isPressed)
            {
                pointer = touch.primaryTouch.position.ReadValue();
                held = true;
            }
            else
            {
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.isPressed)
                {
                    pointer = mouse.position.ReadValue();
                    held = true;
                }
            }

            if (!held)
            {
                pointerHeld = false;
                return;
            }

            // Taps on the settings screen (or on its gear) are not paddle input: the paddle stays put,
            // so closing the screen does not send it to wherever the last tap was.
            var settings = SettingsHud.Active;
            if (settings != null && settings.BlocksPointer(pointer))
            {
                pointerHeld = false;
                return;
            }

            // A pointer on the side bars of the portrait window is not a paddle input: the camera does not
            // draw there. Without the bars the camera pixel rect is the whole screen, so nothing is dropped.
            if (targetCamera != null && !targetCamera.pixelRect.Contains(pointer))
            {
                pointerHeld = false;
                return;
            }

            if (Cfg.paddle.controlMode == PaddleControlMode.Absolute)
            {
                targetX = PointerWorldX(pointer);
                pointerHeld = true;
                lastPointerScreen = pointer;
                return;
            }

            if (!pointerHeld)
            {
                pointerHeld = true;
                lastPointerScreen = pointer;
                return;
            }

            targetX += (pointer.x - lastPointerScreen.x) * WorldPerPixel() * Cfg.paddle.swipeSensitivity;
            lastPointerScreen = pointer;
        }

        /// <summary>How many world units one screen pixel covers along X.</summary>
        float WorldPerPixel()
        {
            // The camera view, not the screen: in the portrait window a wide screen has side bars the
            // camera does not draw into.
            if (targetCamera == null || targetCamera.pixelWidth <= 0) return 0f;
            return 2f * targetCamera.orthographicSize * targetCamera.aspect / targetCamera.pixelWidth;
        }

        /// <summary>World X coordinate of a screen point.</summary>
        float PointerWorldX(Vector2 screenPoint)
        {
            if (targetCamera == null) return 0f;
            return targetCamera.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, 0f)).x;
        }
    }
}
