using System.Collections.Generic;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Brick layout: a brickColumns x brickRows grid from GameConfig,
    /// each brick fills its whole cell, rows cycle through the brick sprite list (row 1 is type 1, row 2 is type 2, ...).
    /// </summary>
    public class BrickField : MonoBehaviour
    {
        [Tooltip("Game parameters asset. When empty, default values are used.")]
        public GameConfig config;

        [Tooltip("Parent for the bricks. Empty = this object.")]
        public Transform parent;

        [Tooltip("Where points for broken bricks go.")]
        public ScoreTracker score;

        readonly List<GameObject> bricks = new List<GameObject>();
        int signature = int.MinValue;

        GameConfig Cfg => GameConfig.Resolve(config);

        /// <summary>Brick tuning from the config, shared with the bricks this field spawns.</summary>
        public BrickSettings Bricks => Cfg.bricks;

        void Awake()
        {
            Rebuild();
        }

        void Update()
        {
            int s = Signature();
            if (s != signature) Rebuild(s);
        }

        /// <summary>Layout settings fingerprint: when it changes, the grid is rebuilt.</summary>
        int Signature()
        {
            var cfg = Cfg;
            unchecked
            {
                int h = 17;
                h = h * 31 + cfg.bricks.columns;
                h = h * 31 + cfg.bricks.rows;
                h = h * 31 + Mathf.RoundToInt(cfg.field.width * 100f);
                h = h * 31 + Mathf.RoundToInt(cfg.field.height * 100f);
                h = h * 31 + Mathf.RoundToInt(cfg.bricks.height * 100f);
                h = h * 31 + Mathf.RoundToInt(cfg.bricks.topOffset * 100f);
                h = h * 31 + Mathf.RoundToInt(cfg.bricks.steelBottomShare * 100f);
                h = h * 31 + cfg.bricks.glassBottomRows;
                h = h * 31 + HashTypes(cfg.bricks.database);
                return h;
            }
        }

        /// <summary>Catalogue fingerprint: the grid is rebuilt when types, hits or points change.</summary>
        static int HashTypes(BrickDatabase database)
        {
            if (database == null || database.types == null) return 0;

            unchecked
            {
                int h = database.types.Length;
                for (int i = 0; i < database.types.Length; i++)
                {
                    var t = database.types[i];
                    if (t == null) continue;
                    h = h * 31 + t.number;
                    h = h * 31 + t.hits;
                    h = h * 31 + t.points;
                }
                return h;
            }
        }

        public void Rebuild()
        {
            Rebuild(Signature());
        }

        public void Rebuild(int newSignature)
        {
            signature = newSignature;
            Clear();

            var cfg = Cfg;
            int cols = Mathf.Max(1, cfg.bricks.columns);
            int rows = Mathf.Max(1, cfg.bricks.rows);
            float brickW = cfg.field.width / cols;
            float brickH = cfg.bricks.height;
            float left = -cfg.field.width * 0.5f;
            float top = cfg.field.height * 0.5f - cfg.bricks.topOffset;
            var root = parent != null ? parent : transform;
            var size = new Vector2(brickW, brickH);
            var types = cfg.bricks.database != null ? cfg.bricks.database.Ordered() : new BrickType[0];
            var glass = TypesByMaterial(types, BrickMaterial.Glass);
            var steel = TypesByMaterial(types, BrickMaterial.Steel);
            int steelRows = Mathf.RoundToInt(rows * Mathf.Clamp01(cfg.bricks.steelBottomShare));
            int glassRows = Mathf.Clamp(cfg.bricks.glassBottomRows, 0, rows);

            for (int row = 0; row < rows; row++)
            {
                var type = TypeForRow(row, rows, steelRows, glassRows, types, glass, steel);

                for (int col = 0; col < cols; col++)
                {
                    float x = left + (col + 0.5f) * brickW;
                    float y = top - (row + 0.5f) * brickH;
                    bricks.Add(CreateBrick(root, col, row, type, new Vector3(x, y, 0f), size));
                }
            }
        }

        /// <summary>
        /// Brick type for a row: the bottom part of the grid is steel, the top part is glass,
        /// and each part cycles through its own types in hierarchy order.
        /// </summary>
        static BrickType TypeForRow(int row, int rows, int steelRows, int glassRows, BrickType[] all, BrickType[] glass, BrickType[] steel)
        {
            // Three bands from top to bottom: glass, steel, glass again.
            int glassStart = Mathf.Clamp(rows - glassRows, 0, rows);
            int steelStart = Mathf.Clamp(glassStart - steelRows, 0, rows);

            bool isGlass;
            int index;

            if (row >= glassStart)
            {
                isGlass = true;
                index = row - glassStart;
            }
            else if (row >= steelStart)
            {
                isGlass = false;
                index = row - steelStart;
            }
            else
            {
                isGlass = true;
                index = row;
            }

            var list = isGlass ? glass : steel;
            if (list == null || list.Length == 0) list = all;
            if (list == null || list.Length == 0) return null;

            return list[index % list.Length];
        }

        /// <summary>Types of one material, in hierarchy order. Empty when the catalogue has none.</summary>
        static BrickType[] TypesByMaterial(BrickType[] types, BrickMaterial material)
        {
            if (types == null || types.Length == 0) return new BrickType[0];

            int count = 0;
            for (int i = 0; i < types.Length; i++)
                if (types[i] != null && types[i].material == material) count++;

            var result = new BrickType[count];
            int n = 0;
            for (int i = 0; i < types.Length; i++)
                if (types[i] != null && types[i].material == material) result[n++] = types[i];

            return result;
        }

        void Clear()
        {
            for (int i = 0; i < bricks.Count; i++)
            {
                var go = bricks[i];
                if (go == null) continue;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
            bricks.Clear();
        }

        GameObject CreateBrick(Transform root, int col, int row, BrickType type, Vector3 position, Vector2 size)
        {
            var sprite = type != null ? type.sprite : null;
            int number = type != null ? type.number : 0;

            var go = new GameObject($"Brick_{number}_{col}_{row}");
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;

            // The sprite lives on a child so that wobbling and tilting never move the collider:
            // the brick stays axis-aligned and the cell stays exactly size.
            var visual = new GameObject("Sprite");
            visual.transform.SetParent(go.transform, false);
            visual.transform.localScale = SpriteScale(sprite, size);

            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;

            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;

            var brick = go.AddComponent<Brick>();
            brick.Init(this, type);

            return go;
        }

        /// <summary>Broken brick: drop it from the list, award points and maybe drop a pickup.</summary>
        public void NotifyBroken(Brick brick, int points)
        {
            if (brick == null) return;

            bricks.Remove(brick.gameObject);
            if (score != null) score.Add(points);
            TryDropPickup(brick.transform.position);
        }

        /// <summary>Rolls the drop chance and spawns a falling pickup where the brick stood.</summary>
        void TryDropPickup(Vector3 position)
        {
            var cfg = Cfg;
            var database = cfg.pickups.database;
            if (database == null || database.Count == 0) return;
            if (Random.value > cfg.pickups.dropChance) return;

            var definition = database.RandomPickup();
            if (definition == null) return;

            SpawnPickup(definition, position);
        }

        /// <summary>Creates a falling pickup token at the given position.</summary>
        public Pickup SpawnPickup(PickupDefinition definition, Vector3 position)
        {
            if (definition == null) return null;

            var cfg = Cfg;
            var go = new GameObject($"Pickup_{definition.number}");
            go.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
            go.transform.position = position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 50;

            var pickup = go.AddComponent<Pickup>();
            pickup.Init(definition, cfg, FindAnyObjectByType<PaddleController>(), cfg.pickups.size);
            return pickup;
        }

        /// <summary>Scale that makes the sprite match the cell exactly.</summary>
        static Vector3 SpriteScale(Sprite sprite, Vector2 size)
        {
            if (sprite == null) return Vector3.one;
            var bounds = sprite.bounds.size;
            if (bounds.x <= 0f || bounds.y <= 0f) return Vector3.one;
            return new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
        }
    }
}
