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
        int totalHits;
        SpriteRenderer visualRenderer;

        /// <summary>How long a hidden brick takes to fade in after the first hit, seconds.</summary>
        const float RevealDuration = 1f;

        bool revealing;
        float revealElapsed;

        /// <summary>True when the brick was forced visible before its first hit, so the reveal costs no hit.</summary>
        bool revealedByForce;

        /// <summary>
        /// How fast the sprite of a broken brick fades out, seconds. The grid cell dies on the very hit,
        /// so the sprite must stop reading as solid at once: otherwise another ball passing within the
        /// break shake flies through a brick that still looks whole.
        /// </summary>
        const float BreakFadeDuration = 0.05f;

        /// <summary>Wobble used when the brick has no type entry in the database.</summary>
        const float DefaultBreakShakeDuration = 0.12f;

        float fadeElapsed;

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
            totalHits = hitsLeft;
            box = GetComponent<Collider2D>();

            // The sprite child is what wobbles and tilts; the brick body stays straight.
            visual = transform.Find("Sprite");
            visualBase = visual != null ? visual.localPosition : Vector3.zero;
            visualRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : null;

            ApplyStage();
        }

        /// <summary>
        /// Swaps the picture to the current damage stage: 0 = untouched, last = one hit left.
        /// Types without stages keep their single sprite.
        /// </summary>
        void ApplyStage()
        {
            var stages = definition != null ? definition.stages : null;
            if (stages == null || stages.Length == 0 || visualRenderer == null) return;

            int index = Mathf.Clamp(totalHits - hitsLeft, 0, stages.Length - 1);
            var sprite = stages[index];

            // Forced reveal of a brick that has not lost a hit yet: show the picture of a hit brick.
            if (sprite == null && revealedByForce) sprite = FirstVisibleStage(stages);

            bool wasHidden = !visualRenderer.enabled;

            // A null stage means the brick is invisible in this state (the hidden brick before the first hit).
            visualRenderer.enabled = sprite != null;
            if (sprite != null) visualRenderer.sprite = sprite;

            // Coming out of hiding: fade in over a second instead of popping.
            if (wasHidden && sprite != null)
            {
                revealing = true;
                revealElapsed = 0f;
                SetVisualAlpha(0f);
            }
        }

        /// <summary>First stage that has a picture: a forced reveal shows the brick that way.</summary>
        static Sprite FirstVisibleStage(Sprite[] stages)
        {
            for (int i = 0; i < stages.Length; i++)
                if (stages[i] != null) return stages[i];

            return null;
        }

        /// <summary>Brick is already breaking: the cell is dead, the sprite is on its way out.</summary>
        public bool IsBreaking => breaking;

        /// <summary>
        /// Brick that still hides its picture: the type starts invisible and the brick has not been hit yet.
        /// </summary>
        public bool IsHidden
        {
            get
            {
                if (breaking || revealedByForce || visualRenderer == null) return false;

                var stages = definition != null ? definition.stages : null;
                if (stages == null || stages.Length == 0 || stages[0] != null) return false;

                return hitsLeft >= totalHits;
            }
        }

        /// <summary>
        /// Shows the brick out of turn: the level must not hide its last bricks.
        /// Reuses the reveal fade of the first hit; the hits left stay exactly as they were.
        /// </summary>
        public void Reveal()
        {
            if (!IsHidden) return;

            revealedByForce = true;
            ApplyStage();
        }

        /// <summary>
        /// Changes the brick to another type on the spot: new look and the full hits of the new type.
        /// Used by pickups that convert the whole field. A breaking brick stays as it is.
        /// </summary>
        public void Convert(BrickType type)
        {
            if (type == null || breaking) return;

            definition = type;
            hitsLeft = Mathf.Max(1, definition.hits);
            totalHits = hitsLeft;

            // A converted brick starts fresh: no tilt, no wobble, no reveal fade from an earlier hit.
            tilting = false;
            tiltAngle = 0f;
            tiltElapsed = tiltDuration;
            shakeElapsed = shakeDuration;
            revealing = false;
            revealedByForce = false;

            if (visual != null)
            {
                visual.localRotation = Quaternion.identity;
                visual.localPosition = visualBase;
            }

            ApplyConvertedLook();
        }

        /// <summary>
        /// Draws the brick of its current type in the untouched state: the first damage stage when the
        /// type has stages, the single sprite otherwise, scaled to the cell.
        /// </summary>
        void ApplyConvertedLook()
        {
            if (visualRenderer == null) return;

            Sprite sprite = definition.sprite;
            var stages = definition.stages;

            if (stages != null && stages.Length > 0)
            {
                sprite = stages[0] != null ? stages[0] : FirstVisibleStage(stages);
                if (sprite == null) sprite = definition.sprite;
            }

            visualRenderer.sprite = sprite;
            visualRenderer.enabled = sprite != null;
            SetVisualAlpha(1f);

            if (visual != null && field != null && sprite != null)
                visual.localScale = BrickField.SpriteScale(sprite, new Vector2(field.CellWidth, field.CellHeight));
        }

        void UpdateReveal()
        {
            if (!revealing || visualRenderer == null) return;

            revealElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(revealElapsed / RevealDuration);
            SetVisualAlpha(t);

            if (t >= 1f) revealing = false;
        }

        void SetVisualAlpha(float alpha)
        {
            if (visualRenderer == null) return;

            var color = visualRenderer.color;
            color.a = alpha;
            visualRenderer.color = color;
        }

        /// <summary>Ball hit: tough bricks survive several hits, the last one still shows a wobble first.</summary>
        public void Hit()
        {
            Hit(1);
        }

        /// <summary>
        /// Several hits at once, like a bullet that takes more than one hit off a brick: the brick loses
        /// that many hits, but the sound and the wobble stay one reaction, not one per hit.
        /// </summary>
        public void Hit(int hits)
        {
            if (breaking || hits <= 0) return;

            PlayHitSound();

            hitsLeft = Mathf.Max(0, hitsLeft - hits);

            if (hitsLeft <= 0)
            {
                StartBreakShake();
                return;
            }

            ApplyStage();

            StartShake();
        }

        void StartShake()
        {
            // A brick that must read as a solid slab answers a hit with its damage stage alone:
            // no wobble, no tilt. Concrete looks immovable, so the player aims at its cracks, not at motion.
            if (definition != null && definition.steadyOnHit) return;

            var settings = Settings;

            StartShake(
                settings != null ? settings.hitShake : 0.7f,
                settings != null ? settings.hitShakeDuration : 0.2f,
                settings != null ? settings.hitShakeFrequency : 22f);

            StartTilt();
        }

        /// <summary>Breaking hit: a quick wobble, the brick disappears only after it.</summary>
        /// <summary>
        /// Blows the brick up at once: no hit counting, straight to the break wobble.
        /// The hit sound is off by default: a fireball blast and the last-brick clean-up have their own
        /// feel, while a normal breaking hit passes true and sounds like any other hit.
        /// </summary>
        public void Blast(bool playHitSound = false)
        {
            if (breaking) return;

            if (playHitSound) PlayHitSound();

            StartBreakShake();
        }

        /// <summary>
        /// Sound of a ball hit. A brick that is still hidden gets the reveal click; every other brick,
        /// whatever its material or damage stage, gets the regular brick hit set.
        /// </summary>
        void PlayHitSound()
        {
            var sound = SoundPlayer.Current;
            if (sound == null) return;

            bool hidden = visualRenderer != null && !visualRenderer.enabled;

            if (hidden) sound.PlayInvisibleReveal();
            else sound.PlayBrickGlassHit();
        }

        void StartBreakShake()
        {
            var settings = Settings;

            // The brick is already dead: stop the ball from bouncing off it again.
            if (box != null) box.enabled = false;

            // And make it stop looking solid in the same frame the cell dies.
            fadeElapsed = 0f;
            SetVisualAlpha(1f);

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
            UpdateReveal();
            UpdateBreakFade();
        }

        /// <summary>Broken brick: the sprite goes away quickly while the last wobble plays.</summary>
        void UpdateBreakFade()
        {
            if (!breaking || visualRenderer == null) return;

            fadeElapsed += Time.deltaTime;
            SetVisualAlpha(1f - Mathf.Clamp01(fadeElapsed / BreakFadeDuration));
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
            // A brick that was hidden must not arrive tilted: it reads as a broken sprite.
            if (definition != null && definition.stages != null && definition.stages.Length > 0 && definition.stages[0] == null)
                return;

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
        public void Break()
        {
            if (field != null) field.NotifyBroken(this, definition != null ? definition.points : 0);
            Destroy(gameObject);
        }

        /// <summary>
        /// Takes the brick off the field without points and without a pickup: the level is already over,
        /// so a late drop would neither be caught nor counted.
        /// </summary>
        public void Vanish()
        {
            Destroy(gameObject);
        }
    }
}
