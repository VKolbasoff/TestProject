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

        BoxCollider2D leftBox;
        BoxCollider2D rightBox;
        BoxCollider2D topBox;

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

            Place(left, ref leftBox, new Vector3(-halfW - t * 0.5f, 0f, 0f), new Vector2(t, height + t * 2f));
            Place(right, ref rightBox, new Vector3(halfW + t * 0.5f, 0f, 0f), new Vector2(t, height + t * 2f));
            Place(top, ref topBox, new Vector3(0f, topY + t * 0.5f, 0f), new Vector2(width + t * 2f, t));
        }

        static void Place(Transform target, ref BoxCollider2D box, Vector3 position, Vector2 size)
        {
            if (target == null) return;

            if (target.position != position) target.position = position;

            // The collider is looked up once, not every frame: Apply runs from Update for live tuning.
            if (box == null) box = target.GetComponent<BoxCollider2D>();
            if (box != null && box.size != size) box.size = size;
        }
    }
}
