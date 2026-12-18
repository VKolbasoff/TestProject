using System;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>One extra ball look: the sprite shown while the listed buff is active.</summary>
    [Serializable]
    public class BallSkin
    {
        [Tooltip("Buff that switches the ball to this sprite while it is active.")]
        public PickupTarget buff = PickupTarget.Fireball;

        [Tooltip("Sprite shown while that buff is active.")]
        public Sprite sprite;
    }

    /// <summary>One ball effect: the particles shown while the listed buff is active.</summary>
    [Serializable]
    public class BallEffect
    {
        [Tooltip("Buff that turns this effect on while it is active.")]
        public PickupTarget buff = PickupTarget.Fireball;

        [Tooltip("Particles that play while that buff is active.")]
        public ParticleSystem effect;
    }

    /// <summary>One ball tail: the trail shown while the listed buff is active.</summary>
    [Serializable]
    public class BallTrail
    {
        [Tooltip("Buff that turns this trail on while it is active.")]
        public PickupTarget buff = PickupTarget.CometBall;

        [Tooltip("Trail that draws while that buff is active.")]
        public TrailRenderer trail;
    }

    /// <summary>
    /// One ball look: the sprite and the particle effects of the buffs.
    /// The ball controller sets the diameter; skins swap the sprite for the running buff
    /// (red fireball today, more balls later), effects play and trails draw while their buff runs.
    /// Only the sprite takes the diameter scale; the effects sit on the root at scale one
    /// and keep their own authored size.
    /// Works in the editor too: previewEffect shows the effects without Play mode and without
    /// a ball controller (test scenes).
    /// </summary>
    [ExecuteAlways]
    public class BallVisual : MonoBehaviour
    {
        [Tooltip("Ball sprite. Its transform is scaled to the ball diameter; the effects are not.")]
        public SpriteRenderer ballSprite;

        [Tooltip("Sprite the ball shows with no buff running. Empty = whatever sprite the ball sprite has right now.")]
        public Sprite baseSprite;

        [Tooltip("Extra looks: the sprite shown while the listed buff runs. First active skin wins, the ball sprite is the default.")]
        public BallSkin[] skins = new BallSkin[0];

        [Tooltip("Particles shown while the listed buff runs.")]
        public BallEffect[] effects = new BallEffect[0];

        [Tooltip("Trails drawn while the listed buff runs.")]
        public BallTrail[] trails = new BallTrail[0];

        [Tooltip("Preview toggle: turns every effect and trail on regardless of the buffs (test scenes without a controller).")]
        public bool previewEffect;

        float diameter;
        bool hasDiameter;
        bool visible = true;

        /// <summary>Ball sprite. Falls back to the first sprite under this object.</summary>
        public SpriteRenderer Sprite
        {
            get
            {
                if (ballSprite == null) ballSprite = GetComponentInChildren<SpriteRenderer>(true);
                return ballSprite;
            }
        }

        /// <summary>
        /// The sprite the ball shows with no buff running. It is a field of the prefab, not the live
        /// sprite: a ball cloned while a buff is on (for example by Multiball) must not take the
        /// buff look for its baseline.
        /// </summary>
        public Sprite BaseSprite
        {
            get
            {
                if (baseSprite == null)
                {
                    var sprite = Sprite;
                    if (sprite != null) baseSprite = sprite.sprite;
                }

                return baseSprite;
            }
        }

        void Update()
        {
            ApplySkin();
            ApplyEffects();
        }

        /// <summary>Shows or hides the ball. Hiding it also stops the effects until it is shown again.</summary>
        public void SetVisible(bool value)
        {
            visible = value;

            var sprite = Sprite;
            if (sprite != null) sprite.enabled = value;

            ApplyEffects();
        }

        /// <summary>Sets the diameter the sprite is scaled to. A skin of another pixel size follows it.</summary>
        public void SetDiameter(float value)
        {
            diameter = value;
            hasDiameter = true;
            ApplyScale();
        }

        /// <summary>Red with the fireball, the plain sprite otherwise. Unknown skins are ignored.</summary>
        void ApplySkin()
        {
            var sprite = Sprite;
            if (sprite == null) return;

            Sprite target = BaseSprite;
            var mods = ModifierService.Current;

            if (mods != null && skins != null)
            {
                for (int i = 0; i < skins.Length; i++)
                {
                    var skin = skins[i];
                    if (skin == null || skin.sprite == null) continue;
                    if (!mods.IsActive(skin.buff)) continue;

                    target = skin.sprite;
                    break;
                }
            }

            if (target == null || sprite.sprite == target) return;

            sprite.sprite = target;
            ApplyScale();
        }

        /// <summary>Every effect and trail follows its own buff; the preview toggle turns them all on. A hidden ball runs none.</summary>
        void ApplyEffects()
        {
            var mods = visible ? ModifierService.Current : null;

            if (effects != null)
            {
                for (int i = 0; i < effects.Length; i++)
                {
                    var entry = effects[i];
                    if (entry == null) continue;

                    bool on = visible && (previewEffect || (mods != null && mods.IsActive(entry.buff)));
                    Toggle(entry.effect, on);
                }
            }

            if (trails != null)
            {
                for (int i = 0; i < trails.Length; i++)
                {
                    var entry = trails[i];
                    if (entry == null) continue;

                    bool on = visible && (previewEffect || (mods != null && mods.IsActive(entry.buff)));
                    ToggleTrail(entry.trail, on);
                }
            }
        }

        void ApplyScale()
        {
            if (!hasDiameter) return;

            var sprite = Sprite;
            if (sprite == null || sprite.sprite == null) return;

            var size = sprite.sprite.bounds.size;
            if (size.x <= 0f || size.y <= 0f) return;

            sprite.transform.localScale = new Vector3(diameter / size.x, diameter / size.y, 1f);
        }

        /// <summary>Plays or quiets the effect. Stopping lets the live particles fade out instead of cutting them.</summary>
        static void Toggle(ParticleSystem system, bool on)
        {
            if (system == null) return;

            if (on)
            {
                // A system stopped with StopEmitting keeps isPlaying true while its last particles fade.
                // Asking only isPlaying would skip the restart and leave the buff without its effect.
                if (!system.isPlaying || !system.isEmitting) system.Play(true);
                return;
            }

            if (system.isPlaying) system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>Starts or stops the tail. Stopping emitting lets the drawn part fade out on its own.</summary>
        static void ToggleTrail(TrailRenderer trail, bool on)
        {
            if (trail == null) return;
            if (trail.emitting == on) return;

            // Outside Play the tail never simulates, but writing emitting=false would still drop an
            // override on every prefab instance in the open scene: in the editor only turn it on.
            if (!Application.isPlaying && !on) return;

            trail.emitting = on;
        }
    }
}
