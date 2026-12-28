using System;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>What a pickup changes while it lasts.</summary>
    public enum PickupTarget
    {
        /// <summary>Paddle width.</summary>
        PaddleWidth = 0,
        /// <summary>Ball speed.</summary>
        BallSpeed = 1,
        /// <summary>Adds extra balls. Instant: it has no duration and is not kept active.</summary>
        Multiball = 2,
        /// <summary>Comet ball: breaks bricks and flies through them instead of bouncing.</summary>
        CometBall = 3,
        /// <summary>Points awarded per brick, multiplied.</summary>
        ScoreMultiplier = 4,
        /// <summary>Balls stick to the paddle and wait for a launch.</summary>
        StickyPaddle = 5,
        /// <summary>Ball radius, multiplied.</summary>
        BallSize = 6,
        /// <summary>One extra life. Instant: it has no duration and is not kept active.</summary>
        AddLife = 7,
        /// <summary>One life taken away. Instant: it has no duration and is not kept active.</summary>
        RemoveLife = 8,
        /// <summary>Fireballs blow up the touched brick together with its neighbours.</summary>
        Fireball = 9,
        /// <summary>Paddle guns: a gun on each end of the paddle. Each catch raises the gun level, up to the pickup amount.</summary>
        Guns = 10,
        /// <summary>Adds seconds to the level time limit. Instant: it has no duration and is not kept active.</summary>
        ExtraTime = 11,
        /// <summary>Converts every standing brick into the target brick type in a wave. Instant: it has no duration and is not kept active.</summary>
        ConvertBricks = 12,
        /// <summary>Takes seconds off the level time limit. Instant: it has no duration and is not kept active.</summary>
        RemoveTime = 13,
        /// <summary>The ball always bounces off the paddle at a fixed angle from vertical: the contact point only picks the side.</summary>
        Angle45 = 14
    }

    /// <summary>
    /// One pickup: what it changes, by how much, for how long and how it looks.
    /// A new pickup is one more entry in the database, no code changes.
    /// </summary>
    [Serializable]
    public class PickupDefinition
    {
        [Tooltip("Number of the pickup in the set.")]
        public int number = 1;

        [Tooltip("Name shown in the editor, for example 'Wider paddle'.")]
        public string title = "Pickup";

        [Tooltip("What the pickup changes while it lasts.")]
        public PickupTarget target = PickupTarget.PaddleWidth;

        [Tooltip("Effects of these kinds that this pickup cancels the moment it is caught. The new pickup wins: the old one stops at once and its timer is gone.")]
        public PickupTarget[] cancels = new PickupTarget[0];

        [Tooltip("Multiplier applied to the target. Above 1 makes it bigger or faster, below 1 smaller or slower.")]
        public float multiplier = 1.5f;

        [Tooltip("How many items a counting pickup adds. Used by Multiball: the number of extra balls. Used by Guns: the highest gun level the buff can reach. Used by ExtraTime: seconds added to the level limit. Used by RemoveTime: seconds taken off the level limit. Used by Angle45: the fixed bounce angle from vertical, degrees.")]
        [Min(1)]
        public int amount = 2;

        [Tooltip("How long the effect lasts, seconds. 0 = until the effect is replaced.")]
        public float duration = 10f;

        [Tooltip("Sprite of the falling token.")]
        public Sprite sprite;

        [Tooltip("Token tint. Green-ish reads as a buff, red-ish as a debuff.")]
        public Color tint = Color.white;

        [Tooltip("Relative chance of this pickup being dropped.")]
        [Range(0f, 10f)]
        public float weight = 1f;

        [Tooltip("True for a debuff: the token is drawn with the tint as is, buffs stay bright.")]
        public bool isDebuff;

        [Tooltip("Brick type number from BrickDatabase that a converting pickup turns every brick into. Used by ConvertBricks when the list is empty.")]
        [Min(0)]
        public int targetBrick = 0;

        [Tooltip("Optional list of brick type numbers from BrickDatabase for a converting pickup: the whole field turns into one colour picked at random from the list, never the same colour as the previous conversion. Empty = targetBrick is used for every brick. Used by ConvertBricks.")]
        public int[] targetBricks = new int[0];

        [Tooltip("Direction of the conversion wave, used by ConvertBricks: true = left to right, false = right to left.")]
        public bool waveLeftToRight = true;

        [Tooltip("Points for catching this pickup. 0 = no points. A debuff takes the same number off the score instead of adding it (the level score never drops below zero).")]
        [Min(0)]
        public int score = 0;
    }

    /// <summary>
    /// Pickup catalogue: every buff and debuff of the game with its numbers and look.
    /// Lives in Assets/Config/PickupDatabase.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Astra Bricks/Pickup Database", fileName = "PickupDatabase")]
    public class PickupDatabase : ScriptableObject
    {
        [Tooltip("All pickups of the set.")]
        public PickupDefinition[] pickups = new PickupDefinition[0];

        /// <summary>How many pickups are defined.</summary>
        public int Count => pickups != null ? pickups.Length : 0;

        /// <summary>Sum of all drop weights. 0 = nothing can drop.</summary>
        public float TotalWeight
        {
            get
            {
                if (pickups == null) return 0f;

                float total = 0f;
                for (int i = 0; i < pickups.Length; i++)
                    if (pickups[i] != null) total += Mathf.Max(0f, pickups[i].weight);

                return total;
            }
        }

        /// <summary>Random pickup, weighted by its drop chance. Null when nothing can drop.</summary>
        public PickupDefinition RandomPickup()
        {
            float total = TotalWeight;
            if (total <= 0f) return null;

            float roll = UnityEngine.Random.Range(0f, total);
            PickupDefinition last = null;

            for (int i = 0; i < pickups.Length; i++)
            {
                var p = pickups[i];
                if (p == null || p.weight <= 0f) continue;

                last = p;
                roll -= p.weight;
                if (roll <= 0f) return p;
            }

            // A float remainder can leave the roll just above zero: fall back to the last pickup that
            // actually can drop, never to the tail of the array (which may be empty or weightless).
            return last;
        }

        /// <summary>
        /// Random pickup of one kind, weighted by its drop chance among its own kind only: true picks a debuff,
        /// false picks a buff. Null when that kind has no drop weight.
        /// </summary>
        public PickupDefinition RandomPickup(bool debuff)
        {
            if (pickups == null) return null;

            float total = 0f;
            for (int i = 0; i < pickups.Length; i++)
                if (pickups[i] != null && pickups[i].isDebuff == debuff) total += Mathf.Max(0f, pickups[i].weight);

            if (total <= 0f) return null;

            float roll = UnityEngine.Random.Range(0f, total);
            PickupDefinition last = null;

            for (int i = 0; i < pickups.Length; i++)
            {
                var p = pickups[i];
                if (p == null || p.isDebuff != debuff) continue;

                last = p;
                roll -= Mathf.Max(0f, p.weight);
                if (roll <= 0f) return p;
            }

            return last;
        }

        /// <summary>Pickup with the given number, or null.</summary>
        public PickupDefinition Find(int number)
        {
            if (pickups == null) return null;

            for (int i = 0; i < pickups.Length; i++)
                if (pickups[i] != null && pickups[i].number == number) return pickups[i];

            return null;
        }
    }
}