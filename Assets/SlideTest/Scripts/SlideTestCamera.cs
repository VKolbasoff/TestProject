using UnityEngine;

namespace AstraBricks.SlideTest
{
    /// <summary>
    /// Standalone orthographic camera for the slide test scene: fits a fixed playfield
    /// (fieldWidth x fieldHeight) to the screen by the tighter side and keeps it centered on the origin.
    /// Same idea as the game's PlayfieldCamera, kept apart so the test project does not depend on game code.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public class SlideTestCamera : MonoBehaviour
    {
        [Tooltip("Playfield width in world units.")]
        public float fieldWidth = 100f;

        [Tooltip("Playfield height in world units.")]
        public float fieldHeight = 170f;

        Camera cam;

        void OnEnable()
        {
            Apply();
        }

        void LateUpdate()
        {
            Apply();
        }

        void Apply()
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (cam == null || fieldWidth <= 0f || fieldHeight <= 0f) return;

            float aspect = cam.aspect > 0f ? cam.aspect : 9f / 16f;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(fieldHeight * 0.5f, fieldWidth * 0.5f / aspect);

            var p = transform.position;
            transform.position = new Vector3(0f, 0f, p.z);
        }
    }
}
