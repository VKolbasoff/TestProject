using System;
using AstraBricks.Core;
using TMPro;
using UnityEngine;

namespace AstraBricks
{
    /// <summary>How the paddle listens to the pointer.</summary>
    public enum PaddleControlMode
    {
        /// <summary>Paddle center follows the pointer (absolute positioning).</summary>
        Absolute = 0,
        /// <summary>Paddle moves by the pointer delta (swipe).</summary>
        Relative = 1
    }

    /// <summary>
    /// Which level of the campaign a session starts with. Kept apart from the brick grid settings, so the
    /// level to test is found at once instead of sitting between the layout fields.
    /// </summary>
    [Serializable]
    public class LevelStartSettings
    {
        [Tooltip("For testing: skip the title and level select screens and start straight in the game on the slot below.")]
        public bool useLevelNumber;

        [Tooltip("Campaign slot number counting from 1 (1..40): 1 = first level of block 1, 11 = first level of block 2.")]
        [Min(1)]
        public int levelNumber = 1;
    }

    /// <summary>Playfield size. 1 unit = 1% of the field width.</summary>
    [Serializable]
    public class FieldSettings
    {
        [Tooltip("Playfield width in units. 1 unit = 1% of the field width.")]
        public float width = 100f;

        [Tooltip("Playfield height in units.")]
        public float height = 170f;

        [Tooltip("Thickness of the walls and border colliders.")]
        public float wallThickness = 2f;
    }

    /// <summary>Brick grid layout and scoring.</summary>
    [Serializable]
    public class BrickSettings
    {
        [Tooltip("Columns in the grid. Brick width = field width / columns.")]
        public int columns = 10;

        [Tooltip("Rows in the grid. The grid grows downwards from the top edge of the field.")]
        public int rows = 20;

        [Tooltip("Brick height in units. Width is derived from the column count.")]
        public float height = 5f;

        [Tooltip("Gap between the grid and the top edge of the field.")]
        public float topOffset = 0f;

        [Tooltip("Level mask: when set, the grid is built from this text instead of the row bands. " +
                 "One line per row, '.' empty, '1'-'5' glass colours, '#' steel, 'b' blue steel, " +
                 "'H' hard, 'S' stable (comet only), 'I' invisible, 'J' the second invisible, 'X' explosive. Rows and columns come from the text.")]
        public TextAsset layout;

        [Tooltip("Campaign levels in play order. When not empty, the level is taken from here instead of the single layout above.")]
        public TextAsset[] levels = new TextAsset[0];

        [Tooltip("Spare levels outside the campaign (pool 5 of the level editor): levels displaced from the campaign slots " +
                 "and other candidates waiting for a slot. Never played; the level editor moves them in and out of the slots above.")]
        public TextAsset[] spareLevels = new TextAsset[0];

        [Tooltip("Seconds before the last remaining brick crumbles by itself, so the level always ends.")]
        public float lastBrickTimeout = 20f;

        [Tooltip("Extra timeout seconds per brick above forty: tougher levels give more time.")]
        public float lastBrickTimeoutPerBrick = 0.2f;

        [Tooltip("When every brick still standing is invisible, reveal them all at once. " +
                 "Keeps the end of a level from turning into a blind hunt.")]
        public bool revealHiddenWhenAlone = true;

        [Tooltip("Brick catalogue: every type with its hierarchy number, look, strength and points.")]
        public BrickDatabase database;

        [Tooltip("Wobble amplitude when a brick takes a hit, units. This is sideways movement, not scaling.")]
        public float hitShake = 0.7f;

        [Tooltip("Wobble duration after a hit that does not break the brick, seconds.")]
        public float hitShakeDuration = 0.2f;

        [Tooltip("Wobble frequency, oscillations per second.")]
        public float hitShakeFrequency = 22f;

        [Tooltip("Smallest tilt angle after a hit that does not break the brick, degrees.")]
        public float hitTiltAngleMin = 2f;

        [Tooltip("Largest tilt angle after a hit that does not break the brick, degrees. The direction is random.")]
        public float hitTiltAngleMax = 4f;

        [Range(0f, 1f)]
        [Tooltip("Share of rows at the bottom of the grid that use steel bricks. 0 = none, 0.5 = bottom half, 1 = all steel.")]
        public float steelBottomShare = 0.5f;

        [Tooltip("How many rows at the very bottom are glass (one-hit) again, below the steel band.")]
        [Min(0)]
        public int glassBottomRows = 2;
    }

    /// <summary>Paddle size, control and bounce angle.</summary>
    [Serializable]
    public class PaddleSettings
    {
        [Tooltip("Paddle width in units.")]
        public float width = 25f;

        [Min(0)]
        [Tooltip("Maximum paddle width in units after buffs and debuffs (the wider paddle gives 30 * 1.6 = 48). 0 = no limit.")]
        public float maxWidth = 50f;

        [Tooltip("Paddle height in units.")]
        public float height = 5f;

        [Tooltip("Height of the paddle center above the bottom edge of the field.")]
        public float heightAboveBottom = 12f;

        [Tooltip("How the paddle listens to the pointer: Absolute = center under the pointer, Relative = swipe delta.")]
        public PaddleControlMode controlMode = PaddleControlMode.Absolute;

        [Tooltip("Swipe sensitivity. 1 = the paddle follows the finger one to one.")]
        public float swipeSensitivity = 1f;

        [Tooltip("Arrow keys and A/D speed in units per second.")]
        public float keyboardSpeed = 120f;

        [Tooltip("Smoothing time for catching up with the target, seconds. 0 = rigid following.")]
        public float followTime = 0.33f;

        [Tooltip("Maximum catch-up speed in Absolute mode, units per second. 0 = unlimited.")]
        public float maxCatchUpSpeed = 300f;

        [Tooltip("Maximum ball bounce angle off the paddle, degrees.")]
        public float boundDirection = 65f;

        [Tooltip("Smallest paddle sag on a ball hit, units. 1 unit = 1% of the field width.")]
        public float hitDipMin = 0.2f;

        [Tooltip("Largest paddle sag on a ball hit, units. Picked at random for every hit.")]
        public float hitDipMax = 0.4f;

        [Tooltip("Time for the paddle to spring back after the dip, seconds.")]
        public float hitReturnTime = 0.22f;

        [Tooltip("Sprite of the buff timer bar, drawn above the paddle. Empty = no buff bar.")]
        public Sprite buffBarSprite;

        [Tooltip("Sprite of the debuff timer bar, drawn below the paddle. Empty = no debuff bar.")]
        public Sprite debuffBarSprite;

        [Tooltip("Height of a timer bar, units.")]
        public float barHeight = 1f;

        [Tooltip("Gap between the paddle edge and its timer bar, units.")]
        public float barSpacing = 0.25f;

        [Tooltip("Share of the paddle width the buff bar spans. 1 = full width, 0.8 = 80%.")]
        [Range(0.1f, 1.5f)]
        public float buffBarWidthShare = 1f;

        [Tooltip("Share of the paddle width the debuff bar spans.")]
        [Range(0.1f, 1.5f)]
        public float debuffBarWidthShare = 0.7f;

        [Tooltip("Hard inset per side for the buff bar, units. Applied after the share.")]
        public float buffBarInset = 0f;

        [Tooltip("Hard inset per side for the debuff bar, units. Applied after the share.")]
        public float debuffBarInset = 0f;
    }

    /// <summary>Ball movement and launch rules.</summary>
    [Serializable]
    public class BallSettings
    {
        [Tooltip("Ball speed in units per second.")]
        public float speed = 43.75f;

        [Tooltip("Ball radius in units.")]
        public float radius = 2f;

        [Tooltip("Horizontal guard: above this deviation the ball is nudged upwards.")]
        public float maxDeviation = 0.9f;

        [Tooltip("Random deviation applied after a bounce.")]
        public float randomDeviation = 0.1f;

        [Tooltip("Seconds before the ball launches on its own if the player does not.")]
        public float autoStartDelay = 3f;

        [Tooltip("Launch angle spread, degrees.")]
        public float startAngleSpread = 5f;
    }

    /// <summary>How the background layers drift. Values are read every frame, so they can be tuned live in Play.</summary>
    [Serializable]
    public class BackgroundSettings
    {
        [Tooltip("Far layer drift, world units per second (nebula). Used by layers that carry this config; block prefabs keep their own speed on the layer.")]
        public Vector2 farSpeed = new Vector2(0.35f, 0.1f);

        [Tooltip("Near layer drift, world units per second (planets). Used by layers that carry this config; block prefabs keep their own speed on the layer.")]
        public Vector2 nearSpeed = new Vector2(1.1f, 0.3f);

        [Tooltip("Report zoom of the planet layer: picture size multiplier. 1.35 = the planets grow by a third. Used by layers that carry this config; block prefabs keep their own zoom (BackgroundLayer.reportZoom).")]
        public float reportNearZoom = 1.35f;

        [Tooltip("Report zoom of the nebula layer: picture size multiplier. 0.85 = the background picture shrinks. Used by layers that carry this config; block prefabs keep their own zoom (BackgroundLayer.reportZoom).")]
        public float reportFarZoom = 0.85f;

        [Tooltip("Time to put the background back after the report, seconds. The zoom itself takes as long as the report runs.")]
        public float reportZoomTime = 0.5f;

        [Tooltip("Background prefab for each campaign block, block 1 first. Every prefab is self-contained: " +
                 "its layers, drift speeds, report zooms and effects are tuned right in the prefab. The Background " +
                 "object of the level scene spawns the one of the running block.")]
        public GameObject[] blockPrefabs = new GameObject[Campaign.Blocks];
    }

    /// <summary>How the score digits chase a new value.</summary>
    [Serializable]
    public class ScoreRoll
    {
        [Tooltip("Roll the digits to the new value instead of switching instantly.")]
        public bool enabled = true;

        [Tooltip("Roll speed, points per second. Higher is snappier, lower is lazier.")]
        public float pointsPerSecond = 220f;

        [Tooltip("Minimum roll duration, seconds, so that even +10 is visible.")]
        public float minDuration = 0.18f;

        [Tooltip("Maximum roll duration, seconds, so that big gains do not drag on.")]
        public float maxDuration = 1.1f;

        [Tooltip("Show instantly when the score drops (level reset) instead of rolling down.")]
        public bool snapOnDecrease = true;
    }

    /// <summary>How a text looks: font, size, color, outline.</summary>
    [Serializable]
    public class TextStyle
    {
        [Tooltip("Font.")]
        public TMP_FontAsset font;

        [Tooltip("Font size.")]
        public float fontSize = 72f;

        [Tooltip("Text color.")]
        public Color color = Color.white;

        [Range(0f, 1f)]
        [Tooltip("Outline thickness. 0 = no outline.")]
        public float outlineWidth = 0.2f;

        [Tooltip("Outline color.")]
        public Color outlineColor = Color.black;

        [Range(0f, 1f)]
        [Tooltip("Outline softness. 0 = crisp, 0.1-0.2 = soft glow.")]
        public float outlineSoftness = 0.15f;

        [Range(-1f, 1f)]
        [Tooltip("Glyph dilation. Set it equal to the outline width so the outline goes OUTWARDS and glyphs do not get thinner.")]
        public float faceDilate = 0.2f;
    }

    /// <summary>Camera feedback.</summary>
    [Serializable]
    public class CameraSettings
    {
        [Tooltip("Camera jolt when a debuff is caught, units.")]
        public float debuffShakeAmount = 1.5f;

        [Tooltip("Camera jolt duration when a debuff is caught, seconds.")]
        public float debuffShakeDuration = 0.3f;

        [Tooltip("Camera jolt frequency, oscillations per second.")]
        public float debuffShakeFrequency = 35f;

        [Min(0f)]
        [Tooltip("Camera jolt when a fireball blows up bricks, units.")]
        public float fireballShakeAmount = 3f;

        [Min(0f)]
        [Tooltip("Camera jolt duration when a fireball blows up bricks, seconds.")]
        public float fireballShakeDuration = 0.35f;

        [Min(1f)]
        [Tooltip("Camera jolt frequency when a fireball blows up bricks, oscillations per second.")]
        public float fireballShakeFrequency = 30f;

        [Min(0f)]
        [Tooltip("Camera jolt when the comet ball breaks a brick it flies through, units. Re-triggered on every brick, so it rumbles while the ball ploughs through the field.")]
        public float cometShakeAmount = 1.2f;

        [Min(0f)]
        [Tooltip("Camera jolt duration for one comet brick, seconds.")]
        public float cometShakeDuration = 0.2f;

        [Min(1f)]
        [Tooltip("Camera jolt frequency for the comet ball, oscillations per second.")]
        public float cometShakeFrequency = 40f;
    }

    /// <summary>Full-screen camera effects: ball lost pulse (blur + dim) and defeat feedback (flash + vignette + shake).</summary>
    [Serializable]
    public class ScreenEffectSettings
    {
        [Tooltip("Play the blur and dim pulse when a ball falls below the field.")]
        public bool lifeLostEnabled = true;

        [Range(0f, 1f)]
        [Tooltip("Peak blur mix when a ball is lost. 0 = sharp frame, 1 = fully blurred.")]
        public float lifeLostBlurAmount = 0.85f;

        [Min(0f)]
        [Tooltip("Blur step in half-resolution pixels: bigger = softer and wider blur.")]
        public float lifeLostBlurRadius = 1.2f;

        [Range(1, 4)]
        [Tooltip("Blur iterations. Every iteration is a horizontal plus a vertical blur pass; more = softer and costlier.")]
        public int lifeLostBlurIterations = 2;

        [Min(0f)]
        [Tooltip("Seconds the blur takes to reach its peak after the ball is lost.")]
        public float lifeLostBlurFadeIn = 0.06f;

        [Min(0f)]
        [Tooltip("Seconds the blur stays at its peak.")]
        public float lifeLostBlurHold = 0.2f;

        [Min(0f)]
        [Tooltip("Seconds the blur takes to fade back to a sharp frame.")]
        public float lifeLostBlurFadeOut = 0.5f;

        [Range(0f, 1f)]
        [Tooltip("Peak flat dim alpha when a ball is lost. 0 = no dim, 1 = fully dark screen.")]
        public float lifeLostDimAlpha = 0.45f;

        [Tooltip("Flat dim colour when a ball is lost.")]
        public Color lifeLostDimColor = Color.black;

        [Min(0f)]
        [Tooltip("Seconds the dim takes to reach its peak after the ball is lost.")]
        public float lifeLostDimFadeIn = 0.06f;

        [Min(0f)]
        [Tooltip("Seconds the dim stays at its peak.")]
        public float lifeLostDimHold = 0.08f;

        [Min(0f)]
        [Tooltip("Seconds the dim takes to fade back to the clear frame.")]
        public float lifeLostDimFadeOut = 0.5f;

        [Tooltip("Play the flash, vignette and camera shake when the last life is lost.")]
        public bool defeatEnabled = true;

        [Range(0f, 1f)]
        [Tooltip("Peak hit flash alpha when the last life is lost. 0 = no flash, 1 = whole screen in the flash colour.")]
        public float defeatFlashAlpha = 0.55f;

        [Tooltip("Hit flash colour when the last life is lost.")]
        public Color defeatFlashColor = new Color(1f, 0.16f, 0.12f, 1f);

        [Min(0f)]
        [Tooltip("Seconds the hit flash takes to reach its peak.")]
        public float defeatFlashFadeIn = 0.03f;

        [Min(0f)]
        [Tooltip("Seconds the hit flash stays at its peak.")]
        public float defeatFlashHold = 0f;

        [Min(0f)]
        [Tooltip("Seconds the hit flash takes to fade away.")]
        public float defeatFlashFadeOut = 0.35f;

        [Range(0f, 1f)]
        [Tooltip("Peak vignette strength when the last life is lost. 0 = no vignette, 1 = corners in the vignette colour.")]
        public float defeatVignetteStrength = 0.85f;

        [Tooltip("Vignette colour on the screen corners when the last life is lost.")]
        public Color defeatVignetteColor = new Color(0.3f, 0f, 0f, 1f);

        [Range(0f, 1f)]
        [Tooltip("Normalised radius from the screen centre where the vignette starts (0 = centre, 1 = corner).")]
        public float defeatVignetteInner = 0.35f;

        [Range(0f, 1f)]
        [Tooltip("Normalised radius where the vignette reaches full strength (0 = centre, 1 = corner).")]
        public float defeatVignetteOuter = 0.95f;

        [Min(0f)]
        [Tooltip("Seconds the vignette takes to reach its peak.")]
        public float defeatVignetteFadeIn = 0.05f;

        [Min(0f)]
        [Tooltip("Seconds the vignette stays at its peak.")]
        public float defeatVignetteHold = 0.35f;

        [Min(0f)]
        [Tooltip("Seconds the vignette takes to fade away.")]
        public float defeatVignetteFadeOut = 0.8f;

        [Min(0f)]
        [Tooltip("Camera jolt when the last life is lost, units.")]
        public float defeatShakeAmount = 3f;

        [Min(0f)]
        [Tooltip("Camera jolt duration when the last life is lost, seconds.")]
        public float defeatShakeDuration = 0.5f;

        [Min(1f)]
        [Tooltip("Camera jolt frequency when the last life is lost, oscillations per second.")]
        public float defeatShakeFrequency = 28f;
    }

    /// <summary>
    /// Portrait window: on screens wider than the portrait shape (tablets, desktop browsers) the game stays
    /// in a centred portrait column and the sides are filled with a bar that fades into the picture.
    /// Tall screens (phones in portrait) are filled edge to edge, so nothing changes there.
    /// </summary>
    [Serializable]
    public class PortraitWindowSettings
    {
        [Tooltip("Keep the game in a centred portrait column on wide screens. Off = the game fills the whole screen.")]
        public bool enabled = true;

        [Range(0f, 0.45f)]
        [Tooltip("Width of the fade inside the column next to a bar, as a share of the column width. 0 = hard edge.")]
        public float feather = 0.04f;

        [Range(0f, 0.45f)]
        [Tooltip("Clear strip between the fade and the playfield edge, as a share of the column width: the column widens so the fade never touches the field.")]
        public float gap = 0.02f;

        [Tooltip("Colour of the side bars and of their fade.")]
        public Color barColor = Color.black;
    }

    /// <summary>How buffs and debuffs drop and fall.</summary>
    [Serializable]
    public class PickupSettings
    {
        [Tooltip("Pickup catalogue: every buff and debuff with its numbers and look.")]
        public PickupDatabase database;

        [Min(0.1f)]
        [Tooltip("Smallest gap the buff clock waits before arming the next buff, seconds. The buff waits for the next broken brick.")]
        public float secondsBetweenMin = 8f;

        [Min(0.1f)]
        [Tooltip("Largest gap the buff clock waits before arming the next buff, seconds. The buff waits for the next broken brick.")]
        public float secondsBetweenMax = 12f;

        [Min(0.1f)]
        [Tooltip("Smallest gap the debuff clock waits before arming the next debuff, seconds. It runs on its own clock, apart from the buff clock.")]
        public float debuffSecondsBetweenMin = 3f;

        [Min(0.1f)]
        [Tooltip("Largest gap the debuff clock waits before arming the next debuff, seconds. It runs on its own clock, apart from the buff clock.")]
        public float debuffSecondsBetweenMax = 4f;

        [Tooltip("Shift of the drop gaps for every pool further into the campaign: the buff gap grows by this many seconds per pool, " +
                 "the debuff gap shrinks by the same step. Pool 1 uses the gaps above as they are.")]
        public float secondsBetweenStepPerPool = 1f;

        [Tooltip("Smallest speed a token pops out with, units per second.")]
        public float launchSpeedMin = 22f;

        [Tooltip("Largest speed a token pops out with, units per second.")]
        public float launchSpeedMax = 30f;

        [Range(0f, 90f)]
        [Tooltip("Largest deviation from straight up on launch, degrees. The direction is random.")]
        public float launchAngle = 14f;

        [Tooltip("Gravity pulling a token down, units per second squared.")]
        public float gravity = 70f;

        [Range(0f, 1f)]
        [Tooltip("How much speed a token keeps after bouncing off a wall. 1 = no loss, 0 = stops dead.")]
        public float wallBounce = 0.7f;

        [Tooltip("Size of the falling token in units.")]
        public float size = 6f;

        [Tooltip("Delay between columns while a pickup converts the whole field, seconds. The wave moves one column per step.")]
        [Min(0f)]
        public float convertWaveColumnDelay = 0.05f;
    }

    /// <summary>Score presentation: rolling behaviour and text look.</summary>
    [Serializable]
    public class ScoreSettings
    {
        [Tooltip("Rolling behaviour of the score digits.")]
        public ScoreRoll roll = new ScoreRoll();

        [Tooltip("Score text look. Level, lives and screen texts will get their own style fields here later.")]
        public TextStyle style = new TextStyle();
    }

    /// <summary>Floating points for a caught pickup: text, rise and colors.</summary>
    [Serializable]
    public class PickupScoreSettings
    {
        [Tooltip("Show the floating points when a pickup is caught.")]
        public bool enabled = true;

        [Tooltip("Text format: {0} = points. Use only glyphs the popup font has (Toxigenesis holds digits only).")]
        public string format = "{0}";

        [Tooltip("Font size of the floating points.")]
        public float fontSize = 60f;

        [Min(0f)]
        [Tooltip("How far the number rises while it fades, canvas units (reference 1080x1920).")]
        public float riseDistance = 120f;

        [Min(0.05f)]
        [Tooltip("How long the number lives, seconds.")]
        public float duration = 1f;

        [Range(0f, 0.9f)]
        [Tooltip("Fade-in time, seconds: the number goes from transparent to solid.")]
        public float fadeIn = 0.15f;

        [Range(0f, 0.9f)]
        [Tooltip("Fade-out time, seconds: the number goes from solid to transparent at the end.")]
        public float fadeOut = 0.35f;

        [Tooltip("Color of the points for a buff.")]
        public Color buffColor = new Color(0f, 0.82f, 1f, 1f);

        [Tooltip("Color of the points for a debuff.")]
        public Color debuffColor = new Color(1f, 0.35f, 0.3f, 1f);
    }

    /// <summary>One sound: a set of clips, volume and a small random pitch so repeats do not sound identical.</summary>
    [Serializable]
    public class Sound
    {
        [Tooltip("Audio clips. With several clips one is picked at random every time, so repeats sound different.")]
        public AudioClip[] clips = new AudioClip[0];

        [Range(0f, 1f)]
        [Tooltip("Playback volume.")]
        public float volume = 1f;

        [Range(0f, 0.5f)]
        [Tooltip("Random pitch spread: 0 = always the same pitch, 0.1 = up to ±10%.")]
        public float pitchRandom = 0.06f;
    }

    /// <summary>Game sounds. A new sound is one more field here plus one Play call in the code.</summary>
    [Serializable]
    public class SoundSettings
    {
        [Tooltip("Ball bounces off the paddle.")]
        public Sound paddleHit = new Sound();

        [Tooltip("Ball hits a glass brick.")]
        public Sound brickGlassHit = new Sound();

        [Tooltip("A button is clicked on screen. Empty clips = silent.")]
        public Sound buttonClick = new Sound();

        [Tooltip("The level clock ran out to zero. Played once, again when time runs out after an extra time pickup. Empty clips = silent.")]
        public Sound timeOff = new Sound();

        [Tooltip("A buff is caught by the paddle. Empty clips = silent.")]
        public Sound buffPickup = new Sound();

        [Tooltip("A debuff is caught by the paddle. Empty clips = silent.")]
        public Sound debuffPickup = new Sound();

        [Tooltip("Ball bounces off a steel brick. It is a bounce, not a break hit, so the brick keeps its strength.")]
        public Sound steelBlockHit = new Sound();

        [Tooltip("The first hit on an invisible brick: it shows up. Later hits use the glass sound.")]
        public Sound invisibleBlockReveal = new Sound();

        [Tooltip("Fireball explosion: played once per blast.")]
        public Sound explosion = new Sound();

        [Tooltip("Paddle guns: one shot of a volley. Empty clips = silent.")]
        public Sound gunShot = new Sound();

        [Tooltip("A life is lost: the ball fell, but the level goes on and a new ball waits on the paddle. The last life plays the level lost sound instead.")]
        public Sound lifeLost = new Sound();

        [Tooltip("Level lost: the last life is gone. The level restarts after the clip finishes.")]
        public Sound lose = new Sound();

        [Tooltip("Level report counter: a loop that ticks while the points count up.")]
        public Sound scoreCounter = new Sound { volume = 0.3f };
    }

    /// <summary>
    /// Background music loops. Two sets: calm plays in the menus and during regular play, aggressive takes
    /// over while the paddle guns shoot, the fireball or the comet ball runs, or there is more than one ball.
    /// </summary>
    [Serializable]
    public class MusicSettings
    {
        [Tooltip("Calm loops: menus and regular play. Played in list order, then from the start again.")]
        public AudioClip[] calmClips = new AudioClip[0];

        [Tooltip("Aggressive loops: guns, fireball, comet ball, multiball. Played in list order, then from the start again.")]
        public AudioClip[] aggressiveClips = new AudioClip[0];

        [Range(0f, 1f)]
        [Tooltip("Playback volume of the calm set.")]
        public float volume = 0.45f;

        [Range(0f, 2f)]
        [Tooltip("Volume multiplier of the aggressive set on top of the calm volume. The aggressive loops are mastered louder, so below 1 keeps them in line.")]
        public float aggressiveGain = 0.8f;

        [Tooltip("Seconds of cross-fade when the mood changes. 0 = instant.")]
        public float crossFade = 1.2f;

        [Tooltip("Seconds the aggressive set stays after the last trigger (guns, fireball, comet, extra balls) is gone. Keeps the music from twitching when the state flickers.")]
        public float aggressiveHold = 2f;
    }

    /// <summary>Session recording used to calibrate the level simulator against real play.</summary>
    [Serializable]
    public class TelemetrySettings
    {
        [Tooltip("Record a session file while playing. The only switch: works in any build. Off by default, so a store release records only when the flag is turned on here.")]
        public bool enabled = false;

        [Tooltip("Folder for session files. Empty = persistent data folder / Telemetry.")]
        public string directory = "";

        [Min(1)]
        [Tooltip("Write a position sample every N frames. 1 = every frame.")]
        public int sampleEveryFrames = 1;

        [Tooltip("Also record the ball direction, so a real run can be compared with a simulated one.")]
        public bool recordDirection = true;
    }

    /// <summary>
    /// Level countdown in the middle of the top edge. The time itself lives in RatingSettings.
    /// Font, colour and outline come from the score style, so the clock reads as part of the same HUD;
    /// only the place, the size and the warning colour are its own.
    /// </summary>
    [Serializable]
    public class ClockSettings
    {
        [Tooltip("Show the countdown.")]
        public bool show = true;

        [Tooltip("Place of the clock from the middle of the top edge of the canvas, canvas units.")]
        public Vector2 offset = new Vector2(0f, -60f);

        [Tooltip("Format: {0} = minutes, {1} = seconds.")]
        public string format = "{0}:{1:00}";

        [Tooltip("Font size of the clock, canvas units.")]
        public float fontSize = 56f;

        [Tooltip("Font of the clock. Empty = the TMP default font.")]
        public TMP_FontAsset font;

        [Tooltip("Colour of the clock when the time is nearly out.")]
        public Color warningColor = new Color(1f, 0.3f, 0.3f, 1f);

        [Tooltip("The clock turns to the warning colour with this many seconds left. 0 = it never turns.")]
        public float warningSeconds = 30f;
    }

    /// <summary>Stars for a finished level: what earns them and how long the result stays on screen.</summary>
    [Serializable]
    public class RatingSettings
    {
        [Tooltip("Rate finished levels with stars. Off = the level just moves on.")]
        public bool enabled = true;

        [Tooltip("Par time in seconds for levels that do not set their own. A level sets it with a '; par 90' comment line in its mask.")]
        public float parTimeSeconds = 90f;

        [Tooltip("Time the level gives, seconds. The clock counts down from here; a level that runs out of time " +
                 "still plays to the end, it just earns no time bonus.")]
        public float levelTimeSeconds = 300f;

        [Tooltip("Points for every whole second left on the clock at the finish. 0 = no time bonus.")]
        public int pointsPerSecondLeft = 1;

        [Tooltip("One star for finishing, one for finishing without losing a ball, one for finishing inside the par time.")]
        public bool starForNoBallLoss = true;

        [Tooltip("Points the brief report adds for every life left at the finish.")]
        public int pointsPerLife = 100;

        [Tooltip("How long the result stays on screen before the next level loads, seconds.")]
        public float resultDelay = 1.8f;

        [Tooltip("How long to wait for falling pickups to leave the field before the briefing, seconds.")]
        public float buffWaitTimeout = 6f;

        [Tooltip("Wipe the saved progress once on every launch, so a session always starts a fresh campaign. Debug switch; off = the campaign continues where it stopped.")]
        public bool resetProgressOnLaunch = false;

        [Tooltip("Grace before the finish starts looking for falling pickups, seconds. The drop of the last brick is spawned after its break wobble, so without it the report opens too early.")]
        public float buffSpawnGrace = 0.25f;
    }

    /// <summary>Fireball buff: how big its blast is.</summary>
    [Serializable]
    public class FireballSettings
    {
        [Min(0)]
        [Tooltip("Bricks destroyed next to the one the ball touched. 0 = only the touched brick, " +
                 "1 = one more of its neighbours, 8 = the whole ring around it.")]
        public int extraBlocks = 1;
    }

    /// <summary>Explosive brick: a burning glow that pulses over the brick and the blast it leaves behind.</summary>
    [Serializable]
    public class BrickExplosionSettings
    {
        [Min(0.05f)]
        [Tooltip("Seconds of one full burning cycle: the glow sprite fades in and out over this time.")]
        public float pulseSeconds = 1f;

        [Tooltip("Explosion effect prefab spawned where an explosive brick goes off. Empty = no effect.")]
        public ParticleSystem explosionPrefab;
    }

    /// <summary>Concrete brick (steady on hit): the dust puff played where the brick takes a hit.</summary>
    [Serializable]
    public class ConcreteHitSettings
    {
        [Tooltip("Dust effect prefab spawned where a concrete brick is hit by a ball, a bullet or a blast. Empty = no effect.")]
        public ParticleSystem hitPrefab;
    }

    /// <summary>
    /// Falling blocks: after a random run of fireball explosions one brick breaks loose from the field,
    /// shakes in place, drops with gravity and kills the paddle on contact. The ball and bullets kill it in one hit.
    /// </summary>
    [Serializable]
    public class FallingBlockSettings
    {
        [Tooltip("Spawn falling blocks after fireball explosions.")]
        public bool enabled = true;

        [Min(1)]
        [Tooltip("Fewest fireball explosions between two falling blocks. The threshold is rolled again after every drop and on level start. Equal to explosionsMax = every N-th explosion.")]
        public int explosionsMin = 2;

        [Min(1)]
        [Tooltip("Most fireball explosions between two falling blocks. Equal to explosionsMin = every N-th explosion drops a block.")]
        public int explosionsMax = 4;

        [Tooltip("Seconds the block shakes before it lets go.")]
        public float shakeDuration = 0.45f;

        [Min(0)]
        [Tooltip("Peak wobble angle while shaking, degrees.")]
        public float shakeAngle = 9f;

        [Min(0)]
        [Tooltip("Wobbles per second while shaking.")]
        public float shakeFrequency = 9f;

        [Min(0.1f)]
        [Tooltip("How the rocking builds up: 1 = grows evenly, 2 = barely noticeable first and strongest at the end.")]
        public float shakeGrowth = 2f;

        [Tooltip("Tumble of the block while falling, degrees per second.")]
        public float fallSpin = 45f;

        [Min(0)]
        [Tooltip("Largest total tumble of the block after it lets go, degrees. The spin stops once the block has turned this far. 0 = no limit.")]
        public float fallSpinMaxAngle = 30f;

        [Tooltip("Sideways drift of a falling block, units per second.")]
        public float fallDrift = 1f;

        [Tooltip("Downward acceleration of a falling block, units per second squared. A quarter of the old 220 with half fallSpeed = twice slower fall.")]
        public float gravity = 55f;

        [Tooltip("Downward speed a block starts its fall with, units per second.")]
        public float fallSpeed = 7.5f;

        [Tooltip("How far below the bottom edge of the field a fallen block is removed, units.")]
        public float removeBelowField = 10f;

        [Tooltip("Sorting order of the falling block sprite. Bricks are 0, the paddle is 10, the ball is 11.")]
        public int sortingOrder = 20;
    }

    /// <summary>Paddle guns: the buff that turns both ends of the paddle into cannons.</summary>
    [Serializable]
    public class GunSettings
    {
        [Tooltip("Gun sprites by upgrade level: index 0 = level 1 (shortest barrel), the last one = the highest level. Taken from the atlas.")]
        public Sprite[] levels = new Sprite[0];

        [Tooltip("Bullet sprites. One sprite = every shot uses it. Several sprites = volleys take them in turn, so different looks can be compared live.")]
        public Sprite[] bulletSprites = new Sprite[0];

        [Tooltip("Seconds between two volleys. Both guns shoot together.")]
        public float fireInterval = 0.55f;

        [Tooltip("Bullet speed, units per second.")]
        public float bulletSpeed = 120f;

        [Min(0)]
        [Tooltip("Hits a bullet takes off the brick it meets. 0 = bullets do no damage.")]
        public int damage = 1;

        [Tooltip("Gun sprite scale next to the atlas pixels. 1 = the paddle is 5 units tall and the atlas is 10.8 px per unit.")]
        public float gunScale = 1f;

        [Tooltip("Bullet sprite scale next to the atlas pixels.")]
        public float bulletScale = 1f;

        [Tooltip("Distance of the gun mount from the side edge of the paddle, units. " +
                 "The round ports of paddle_01_tech sit 13 px from the edge: 13 / 10.8 = 1.2037.")]
        public float mountInset = 1.2037f;

        [Tooltip("Height of the gun mount above the paddle centre, units. " +
                 "The ports sit 6.5 px above the centre of the 59 px tall sprite: 6.5 * (5 / 59) = 0.55.")]
        public float mountHeight = 0.55f;

        [Tooltip("Sorting order of the gun sprites. The paddle sprite is 10, so 9 keeps the guns behind it: they slide out from behind the paddle.")]
        public int gunSortingOrder = 9;

        [Tooltip("Sorting order of the bullets. The ball is 11.")]
        public int bulletSortingOrder = 11;

        [Tooltip("First move on pickup: seconds the lying gun slides out from behind the paddle to its port. 0 = no slide.")]
        public float slideTime = 0.18f;

        [Tooltip("Second move on pickup: seconds the gun turns from lying flat to pointing up at its port. 0 = no turn.")]
        public float rotateTime = 0.2f;

        [Tooltip("Third move on pickup: seconds the upright gun lowers from the hidden height to the mount height. 0 = it lands at the mount at once.")]
        public float dropTime = 0.15f;

        [Tooltip("Height above the paddle centre where the guns hide and slide out from behind the paddle, units. 0 keeps the lying gun fully hidden behind the paddle body.")]
        public float spawnHeight = 0f;
    }

    /// <summary>Which part of the campaign is open for playing in this build.</summary>
    [Serializable]
    public class CampaignSettings
    {
        [Tooltip("Blocks of the campaign open for playing, counting from the first: 1 = only the first pool, " +
                 "4 = the whole campaign. Levels of a locked block stay visible on the block select screen " +
                 "but never start.")]
        [Range(0, Campaign.Blocks)]
        public int unlockedBlocks = 1;

        [Tooltip("Beta: every level of an open block answers a tap right away, in any order. " +
                 "Off keeps the regular flow: won levels plus the next level of the block.")]
        public bool openAllLevelsInBlock = false;

        /// <summary>True when the block index (0-based) is open for playing.</summary>
        public bool IsBlockOpen(int block)
        {
            return block >= 0 && block < Mathf.Clamp(unlockedBlocks, 0, Campaign.Blocks);
        }
    }

    /// <summary>Lives in Assets/Config/GameConfig.asset and is edited in the inspector.
    /// Values are read every frame, so they can be changed live in Play mode.
    /// Sections are nested serializable classes, so the inspector shows them as foldouts.
    /// </summary>
    [CreateAssetMenu(menuName = "Astra Bricks/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        [Tooltip("Campaign blocks open for playing.")]
        public CampaignSettings campaign = new CampaignSettings();

        [Tooltip("Playfield size and walls.")]
        public FieldSettings field = new FieldSettings();

        [Tooltip("Which level the session starts with.")]
        public LevelStartSettings startLevel = new LevelStartSettings();

        [Tooltip("Brick grid layout and points.")]
        public BrickSettings bricks = new BrickSettings();

        [Tooltip("Paddle size, control and bounce angle.")]
        public PaddleSettings paddle = new PaddleSettings();

        [Tooltip("Ball speed, launch and bounce behaviour.")]
        public BallSettings ball = new BallSettings();

        [Tooltip("Background layer drift speeds.")]
        public BackgroundSettings background = new BackgroundSettings();

        [Tooltip("Buff and debuff drops.")]
        public PickupSettings pickups = new PickupSettings();

        [Tooltip("Fireball buff: how big its blast is.")]
        public FireballSettings fireball = new FireballSettings();

        [Tooltip("Explosive brick: burning glow pulse and blast effect.")]
        public BrickExplosionSettings brickExplosion = new BrickExplosionSettings();

        [Tooltip("Concrete brick hit effect.")]
        public ConcreteHitSettings concreteHit = new ConcreteHitSettings();

        [Tooltip("Falling blocks triggered by fireball explosions.")]
        public FallingBlockSettings fallingBlocks = new FallingBlockSettings();

        [Tooltip("Paddle guns: sprites by upgrade level, bullet, rate of fire and mounts.")]
        public GunSettings guns = new GunSettings();

        [Tooltip("Camera feedback.")]
        public CameraSettings camera = new CameraSettings();

        [Tooltip("Full-screen effects: ball lost blur and dim, defeat flash, vignette and shake.")]
        public ScreenEffectSettings screenEffects = new ScreenEffectSettings();

        [Tooltip("Portrait window: side bars and the fade into the picture on wide screens.")]
        public PortraitWindowSettings portraitWindow = new PortraitWindowSettings();

        [Tooltip("Score rolling and text look.")]
        public ScoreSettings score = new ScoreSettings();

        [Tooltip("Floating points where a pickup is caught.")]
        public PickupScoreSettings pickupScore = new PickupScoreSettings();

        [Tooltip("Level countdown: where it sits, how it looks and when it warns.")]
        public ClockSettings clock = new ClockSettings();


        [Tooltip("Stars earned for finishing a level.")]
        public RatingSettings rating = new RatingSettings();

        [Tooltip("Game sounds.")]
        public SoundSettings sounds = new SoundSettings();

        [Tooltip("Background music: calm and aggressive loop sets.")]
        public MusicSettings music = new MusicSettings();

        [Tooltip("Session recording for simulator calibration.")]
        public TelemetrySettings telemetry = new TelemetrySettings();

        static GameConfig runtimeFallback;

        /// <summary>
        /// Core parameters of this config: the one place that knows how GameConfig maps onto FieldParams.
        /// Pickup multipliers are not applied here, the gameplay layer does that when it syncs the world,
        /// because the core must stay free of the modifier service.
        /// </summary>
        public FieldParams ToFieldParams()
        {
            return new FieldParams
            {
                Width = field.width,
                Height = field.height,
                WallThickness = field.wallThickness,

                BallRadius = ball.radius,
                BallSpeed = ball.speed,
                MaxDeviation = ball.maxDeviation,
                RandomDeviation = ball.randomDeviation,
                StartAngleSpread = ball.startAngleSpread,

                PaddleWidth = paddle.width,
                PaddleHeight = paddle.height,
                PaddleHeightAboveBottom = paddle.heightAboveBottom,
                PaddleBoundAngle = paddle.boundDirection,
                PaddleFollowTime = paddle.followTime,
                PaddleMaxCatchUpSpeed = paddle.maxCatchUpSpeed,

                BrickHeight = bricks.height,
                BrickTopOffset = bricks.topOffset,

                FireballExtraBlocks = fireball.extraBlocks
            };
        }

        /// <summary>Returns the assigned asset, or a temporary one with default values when none is set.</summary>
        public static GameConfig Resolve(GameConfig assigned)
        {
            if (assigned != null) return assigned;
            if (runtimeFallback == null) runtimeFallback = CreateInstance<GameConfig>();
            return runtimeFallback;
        }
    }
}
