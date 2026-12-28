using UnityEngine;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// On/off icon button for screens that have no EventSystem. It is built like <see cref="PressButton"/>:
    /// the round button keeps its sprite and a pressed group sits over it while the pointer is held inside.
    /// The state changes the icon tint only: bright when on, dimmed when off. The button knows nothing about
    /// what it switches; the screen saves the state and applies it, the button reports every flip.
    /// </summary>
    public class ToggleButton : MonoBehaviour
    {
        [Tooltip("Press logic: shows the pressed cap while the pointer is held and reports the click.")]
        public PressButton button;

        [Tooltip("Icon sprite drawn on the button in both states: on the resting layer and on the pressed layer.")]
        public Sprite sprite;

        [Tooltip("Icon images that draw the sprite and take the state tint: the resting icon and its copy inside the pressed group.")]
        public Image[] icons = new Image[0];

        [Tooltip("Largest box the icon fits into, canvas units. The sprite keeps its aspect inside the box.")]
        public Vector2 iconBox = new Vector2(44f, 44f);

        [Tooltip("Icon tint of the on state.")]
        public Color onColor = Color.white;

        [Tooltip("Icon tint of the off state.")]
        public Color offColor = new Color(1f, 1f, 1f, 0.25f);

        [Tooltip("State the button starts with when the screen does not restore a saved one.")]
        public bool startOn = true;

        bool isOn;
        bool assigned;

        /// <summary>Current state: true = on, false = off.</summary>
        public bool IsOn => isOn;

        /// <summary>Raised when a tap flips the toggle. The argument is the new state.</summary>
        public event System.Action<bool> Changed;

        void Awake()
        {
            if (!assigned) isOn = startOn;
            ApplyLook();
        }

        void OnEnable()
        {
            if (button != null) button.Clicked += Flip;
        }

        void OnDisable()
        {
            if (button != null) button.Clicked -= Flip;
        }

        void OnValidate()
        {
            ApplyLook();
        }

        /// <summary>Sets the state without raising <see cref="Changed"/>: the screen restores a saved value with it.</summary>
        public void Set(bool value)
        {
            assigned = true;
            isOn = value;
            ApplyLook();
        }

        /// <summary>Player tap: flips the state and reports it.</summary>
        void Flip()
        {
            isOn = !isOn;
            assigned = true;
            ApplyLook();
            Changed?.Invoke(isOn);
        }

        /// <summary>Paints the icon: sprite, aspect fit inside the box and the tint of the current state.</summary>
        void ApplyLook()
        {
            if (icons == null) return;

            float boxWidth = Mathf.Max(1f, iconBox.x);
            float boxHeight = Mathf.Max(1f, iconBox.y);
            Color color = isOn ? onColor : offColor;

            foreach (var image in icons)
            {
                if (image == null) continue;

                if (image.sprite != sprite) image.sprite = sprite;
                image.color = color;
                image.preserveAspect = true;

                if (sprite == null) continue;

                Vector2 size = sprite.rect.size;
                float factor = Mathf.Min(boxWidth / Mathf.Max(1f, size.x), boxHeight / Mathf.Max(1f, size.y));
                image.rectTransform.sizeDelta = size * factor;
            }
        }
    }
}
