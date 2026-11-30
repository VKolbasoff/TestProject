using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Places the walls on the field borders from GameConfig. Single source of truth for field size.
    /// </summary>
    public class FieldBounds : MonoBehaviour
    {
        [Tooltip("Game parameters asset.")]
        public GameConfig config;

        [Tooltip("Left wall.")]
        public Transform left;

        [Tooltip("Right wall.")]
        public Transform right;

        [Tooltip("Top wall.")]
        public Transform top;

        GameConfig Cfg => GameConfig.Resolve(config);

        void Start()
        {
            Apply();
        }

        void Update()
        {
            Apply();
        }

        public void Apply()
        {
            var cfg = Cfg;
            float width = cfg.field.width;
            float height = cfg.field.height;
            float t = cfg.field.wallThickness;

            float halfW = width * 0.5f;
            float topY = height * 0.5f;

            Place(left, new Vector3(-halfW - t * 0.5f, 0f, 0f), new Vector2(t, height + t * 2f));
            Place(right, new Vector3(halfW + t * 0.5f, 0f, 0f), new Vector2(t, height + t * 2f));
            Place(top, new Vector3(0f, topY + t * 0.5f, 0f), new Vector2(width + t * 2f, t));
        }

        static void Place(Transform target, Vector3 position, Vector2 size)
        {
            if (target == null) return;

            if (target.position != position) target.position = position;

            var box = target.GetComponent<BoxCollider2D>();
            if (box != null && box.size != size) box.size = size;
        }
    }
}
