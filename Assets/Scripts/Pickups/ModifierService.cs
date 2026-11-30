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
        public static ModifierService Current => current;

        void Awake()
        {
            if (current == null) current = this;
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