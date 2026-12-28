using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Tap button for screens that have no EventSystem: the button keeps its own sprite on and shows a
    /// pressed group over it while the pointer is held inside its rect. The click fires when the pointer
    /// is let go inside the rect; dragging off the button drops the press and fires nothing.
    /// </summary>
    public class PressButton : MonoBehaviour
    {
        [Tooltip("Rect the pointer must press: the button counts inside it. Empty = this object's own rect.")]
        public RectTransform area;

        [Tooltip("Group shown over the button while it is held: the pressed cap and the icon, sunk down a little.")]
        public GameObject pressed;

        /// <summary>Raised when the pointer is let go over the button.</summary>
        public event System.Action Clicked;

        bool held;

        /// <summary>True while the pointer is held on the button.</summary>
        public bool Held => held;

        RectTransform Area
        {
            get
            {
                if (area == null) area = transform as RectTransform;
                return area;
            }
        }

        void OnDisable()
        {
            SetHeld(false);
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

                if (click)
                {
                    var sound = SoundPlayer.Current;
                    if (sound != null) sound.PlayButtonClick();

                    Clicked?.Invoke();
                }
            }
        }

        /// <summary>The pressed group goes on while the button is held, the button itself stays on.</summary>
        void SetHeld(bool value)
        {
            held = value;

            if (pressed != null && pressed.activeSelf != held) pressed.SetActive(held);
        }

        /// <summary>True when the screen point is inside the rect drawn on the canvas.</summary>
        bool Contains(Vector2 screen)
        {
            var rect = Area;
            if (rect == null || !rect.gameObject.activeInHierarchy) return false;

            var canvas = rect.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;

            return RectTransformUtility.RectangleContainsScreenPoint(rect, screen, camera);
        }

        /// <summary>
        /// Snapshot of the pointer this frame: pressed now, still held, released now, and where it is.
        /// Same devices the paddle and the report read.
        /// </summary>
        static void ReadPointer(out bool downNow, out bool pointerHeld, out bool releasedNow, out Vector2 screen)
        {
            downNow = false;
            pointerHeld = false;
            releasedNow = false;
            screen = Vector2.zero;

            var touch = UnityEngine.InputSystem.Touchscreen.current;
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

            var mouse = UnityEngine.InputSystem.Mouse.current;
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
