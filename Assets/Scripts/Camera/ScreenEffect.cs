using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Full-screen camera effect built on OnRenderImage. Two pulses share one shader:
    /// a ball lost gives a short blur plus a flat dim, and the last life lost gives a hit flash,
    /// a vignette and a camera jolt. Every number comes from ScreenEffectSettings in GameConfig;
    /// when nothing is playing the frame is copied untouched.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ScreenEffect : MonoBehaviour
    {
        static ScreenEffect current;

        [Tooltip("Game parameters asset with the ScreenEffectSettings section.")]
        public GameConfig config;

        [Tooltip("Material built from the AstraBricks/Screen Effect shader.")]
        public Material material;

        // Seconds since each pulse started; negative = that layer is idle.
        float blurTime = -1f;
        float dimTime = -1f;
        float flashTime = -1f;
        float vignetteTime = -1f;

        /// <summary>Effect in the scene, or null when the scene has none.</summary>
        public static ScreenEffect Current
        {
            get
            {
                // A static reference can survive as a destroyed object after a domain reload,
                // so it is re-found when needed instead of staying dead for the whole session.
                if (current == null) current = FindAnyObjectByType<ScreenEffect>();
                return current;
            }
        }

        GameConfig Cfg => GameConfig.Resolve(config);

        void Awake()
        {
            current = this;
        }

        void OnEnable()
        {
            current = this;
            ResetPulses();
        }

        void OnDisable()
        {
            if (current == this) current = null;
        }

        /// <summary>Blur plus flat dim: a ball fell below the field and a life was spent.</summary>
        public void PlayLifeLost()
        {
            if (!Application.isPlaying) return;

            var settings = Cfg.screenEffects;
            if (!settings.lifeLostEnabled) return;

            blurTime = 0f;
            dimTime = 0f;
        }

        /// <summary>Hit flash, vignette and a camera jolt: the last life is gone.</summary>
        public void PlayDefeat()
        {
            if (!Application.isPlaying) return;

            var settings = Cfg.screenEffects;
            if (!settings.defeatEnabled) return;

            flashTime = 0f;
            vignetteTime = 0f;

            var camera = PlayfieldCamera.Current;
            if (camera != null) camera.Shake(settings.defeatShakeAmount, settings.defeatShakeDuration, settings.defeatShakeFrequency);
        }

        /// <summary>Drops every running pulse at once, e.g. when the scene object comes back to life.</summary>
        public void ResetPulses()
        {
            blurTime = -1f;
            dimTime = -1f;
            flashTime = -1f;
            vignetteTime = -1f;
        }

        void Update()
        {
            var settings = Cfg.screenEffects;
            float dt = Time.unscaledDeltaTime;

            blurTime = Advance(blurTime, dt, settings.lifeLostBlurFadeIn + settings.lifeLostBlurHold + settings.lifeLostBlurFadeOut);
            dimTime = Advance(dimTime, dt, settings.lifeLostDimFadeIn + settings.lifeLostDimHold + settings.lifeLostDimFadeOut);
            flashTime = Advance(flashTime, dt, settings.defeatFlashFadeIn + settings.defeatFlashHold + settings.defeatFlashFadeOut);
            vignetteTime = Advance(vignetteTime, dt, settings.defeatVignetteFadeIn + settings.defeatVignetteHold + settings.defeatVignetteFadeOut);
        }

        static float Advance(float elapsed, float dt, float total)
        {
            if (elapsed < 0f) return -1f;

            elapsed += dt;
            return elapsed >= total ? -1f : elapsed;
        }

        /// <summary>Rise over fadeIn, stay at 1 for hold, fall back to 0 over fadeOut.</summary>
        static float Envelope(float elapsed, float fadeIn, float hold, float fadeOut)
        {
            if (elapsed < 0f) return 0f;

            if (elapsed < fadeIn) return Mathf.SmoothStep(0f, 1f, fadeIn > 0f ? elapsed / fadeIn : 1f);

            elapsed -= fadeIn;
            if (elapsed < hold) return 1f;

            elapsed -= hold;
            if (fadeOut <= 0f || elapsed >= fadeOut) return 0f;

            return 1f - Mathf.SmoothStep(0f, 1f, elapsed / fadeOut);
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var settings = Cfg.screenEffects;

            float blurMix = blurTime >= 0f
                ? Envelope(blurTime, settings.lifeLostBlurFadeIn, settings.lifeLostBlurHold, settings.lifeLostBlurFadeOut) * settings.lifeLostBlurAmount
                : 0f;
            float dim = dimTime >= 0f
                ? Envelope(dimTime, settings.lifeLostDimFadeIn, settings.lifeLostDimHold, settings.lifeLostDimFadeOut) * settings.lifeLostDimAlpha
                : 0f;
            float flash = flashTime >= 0f
                ? Envelope(flashTime, settings.defeatFlashFadeIn, settings.defeatFlashHold, settings.defeatFlashFadeOut) * settings.defeatFlashAlpha
                : 0f;
            float vignette = vignetteTime >= 0f
                ? Envelope(vignetteTime, settings.defeatVignetteFadeIn, settings.defeatVignetteHold, settings.defeatVignetteFadeOut) * settings.defeatVignetteStrength
                : 0f;

            bool blur = blurMix > 0.001f && settings.lifeLostBlurRadius > 0f;
            bool overlay = blur || dim > 0.001f || flash > 0.001f || vignette > 0.001f;

            if (!overlay)
            {
                Graphics.Blit(source, destination);
                return;
            }

            RenderTexture blurred = null;
            RenderTexture buffer = null;

            if (blur)
            {
                int width = Mathf.Max(1, source.width / 2);
                int height = Mathf.Max(1, source.height / 2);

                blurred = RenderTexture.GetTemporary(width, height, 0, source.format);
                buffer = RenderTexture.GetTemporary(width, height, 0, source.format);
                blurred.filterMode = FilterMode.Bilinear;
                buffer.filterMode = FilterMode.Bilinear;

                Graphics.Blit(source, blurred);

                material.SetFloat("_BlurRadius", settings.lifeLostBlurRadius);
                int iterations = Mathf.Clamp(settings.lifeLostBlurIterations, 1, 4);
                for (int i = 0; i < iterations; i++)
                {
                    material.SetVector("_BlurDir", new Vector4(1f, 0f, 0f, 0f));
                    Graphics.Blit(blurred, buffer, material, 0);

                    material.SetVector("_BlurDir", new Vector4(0f, 1f, 0f, 0f));
                    Graphics.Blit(buffer, blurred, material, 0);
                }
            }

            float inner = Mathf.Min(settings.defeatVignetteInner, settings.defeatVignetteOuter);
            float outer = Mathf.Max(settings.defeatVignetteInner, settings.defeatVignetteOuter);

            material.SetTexture("_SharpTex", source);
            material.SetFloat("_BlurMix", blur ? blurMix : 0f);
            material.SetColor("_VignetteColor", settings.defeatVignetteColor);
            material.SetFloat("_VignetteStrength", vignette);
            material.SetFloat("_VignetteInner", inner);
            material.SetFloat("_VignetteOuter", outer);
            material.SetColor("_DimColor", settings.lifeLostDimColor);
            material.SetFloat("_DimAlpha", dim);
            material.SetColor("_FlashColor", settings.defeatFlashColor);
            material.SetFloat("_FlashAlpha", flash);

            Graphics.Blit(blur ? blurred : source, destination, material, 1);

            if (blurred != null) RenderTexture.ReleaseTemporary(blurred);
            if (buffer != null) RenderTexture.ReleaseTemporary(buffer);
        }
    }
}
