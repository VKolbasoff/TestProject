using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Brick. The type from the database sets the look, the points and how many ball hits it survives.
    /// A hit that does not break the brick makes it wobble; the breaking hit wobbles briefly
    /// and only then removes the brick, so the last hit still reads as a hit.
    /// </summary>
    public class Brick : MonoBehaviour
    {
        BrickType definition;
        BrickField field;
        Collider2D box;
        Transform visual;
        Vector3 visualBase;
        int hitsLeft;

        /// <summary>Wobble used when the brick has no type entry in the database.</summary>
        const float DefaultBreakShakeDuration = 0.12f;

        float shakeElapsed;
        float shakeDuration;
        float shakeAmplitude;
        float shakeFrequency;
        float shakePhase;
        bool breaking;

        float tiltAngle;
        float tiltFrom;
        float tiltTarget;
        float tiltDuration;
        float tiltElapsed;
        bool tilting;

        /// <summary>Hierarchical number of the brick type, 0 when the database has no entry.</summary>
        public int Number => definition != null ? definition.number : 0;

        /// <summary>Material of the brick: glass or steel.</summary>
        public BrickMaterial Material => definition != null ? definition.material : BrickMaterial.Glass;

        /// <summary>Colour of the brick in spectrum order.</summary>
        public BrickColor Color => definition != null ? definition.color : BrickColor.Red;

        public int HitsLeft => hitsLeft;

        BrickSettings Settings => field != null ? field.Bricks : null;

        public void Init(BrickField owner, BrickType brickType)
        {
            field = owner;
            definition = brickType;
            hitsLeft = definition != null ? Mathf.Max(1, definition.hits) : 1;
            box = GetComponent<Collider2D>();

            // The sprite child is what wobbles and tilts; the brick body stays straight.
            visual = transform.Find("Sprite");
            visualBase = visual != null ? visual.localPosition : Vector3.zero;
        }

        /// <summary>Ball hit: tough bricks survive several hits, the last one still shows a wobble first.</summary>
        public void Hit()
        {
            if (breaking) return;

            // Glass sounds different from steel; the clip set lives in GameConfig.sounds.
            if (Material == BrickMaterial.Glass)
            {
                var sound = SoundPlayer.Current;
                if (sound != null) sound.PlayBrickGlassHit();
            }

            hitsLeft--;

            if (hitsLeft <= 0)
            {
                StartBreakShake();
                return;
            }

            StartShake();
        }

        void StartShake()
        {
            var settings = Settings;

            StartShake(
                settings != null ? settings.hitShake : 0.7f,
                settings != null ? settings.hitShakeDuration : 0.2f,
                settings != null ? settings.hitShakeFrequency : 22f);

            StartTilt();
        }

        /// <summary>Breaking hit: a quick wobble, the brick disappears only after it.</summary>
        void StartBreakShake()
        {
            var settings = Settings;

            // The brick is already dead: stop the ball from bouncing off it again.
            if (box != null) box.enabled = false;

            // The duration belongs to the brick type: lighter types vanish faster.
            float duration = definition != null ? definition.breakShakeDuration : DefaultBreakShakeDuration;

            StartShake(
                settings != null ? settings.hitShake : 0.7f,
                duration,
                settings != null ? settings.hitShakeFrequency : 22f);

            breaking = true;
        }

        void StartShake(float amplitude, float duration, float frequency)
        {
            shakeAmplitude = amplitude;
            shakeDuration = Mathf.Max(0.01f, duration);
            shakeFrequency = frequency;
            shakeElapsed = 0f;
            shakePhase = Random.Range(0f, Mathf.PI * 2f);
        }

        void Update()
        {
            UpdateShake();
            UpdateTilt();
        }

        void UpdateShake()
        {
            if (shakeElapsed >= shakeDuration) return;

            shakeElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(shakeElapsed / shakeDuration);

            if (t >= 1f)
            {
                SetVisualOffset(Vector3.zero);
                if (breaking) Break();
                return;
            }

            // Pure sideways wobble: the brick shifts back and forth and settles, no scaling.
            float decay = (1f - t) * (1f - t);
            float shake = Mathf.Sin(shakePhase + shakeElapsed * Mathf.PI * 2f * shakeFrequency);
            SetVisualOffset(new Vector3(shake * shakeAmplitude * decay, 0f, 0f));
        }

        void SetVisualOffset(Vector3 offset)
        {
            if (visual != null) visual.localPosition = visualBase + offset;
        }

        /// <summary>
        /// A brick that survived a hit tilts to one side and stays tilted, so the player can count
        /// which steel bricks were already hit without remembering them.
        /// </summary>
        void UpdateTilt()
        {
            if (!tilting) return;

            tiltElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(tiltElapsed / Mathf.Max(0.01f, tiltDuration));
            float eased = 1f - (1f - t) * (1f - t);

            tiltAngle = Mathf.Lerp(tiltFrom, tiltTarget, eased);
            if (visual != null) visual.localRotation = Quaternion.Euler(0f, 0f, tiltAngle);

            if (t >= 1f)
            {
                tiltAngle = tiltTarget;
                tilting = false;
            }
        }

        /// <summary>Tilts the brick by a random angle in a random direction after a hit.</summary>
        void StartTilt()
        {
            var settings = Settings;
            float min = settings != null ? settings.hitTiltAngleMin : 2f;
            float max = settings != null ? settings.hitTiltAngleMax : 4f;
            if (max < min) max = min;

            float angle = Random.Range(min, max);
            if (Mathf.Approximately(angle, 0f)) return;

            tiltFrom = tiltAngle;
            tiltTarget = Random.value < 0.5f ? -angle : angle;
            tiltDuration = settings != null ? settings.hitShakeDuration : 0.2f;
            tiltElapsed = 0f;
            tilting = true;
        }

        /// <summary>Remove the brick: drop it from the layout, award points, destroy the object.</summary>
        public void Break()        {
            if (field != null) field.NotifyBroken(this, definition != null ? definition.points : 0);
            Destroy(gameObject);
        }
    }
}
