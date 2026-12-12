using System.Collections.Generic;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Active buffs and debuffs. Pickups report here, the paddle and the ball ask for their multipliers,
    /// so every effect is applied in one place and expires on its own timer.
    /// </summary>
    public class ModifierService : MonoBehaviour
    {
        static ModifierService current;

        class ActiveModifier
        {
            public PickupDefinition definition;
            public float remaining;
        }

        readonly List<ActiveModifier> active = new List<ActiveModifier>();

        /// <summary>Service in the scene, or null when the scene has none.</summary>
        public static ModifierService Current
        {
            get
            {
                // A static reference can survive as a destroyed object after a domain reload,
                // so it is re-found when needed instead of staying dead for the whole session.
                if (current == null) current = FindAnyObjectByType<ModifierService>();
                return current;
            }
        }

        void Awake()
        {
            current = this;
        }

        void OnEnable()
        {
            current = this;
        }

        void OnDestroy()
        {
            if (current == this) current = null;
        }

        void Update()
        {
            if (active.Count == 0) return;

            float dt = Time.deltaTime;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var mod = active[i];
                if (mod.definition == null || mod.definition.duration <= 0f) continue;

                mod.remaining -= dt;
                if (mod.remaining <= 0f) active.RemoveAt(i);
            }
        }

        /// <summary>Applies a pickup. Catching the same one again refreshes its timer.</summary>
        public void Apply(PickupDefinition definition)
        {
            if (definition == null) return;

            // Instant effects fire once and never enter the timed list.
            if (definition.target == PickupTarget.Multiball)
            {
                var balls = FindAnyObjectByType<BallController>();
                if (balls != null) balls.SpawnExtraBalls(Mathf.Max(1, definition.amount));
                return;
            }

            if (definition.target == PickupTarget.AddLife)
            {
                var lives = LifeTracker.Current;
                if (lives != null) lives.Add(Mathf.Max(1, definition.amount));
                return;
            }

            if (definition.target == PickupTarget.RemoveLife)
            {
                var lives = LifeTracker.Current;
                if (lives != null) lives.Spend();
                return;
            }

            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].definition != null && active[i].definition.number == definition.number)
                {
                    active[i].remaining = definition.duration;
                    return;
                }
            }

            active.Add(new ActiveModifier { definition = definition, remaining = definition.duration });
        }

        /// <summary>Combined multiplier for the paddle width: 1 = unchanged.</summary>
        public float PaddleWidthMultiplier => Product(PickupTarget.PaddleWidth);

        /// <summary>Combined multiplier for the ball speed: 1 = unchanged.</summary>
        public float BallSpeedMultiplier => Product(PickupTarget.BallSpeed);

        /// <summary>Combined multiplier for the points awarded per brick: 1 = unchanged.</summary>
        public float ScoreMultiplier => Product(PickupTarget.ScoreMultiplier);

        /// <summary>Combined multiplier for the ball radius: 1 = unchanged.</summary>
        public float BallSizeMultiplier => Product(PickupTarget.BallSize);

        /// <summary>True while an effect of this kind is running.</summary>
        public bool IsActive(PickupTarget target)
        {
            for (int i = 0; i < active.Count; i++)
            {
                var definition = active[i].definition;
                if (definition != null && definition.target == target) return true;
            }

            return false;
        }

        /// <summary>
        /// Fill 0..1 of the bar of the given sign: taken from the effect that expires last,
        /// so a running buff and a running debuff each show their own timer.
        /// Effects with no duration never expire and get no bar.
        /// </summary>
        public bool TryGetFill(bool debuff, out float fill)
        {
            fill = 0f;

            float bestRemaining = -1f;
            float bestDuration = 1f;

            for (int i = 0; i < active.Count; i++)
            {
                var mod = active[i];
                var definition = mod.definition;
                if (definition == null || definition.isDebuff != debuff || definition.duration <= 0f) continue;

                if (mod.remaining > bestRemaining)
                {
                    bestRemaining = mod.remaining;
                    bestDuration = definition.duration;
                }
            }

            if (bestRemaining < 0f) return false;

            fill = Mathf.Clamp01(bestRemaining / Mathf.Max(0.01f, bestDuration));
            return fill > 0f;
        }

        /// <summary>How many effects are running, for the HUD.</summary>
        public int ActiveCount => active.Count;

        float Product(PickupTarget target)
        {
            float result = 1f;

            for (int i = 0; i < active.Count; i++)
            {
                var mod = active[i];
                if (mod.definition == null || mod.definition.target != target) continue;
                result *= Mathf.Max(0.01f, mod.definition.multiplier);
            }

            return result;
        }
    }
}