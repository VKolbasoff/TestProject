using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// Block select screen: four full-height strips, one per campaign block, each with a vertical list of
    /// level buttons that scrolls under the finger. A tap on a level button plays that slot (a won level or
    /// the next level of the block); a drag scrolls the strip and coasts a little after the release.
    /// The strips have no EventSystem in this project: the screen reads the pointer devices directly.
    /// </summary>
    public class LevelSelectScreen : MonoBehaviour
    {
        /// <summary>One block strip: the tap area, its darkening plate and the scrolling level icons.</summary>
        [System.Serializable]
        public class BlockStrip
        {
            [Tooltip("Whole strip rect: a pointer press anywhere inside counts, and the strip's rect clips the scrolling icons.")]
            public RectTransform rect;

            [Tooltip("Background picture of the block, mapped by UV so it is not stretched and can drift.")]
            public RawImage background;

            [Tooltip("Darkening plate over the background: its alpha changes while the strip is held.")]
            public Image shade;

            [Tooltip("Viewport of the scrolling list: stretched over the strip and masked, so the icons are clipped at its edges.")]
            public RectTransform viewport;

            [Tooltip("Scrolling container under the viewport, anchored to its top: it carries every level icon and moves up and down.")]
            public RectTransform content;

            [Tooltip("Level icons from level 1 at the top to the last level of the block at the bottom.")]
            public Image[] icons = new Image[0];

            [Tooltip("Overlay shown over a block that is closed in GameConfig.campaign: a semi-transparent vertical COMING SOON label.")]
            public GameObject comingSoon;
        }

        [Header("Wiring")]
        [Tooltip("Game parameters asset: the launch reset option is read from it.")]
        public GameConfig config;

        [Tooltip("Block strips left to right: block 1 to block 4.")]
        public BlockStrip[] strips = new BlockStrip[0];

        [Header("Look")]
        [Tooltip("Darkening colour of a strip at rest.")]
        public Color shadeColor = new Color(0f, 0f, 0f, 0.45f);

        [Tooltip("Darkening colour of a strip while the pointer is held on it.")]
        public Color shadePressedColor = new Color(0f, 0f, 0f, 0.25f);

        [Tooltip("Colour of an icon whose level has been won.")]
        public Color passedColor = Color.white;

        [Tooltip("Colour of an icon whose level has not been won yet: the same icon, 25% darker (0.75 grey). Not as dark as the level number of such an icon.")]
        public Color dimmedColor = new Color(0.75f, 0.75f, 0.75f, 1f);

        [Header("Layout")]
        [Tooltip("How many whole level rows fill the strip height. The icons are spread evenly, so the list always rests on whole rows at any screen shape: the row after the screen starts exactly at the bottom edge.")]
        [Min(1)]
        public int visibleRows = 10;

        [Tooltip("Smallest gap allowed above the first row, between rows and below the last row, canvas units. When the strip is too short for that gap, one row fewer is shown.")]
        [Min(0f)]
        public float minRowGap = 32f;

        [Header("Level numbers")]
        [Tooltip("Digit sprites 0..9: the level number on an icon is made of these. Positions, sizes and sprites of the pressed picture, the digits and the stars come from the icon itself (the LevelButton prefab), not from this component.")]
        public Sprite[] digitSprites = new Sprite[0];

        [Tooltip("Seconds the pressed picture takes to fade in while the icon is held and to fade out after the release.")]
        [Min(0f)]
        public float pressedFadeSeconds = 0.05f;

        [Header("Scrolling")]
        [Tooltip("How far the finger must travel before a press on a strip turns into a scroll, canvas units. Less = the list follows the finger almost at once.")]
        [Min(0f)]
        public float scrollDragThreshold = 24f;

        [Tooltip("Speed the scroll loses per second after the finger lets go, canvas units per second squared. 0 = the scroll stops the moment the finger lifts.")]
        [Min(0f)]
        public float scrollFriction = 2400f;

        [Tooltip("Fastest scroll speed a finger flick can launch, canvas units per second. 0 = no limit.")]
        [Min(0f)]
        public float maxScrollSpeed = 6000f;

        [Tooltip("Colour of the level number on a level not won yet. Won levels draw the number white.")]
        public Color dimmedDigitColor = new Color(0.5f, 0.5f, 0.5f, 1f);

        [Header("Intro")]
        [Tooltip("Drop the level icons in from above the top edge when the screen opens.")]
        public bool playIntro = true;

        [Tooltip("Total time the intro takes: from the first icon starting to fall to the last one settling, seconds.")]
        [Min(0.1f)]
        public float introDuration = 2f;

        [Tooltip("Time one icon takes to fall from above the screen into its slot, seconds.")]
        [Min(0.05f)]
        public float introFallTime = 0.7f;

        [Tooltip("Time of the small sink and rise after an icon lands, seconds. 0 = no bounce.")]
        [Min(0f)]
        public float introBounceTime = 0.12f;

        [Tooltip("How far an icon sinks below its slot on landing, canvas units.")]
        [Min(0f)]
        public float introBounce = 14f;

        [Tooltip("Start delay of each next block column, so the four columns fall in a quick wave, seconds.")]
        [Min(0f)]
        public float introBlockDelay = 0.1f;

        [Tooltip("Extra distance above the top edge where the icons start, canvas units.")]
        [Min(0f)]
        public float introTopMargin = 80f;

        [Header("Block backgrounds")]
        [Tooltip("Size of the background picture: 1 = the whole picture fills the strip height, " +
                 "2 = zoomed in twice, 0.5 = zoomed out to half (with room around the picture).")]
        [Min(0.05f)]
        public float backgroundScale = 1f;

        [Tooltip("How fast a block background mapping drifts, texture repeats per second. Zero = still picture.")]
        [Min(0f)]
        public float backgroundSpeed = 0.0085f;

        [Tooltip("Every block picks its own random drift direction each time the screen opens. Off = all blocks drift the direction below.")]
        public bool backgroundRandomDirection = true;

        [Tooltip("Drift direction when random direction is off. x right, y up in texture space.")]
        public Vector2 backgroundDirection = new Vector2(1f, 0.5f);

        [Header("Scenes")]
        [Tooltip("Scene loaded with the picked slot.")]
        public string mainScene = Campaign.MainScene;

        [Tooltip("Scene the back button or Escape returns to.")]
        public string titleScene = Campaign.TitleScene;

        int pressedBlock = -1;
        int pressedIcon = -1;

        // Scroll state per strip and the press that may turn into a scroll.
        float[] scrollOffset = new float[0];
        float[] scrollVelocity = new float[0];
        int dragBlock = -1;
        bool dragging;
        Vector2 dragStartLocal;
        float dragStartOffset;

        // Recent scroll positions of the held strip: the launch speed is measured over this window,
        // so one still frame before the lift does not kill the inertia and one jump does not blow it up.
        const int DragSamples = 8;
        const float VelocityWindow = 0.1f;
        float[] dragSampleOffset = new float[DragSamples];
        float[] dragSampleTime = new float[DragSamples];
        int dragSampleCount;
        int dragSampleNext;
        float dragClock;

        Vector2[] backgroundTravel = new Vector2[0];
        Vector2[] backgroundVelocity = new Vector2[0];

        // Parts of the LevelButton prefab found by name under every icon: the pressed picture, the two
        // digits of the level number and the three stars of the rating row.
        Image[][] pressOverlays = new Image[0][];
        Image[][] iconDigits = new Image[0][];
        Image[][] starRows = new Image[0][];

        // Digit layout read once from the prefab children, so tuning the prefab moves the runtime layout too.
        // The stars keep their prefab positions as they are: the code only switches them on and off.
        float digitGap;
        float digitCenterX;
        float[] digitHeights = new float[2];

        // Per icon: where it rests, how high above the screen it starts and when its fall begins.
        Vector2[][] restPositions = new Vector2[0][];
        float[][] startOffsets = new float[0][];
        float[][] startDelays = new float[0][];
        int[] visibleCount = new int[0];
        float introRowDelay;
        float introEnd;
        float introElapsed;
        bool introRunning;
        bool introReady;
        bool layoutApplied;

        void Awake()
        {
            var cfg = GameConfig.Resolve(config);
            if (Application.isPlaying) ProgressStore.PrepareLaunch(cfg.rating.resetProgressOnLaunch);

            CaptureRestPositions();
            BindIconParts();
            InitBackgroundDrift();
        }

        void OnEnable()
        {
            // Fresh scene: no press is held, every strip is back at the top, every icon shows its own passed look.
            pressedBlock = -1;
            pressedIcon = -1;
            ResetScroll();
            ApplyVisuals();

            PrepareIntro();
        }

        void Update()
        {
            StepBackgrounds(Application.isPlaying ? Time.unscaledDeltaTime : 0f);

            if (!Application.isPlaying) return;

            if (BackPressed())
            {
                Back();
                return;
            }

            StepPressedFade();

            EnsureLayout();

            if (introRunning)
            {
                StepIntro();
                return;
            }

            StepScroll();

            ReadPointer(out bool downNow, out bool pointerHeld, out bool releasedNow, out Vector2 screen);

            bool changed = false;

            if (downNow) BeginPress(screen);
            if (downNow) changed = true;

            if (dragBlock >= 0)
            {
                if (pointerHeld && !releasedNow)
                {
                    if (StepDrag(screen)) changed = true;
                }
                else
                {
                    // The last frame of a drag still carries the move the finger made on its way up.
                    if (dragging) StepDrag(screen);
                    EndPress(screen, releasedNow);
                    changed = true;
                }
            }
            else if (releasedNow && (pressedBlock >= 0 || pressedIcon >= 0))
            {
                pressedBlock = -1;
                pressedIcon = -1;
                changed = true;
            }

            if (changed) ApplyVisuals();
        }

        // ------------------------------------------------------------------ layout

        /// <summary>
        /// Spreads the level icons once the viewport has its real height: the same gap sits above the
        /// first row, between rows and below the last row, so a whole number of rows fills the strip.
        /// Then the list at rest shows whole icons only on any screen shape (the row below the screen
        /// starts exactly at the bottom edge, and at the end of the scroll the row above ends at the
        /// top edge) and one row always scrolls by the same step.
        /// </summary>
        void EnsureLayout()
        {
            if (layoutApplied) return;

            int count = strips != null ? strips.Length : 0;
            if (count == 0)
            {
                layoutApplied = true;
                return;
            }

            Canvas.ForceUpdateCanvases();

            // Wait for the canvas to get its real size before laying anything out.
            RectTransform view = null;
            for (int b = 0; b < count && view == null; b++)
            {
                var strip = strips[b];
                if (strip != null) view = strip.viewport != null ? strip.viewport : strip.rect;
            }

            if (view != null && view.rect.height <= 1f) return;

            for (int b = 0; b < count; b++) LayoutStrip(b);

            layoutApplied = true;
            CaptureRestPositions();
        }

        /// <summary>Lays the icons of one strip out from the top of its content with equal gaps.</summary>
        void LayoutStrip(int block)
        {
            var strip = strips[block];
            if (strip == null || strip.content == null) return;

            var icons = strip.icons;
            int count = icons != null ? icons.Length : 0;
            if (count == 0) return;

            RectTransform view = strip.viewport != null ? strip.viewport : strip.rect;
            if (view == null) return;

            float height = view.rect.height;
            if (height <= 1f) return;

            float iconHeight = IconHeight(icons);
            if (iconHeight <= 0f) return;

            // As many whole rows as the strip holds while the gaps stay at least minRowGap.
            int rows = Mathf.Clamp(visibleRows, 1, count);
            float gapMin = Mathf.Max(0f, minRowGap);
            while (rows > 1 && (height - rows * iconHeight) / (rows + 1) < gapMin) rows--;

            float gap = Mathf.Max(0f, (height - rows * iconHeight) / (rows + 1));
            float step = iconHeight + gap;

            for (int i = 0; i < count; i++)
            {
                if (icons[i] == null) continue;

                var position = icons[i].rectTransform.anchoredPosition;
                position.y = -(gap + iconHeight * 0.5f + step * i);
                icons[i].rectTransform.anchoredPosition = position;
            }

            var size = strip.content.sizeDelta;
            size.y = gap + step * count;
            strip.content.sizeDelta = size;
        }

        static float IconHeight(Image[] icons)
        {
            for (int i = 0; i < icons.Length; i++)
            {
                if (icons[i] == null) continue;

                float height = Mathf.Abs(icons[i].rectTransform.rect.height);
                if (height > 0.01f) return height;

                height = Mathf.Abs(icons[i].rectTransform.sizeDelta.y);
                if (height > 0.01f) return height;
            }

            return 0f;
        }

        // ------------------------------------------------------------------ scroll

        /// <summary>Puts every strip back at the top of its list and stops every scroll.</summary>
        void ResetScroll()
        {
            int count = strips != null ? strips.Length : 0;

            scrollOffset = new float[count];
            scrollVelocity = new float[count];

            dragBlock = -1;
            dragging = false;
            dragSampleCount = 0;
            dragSampleNext = 0;
            dragClock = 0f;

            for (int b = 0; b < count; b++) ApplyScroll(b);
        }

        /// <summary>Farthest the list of a strip can scroll: its content height over the viewport height.</summary>
        float MaxScroll(int block)
        {
            if (strips == null || block < 0 || block >= strips.Length) return 0f;

            var strip = strips[block];
            if (strip == null || strip.content == null) return 0f;

            RectTransform view = strip.viewport != null ? strip.viewport : strip.rect;
            if (view == null) return 0f;

            return Mathf.Max(0f, strip.content.rect.height - view.rect.height);
        }

        /// <summary>Writes the scroll offset of a strip into its content, clamped to the list ends.</summary>
        void ApplyScroll(int block)
        {
            if (strips == null || block < 0 || block >= strips.Length) return;

            var strip = strips[block];
            if (strip == null || strip.content == null) return;

            float max = MaxScroll(block);
            float offset = Mathf.Clamp(scrollOffset[block], 0f, max);
            scrollOffset[block] = offset;

            var position = strip.content.anchoredPosition;
            if (Mathf.Approximately(position.y, offset)) return;

            strip.content.anchoredPosition = new Vector2(position.x, offset);
        }

        /// <summary>Coasting after a flick: the scroll keeps its speed and slows down by the friction.</summary>
        void StepScroll()
        {
            if (strips == null || scrollVelocity.Length != strips.Length) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            float friction = Mathf.Max(0f, scrollFriction);

            for (int b = 0; b < strips.Length; b++)
            {
                if (b == dragBlock) continue;

                float velocity = scrollVelocity[b];
                if (Mathf.Abs(velocity) < 0.01f) continue;

                float max = MaxScroll(b);
                float offset = scrollOffset[b] + velocity * dt;

                if (offset <= 0f)
                {
                    offset = 0f;
                    velocity = 0f;
                }
                else if (offset >= max)
                {
                    offset = max;
                    velocity = 0f;
                }
                else
                {
                    velocity = Mathf.MoveTowards(velocity, 0f, friction * dt);
                }

                scrollOffset[b] = offset;
                scrollVelocity[b] = velocity;
                ApplyScroll(b);
            }
        }

        void BeginPress(Vector2 screen)
        {
            dragBlock = -1;
            dragging = false;
            dragSampleCount = 0;
            dragSampleNext = 0;
            dragClock = 0f;

            int block = BlockAt(screen);
            if (block < 0)
            {
                pressedBlock = -1;
                pressedIcon = -1;
                return;
            }

            var strip = strips[block];
            if (scrollVelocity.Length == strips.Length) scrollVelocity[block] = 0f;

            dragBlock = block;
            dragStartLocal = ToLocalPoint(strip.rect, screen);
            dragStartOffset = scrollOffset.Length == strips.Length ? scrollOffset[block] : 0f;

            pressedBlock = block;
            pressedIcon = ClickableIconAt(block, screen);
        }

        /// <summary>Moves the list of the held strip once the finger has travelled past the drag threshold.</summary>
        bool StepDrag(Vector2 screen)
        {
            if (dragBlock < 0 || strips == null || dragBlock >= strips.Length) return false;

            var strip = strips[dragBlock];
            if (strip == null || strip.rect == null) return false;

            float delta = ToLocalPoint(strip.rect, screen).y - dragStartLocal.y;

            if (!dragging)
            {
                if (Mathf.Abs(delta) < Mathf.Max(0f, scrollDragThreshold)) return false;

                // The hold has become a scroll: the strip and the icon stop reading as pressed.
                dragging = true;

                bool changed = pressedBlock >= 0 || pressedIcon >= 0;
                pressedBlock = -1;
                pressedIcon = -1;
                return changed;
            }

            float max = MaxScroll(dragBlock);

            // The list follows the finger: dragging up moves the content up and shows the lower levels.
            float target = Mathf.Clamp(dragStartOffset + delta, 0f, max);
            float dt = Time.unscaledDeltaTime;

            scrollOffset[dragBlock] = target;
            ApplyScroll(dragBlock);
            AddDragSample(target, dt);
            return false;
        }

        void AddDragSample(float offset, float dt)
        {
            dragClock += Mathf.Max(0f, dt);

            dragSampleOffset[dragSampleNext] = offset;
            dragSampleTime[dragSampleNext] = dragClock;
            dragSampleNext = (dragSampleNext + 1) % DragSamples;
            if (dragSampleCount < DragSamples) dragSampleCount++;
        }

        /// <summary>Scroll speed across the last <see cref="VelocityWindow"/> seconds of the drag, canvas units per second.</summary>
        float DragVelocityNow()
        {
            if (dragSampleCount < 2) return 0f;

            int newest = (dragSampleNext - 1 + DragSamples) % DragSamples;
            float newestTime = dragSampleTime[newest];
            float cutoff = newestTime - VelocityWindow;
            int oldest = newest;

            for (int i = 1; i < dragSampleCount; i++)
            {
                int index = (newest - i + DragSamples * 2) % DragSamples;
                if (dragSampleTime[index] < cutoff) break;
                oldest = index;
            }

            float span = newestTime - dragSampleTime[oldest];
            if (span < 0.0001f) return 0f;

            return (dragSampleOffset[newest] - dragSampleOffset[oldest]) / span;
        }

        /// <summary>
        /// Finger lifted: a drag launches the coast, a hold without movement is a tap on the pressed level.
        /// Only a level icon starts a level; the empty part of a strip starts nothing.
        /// </summary>
        void EndPress(Vector2 screen, bool released)
        {
            int block = dragBlock;
            bool wasDragging = dragging;
            int pressBlock = pressedBlock;
            int icon = pressedIcon;

            dragBlock = -1;
            dragging = false;
            pressedBlock = -1;
            pressedIcon = -1;

            if (block < 0 || block >= strips.Length)
            {
                dragSampleCount = 0;
                return;
            }

            if (wasDragging)
            {
                if (released && scrollVelocity.Length == strips.Length)
                {
                    float speed = Mathf.Max(0f, maxScrollSpeed);
                    float launch = DragVelocityNow();
                    scrollVelocity[block] = speed > 0f ? Mathf.Clamp(launch, -speed, speed) : launch;
                }
            }
            else if (released && pressBlock == block && icon >= 0 && IsClickable(block, icon) && Contains(strips[block].rect, screen))
            {
                Choose(block, icon);
            }

            dragSampleCount = 0;
        }

        static Vector2 ToLocalPoint(RectTransform rect, Vector2 screen)
        {
            var canvas = rect.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;

            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, camera, out local);
            return local;
        }

        // ------------------------------------------------------------------ intro

        /// <summary>Gives every block its own drift vector: same speed, a random direction when asked.</summary>
        void InitBackgroundDrift()
        {
            int count = strips.Length;
            backgroundTravel = new Vector2[count];
            backgroundVelocity = new Vector2[count];

            Vector2 fallback = backgroundDirection.sqrMagnitude > 0.000001f
                ? backgroundDirection.normalized
                : Vector2.right;

            float speed = Mathf.Max(0f, backgroundSpeed);

            for (int b = 0; b < count; b++)
            {
                Vector2 direction = fallback;

                if (backgroundRandomDirection && Application.isPlaying)
                {
                    float angle = Random.Range(0f, Mathf.PI * 2f);
                    direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                }

                backgroundVelocity[b] = direction * speed;
            }
        }

        /// <summary>
        /// Maps each block background by UV: the whole picture fills the strip height and is cropped by
        /// width (aspect kept, the picture is never stretched), each block sliding in its own direction.
        /// </summary>
        void StepBackgrounds(float dt)
        {
            if (backgroundTravel.Length != strips.Length || backgroundVelocity.Length != strips.Length)
                InitBackgroundDrift();

            float scale = Mathf.Max(0.05f, backgroundScale);

            for (int b = 0; b < strips.Length; b++)
            {
                var strip = strips[b];
                if (strip == null) continue;

                backgroundTravel[b] += backgroundVelocity[b] * dt;

                if (strip.background == null || strip.rect == null) continue;

                var area = strip.rect.rect;
                if (area.width <= 0.001f || area.height <= 0.001f) continue;

                // Strip aspect: how wide the visible horizontal slice of the square texture is.
                float slice = area.width / area.height;
                float uvHeight = 1f / scale;
                float uvWidth = Mathf.Min(1f, slice / scale);

                // Centre the crop horizontally, then slide the mapping.
                float x = Mathf.Repeat(0.5f - uvWidth * 0.5f - backgroundTravel[b].x, 1f);
                float y = Mathf.Repeat(-backgroundTravel[b].y, 1f);

                // Write only when the mapping changes: in edit mode an unconditional write keeps
                // the scene marked dirty every frame.
                var mapping = new Rect(x, y, uvWidth, uvHeight);
                if (strip.background.uvRect != mapping) strip.background.uvRect = mapping;
            }
        }

        /// <summary>
        /// Finds the parts of every level button by name: the pressed picture, the two digits and the
        /// three stars. The buttons come from the LevelButton prefab, so they already carry all of
        /// them; the code only switches them on and off and changes the digits.
        /// </summary>
        void BindIconParts()
        {
            pressOverlays = new Image[strips.Length][];
            iconDigits = new Image[strips.Length][];
            starRows = new Image[strips.Length][];

            Transform template = null;

            for (int b = 0; b < strips.Length; b++)
            {
                var strip = strips[b];
                var icons = strip != null ? strip.icons : null;
                int count = icons != null ? icons.Length : 0;
                pressOverlays[b] = new Image[count];
                iconDigits[b] = new Image[count * 2];
                starRows[b] = new Image[count * LevelRating.MaxStars];

                for (int i = 0; i < count; i++)
                {
                    var icon = icons[i];
                    if (icon == null) continue;

                    var root = icon.transform;
                    pressOverlays[b][i] = FindPart(root, "Pressed");
                    iconDigits[b][i * 2] = FindPart(root, "DigitTens");
                    iconDigits[b][i * 2 + 1] = FindPart(root, "DigitOnes");

                    // The pressed picture stays on, fully transparent: the fade moves its alpha.
                    var overlay = pressOverlays[b][i];
                    if (overlay != null)
                    {
                        var tint = overlay.color;
                        tint.a = 0f;
                        overlay.color = tint;
                        if (!overlay.gameObject.activeSelf) overlay.gameObject.SetActive(true);
                    }

                    for (int k = 0; k < LevelRating.MaxStars; k++)
                        starRows[b][i * LevelRating.MaxStars + k] = FindPart(root, "Star_" + (k + 1));

                    if (template == null && iconDigits[b][i * 2] != null && iconDigits[b][i * 2 + 1] != null)
                        template = root;
                }
            }

            MeasureParts(template);
        }

        static Image FindPart(Transform icon, string partName)
        {
            var part = icon.Find(partName);
            return part != null ? part.GetComponent<Image>() : null;
        }

        /// <summary>
        /// Reads the authored layout of the digits off one button: digit heights, the gap between the
        /// two digits and where the middle of the digit pair sits. Runtime placement only centers the
        /// shown digits around that point, so any move made in the prefab carries over to the game.
        /// The stars need no measuring: they stay exactly where the prefab puts them.
        /// </summary>
        void MeasureParts(Transform template)
        {
            digitGap = 0f;
            digitCenterX = 0f;
            digitHeights[0] = 0f;
            digitHeights[1] = 0f;

            if (template == null) return;

            var tens = FindPart(template, "DigitTens");
            var ones = FindPart(template, "DigitOnes");
            if (tens == null || ones == null) return;

            digitHeights[0] = tens.rectTransform.sizeDelta.y;
            digitHeights[1] = ones.rectTransform.sizeDelta.y;

            float widthTens = DigitWidth(tens.sprite, digitHeights[0]);
            float widthOnes = DigitWidth(ones.sprite, digitHeights[1]);
            float tx = tens.rectTransform.anchoredPosition.x;
            float ox = ones.rectTransform.anchoredPosition.x;

            float pairLeft = Mathf.Min(tx - widthTens * 0.5f, ox - widthOnes * 0.5f);
            float pairRight = Mathf.Max(tx + widthTens * 0.5f, ox + widthOnes * 0.5f);

            digitCenterX = (pairLeft + pairRight) * 0.5f;
            digitGap = Mathf.Max(0f, pairRight - pairLeft - widthTens - widthOnes);
        }

        /// <summary>
        /// Fades the pressed picture of the held icon in and the rest out through its alpha: quick,
        /// but not instant. The icon under the pointer keeps its own look, the pressed picture is laid
        /// over it. Runs on unscaled time so the fade keeps working while the game is paused.
        /// </summary>
        void StepPressedFade()
        {
            if (pressOverlays == null) return;

            float step = pressedFadeSeconds > 0f ? Time.unscaledDeltaTime / pressedFadeSeconds : 1f;

            for (int b = 0; b < pressOverlays.Length; b++)
            {
                var row = pressOverlays[b];
                if (row == null) continue;

                for (int i = 0; i < row.Length; i++)
                {
                    var overlay = row[i];
                    if (overlay == null) continue;

                    // Only a clickable level reacts to the hold: a locked one has no pressed state.
                    bool held = pressedIcon >= 0 && b == pressedBlock && i == pressedIcon
                        && IsClickable(b, i);
                    float target = held ? 1f : 0f;

                    var tint = overlay.color;
                    if (Mathf.Approximately(tint.a, target)) continue;

                    tint.a = Mathf.MoveTowards(tint.a, target, step);
                    overlay.color = tint;
                }
            }
        }

        /// <summary>Digit sprite for a value 0..9 from the configured list, null when it is missing.</summary>
        Sprite DigitSprite(int digit)
        {
            if (digitSprites == null || digit < 0 || digit >= digitSprites.Length) return null;
            return digitSprites[digit];
        }

        /// <summary>Width of a digit sprite at the given height, aspect kept.</summary>
        static float DigitWidth(Sprite sprite, float height)
        {
            height = Mathf.Max(1f, height);
            if (sprite == null || sprite.rect.height <= 0f) return height;
            return height * sprite.rect.width / sprite.rect.height;
        }

        /// <summary>
        /// Shows the level number on one icon: 1..9 as one digit, 10 as two digits side by side,
        /// centered on the digit pair of the prefab. Heights, gap, vertical position and the center
        /// come from the prefab children; only the horizontal centering is laid out here. A won level
        /// draws the number white, a level not won yet draws it in the dimmed colour.
        /// </summary>
        void ShowNumber(int block, int iconIndex, int number, bool won)
        {
            bool visible = true;
            Color tint = won ? Color.white : dimmedDigitColor;
            if (iconDigits == null || block < 0 || block >= iconDigits.Length) return;

            var row = iconDigits[block];
            if (row == null) return;

            int start = iconIndex * 2;
            if (start + 1 >= row.Length) return;

            var tens = row[start];
            var ones = row[start + 1];
            if (tens == null || ones == null) return;

            int value = Mathf.Max(0, number);
            var tensSprite = visible && value >= 10 ? DigitSprite(value / 10) : null;
            var onesSprite = visible ? DigitSprite(value % 10) : null;

            float wTens = DigitWidth(tensSprite, digitHeights[0]);
            float wOnes = DigitWidth(onesSprite, digitHeights[1]);
            bool both = tensSprite != null && onesSprite != null;
            float gap = both ? digitGap : 0f;
            float total = (tensSprite != null ? wTens : 0f) + gap + (onesSprite != null ? wOnes : 0f);
            float x = digitCenterX - total * 0.5f;

            if (tensSprite != null)
            {
                PlaceDigit(tens, tensSprite, digitHeights[0], x + wTens * 0.5f, wTens, tint);
                x += wTens + gap;
            }
            else HideDigit(tens);

            if (onesSprite != null) PlaceDigit(ones, onesSprite, digitHeights[1], x + wOnes * 0.5f, wOnes, tint);
            else HideDigit(ones);
        }

        static void PlaceDigit(Image digit, Sprite sprite, float height, float centerX, float width, Color tint)
        {
            if (!digit.gameObject.activeSelf) digit.gameObject.SetActive(true);
            if (digit.sprite != sprite) digit.sprite = sprite;
            if (digit.color != tint) digit.color = tint;

            var rect = digit.rectTransform;
            rect.sizeDelta = new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, height));
            rect.anchoredPosition = new Vector2(centerX, rect.anchoredPosition.y);
        }

        static void HideDigit(Image digit)
        {
            if (digit.gameObject.activeSelf) digit.gameObject.SetActive(false);
        }

        /// <summary>
        /// Shows the star row of one icon: only the earned stars, no empty frames. The stars stay
        /// exactly where the prefab puts them — no centering, no size or position changes — the code
        /// only switches Star_1..Star_N on. Zero hides the whole row (level not won yet).
        /// </summary>
        void ShowStars(int block, int iconIndex, int earned)
        {
            if (starRows == null || block < 0 || block >= starRows.Length) return;

            var row = starRows[block];
            if (row == null) return;

            int start = iconIndex * LevelRating.MaxStars;
            int count = Mathf.Clamp(earned, 0, LevelRating.MaxStars);

            for (int k = 0; k < LevelRating.MaxStars; k++)
            {
                if (start + k >= row.Length) return;

                var star = row[start + k];
                if (star == null) continue;

                bool show = k < count;
                if (star.gameObject.activeSelf != show) star.gameObject.SetActive(show);
            }
        }

        /// <summary>Remembers where every icon sits so the drop animation always returns to it.</summary>
        void CaptureRestPositions()
        {
            restPositions = new Vector2[strips.Length][];

            for (int b = 0; b < strips.Length; b++)
            {
                var icons = strips[b] != null ? strips[b].icons : null;
                int count = icons != null ? icons.Length : 0;
                restPositions[b] = new Vector2[count];

                for (int i = 0; i < count; i++)
                {
                    if (icons[i] != null) restPositions[b][i] = icons[i].rectTransform.anchoredPosition;
                }
            }
        }

        /// <summary>Arms the drop intro: every icon starts above the screen and falls into its slot.</summary>
        void PrepareIntro()
        {
            introRunning = Application.isPlaying && playIntro && strips.Length > 0;
            introElapsed = 0f;
            introReady = false;

            RestorePositions();
        }

        /// <summary>
        /// One frame of the drop: the rows start one after another from the top, the columns follow in a
        /// short wave, every icon accelerates down from above the screen and sinks a little on landing.
        /// The last icon settles exactly at introDuration.
        /// </summary>
        void StepIntro()
        {
            if (!introReady)
            {
                Canvas.ForceUpdateCanvases();
                if (!MeasureIntro()) return;
                introReady = true;

                // First frame of the intro: everything hangs above the screen before the first move.
                ApplyIntroPositions(0f);
            }

            introElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            ApplyIntroPositions(introElapsed);

            if (introElapsed < introEnd) return;

            introRunning = false;
            RestorePositions();
            ApplyVisuals();
        }

        /// <summary>
        /// Shelf heights and delays from the current layout, for the icons visible at the top of the scroll.
        /// False while the canvas has no size yet.
        /// </summary>
        bool MeasureIntro()
        {
            startOffsets = new float[strips.Length][];
            startDelays = new float[strips.Length][];
            visibleCount = new int[strips.Length];

            int maxRows = 1;

            for (int b = 0; b < strips.Length; b++)
            {
                var strip = strips[b];
                if (strip == null || strip.rect == null) return false;

                RectTransform view = strip.viewport != null ? strip.viewport : strip.rect;
                float height = view.rect.height;
                if (height <= 1f) return false;

                var icons = strip.icons;
                int count = icons != null ? icons.Length : 0;
                startOffsets[b] = new float[count];
                startDelays[b] = new float[count];
                visibleCount[b] = 0;

                for (int i = 0; i < count; i++)
                {
                    var icon = icons[i];
                    if (icon == null) continue;

                    // The content is anchored to the top of the viewport, so the rest position states
                    // how far down the list the icon sits: the drop starts above the viewport's top edge.
                    var rect = icon.rectTransform;
                    float restY = restPositions[b][i].y;
                    startOffsets[b][i] = -restY + Mathf.Abs(rect.rect.height) * 0.5f + introTopMargin;

                    // Only the icons on screen at the top of the scroll drop in; the rest wait below the mask.
                    if (-restY <= height) visibleCount[b]++;
                }

                if (visibleCount[b] > maxRows) maxRows = visibleCount[b];
            }

            float rows = Mathf.Max(0, maxRows - 1);
            float span = introDuration - introFallTime - introBounceTime - (Campaign.Blocks - 1) * introBlockDelay;
            introRowDelay = rows > 0f ? Mathf.Max(0f, span / rows) : 0f;
            introEnd = (Campaign.Blocks - 1) * introBlockDelay + rows * introRowDelay + introFallTime + introBounceTime;

            for (int b = 0; b < strips.Length; b++)
            {
                for (int i = 0; i < startDelays[b].Length; i++)
                    startDelays[b][i] = b * introBlockDelay + i * introRowDelay;
            }

            return true;
        }

        void ApplyIntroPositions(float elapsed)
        {
            float bounceTime = introBounce > 0f ? introBounceTime : 0f;

            for (int b = 0; b < restPositions.Length; b++)
            {
                var icons = strips[b] != null ? strips[b].icons : null;
                if (icons == null) continue;

                int visible = visibleCount != null && b < visibleCount.Length ? visibleCount[b] : icons.Length;

                for (int i = 0; i < icons.Length; i++)
                {
                    var icon = icons[i];
                    if (icon == null) continue;

                    // Icons below the first screen wait in place behind the mask during the intro.
                    if (i >= visible) continue;

                    float start = startOffsets[b][i];
                    float t = elapsed - startDelays[b][i];
                    float offset;

                    if (t <= 0f)
                    {
                        offset = start;
                    }
                    else if (t < introFallTime)
                    {
                        // Gravity: slow off the top edge, fast into the slot.
                        float k = t / introFallTime;
                        offset = start * (1f - k * k);
                    }
                    else if (t < introFallTime + bounceTime)
                    {
                        // Small sink under the slot and back up.
                        float k = (t - introFallTime) / bounceTime;
                        offset = -introBounce * Mathf.Sin(Mathf.PI * k) * (1f - k);
                    }
                    else
                    {
                        offset = 0f;
                    }

                    icon.rectTransform.anchoredPosition = restPositions[b][i] + new Vector2(0f, offset);
                }
            }
        }

        void RestorePositions()
        {
            for (int b = 0; b < strips.Length; b++)
            {
                var icons = strips[b] != null ? strips[b].icons : null;
                if (icons == null || b >= restPositions.Length) continue;

                for (int i = 0; i < icons.Length && i < restPositions[b].Length; i++)
                {
                    if (icons[i] != null) icons[i].rectTransform.anchoredPosition = restPositions[b][i];
                }
            }
        }

        /// <summary>Starts the slot of a tapped level button.</summary>
        void Choose(int block, int iconIndex)
        {
            if (block < 0 || block >= strips.Length) return;
            if (iconIndex < 0 || iconIndex >= Campaign.LevelsPerBlock) return;

            int slot = block * Campaign.LevelsPerBlock + iconIndex;

            LevelFlow.Select(slot);
            SceneManager.LoadScene(mainScene);
        }

        /// <summary>Back to the title screen: Escape on the keyboard, the system back button on Android.</summary>
        public void Back()
        {
            SceneManager.LoadScene(titleScene);
        }

        static bool BackPressed()
        {
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
        }

        /// <summary>Writes the passed look of every icon and the held look of the pressed strip and icon.</summary>
        void ApplyVisuals()
        {
            for (int b = 0; b < strips.Length; b++)
            {
                var strip = strips[b];
                if (strip == null) continue;

                bool held = b == pressedBlock;
                if (strip.shade != null) strip.shade.color = held ? shadePressedColor : shadeColor;

                bool open = IsBlockOpen(b);
                if (strip.comingSoon != null && strip.comingSoon.activeSelf == open)
                    strip.comingSoon.SetActive(!open);

                var icons = strip.icons;
                if (icons == null) continue;

                for (int i = 0; i < icons.Length; i++)
                {
                    var icon = icons[i];
                    if (icon == null) continue;

                    int slot = b * Campaign.LevelsPerBlock + i;
                    bool passed = open && ProgressStore.IsPassed(slot);
                    icon.color = passed ? passedColor : dimmedColor;

                    // Every icon shows its level number inside the block; not won yet reads darker.
                    // The stars come with a won level, and a locked block never shows them.
                    ShowNumber(b, i, i + 1, passed);
                    ShowStars(b, i, open ? ProgressStore.Stars(slot) : 0);
                }
            }
        }

        /// <summary>Strip under the screen point, -1 when none.</summary>
        int BlockAt(Vector2 screen)
        {
            for (int b = 0; b < strips.Length; b++)
            {
                if (strips[b] != null && Contains(strips[b].rect, screen)) return b;
            }

            return -1;
        }

        /// <summary>Index of the first level of the block that has not been won yet, -1 when the whole block is passed.</summary>
        int NextUnpassed(int block)
        {
            for (int i = 0; i < Campaign.LevelsPerBlock; i++)
            {
                if (!ProgressStore.IsPassed(block * Campaign.LevelsPerBlock + i)) return i;
            }

            return -1;
        }

        /// <summary>True when the block is open for playing in the current build.</summary>
        bool IsBlockOpen(int block)
        {
            var cfg = GameConfig.Resolve(config);
            return cfg == null || cfg.campaign.IsBlockOpen(block);
        }

        /// <summary>
        /// Level buttons that answer a tap: only the blocks open in the config count, and inside an open
        /// block every won level of the block plus the next level to play. With the beta option
        /// campaign.openAllLevelsInBlock every level of an open block answers a tap.
        /// </summary>
        bool IsClickable(int block, int iconIndex)
        {
            if (strips == null || block < 0 || block >= strips.Length) return false;

            var icons = strips[block] != null ? strips[block].icons : null;
            if (icons == null || iconIndex < 0 || iconIndex >= icons.Length) return false;

            if (!IsBlockOpen(block)) return false;

            var cfg = GameConfig.Resolve(config);
            if (cfg != null && cfg.campaign.openAllLevelsInBlock) return true;

            int slot = block * Campaign.LevelsPerBlock + iconIndex;
            if (ProgressStore.IsPassed(slot)) return true;

            return iconIndex == NextUnpassed(block);
        }

        /// <summary>Icon index of a clickable level under the screen point inside the strip, -1 when none.</summary>
        int ClickableIconAt(int block, Vector2 screen)
        {
            var icons = strips[block].icons;
            if (icons == null) return -1;

            for (int i = 0; i < icons.Length; i++)
            {
                if (icons[i] == null) continue;
                if (!IsClickable(block, i)) continue;
                if (Contains(icons[i].rectTransform, screen)) return i;
            }

            return -1;
        }

        /// <summary>True when the screen point is inside the rect drawn on the canvas.</summary>
        static bool Contains(RectTransform target, Vector2 screen)
        {
            if (target == null || !target.gameObject.activeInHierarchy) return false;

            var canvas = target.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;

            return RectTransformUtility.RectangleContainsScreenPoint(target, screen, camera);
        }

        /// <summary>
        /// Snapshot of the pointer this frame: pressed now, still held, released now, and where it is.
        /// Same devices the report and the paddle read.
        /// </summary>
        static void ReadPointer(out bool downNow, out bool pointerHeld, out bool releasedNow, out Vector2 screen)
        {
            downNow = false;
            pointerHeld = false;
            releasedNow = false;
            screen = Vector2.zero;

            var touch = Touchscreen.current;
            if (touch != null)
            {
                var press = touch.primaryTouch.press;
                if (press.isPressed || press.wasPressedThisFrame || press.wasReleasedThisFrame)
                {
                    downNow = press.wasPressedThisFrame;
                    pointerHeld = press.isPressed;
                    releasedNow = press.wasReleasedThisFrame;
                    screen = touch.primaryTouch.position.ReadValue();
                    return;
                }
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                var button = mouse.leftButton;
                downNow = button.wasPressedThisFrame;
                pointerHeld = button.isPressed;
                releasedNow = button.wasReleasedThisFrame;
                screen = mouse.position.ReadValue();
            }
        }
    }
}
