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
            /// <summary>How many times the same pickup was caught while its effect is still running.</summary>
            public int stacks = 1;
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

            // A pickup may cancel other kinds: the new one wins, so the old effect ends here
            // together with its timer. The list lives in the pickup database, not in code.
            if (definition.cancels != null)
            {
                for (int i = 0; i < definition.cancels.Length; i++) Cancel(definition.cancels[i]);
            }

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
                // The life loss goes through the ball controller: the last life ends the level exactly
                // like a lost ball does, instead of leaving the run alive with zero lives.
                var lives = LifeTracker.Current;
                if (lives == null) return;

                var balls = FindAnyObjectByType<BallController>();
                if (balls != null)
                {
                    balls.LoseLife();
                    return;
                }

                if (!lives.Spend())
                {
                    var defeat = ScreenEffect.Current;
                    if (defeat != null) defeat.PlayDefeat();
                }
                return;
            }

            if (definition.target == PickupTarget.ExtraTime)
            {
                var ball = FindAnyObjectByType<BallController>();
                if (ball != null) ball.AddTime(Mathf.Max(1, definition.amount));
                return;
            }

            if (definition.target == PickupTarget.RemoveTime)
            {
                var ball = FindAnyObjectByType<BallController>();
                if (ball != null) ball.RemoveTime(Mathf.Max(1, definition.amount));
                return;
            }

            if (definition.target == PickupTarget.ConvertBricks)
            {
                var field = FindAnyObjectByType<BrickField>();
                if (field != null) field.ConvertAll(definition.targetBricks, definition.targetBrick, definition.waveLeftToRight);
                return;
            }

            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].definition != null && active[i].definition.number == definition.number)
                {
                    active[i].remaining = definition.duration;

                    // Catching the gun buff again while it lasts raises the gun level, up to the limit of the pickup.
                    if (definition.target == PickupTarget.Guns)
                        active[i].stacks = Mathf.Min(MaxStacks(definition), active[i].stacks + 1);

                    return;
                }
            }

            active.Add(new ActiveModifier { definition = definition, remaining = definition.duration, stacks = 1 });
        }

        /// <summary>Stops every running effect of the given kind at once, timer and all.</summary>
        public void Cancel(PickupTarget target)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var definition = active[i].definition;
                if (definition != null && definition.target == target) active.RemoveAt(i);
            }
        }

        /// <summary>Combined multiplier for the paddle width: 1 = unchanged.</summary>
        public float PaddleWidthMultiplier => Product(PickupTarget.PaddleWidth);

        /// <summary>Combined multiplier for the ball speed: 1 = unchanged.</summary>
        public float BallSpeedMultiplier => Product(PickupTarget.BallSpeed);

        /// <summary>Combined multiplier for the points awarded per brick: 1 = unchanged.</summary>
        public float ScoreMultiplier => Product(PickupTarget.ScoreMultiplier);

        /// <summary>Combined multiplier for the ball radius: 1 = unchanged.</summary>
        public float BallSizeMultiplier => Product(PickupTarget.BallSize);

        /// <summary>
        /// Fixed bounce angle off the paddle in degrees while the Angle45 debuff is running: the contact
        /// point only picks the side. 0 when the debuff is not active, so the regular angle applies.
        /// </summary>
        public float PaddleFixedAngle
        {
            get
            {
                for (int i = 0; i < active.Count; i++)
                {
                    var definition = active[i].definition;
                    if (definition != null && definition.target == PickupTarget.Angle45)
                        return Mathf.Clamp(definition.amount, 1, 89);
                }

                return 0f;
            }
        }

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

        /// <summary>
        /// Level of the paddle guns: 0 when the gun buff is not running, 1 after the first catch and
        /// one higher for every further catch while it lasts, up to the pickup's amount.
        /// </summary>
        public int GunLevel
        {
            get
            {
                for (int i = 0; i < active.Count; i++)
                {
                    var definition = active[i].definition;
                    if (definition != null && definition.target == PickupTarget.Guns)
                        return Mathf.Clamp(active[i].stacks, 1, MaxStacks(definition));
                }

                return 0;
            }
        }

        static int MaxStacks(PickupDefinition definition)
        {
            return definition != null ? Mathf.Max(1, definition.amount) : 1;
        }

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