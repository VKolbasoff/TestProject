using System;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>Brick material: decides how the brick looks and how tough it is.</summary>
    public enum BrickMaterial
    {
        /// <summary>Glossy tile without a rim, breaks at once.</summary>
        Glass = 0,
        /// <summary>Tile with a metal rim, survives several hits.</summary>
        Steel = 1
    }

    /// <summary>Brick colour, ordered by the light spectrum: red first, violet last.</summary>
    public enum BrickColor
    {
        Red = 0,
        Gold = 1,
        Green = 2,
        Blue = 3,
        Purple = 4
    }

    /// <summary>
    /// One brick type: hierarchy number, look, strength and points.
    /// New properties are added here and show up for every type at once.
    /// </summary>
    [Serializable]
    public class BrickType
    {
        [Tooltip("Hierarchical number: glass types come first in spectrum order, then the steel ones. Rows follow this order.")]
        public int number = 1;

        [Tooltip("Material of the brick.")]
        public BrickMaterial material = BrickMaterial.Glass;

        [Tooltip("Colour of the brick in spectrum order.")]
        public BrickColor color = BrickColor.Red;

        [Tooltip("Sprite drawn for this type. Taken from the brick atlas.")]
        public Sprite sprite;

        [Tooltip("Optional damage stages. Index 0 = untouched brick, the last one = one hit left. " +
                 "When set, the brick switches the picture after every hit; 'hits' should match the length.")]
        public Sprite[] stages = new Sprite[0];

        [Min(1)]
        [Tooltip("Ball hits needed to break the brick. 1 = breaks at once, 2 = needs two hits.")]
        public int hits = 1;

        [Tooltip("Wobble duration before the brick disappears, seconds. Lighter types vanish faster.")]
        public float breakShakeDuration = 0.12f;

        [Tooltip("Points awarded when the brick breaks.")]
        public int points = 10;

        [Tooltip("Stable brick: nothing breaks it except the comet ball, which pays its points.")]
        public bool stable;

        [Tooltip("Comet proof: the comet ball bounces off this brick instead of breaking it. " +
                 "Only the special buff that is not in the game yet can open it.")]
        public bool cometProof;

        [Tooltip("Stands still when hit: no wobble, no tilt, only the damage stage changes. " +
                 "Use it for concrete that has to read as a solid slab.")]
        public bool steadyOnHit;

        [Tooltip("Explosive brick: when broken it blows up every breakable brick in the eight cells around it. " +
                 "Stable bricks survive, concrete drops to its third picture, and other explosive bricks go off in a chain.")]
        public bool explosive;

        [Tooltip("Sprite drawn over the brick picture that fades in and out like a burning fuse. " +
                 "Empty = no overlay. Used by explosive bricks.")]
        public Sprite glowSprite;
    }

    /// <summary>
    /// Brick catalogue: the whole set with its properties, stored in Assets/Config/BrickDatabase.asset.
    /// The grid orders types by the hierarchy number, so the list order in the inspector does not matter.
    /// </summary>
    [CreateAssetMenu(menuName = "Astra Bricks/Brick Database", fileName = "BrickDatabase")]
    public class BrickDatabase : ScriptableObject
    {
        [Tooltip("All brick types of the set.")]
        public BrickType[] types = new BrickType[0];

        /// <summary>How many brick types are defined.</summary>
        public int Count => types != null ? types.Length : 0;

        /// <summary>Types sorted by the hierarchy number: the order the brick grid uses.</summary>
        public BrickType[] Ordered()
        {
            if (types == null) return new BrickType[0];

            var copy = (BrickType[])types.Clone();
            Array.Sort(copy, CompareByNumber);
            return copy;
        }

        /// <summary>Type with the given hierarchy number, or null.</summary>
        public BrickType Find(int number)
        {
            if (types == null) return null;

            for (int i = 0; i < types.Length; i++)
                if (types[i] != null && types[i].number == number) return types[i];

            return null;
        }

        static int CompareByNumber(BrickType a, BrickType b)
        {
            int na = a != null ? a.number : int.MaxValue;
            int nb = b != null ? b.number : int.MaxValue;
            return na.CompareTo(nb);
        }
    }
}
