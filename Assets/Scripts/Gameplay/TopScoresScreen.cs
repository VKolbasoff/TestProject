using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstraBricks
{
    /// <summary>
    /// Statistics screen: the career score in the header and four block panels stacked in one
    /// scrolling list — each panel is exactly twenty level rows high and carries its own block
    /// background, and the whole list scrolls under the finger. A row shows the level number, three
    /// stars and the six-digit best score; a level not passed yet reads dimmed. Everything comes
    /// from ProgressStore when the screen opens; the header and the Home button stay in place over
    /// the scroll. The screen has no EventSystem in this project: it reads the pointer directly.
    /// </summary>
    public class TopScoresScreen : MonoBehaviour
    {
        /// <summary>One block panel of the scrolling list: its own background and the twenty level rows.</summary>
        [System.Serializable]
        public class Section
        {
            [Tooltip("Panel rect: a band of the scrolling content, as tall as its twenty level rows.")]
            public RectTransform rect;

            [Tooltip("Background picture of the block, mapped by UV to cover the panel without stretching.")]
            public RawImage background;

            [Tooltip("Level rows of the block, level 1 at the top to level 20 at the bottom.")]
            public TopScoreRow[] rows = new TopScoreRow[0];
        }

        [Header("Wiring")]
        [Tooltip("Game parameters asset: the launch reset option is read from it.")]
        public GameConfig config;

        [Tooltip("Home button: its click opens the block select screen.")]
        public PressButton homeButton;

        [Tooltip("Career score in the header: every finished level adds its final points here.")]
        public TMP_Text totalScore;

        [Tooltip("Header group holding the trophy and the career score: it stays in place over the scroll.")]
        public GameObject header;

        [Tooltip("Masked area over the whole screen: the scrolling list shows through it and it takes the scroll pointer.")]
        public RectTransform viewport;

        [Tooltip("Scrolling container under the viewport, anchored to its top: carries the four block panels and moves up and down.")]
        public RectTransform content;

        [Tooltip("Block panels top to bottom: block 1 to block 4.")]
        public Section[] sections = new Section[0];

        [Header("Visibility")]
        [Tooltip("Show the header, the level rows and the Home button. Off = only the block backgrounds are drawn.")]
        public bool showInfo = true;

        [Header("Scrolling")]
        [Tooltip("How far the finger must travel before a press turns into a scroll, canvas units.")]
        [Min(0f)]
        public float scrollDragThreshold = 24f;

        [Tooltip("Speed the scroll loses per second after the finger lets go, canvas units per second squared. 0 = stops at once.")]
        [Min(0f)]
        public float scrollFriction = 2400f;

        [Tooltip("Fastest scroll speed a finger flick can launch, canvas units per second. 0 = no limit.")]
        [Min(0f)]
        public float maxScrollSpeed = 6000f;

        [Header("Scenes")]
        [Tooltip("Scene the Home button opens.")]
        public string levelSelectScene = Campaign.LevelSelectScene;

        // Scroll state and the press that may turn into a scroll.
        float scrollOffset;
        float scrollVelocity;
        bool pressing;
        bool dragging;
        Vector2 dragStartLocal;
        float dragStartOffset;

        // Recent scroll positions: the launch speed is measured over this window, so one still frame
        // before the lift does not kill the inertia and one jump does not blow it up.
        const int DragSamples = 8;
        const float VelocityWindow = 0.1f;
        float[] dragSampleOffset = new float[DragSamples];
        float[] dragSampleTime = new float[DragSamples];
        int dragSampleCount;
        int dragSampleNext;
        float dragClock;

        void Awake()
        {
            var cfg = GameConfig.Resolve(config);

            // Entering this scene directly in Play must run the once-per-launch progress check,
            // the same way the title screen does.
            if (Application.isPlaying) ProgressStore.PrepareLaunch(cfg.rating.resetProgressOnLaunch);

            if (homeButton != null) homeButton.Clicked += OpenLevelSelect;
        }

        void OnEnable()
        {
            ResetScroll();
            ApplyInfo();
            ApplyBackgrounds();
        }

        void Start()
        {
            Fill();
            ApplyInfo();
            Canvas.ForceUpdateCanvases();
            ApplyBackgrounds();
        }

        void OnDestroy()
        {
            if (homeButton != null) homeButton.Clicked -= OpenLevelSelect;
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            StepScroll();

            ReadPointer(out bool downNow, out bool pointerHeld, out bool releasedNow, out Vector2 screen);

            if (downNow) BeginPress(screen);

            if (pressing)
            {
                if (pointerHeld && !releasedNow)
                {
                    StepDrag(screen);
                }
                else
                {
                    // The last frame of a drag still carries the move the finger made on its way up.
                    if (dragging) StepDrag(screen);
                    EndPress(releasedNow);
                }
            }
        }

        /// <summary>Home: back to the block select screen.</summary>
        public void OpenLevelSelect()
        {
            SceneManager.LoadScene(levelSelectScene);
        }

        /// <summary>Writes the saved progress into the header and the level rows of the screen.</summary>
        public void Fill()
        {
            var data = ProgressStore.Current;
            if (totalScore != null) totalScore.text = string.Format("{0:000000}", Mathf.Max(0, data.totalScore));

            if (sections == null) return;

            for (int b = 0; b < sections.Length; b++)
            {
                var section = sections[b];
                var rows = section != null ? section.rows : null;
                if (rows == null) continue;

                for (int i = 0; i < rows.Length; i++)
                {
                    if (rows[i] == null) continue;

                    int slot = Campaign.SlotOf(b, i + 1);
                    rows[i].Apply(ProgressStore.IsPassed(slot), ProgressStore.Stars(slot), ProgressStore.BestScore(slot));
                }
            }
        }

        /// <summary>
        /// Shows or hides every piece of information over the block backgrounds: the header, the Home
        /// button and the level rows. The panels keep their size, so the scroll range stays the same.
        /// </summary>
        public void ApplyInfo()
        {
            if (header != null && header.activeSelf != showInfo) header.SetActive(showInfo);
            if (homeButton != null && homeButton.gameObject.activeSelf != showInfo) homeButton.gameObject.SetActive(showInfo);

            if (sections == null) return;

            for (int b = 0; b < sections.Length; b++)
            {
                var section = sections[b];
                var rows = section != null ? section.rows : null;
                if (rows == null) continue;

                for (int i = 0; i < rows.Length; i++)
                {
                    if (rows[i] != null && rows[i].gameObject.activeSelf != showInfo) rows[i].gameObject.SetActive(showInfo);
                }
            }
        }

        // ------------------------------------------------------------------ backgrounds

        /// <summary>
        /// Maps every panel background by UV so the square picture keeps its proportions: it fills the
        /// panel width, and when the panel is taller than wide the picture tiles vertically down the
        /// panel, starting from its top edge (the panel grows with its level rows).
        /// </summary>
        void ApplyBackgrounds()
        {
            if (sections == null) return;

            for (int b = 0; b < sections.Length; b++)
            {
                var section = sections[b];
                if (section == null || section.background == null || section.rect == null) continue;

                var area = section.rect.rect;
                if (area.width <= 0.001f || area.height <= 0.001f) continue;

                float heightOverWidth = area.height / area.width;
                Rect mapping = heightOverWidth >= 1f
                    ? new Rect(0f, 1f - heightOverWidth, 1f, heightOverWidth)
                    : new Rect(0f, 0.5f - 0.5f * heightOverWidth, 1f, heightOverWidth);

                if (section.background.uvRect != mapping) section.background.uvRect = mapping;
            }
        }

        // ------------------------------------------------------------------ scroll

        /// <summary>Puts the list back at the top and stops the scroll.</summary>
        void ResetScroll()
        {
            scrollOffset = 0f;
            scrollVelocity = 0f;
            pressing = false;
            dragging = false;
            dragSampleCount = 0;
            dragSampleNext = 0;
            dragClock = 0f;

            ApplyScroll();
        }

        /// <summary>Farthest the list can scroll: its content height over the viewport height.</summary>
        float MaxScroll()
        {
            if (viewport == null || content == null) return 0f;
            return Mathf.Max(0f, content.rect.height - viewport.rect.height);
        }

        /// <summary>Writes the scroll offset into the content, clamped to the list ends.</summary>
        void ApplyScroll()
        {
            if (content == null) return;

            float max = MaxScroll();
            scrollOffset = Mathf.Clamp(scrollOffset, 0f, max);

            var position = content.anchoredPosition;
            if (Mathf.Approximately(position.y, scrollOffset)) return;

            content.anchoredPosition = new Vector2(position.x, scrollOffset);
        }

        /// <summary>Coasting after a flick: the scroll keeps its speed and slows down by the friction.</summary>
        void StepScroll()
        {
            if (dragging) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            float velocity = scrollVelocity;
            if (Mathf.Abs(velocity) < 0.01f) return;

            float friction = Mathf.Max(0f, scrollFriction);
            float max = MaxScroll();
            float offset = scrollOffset + velocity * dt;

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

            scrollOffset = offset;
            scrollVelocity = velocity;
            ApplyScroll();
        }

        void BeginPress(Vector2 screen)
        {
            pressing = false;
            dragging = false;
            dragSampleCount = 0;
            dragSampleNext = 0;
            dragClock = 0f;

            if (viewport == null || !Contains(viewport, screen)) return;

            scrollVelocity = 0f;
            pressing = true;
            dragStartLocal = ToLocalPoint(viewport, screen);
            dragStartOffset = scrollOffset;
        }

        /// <summary>Moves the list once the finger has travelled past the drag threshold.</summary>
        void StepDrag(Vector2 screen)
        {
            if (!pressing || viewport == null) return;

            float delta = ToLocalPoint(viewport, screen).y - dragStartLocal.y;

            if (!dragging)
            {
                if (Mathf.Abs(delta) < Mathf.Max(0f, scrollDragThreshold)) return;
                dragging = true;
            }

            // The list follows the finger: dragging up moves the content up and shows the lower levels.
            float target = Mathf.Clamp(dragStartOffset + delta, 0f, MaxScroll());
            float dt = Time.unscaledDeltaTime;

            scrollOffset = target;
            ApplyScroll();
            AddDragSample(target, dt);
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

        /// <summary>Finger lifted: a drag launches the coast; nothing on this screen answers a tap.</summary>
        void EndPress(bool released)
        {
            bool wasDragging = dragging;

            pressing = false;
            dragging = false;

            if (wasDragging && released)
            {
                float speed = Mathf.Max(0f, maxScrollSpeed);
                float launch = DragVelocityNow();
                scrollVelocity = speed > 0f ? Mathf.Clamp(launch, -speed, speed) : launch;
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
        /// Same devices the block select, the report and the paddle read.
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
