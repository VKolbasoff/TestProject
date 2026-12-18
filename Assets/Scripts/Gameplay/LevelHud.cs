using System.Collections.Generic;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Pieces of the level HUD — score, clock, lives, the settings gear — that a full-screen screen
    /// covers: the level briefing and the settings. While either is up the parts are hidden, so the
    /// counters do not show through the dark plate. Several screens may ask for the hide at once:
    /// the parts come back only when the last of them has let go.
    /// </summary>
    public class LevelHud : MonoBehaviour
    {
        [Tooltip("Parts of the level HUD hidden while a screen is up: score, clock, lives, settings gear.")]
        public GameObject[] parts = new GameObject[0];

        static LevelHud current;

        readonly List<object> hiddenBy = new List<object>();

        /// <summary>The level HUD of the running scene. Empty in a scene without one, like the test sandbox.</summary>
        public static LevelHud Current
        {
            get
            {
                if (current == null) current = FindAnyObjectByType<LevelHud>();
                return current;
            }
        }

        void OnEnable()
        {
            current = this;
        }

        /// <summary>One screen asks to hide the parts, or lets them go.</summary>
        public void SetHidden(object owner, bool hidden)
        {
            if (owner == null) return;

            bool listed = hiddenBy.Contains(owner);
            if (hidden == listed) return;

            if (hidden) hiddenBy.Add(owner);
            else hiddenBy.Remove(owner);

            Apply();
        }

        /// <summary>The parts are drawn only while nobody keeps them hidden.</summary>
        void Apply()
        {
            bool show = hiddenBy.Count == 0;

            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (part == null) continue;

                if (part.activeSelf != show) part.SetActive(show);
            }
        }
    }
}
