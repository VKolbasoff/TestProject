using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Buff or debuff token. It pops out of a broken brick upwards with a small sideways deviation,
    /// then falls under gravity, bounces off the walls and is caught by the paddle.
    /// Movement and catching are manual like the ball, no physics. Tokens always draw in front.
    /// </summary>
    public class Pickup : MonoBehaviour
    {
        GameConfig config;
        PickupDefinition definition;
        PaddleController paddle;
        float halfSize;
        Vector2 velocity;

        GameConfig Cfg => GameConfig.Resolve(config);

        /// <summary>The effect this token carries.</summary>
        public PickupDefinition Definition => definition;

        /// <summary>Fills the token in: look, size, launch velocity and the paddle that can catch it.</summary>
        public void Init(PickupDefinition pickup, GameConfig cfg, PaddleController owner, float size)
        {
            definition = pickup;
            config = cfg;
            paddle = owner;
            halfSize = size * 0.5f;

            var settings = Cfg.pickups;
            float speed = Random.Range(
                Mathf.Min(settings.launchSpeedMin, settings.launchSpeedMax),
                Mathf.Max(settings.launchSpeedMin, settings.launchSpeedMax));
            float angle = Random.Range(-settings.launchAngle, settings.launchAngle) * Mathf.Deg2Rad;
            velocity = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * speed;

            var sr = GetComponent<SpriteRenderer>();
            if (sr == null || pickup == null || pickup.sprite == null) return;

            sr.sprite = pickup.sprite;
            sr.color = pickup.tint;

            var sprite = pickup.sprite.bounds.size;
            if (sprite.x > 0f && sprite.y > 0f)
                transform.localScale = new Vector3(size / sprite.x, size / sprite.y, 1f);
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            var cfg = Cfg;
            var settings = cfg.pickups;
            float dt = Time.deltaTime;

            velocity.y -= settings.gravity * dt;

            var next = (Vector2)transform.position + velocity * dt;
            Bounce(ref next, cfg, settings);

            transform.position = next;

            if (paddle != null && Caught(next)) return;

            // Missed: the token is gone once it is below the field.
            float bottom = -cfg.field.height * 0.5f - halfSize * 2f;
            if (next.y < bottom) Destroy(gameObject);
        }

        /// <summary>Side and top walls push the token back; the bottom is open.</summary>
        void Bounce(ref Vector2 position, GameConfig cfg, PickupSettings settings)
        {
            float halfW = cfg.field.width * 0.5f - halfSize;
            float halfH = cfg.field.height * 0.5f - halfSize;
            float bounce = Mathf.Clamp01(settings.wallBounce);

            if (position.x < -halfW)
            {
                position.x = -halfW;
                velocity.x = Mathf.Abs(velocity.x) * bounce;
            }
            else if (position.x > halfW)
            {
                position.x = halfW;
                velocity.x = -Mathf.Abs(velocity.x) * bounce;
            }

            if (position.y > halfH)
            {
                position.y = halfH;
                velocity.y = -Mathf.Abs(velocity.y) * bounce;
            }
        }

        /// <summary>The token reaches the paddle top and is inside its width.</summary>
        bool Caught(Vector3 token)
        {
            // A hidden paddle catches nothing: after the level finish the pickups just fall off the
            // field and disappear, they must not apply effects to a finished run.
            if (paddle == null || !paddle.gameObject.activeInHierarchy) return false;

            var paddlePosition = paddle.transform.position;
            if (token.y > paddle.TopEdgeY + halfSize) return false;
            if (token.y < paddlePosition.y - paddle.HalfHeight - halfSize) return false;
            if (Mathf.Abs(token.x - paddlePosition.x) > paddle.HalfWidth + halfSize) return false;

            var modifiers = ModifierService.Current;
            if (modifiers != null) modifiers.Apply(definition);

            // Debuffs give the camera a short jolt and a warning tick the moment they are caught,
            // buffs stay quiet.
            if (definition != null && definition.isDebuff)
            {
                var sound = SoundPlayer.Current;
                if (sound != null) sound.PlayDebuffPickup();

                var camera = PlayfieldCamera.Current;
                if (camera != null)
                {
                    var settings = Cfg.camera;
                    camera.Shake(settings.debuffShakeAmount, settings.debuffShakeDuration, settings.debuffShakeFrequency);
                }
            }

            Destroy(gameObject);
            return true;
        }
    }
}