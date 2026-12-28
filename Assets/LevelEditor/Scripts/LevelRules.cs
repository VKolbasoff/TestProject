using System.IO;
using System.Text;
using AstraBricks.Core;
using UnityEngine;

namespace AstraBricks.LevelEditor
{
    /// <summary>
    /// Brick composition rules of the campaign blocks (GDD, rule of 24.12.2026):
    /// concrete 'H' appears from block 2, stable steel 'S' from block 3, explosive 'X' only in block 4.
    /// Glass, steel frames and invisible bricks are allowed in every block.
    /// </summary>
    public static class LevelRules
    {
        /// <summary>True when the brick symbol may stand on a level of the given zero based block.</summary>
        public static bool IsSymbolAllowed(int block, int symbol)
        {
            switch (symbol)
            {
                case LevelMask.SymbolEmpty: return true;
                case LevelMask.SymbolHard: return block >= 1;
                case LevelMask.SymbolStable: return block >= 2;
                case LevelMask.SymbolExplosive: return block >= 3;
                default: return true;
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// Removes every brick that is not allowed in the given block from the level file and reimports
        /// it. Comments of the old file stay on top. Returns true when the file changed.
        /// </summary>
        public static bool EraseForbiddenBricks(TextAsset asset, int block)
        {
            if (asset == null) return false;

            var mask = LevelMask.Parse(asset.name, asset.text);
            if (mask.Cols <= 0 || mask.Rows <= 0 || mask.Symbols == null) return false;

            var cells = (int[])mask.Symbols.Clone();
            bool changed = false;
            for (int i = 0; i < cells.Length; i++)
            {
                if (IsSymbolAllowed(block, cells[i])) continue;
                cells[i] = LevelMask.SymbolEmpty;
                changed = true;
            }

            if (!changed) return false;

            string path = UnityEditor.AssetDatabase.GetAssetPath(asset);
            if (string.IsNullOrEmpty(path)) return false;

            var builder = new StringBuilder();
            string normalized = asset.text.Replace("\r\n", "\n").Replace('\r', '\n');
            foreach (string line in normalized.Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0) continue;
                if (trimmed[0] != ';' && trimmed[0] != '/') continue;
                builder.Append(trimmed).Append('\n');
            }

            for (int row = 0; row < mask.Rows; row++)
            {
                for (int col = 0; col < mask.Cols; col++)
                    builder.Append(LevelMask.CharOfSymbol(cells[row * mask.Cols + col]));

                if (row < mask.Rows - 1) builder.Append('\n');
            }

            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
            UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceUpdate);
            return true;
        }
#endif
    }
}
