using System;
using System.Collections.Generic;

namespace AstraBricks.Core
{
    /// <summary>One brick type as the simulator needs it: strength, flags and the break timing.</summary>
    public sealed class BrickKind
    {
        public int Number;
        public int Hits = 1;

        /// <summary>0 = glass, 1 = steel, the values of the game's BrickMaterial enum.</summary>
        public int Material;

        public int Color;
        public bool Stable;
        public bool CometProof;
        public bool SteadyOnHit;

        /// <summary>Explosive brick: its break blasts the ring of neighbours (BrickExplosion).</summary>
        public bool Explosive;

        /// <summary>The type starts without a picture (stages[0] is empty): an invisible brick.</summary>
        public bool StartsHidden;

        public float BreakShakeDuration = 0.12f;
        public int Points = 10;
    }

    /// <summary>
    /// The brick catalogue of the game, mirrored into plain data. The symbol-to-type rules copy
    /// BrickField.TypeForSymbol one for one, so the simulator builds the very same grid the game builds.
    /// </summary>
    public sealed class BrickCatalog
    {
        /// <summary>Types sorted by number: the order the brick grid works in.</summary>
        public BrickKind[] Types = new BrickKind[0];

        public BrickKind Kind(int index)
        {
            return Types != null && index >= 0 && index < Types.Length ? Types[index] : null;
        }

        public int IndexOf(BrickKind kind)
        {
            if (kind == null || Types == null) return -1;

            for (int i = 0; i < Types.Length; i++)
                if (ReferenceEquals(Types[i], kind)) return i;

            return -1;
        }

        public int IndexOfNumber(int number)
        {
            if (Types == null) return -1;

            for (int i = 0; i < Types.Length; i++)
                if (Types[i] != null && Types[i].Number == number) return i;

            return -1;
        }

        /// <summary>
        /// Brick type index for a mask symbol, -1 when the symbol gives no brick.
        /// Mirrors BrickField.TypeForSymbol: steel by colour, I/J invisible, H hard, S stable,
        /// '@' the toughest type, '#' the first steel type, digits 1..5 the glass colours.
        /// </summary>
        public int IndexForSymbol(int symbol)
        {
            if (Types == null || Types.Length == 0 || symbol == LevelMask.SymbolEmpty) return -1;

            if (symbol >= LevelMask.SymbolSteelRed)
            {
                int color = symbol - LevelMask.SymbolSteelRed;
                for (int i = 0; i < Types.Length; i++)
                {
                    var t = Types[i];
                    if (t != null && t.Material == 1 && t.Color == color) return i;
                }
            }

            if (symbol == LevelMask.SymbolInvisible || symbol == LevelMask.SymbolInvisible2)
                return InvisibleFor(symbol);

            if (symbol == LevelMask.SymbolExplosive)
            {
                for (int i = 0; i < Types.Length; i++)
                    if (Types[i] != null && Types[i].Explosive) return i;

                return -1;
            }

            if (symbol == LevelMask.SymbolHard || symbol == LevelMask.SymbolStable)
            {
                int match = -1;
                for (int i = 0; i < Types.Length; i++)
                {
                    var t = Types[i];
                    if (t == null) continue;

                    bool ok = symbol == LevelMask.SymbolStable ? t.Stable : t.Hits >= 4;
                    if (!ok) continue;

                    if (match < 0 || t.Number < Types[match].Number) match = i;
                }

                if (match >= 0) return match;
            }

            if (symbol == LevelMask.SymbolReinforced)
            {
                int strongest = -1;
                for (int i = 0; i < Types.Length; i++)
                {
                    if (Types[i] == null) continue;
                    if (strongest < 0 || Types[i].Hits > Types[strongest].Hits) strongest = i;
                }

                return strongest;
            }

            if (symbol == LevelMask.SymbolSteel)
            {
                for (int i = 0; i < Types.Length; i++)
                    if (Types[i] != null && Types[i].Material == 1) return i;

                return Types.Length - 1;
            }

            for (int i = 0; i < Types.Length; i++)
                if (Types[i] != null && Types[i].Number == symbol) return i;

            int fallback = symbol - 1;
            if (fallback < 0) fallback = 0;
            if (fallback >= Types.Length) fallback = Types.Length - 1;
            return fallback;
        }

        /// <summary>
        /// The two invisible types: two hits and no picture on the first stage, ordered by number.
        /// 'I' takes the first one, 'J' the second.
        /// </summary>
        int InvisibleFor(int symbol)
        {
            bool wantSecond = symbol == LevelMask.SymbolInvisible2;
            int first = -1;
            int second = -1;

            for (int i = 0; i < Types.Length; i++)
            {
                var t = Types[i];
                if (t == null) continue;
                if (!(t.Hits == 2 && t.StartsHidden)) continue;

                if (first < 0 || t.Number < Types[first].Number)
                {
                    second = first;
                    first = i;
                }
                else if (second < 0 || t.Number < Types[second].Number)
                {
                    second = i;
                }
            }

            return wantSecond && second >= 0 ? second : first;
        }
    }
}
