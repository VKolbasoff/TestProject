using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstraBricks.SlideTest
{
    /// <summary>
    /// Temporary entry to the slide test scene: a small button at the bottom of the title screen that
    /// opens the sandbox on tap. Reads the pointer on its own, like the game's PressButton, so the test
    /// project stays apart from the game code. Remove this object and the SlideTest folder when done.
    /// </summary>
    public class SlideTestButton : MonoBehaviour
    {
        [Tooltip("Scene opened on tap.")]
        public string sceneName = "SlideTest";

        [Tooltip("Button tint while the pointer is not on it.")]
        public Color idleColor = new Color(1f, 1f, 1f, 0.16f);

        [Tooltip("Button tint while the pointer is held on it.")]
        public Color pressedColor = new Color(1f, 1f, 1f, 0.38f);

        Image background;
        bool held;

        void Awake()
        {
            background = GetComponent<Image>();
            ApplyColor();
        }

        void OnDisable()
        {
            held = false;
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            ReadPointer(out bool downNow, out bool pointerHeld, out bool releasedNow, out Vector2 screen);
            bool inside = Contains(screen);

            if (downNow) SetHeld(inside);
            else if (pointerHeld && held && !inside) SetHeld(false);

            if (releasedNow)
            {
                bool click = held && inside;
                SetHeld(false);

                if (click) SceneManager.LoadScene(sceneName);
            }
        }

        void SetHeld(bool value)
        {
            if (held == value) return;
            held = value;
            ApplyColor();
        }

        void ApplyColor()
        {
            if (background == null) background = GetComponent<Image>();
            if (background != null) background.color = held ? pressedColor : idleColor;
        }

        bool Contains(Vector2 screen)
        {
            var rect = transform as RectTransform;
            if (rect == null || !gameObject.activeInHierarchy) return false;

            var canvas = GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;

            return RectTransformUtility.RectangleContainsScreenPoint(rect, screen, camera);
        }

        /// <summary>Snapshot of the pointer this frame, the same devices the game buttons read.</summary>
        static void ReadPointer(out bool downNow, out bool pointerHeld, out bool releasedNow, out Vector2 screen)
        {
            downNow = false;
            pointerHeld = false;
            releasedNow = false;
            screen = Vector2.zero;

            var touch = Touchscreen.current;
            if (touch != null)
            {
                var press = touch.primaryTouch.press;
                if (press.isPressed || press.wasPressedThisFrame || press.wasReleasedThisFrame)
                {
                    downNow = press.wasPressedThisFrame;
                    pointerHeld = press.isPressed;
                    releasedNow = press.wasReleasedThisFrame;
                    screen = touch.primaryTouch.position.ReadValue();
                    return;
                }
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                var button = mouse.leftButton;
                downNow = button.wasPressedThisFrame;
                pointerHeld = button.isPressed;
                releasedNow = button.wasReleasedThisFrame;
                screen = mouse.position.ReadValue();
            }
        }
    }
}
