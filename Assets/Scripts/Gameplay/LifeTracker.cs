using System;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Lives of the current run. The ball asks here when it falls below the field:
    /// a life is spent, and when the last one is gone the level restarts.
    /// The starting amount and the hard cap are separate, so a life buff can push the player
    /// above the usual three but never past the cap. Every level starts from the starting amount again.
    /// </summary>
    public class LifeTracker : MonoBehaviour
    {
        static LifeTracker current;

        [Tooltip("Lives at the start of a level. Every level starts from this number again.")]
        [Min(1)]
        public int startLives = 3;

        [Tooltip("Hard cap for life buffs. The HUD shows the number, so the cap is not limited by the icon count.")]
        [Min(1)]
        public int maxLives = 10;

        int lives;

        /// <summary>Tracker in the scene, or null when the scene has none.</summary>
        public static LifeTracker Current
        {
            get
            {
                // A static reference can survive as a destroyed object after a domain reload,
                // so it is re-found when needed instead of staying dead for the whole session.
                if (current == null) current = FindAnyObjectByType<LifeTracker>();
                return current;
            }
        }

        /// <summary>
        /// Outside Play mode the level starts full, so the HUD in the editor shows the real look
        /// instead of an empty row.
        /// </summary>
        public int Lives => Application.isPlaying ? lives : StartLives;

        public int StartLives => Mathf.Clamp(startLives, 1, MaxLives);

        public int MaxLives => Mathf.Max(1, maxLives);

        /// <summary>Raised after every change: for the HUD and for effects.</summary>
        public event Action Changed;

        void Awake()
        {
            current = this;
            lives = StartLives;
        }

        void OnEnable()
        {
            current = this;
            if (lives <= 0) lives = StartLives;
        }

        void OnValidate()
        {
            if (maxLives < startLives) maxLives = startLives;
            if (startLives < 1) startLives = 1;
        }

        void OnDestroy()
        {
            if (current == this) current = null;
        }

        /// <summary>Spends one life. Returns false when that was the last one.</summary>
        public bool Spend()
        {
            if (lives <= 0) return false;

            lives--;
            Changed?.Invoke();

            return lives > 0;
        }

        /// <summary>Gives lives back, never above the cap.</summary>
        public void Add(int count)
        {
            if (count <= 0) return;

            lives = Mathf.Clamp(lives + count, 0, MaxLives);
            Changed?.Invoke();
        }

        public void ResetLives()
        {
            lives = StartLives;
            Changed?.Invoke();
        }
    }
}
