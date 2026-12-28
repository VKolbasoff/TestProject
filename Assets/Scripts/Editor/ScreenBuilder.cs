using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AstraBricks.EditorTools
{
    /// <summary>
    /// Builds the entry screens of the game: the title scene, the block select scene and the extra
    /// button on the settings panel of the game scene. The scenes are plain assets made once from the
    /// existing art; this tool is kept so the screens can be rebuilt or restyled without doing it by hand.
    /// </summary>
    public static class ScreenBuilder
    {
        const string ConfigPath = "Assets/Config/GameConfig.asset";
        const string ContinuePrefabPath = "Assets/Prefabs/ContinueButton.prefab";
        const string LevelButtonPrefabPath = "Assets/Prefabs/LevelButton.prefab";
        const string TogglePrefabPath = "Assets/Prefabs/ToggleButton.prefab";
        // Block backgrounds: block 1 is the original blue nebula, blocks 2-4 are recolours in each block's hue.
        static readonly string[] BlockBackgroundPaths =
        {
            "Assets/Art/Backgrounds/back_01.png",
            "Assets/Art/Backgrounds/back_block_02.png",
            "Assets/Art/Backgrounds/back_block_03.png",
            "Assets/Art/Backgrounds/back_block_04.png"
        };
        // Game background picture per block: block 1 is the original blue nebula, blocks 2-4 are recolours in
        // each block's hue.
        static readonly string[] BlockFarBackgroundPaths =
        {
            "Assets/Art/Backgrounds/back_01.png",
            "Assets/Art/Backgrounds/back_block_02.png",
            "Assets/Art/Backgrounds/back_block_03.png",
            "Assets/Art/Backgrounds/back_block_04.png"
        };
        // Asteroid sheet is an atlas of belts: the near layer of block 2 uses one belt sprite sliced out of it.
        // Names must match the slices in asteroids_01.png.meta (the sheet holds rock belts only; the old
        // belt_ice_* slices are gone, a missing name silently leaves the layer with no sprite).
        const string Asteroids01Path = "Assets/Art/Backgrounds/asteroids_01.png";
        const string AsteroidsNearSprite = "belt_rock_dense";
        // Second belt of block 2: another sprite of the same sheet, higher on the screen, drifting slower.
        const string AsteroidsNearSprite2 = "belt_sparse_rocks";
        // Third belt of block 2: one more sprite of the sheet, lower on the screen, drifting slower still.
        const string AsteroidsNearSprite3 = "belt_rock_mid";
        const string GameAtlasPath = "Assets/Art/Atlases/GameAtlas.png";
        const string GameAtlas2Path = "Assets/Art/Atlases/GameAtlas2.png";
        const string LiberationPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        const string ToxigenesisPath = "Assets/Art/Text/Toxigenesis SDF.asset";
        const string ScoreOutlinePath = "Assets/Art/Text/Score_Outline.mat";
        const string TitleOutlinePath = "Assets/Art/Text/Title_Outline.mat";
        const string Back02Path = "Assets/Art/Backgrounds/back_02.png";
        const string BackgroundScrollPath = "Assets/Art/Backgrounds/Background_Scroll.mat";
        // Own copy of the scroll material for the asteroid belt layer of block 2, so it can be tuned apart.
        const string BackgroundScrollAsteroidsPath = "Assets/Art/Backgrounds/Background_Scroll_Asteroids.mat";
        // One background prefab per campaign block: the level scene spawns the one of the running block.
        const string BackgroundPrefabFolder = "Assets/Prefabs/Backgrounds";
        static readonly string[] BlockPrefabNames = { "Block_01", "Block_02", "Block_03", "Block_04" };
        // Gap between the bottom screen edge and the home button on the statistics screen.
        const float HomeBottomMargin = 56f;
        static readonly Color ComingSoonColor = new Color(1f, 1f, 1f, 0.4f);
        const string TitleScenePath = "Assets/Scenes/Title.unity";
        const string LevelSelectScenePath = "Assets/Scenes/LevelSelect.unity";
        const string MainScenePath = "Assets/Scenes/Main.unity";
        const string TopScoresScenePath = "Assets/Scenes/TopScores.unity";
        const string TestScenePath = "Assets/Scenes/TestScene.unity";

        // Reference layout of the new screens: 1080 x 2400, four strips of 270 each.
        const float RefWidth = 1080f;
        const float RefHeight = 2400f;
        // Ten level rows stay on screen per strip: the ball takes 64% of the strip width, the same gap
        // sits above the first row, between rows and below the last row, so the strip rests on whole
        // rows only (no icon peeks at the bottom edge); the strip scrolls through all the levels of its block.
        const int VisibleRows = 10;
        const float IconWidthShare = 0.64f;
        const float SeparatorWidth = 3f;

        // Overlay of a block that is closed in GameConfig.campaign: a rotated (vertical) label over the strip.
        const string ComingSoonText = "COMING SOON";
        const float ComingSoonSize = 96f;
        const float ComingSoonWidth = 900f;
        const float ComingSoonHeight = 160f;

        [MenuItem("Astra Bricks/Screens/Rebuild Title and LevelSelect")]
        public static void BuildAll()
        {
            ApplyConfig();
            WireMain();

            BuildTitle();
            BuildLevelSelect();
            BuildTopScores();
            BuildTopScoresPreview();
            BuildBlockBackgrounds();

            ApplyBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            Debug.Log("[screens] Title, LevelSelect, TopScores and the Main settings button are built.");
        }

        /// <summary>Switches the debug-only options off: the game starts at the title and keeps its progress.</summary>
        public static void ApplyConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (config == null)
            {
                Debug.LogError("[screens] config not found at " + ConfigPath);
                return;
            }

            config.startLevel.useLevelNumber = false;
            config.rating.resetProgressOnLaunch = false;

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Wires the game scene: the entry guard that sends a direct play without a picked slot back to the title.</summary>
        public static void WireMain()
        {
            var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);

            // Guard: the game scene runs only after a slot has been picked.
            var game = GameObject.Find("Game");
            if (game == null)
            {
                Debug.LogError("[screens] Game object not found in Main.");
                return;
            }

            var gate = game.GetComponent<LevelGate>();
            if (gate == null) gate = game.AddComponent<LevelGate>();
            gate.config = config;

            EnsureSettingsButtons();

            EditorUtility.SetDirty(game);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // Five round buttons around the Play button, evenly spaced on one circle every 72 degrees:
        // Home on top, then clockwise: Top Score, Sound, Music, Restart.
        const float CircleRadius = 360f;
        static readonly string[] SettingsCircleOrder = { "HomeButton", "TopScoreButton", "SoundButton", "MusicButton", "RestartButton" };

        /// <summary>
        /// Puts the five round buttons of the settings panel on an even circle around the Play button:
        /// 72 degrees per button, starting at the top and going clockwise. The Top Score button is
        /// rebuilt from the Home button when the scene has none yet.
        /// </summary>
        static void EnsureSettingsButtons()
        {
            var hudObject = GameObject.Find("HUD");
            if (hudObject == null)
            {
                Debug.LogError("[screens] HUD not found in Main.");
                return;
            }

            var hud = hudObject.GetComponent<SettingsHud>();
            if (hud == null)
            {
                Debug.LogError("[screens] SettingsHud not found on HUD.");
                return;
            }

            Transform panel = hud.panel != null ? hud.panel.transform : hudObject.transform.Find("SettingsPanel");
            if (panel == null)
            {
                Debug.LogError("[screens] SettingsPanel not found.");
                return;
            }

            EnsureTopScoreButton(panel as RectTransform, hud);

            // Even circle: 72 degrees per button, starting at the top and going clockwise.
            float step = 360f / SettingsCircleOrder.Length;
            for (int i = 0; i < SettingsCircleOrder.Length; i++)
            {
                var child = panel.Find(SettingsCircleOrder[i]);
                if (child == null)
                {
                    Debug.LogError("[screens] settings button not found: " + SettingsCircleOrder[i]);
                    continue;
                }

                var buttonRt = child as RectTransform;
                if (buttonRt == null) continue;

                float angle = (90f - step * i) * Mathf.Deg2Rad;
                buttonRt.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * CircleRadius;
            }

            EditorUtility.SetDirty(hud);
        }

        /// <summary>
        /// Places the Top Score button of the settings panel and points the settings screen at it: the
        /// same round button as the Home button with the trophy icon, copied from the Home button when
        /// the scene has none yet.
        /// </summary>
        static void EnsureTopScoreButton(RectTransform panel, SettingsHud hud)
        {
            var existing = panel.Find("TopScoreButton");
            if (existing != null)
            {
                hud.topScoreButton = existing.GetComponent<PressButton>();
                return;
            }

            var home = panel.Find("HomeButton");
            if (home == null)
            {
                Debug.LogError("[screens] HomeButton not found: cannot build the Top Score button.");
                return;
            }

            var clone = (GameObject)Object.Instantiate(home.gameObject, panel);
            clone.name = "TopScoreButton";

            var trophy = LoadAtlasSprite(GameAtlas2Path, "trophy");
            const float iconHeight = 120f;
            float iconWidth = trophy != null && trophy.rect.height > 0f
                ? iconHeight * trophy.rect.width / trophy.rect.height
                : 102.75f;

            // Both the resting icon and the pressed icon show the trophy.
            foreach (var iconPath in new[] { "Icon", "Press/Icon" })
            {
                var iconTransform = clone.transform.Find(iconPath);
                if (iconTransform == null) continue;

                var icon = iconTransform.GetComponent<Image>();
                if (icon == null) continue;

                icon.sprite = trophy;
                ((RectTransform)iconTransform).sizeDelta = new Vector2(iconWidth, iconHeight);
            }

            hud.topScoreButton = clone.GetComponent<PressButton>();
        }

        public static void BuildTitle()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);

            CreateCamera();
            var canvas = CreateCanvas("Title");
            var screen = canvas.gameObject.AddComponent<TitleScreen>();
            screen.config = config;

            // Everything sits on the screen center: the play button is exactly in the center, the two
            // title words are symmetric above and below it, and the comet floats above the top word.
            const float wordOffsetY = 420f;
            const float cometOffsetY = 720f;

            // Transparent title from the second atlas: the two words as separate sprites, Astra above Bricks.
            var titleRt = CreateChild(canvas, "TitleLogo");
            titleRt.anchorMin = titleRt.anchorMax = new Vector2(0.5f, 0.5f);
            titleRt.pivot = new Vector2(0.5f, 0.5f);
            titleRt.anchoredPosition = Vector2.zero;
            titleRt.sizeDelta = new Vector2(1000f, 1600f);

            var astraRt = CreateChild(titleRt, "Astra");
            astraRt.anchorMin = astraRt.anchorMax = new Vector2(0.5f, 0.5f);
            astraRt.pivot = new Vector2(0.5f, 0.5f);
            astraRt.anchoredPosition = new Vector2(0f, wordOffsetY);
            astraRt.sizeDelta = new Vector2(1000f, 340f);
            AddImage(astraRt, LoadAtlasSprite(GameAtlas2Path, "title_astra"), Color.white, true);

            var bricksRt = CreateChild(titleRt, "Bricks");
            bricksRt.anchorMin = bricksRt.anchorMax = new Vector2(0.5f, 0.5f);
            bricksRt.pivot = new Vector2(0.5f, 0.5f);
            bricksRt.anchoredPosition = new Vector2(0f, -wordOffsetY);
            bricksRt.sizeDelta = new Vector2(1000f, 340f);
            AddImage(bricksRt, LoadAtlasSprite(GameAtlas2Path, "title_bricks"), Color.white, true);

            // Shooting star above the word Astra.
            var cometRt = CreateChild(titleRt, "Comet");
            cometRt.anchorMin = cometRt.anchorMax = new Vector2(0.5f, 0.5f);
            cometRt.pivot = new Vector2(0.5f, 0.5f);
            cometRt.anchoredPosition = new Vector2(0f, cometOffsetY);
            cometRt.sizeDelta = new Vector2(260f, 150f);
            AddImage(cometRt, LoadAtlasSprite(GameAtlas2Path, "comet"), Color.white, true);

            // Play button: the same prefab as the continue button (button + triangle + pressed state).
            const float playButtonSize = 320f;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ContinuePrefabPath);
            if (prefab == null)
            {
                Debug.LogError("[screens] prefab not found at " + ContinuePrefabPath);
            }
            else
            {
                var button = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas);
                button.name = "PlayButton";
                var buttonRt = (RectTransform)button.transform;
                buttonRt.anchorMin = buttonRt.anchorMax = new Vector2(0.5f, 0.5f);
                buttonRt.anchoredPosition = Vector2.zero;
                buttonRt.sizeDelta = new Vector2(playButtonSize, playButtonSize);

                screen.playButton = button.GetComponent<PressButton>();
            }

            // Two smaller round switches flank the Play button: music on the left, sound effects on the
            // right. Same prefab as the switches of the settings screen; 240 against the 320 Play button
            // with a 40 px gap in between.
            const float toggleSize = 240f;
            const float toggleGap = 40f;
            float toggleX = playButtonSize * 0.5f + toggleGap + toggleSize * 0.5f;

            screen.musicToggle = CreateTitleToggle(canvas, "MusicButton", "music", -toggleX, toggleSize);
            screen.soundToggle = CreateTitleToggle(canvas, "SoundButton", "sound", toggleX, toggleSize);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TitleScenePath);
        }

        /// <summary>
        /// Instantiates the round toggle switch of the settings screen as one of the title screen
        /// switches: centered on the canvas at the given X, with the given atlas icon drawn on it.
        /// </summary>
        static ToggleButton CreateTitleToggle(RectTransform canvas, string name, string spriteName, float x, float size)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TogglePrefabPath);
            if (prefab == null)
            {
                Debug.LogError("[screens] prefab not found at " + TogglePrefabPath);
                return null;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas);
            go.name = name;

            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(size, size);

            var toggle = go.GetComponent<ToggleButton>();
            if (toggle == null)
            {
                Debug.LogError("[screens] ToggleButton component missing on " + TogglePrefabPath);
                return null;
            }

            toggle.sprite = LoadAtlasSprite(GameAtlas2Path, spriteName);
            if (toggle.sprite == null) Debug.LogError("[screens] sprite not found: " + spriteName);

            // Paints the icon, its fitted size and the on tint right away, so the scene reads correctly before Play.
            toggle.Set(true);
            return toggle;
        }

        public static void BuildLevelSelect()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            FillLevelSelectScene();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, LevelSelectScenePath);
        }

        [MenuItem("Astra Bricks/Screens/Rebuild Top Scores")]
        public static void BuildTopScores()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            FillTopScoresScene();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TopScoresScenePath);
        }

        /// <summary>
        /// Fills the active scene with the statistics screen. The four block panels cover the whole
        /// screen, so the scene needs no world background: only the camera and the screen canvas.
        /// </summary>
        public static void FillTopScoresScene()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            CreateCamera();

            var canvas = CreateCanvas("TopScores");
            FillTopScoresCanvas(canvas, config);
        }

        /// <summary>
        /// Builds the visible part of the statistics screen inside the given canvas: the trophy, the
        /// title, the career score and the home button pinned to the bottom edge. Shared by the real
        /// TopScores scene and the preview canvas in the sandbox scene.
        /// </summary>
        // ---- statistics screen layout (reference 1080 x 2400) ----
        // Header: the trophy on the left and the career score filling the rest of the row.
        const float TopHeaderCenterY = 200f;      // below the top edge
        const float TopTrophyX = -410f;
        const float TopTrophyWidth = 120f;
        const float TopTrophyHeight = 140f;
        const float TopScoreCenterX = 80f;
        const float TopScoreWidth = 800f;
        const float TopScoreHeight = 240f;
        const float TopScoreFontSize = 160f;
        // The four block panels sit in one scrolling list that fills the screen: every panel is exactly
        // as tall as its twenty level rows, and the panels touch each other edge to edge.
        const float TopRowHeight = 100f;
        const float TopPoolHeight = Campaign.LevelsPerBlock * TopRowHeight;
        // Top padding of the first pool only: it starts under the header, so the first level does not
        // hide behind the trophy and the career score.
        const float TopFirstPoolPad = 320f;
        // Gap before every pool after the first: one level row of that pool's own background, so the
        // pass from one pool to the next reads as a break.
        const float TopPoolGap = 100f;
        // Information over the pool backgrounds: the header (trophy + career score) and the Home button.
        const bool TopShowInfo = true;
        // Level tile: the block select's LevelButton, scaled down to the row.
        const float TopIconSize = 88f;
        const float TopIconLeft = 24f;
        // Briefing stars: an empty frame with the earned star over it.
        const float TopStarX = 164f;              // center of the first star inside a row
        const float TopStarStep = 64f;
        const float TopStarSize = 60f;
        const float TopRowScoreX = 360f;          // left edge of the score text inside a row
        const float TopRowScoreWidth = 660f;
        const float TopRowScoreFontSize = 58f;
        static readonly Color TopScoreCyan = new Color(0f, 0.82f, 1f, 1f);
        static readonly Color TopPoolShade = new Color(0f, 0f, 0f, 0.35f);

        static void FillTopScoresCanvas(RectTransform canvas, GameConfig config)
        {
            var screen = canvas.gameObject.AddComponent<TopScoresScreen>();
            screen.config = config;

            var tox = LoadFont(ToxigenesisPath);
            var scoreMat = AssetDatabase.LoadAssetAtPath<Material>(ScoreOutlinePath);
            var cyan = TopScoreCyan;
            var white = Color.white;

            // One scrolling list over the whole screen: the viewport masks the list at the screen edges
            // and the content under it carries all four block panels.
            var viewportRt = CreateChild(canvas, "ScrollViewport");
            Stretch(viewportRt);
            viewportRt.gameObject.AddComponent<RectMask2D>();

            var contentRt = CreateChild(viewportRt, "Content");
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, TopFirstPoolPad + TopPoolHeight * Campaign.Blocks + TopPoolGap * (Campaign.Blocks - 1));

            // Row art: the block select's level tile (with its digit sprites) and the briefing stars.
            var starSprite = LoadAtlasSprite(GameAtlasPath, "star");
            var starFrameSprite = LoadAtlasSprite(GameAtlasPath, "star_bkg");
            var digitSprites = new Sprite[10];
            for (int d = 0; d < digitSprites.Length; d++) digitSprites[d] = LoadAtlasSprite(GameAtlas2Path, "level_digit_" + d);
            var levelButtonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LevelButtonPrefabPath);
            if (levelButtonPrefab == null) Debug.LogError("[screens] prefab not found at " + LevelButtonPrefabPath);

            var sections = new List<TopScoresScreen.Section>();

            // Panels are stacked band after band from the top of the content: the first carries the header
            // padding, every next one starts with a one-row gap of its own background.
            float cursor = 0f;
            for (int b = 0; b < Campaign.Blocks; b++)
            {
                float topPad = b == 0 ? TopFirstPoolPad : TopPoolGap;
                float panelTop = cursor;
                cursor += topPad + TopPoolHeight;

                // Panel band of the content: full width, its top padding plus exactly twenty level rows.
                var panelRt = CreateChild(contentRt, "Pool_" + (b + 1));
                panelRt.anchorMin = new Vector2(0f, 1f);
                panelRt.anchorMax = new Vector2(1f, 1f);
                panelRt.pivot = new Vector2(0.5f, 1f);
                panelRt.anchoredPosition = new Vector2(0f, -panelTop);
                panelRt.sizeDelta = new Vector2(0f, topPad + TopPoolHeight);

                // Background picture of the block: the cover mapping (no stretch) is set by the screen.
                string bgPath = BlockBackgroundPaths[Mathf.Min(b, BlockBackgroundPaths.Length - 1)];
                var backTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(bgPath);
                if (backTexture == null) Debug.LogError("[screens] texture not found at " + bgPath);

                var bgRt = CreateChild(panelRt, "Background");
                Stretch(bgRt);
                var background = bgRt.gameObject.AddComponent<RawImage>();
                background.texture = backTexture;
                background.color = white;
                background.raycastTarget = false;

                var shadeRt = CreateChild(panelRt, "Shade");
                Stretch(shadeRt);
                AddImage(shadeRt, null, TopPoolShade, false);

                var rows = new TopScoreRow[Campaign.LevelsPerBlock];
                for (int i = 0; i < Campaign.LevelsPerBlock; i++)
                    rows[i] = BuildTopScoreRow(panelRt, i + 1, i, topPad, levelButtonPrefab, digitSprites, tox, scoreMat, starSprite, starFrameSprite, cyan, white);

                sections.Add(new TopScoresScreen.Section
                {
                    rect = panelRt,
                    background = background,
                    rows = rows
                });
            }

            screen.sections = sections.ToArray();
            screen.viewport = viewportRt;
            screen.content = contentRt;
            screen.showInfo = TopShowInfo;

            // Header group over the scroll: the trophy on the left, the career score fills the rest of the row.
            var headerRt = CreateChild(canvas, "Header");
            Stretch(headerRt);

            var trophyRt = CreateChild(headerRt, "Trophy");
            PlaceTop(trophyRt, TopTrophyX, TopHeaderCenterY, TopTrophyWidth, TopTrophyHeight);
            AddImage(trophyRt, LoadAtlasSprite(GameAtlas2Path, "trophy"), white, true);

            var total = AddText(headerRt, "TotalScore", "000000", tox, scoreMat, TopScoreFontSize, cyan, TextAlignmentOptions.Center);
            PlaceTop(total.rectTransform, TopScoreCenterX, TopHeaderCenterY, TopScoreWidth, TopScoreHeight);
            screen.totalScore = total;
            screen.header = headerRt.gameObject;

            // Home button pinned to the bottom edge of the screen with a small margin, so it keeps its
            // place on any aspect ratio. The same 240 round button as the others in the briefing.
            var homeRt = CreateChild(canvas, "HomeButton");
            homeRt.anchorMin = homeRt.anchorMax = new Vector2(0.5f, 0f);
            homeRt.pivot = new Vector2(0.5f, 0.5f);
            homeRt.anchoredPosition = new Vector2(0f, HomeBottomMargin + 120f);
            homeRt.sizeDelta = new Vector2(240f, 240f);
            AddImage(homeRt, LoadAtlasSprite(GameAtlas2Path, "btn_01"), white, false);

            var homeIconRt = CreateChild(homeRt, "Icon");
            Place(homeIconRt, 0f, 0f, 120f, 118.72f);
            AddImage(homeIconRt, LoadAtlasSprite(GameAtlas2Path, "home"), white, true);

            var homePressRt = CreateChild(homeRt, "Press");
            homePressRt.anchorMin = homePressRt.anchorMax = new Vector2(0.5f, 0.5f);
            homePressRt.pivot = new Vector2(0.5f, 0.5f);
            homePressRt.anchoredPosition = new Vector2(0f, -1.5f);
            homePressRt.sizeDelta = Vector2.zero;

            var capRt = CreateChild(homePressRt, "Cap");
            Place(capRt, 0f, 0f, 240f, 240f);
            AddImage(capRt, LoadAtlasSprite(GameAtlas2Path, "btn_01_press"), white, false);

            var pressIconRt = CreateChild(homePressRt, "Icon");
            Place(pressIconRt, 0f, 0f, 120f, 118.72f);
            AddImage(pressIconRt, LoadAtlasSprite(GameAtlas2Path, "home"), white, true);
            homePressRt.gameObject.SetActive(false);

            var homeButton = homeRt.gameObject.AddComponent<PressButton>();
            homeButton.pressed = homePressRt.gameObject;
            screen.homeButton = homeButton;

            // Header, Home button and level rows follow the visibility switch (off for now).
            screen.ApplyInfo();
        }

        /// <summary>
        /// Builds one level row of a statistics panel: the numbered level tile (the same LevelButton the
        /// block select uses, scaled to the row), three briefing stars — an empty frame with the earned
        /// star over it — and six zeros as the not-passed default. The row spans the content width and
        /// sits at its fixed height down the list.
        /// </summary>
        static TopScoreRow BuildTopScoreRow(RectTransform panel, int levelNumber, int index, float topPad, GameObject levelButtonPrefab,
            Sprite[] digitSprites, TMP_FontAsset font, Material outline, Sprite starSprite, Sprite starFrameSprite,
            Color cyan, Color white)
        {
            var rowRt = CreateChild(panel, "Level_" + levelNumber);
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.pivot = new Vector2(0.5f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, -(topPad + TopRowHeight * index));
            rowRt.sizeDelta = new Vector2(0f, TopRowHeight);

            var group = rowRt.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = false;
            group.blocksRaycasts = false;

            // Level tile: the same numbered LevelButton prefab as on the block select, scaled down to the
            // row height. Its own stars are switched off: the briefing stars of the row replace them.
            if (levelButtonPrefab != null)
            {
                var iconGo = (GameObject)PrefabUtility.InstantiatePrefab(levelButtonPrefab, rowRt);
                iconGo.name = "Tile";

                var iconRt = (RectTransform)iconGo.transform;
                iconRt.anchorMin = iconRt.anchorMax = new Vector2(0f, 0.5f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = new Vector2(TopIconLeft + TopIconSize * 0.5f, 0f);

                float nativeSize = iconRt.sizeDelta.x;
                float scale = nativeSize > 0.001f ? TopIconSize / nativeSize : 1f;
                iconRt.localScale = new Vector3(scale, scale, 1f);

                for (int k = 1; k <= LevelRating.MaxStars; k++)
                {
                    var star = iconGo.transform.Find("Star_" + k);
                    if (star != null) star.gameObject.SetActive(false);
                }

                ApplyLevelNumber(iconGo, levelNumber, digitSprites);
            }

            // Briefing stars: every slot is an empty frame with the earned star drawn over it.
            var stars = new Image[LevelRating.MaxStars];
            for (int k = 0; k < stars.Length; k++)
            {
                float centerX = TopStarX + TopStarStep * k;

                var frameRt = CreateChild(rowRt, "StarFrame_" + (k + 1));
                frameRt.anchorMin = frameRt.anchorMax = new Vector2(0f, 0.5f);
                frameRt.pivot = new Vector2(0.5f, 0.5f);
                frameRt.anchoredPosition = new Vector2(centerX, 0f);
                frameRt.sizeDelta = new Vector2(TopStarSize, TopStarSize);
                AddImage(frameRt, starFrameSprite, white, true);

                var starRt = CreateChild(rowRt, "Star_" + (k + 1));
                starRt.anchorMin = starRt.anchorMax = new Vector2(0f, 0.5f);
                starRt.pivot = new Vector2(0.5f, 0.5f);
                starRt.anchoredPosition = new Vector2(centerX, 0f);
                starRt.sizeDelta = new Vector2(TopStarSize, TopStarSize);
                stars[k] = AddImage(starRt, starSprite, white, true);
            }

            var score = AddText(rowRt, "Score", "000000", font, outline, TopRowScoreFontSize, cyan, TextAlignmentOptions.Left);
            var scoreRt = score.rectTransform;
            scoreRt.anchorMin = scoreRt.anchorMax = new Vector2(0f, 0.5f);
            scoreRt.pivot = new Vector2(0f, 0.5f);
            scoreRt.anchoredPosition = new Vector2(TopRowScoreX, 0f);
            scoreRt.sizeDelta = new Vector2(TopRowScoreWidth, TopRowHeight);

            var row = rowRt.gameObject.AddComponent<TopScoreRow>();
            row.stars = stars;
            row.score = score;
            row.group = group;

            // Default look of the editor scene: a level not passed yet.
            row.Apply(false, 0, 0);
            return row;
        }

        /// <summary>
        /// Writes the level number onto a LevelButton tile the same way the block select does: one digit
        /// for 1..9 and two digits for 10..20, centred on the digit pair authored in the prefab.
        /// </summary>
        static void ApplyLevelNumber(GameObject iconGo, int number, Sprite[] digitSprites)
        {
            var tensTransform = iconGo.transform.Find("DigitTens");
            var onesTransform = iconGo.transform.Find("DigitOnes");
            if (tensTransform == null || onesTransform == null) return;

            var tens = tensTransform.GetComponent<Image>();
            var ones = onesTransform.GetComponent<Image>();
            if (tens == null || ones == null) return;

            float height = ones.rectTransform.sizeDelta.y;
            float tx = tens.rectTransform.anchoredPosition.x;
            float ox = ones.rectTransform.anchoredPosition.x;

            // The pair centre and gap come from the prefab: the digits it was authored with.
            float widthTens = DigitWidth(tens.sprite, height);
            float widthOnes = DigitWidth(ones.sprite, height);
            float pairLeft = Mathf.Min(tx - widthTens * 0.5f, ox - widthOnes * 0.5f);
            float pairRight = Mathf.Max(tx + widthTens * 0.5f, ox + widthOnes * 0.5f);
            float centerX = (pairLeft + pairRight) * 0.5f;
            float gap = Mathf.Max(0f, pairRight - pairLeft - widthTens - widthOnes);

            int value = Mathf.Max(0, number);
            Sprite tensSprite = value >= 10 && digitSprites != null && value / 10 < digitSprites.Length ? digitSprites[value / 10] : null;
            Sprite onesSprite = digitSprites != null && value % 10 < digitSprites.Length ? digitSprites[value % 10] : null;

            float wTens = tensSprite != null ? DigitWidth(tensSprite, height) : 0f;
            float wOnes = onesSprite != null ? DigitWidth(onesSprite, height) : 0f;
            float between = tensSprite != null && onesSprite != null ? gap : 0f;
            float x = centerX - (wTens + between + wOnes) * 0.5f;

            if (tensSprite != null)
            {
                PlaceDigit(tens, tensSprite, height, x + wTens * 0.5f, wTens);
                x += wTens + between;
            }
            else
            {
                tens.gameObject.SetActive(false);
            }

            if (onesSprite != null)
            {
                PlaceDigit(ones, onesSprite, height, x + wOnes * 0.5f, wOnes);
            }
            else
            {
                ones.gameObject.SetActive(false);
            }
        }

        static float DigitWidth(Sprite sprite, float height)
        {
            if (sprite == null || sprite.rect.height <= 0f) return height;
            return height * sprite.rect.width / sprite.rect.height;
        }

        static void PlaceDigit(Image digit, Sprite sprite, float height, float centerX, float width)
        {
            if (!digit.gameObject.activeSelf) digit.gameObject.SetActive(true);
            digit.sprite = sprite;

            var rect = digit.rectTransform;
            rect.sizeDelta = new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, height));
            rect.anchoredPosition = new Vector2(centerX, rect.anchoredPosition.y);
        }

        /// <summary>
        /// Adds the statistics screen preview to the sandbox scene: a canvas with the same content as
        /// the real TopScores screen, drawn over the sandbox background (with its planets). Lets the
        /// screen be seen in the editor and in Play without loading the TopScores scene.
        /// </summary>
        [MenuItem("Astra Bricks/Screens/Rebuild Top Scores Preview (TestScene)")]
        public static void BuildTopScoresPreview()
        {
            var scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);

            // The preview may be switched off in the sandbox scene while other things are tried out:
            // look among the inactive roots too, drop every leftover and keep the on/off state.
            var leftovers = new List<GameObject>();
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "TopScoresPreview") leftovers.Add(root);
            }

            bool wasActive = leftovers.Count == 0;
            foreach (var root in leftovers)
            {
                if (root.activeSelf) wasActive = true;
                Object.DestroyImmediate(root);
            }

            var canvas = CreateCanvas("TopScoresPreview");
            FillTopScoresCanvas(canvas, config);
            if (!wasActive) canvas.gameObject.SetActive(false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>
        /// Builds the background prefab of every campaign block. Each prefab is self-contained: its
        /// layers, drift speeds, report zooms and effects are tuned right in the prefab; the level scene
        /// spawns the one of the running block (GameConfig.background.blockPrefabs). Block 1 keeps the
        /// original nebula with the planets over it; block 2 drifts its own background picture with the
        /// asteroids sheet as the near layer; blocks 3-4 start with their block picture only. Rebuilding an
        /// existing prefab replaces its scrolling layers only: hand-made parts (the green star of block 3,
        /// the black hole of block 4 and its report scaling) stay untouched.
        /// </summary>
        [MenuItem("Astra Bricks/Screens/Rebuild Block Background Prefabs")]
        public static void BuildBlockBackgrounds()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(BackgroundScrollPath);
            if (material == null)
            {
                Debug.LogError("[screens] material not found at " + BackgroundScrollPath);
                return;
            }

            var bg = config != null ? config.background : null;
            Vector2 farSpeed = bg != null ? bg.farSpeed : new Vector2(0.1f, -0.3f);
            Vector2 nearSpeed = bg != null ? bg.nearSpeed : new Vector2(0.3f, 0f);
            float farZoom = bg != null ? bg.reportFarZoom : 0.75f;
            float nearZoom = bg != null ? bg.reportNearZoom : 1.75f;

            if (!AssetDatabase.IsValidFolder(BackgroundPrefabFolder))
                AssetDatabase.CreateFolder("Assets/Prefabs", "Backgrounds");

            for (int b = 0; b < BlockFarBackgroundPaths.Length; b++)
            {
                string path = BackgroundPrefabFolder + "/" + BlockPrefabNames[b] + ".prefab";
                bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
                // An existing prefab is opened in place, so the parts this builder does not create (the green
                // star of block 3, the black hole of block 4 with its depth layout and report scaling) survive
                // the rebuild; only the scrolling layers owned by IsBackgroundLayerName are replaced.
                var root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(BlockPrefabNames[b]);
                try
                {
                    var stale = new List<GameObject>();
                    foreach (Transform child in root.transform)
                    {
                        if (IsBackgroundLayerName(child.name)) stale.Add(child.gameObject);
                    }
                    foreach (var child in stale) Object.DestroyImmediate(child);

                    var farSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BlockFarBackgroundPaths[b]);
                    if (farSprite == null) Debug.LogError("[screens] sprite not found at " + BlockFarBackgroundPaths[b]);
                    var farLayer = AddBackgroundLayer(root.transform, "BG_Far_Nebula", farSprite, material, BackgroundSlot.Far, -20, farSpeed, farZoom);
                    // Block 4: the nebula lives behind the black hole cutout sphere (z=22, its front face is
                    // around z=3.35), so the opaque disc screens the nebula and gives the hole its black centre.
                    if (b == 3) farLayer.transform.localPosition = new Vector3(0f, 0f, 30f);

                    // Near layer: block 1 has the planets over the nebula; block 2 has the asteroids on its own
                    // background (the same drift). Blocks 3-4 start with their background layer only.
                    if (b <= 1)
                    {
                        string nearPath = b == 0 ? Back02Path : Asteroids01Path;
                        string nearName = b == 0 ? "BG_Near_Planets" : "BG_Near_Asteroids 01";
                        var nearSprite = b == 0
                            ? AssetDatabase.LoadAssetAtPath<Sprite>(nearPath)
                            : LoadSheetSprite(nearPath, AsteroidsNearSprite);
                        if (nearSprite == null) Debug.LogError("[screens] sprite not found: " + nearPath + " (" + AsteroidsNearSprite + ")");
                        // Block 2 near layer is an asteroid belt: a strip that crosses the screen, not a full tiled layer,
                        // on its own copy of the scroll material.
                        Material nearMaterial = material;
                        if (b == 1)
                        {
                            var asteroidsMaterial = AssetDatabase.LoadAssetAtPath<Material>(BackgroundScrollAsteroidsPath);
                            if (asteroidsMaterial == null) Debug.LogError("[screens] material not found at " + BackgroundScrollAsteroidsPath);
                            else nearMaterial = asteroidsMaterial;
                        }
                        AddBackgroundLayer(root.transform, nearName, nearSprite, nearMaterial, BackgroundSlot.Near, -10, nearSpeed, nearZoom,
                            fillView: b == 0);

                        if (b == 1)
                        {
                            var secondSprite = LoadSheetSprite(Asteroids01Path, AsteroidsNearSprite2);
                            if (secondSprite == null) Debug.LogError("[screens] sprite not found: " + Asteroids01Path + " (" + AsteroidsNearSprite2 + ")");
                            var second = AddBackgroundLayer(root.transform, "BG_Near_Asteroids 02", secondSprite, nearMaterial,
                                BackgroundSlot.Near2, -15, nearSpeed * 0.65f, nearZoom, fillView: false);
                            second.transform.localPosition = new Vector3(0f, 40f, 0f);

                            var thirdSprite = LoadSheetSprite(Asteroids01Path, AsteroidsNearSprite3);
                            if (thirdSprite == null) Debug.LogError("[screens] sprite not found: " + Asteroids01Path + " (" + AsteroidsNearSprite3 + ")");
                            var third = AddBackgroundLayer(root.transform, "BG_Near_Asteroids 03", thirdSprite, nearMaterial,
                                BackgroundSlot.Near3, -12, nearSpeed * 0.4f, nearZoom, fillView: false);
                            third.transform.localPosition = new Vector3(0f, -40f, 0f);
                        }
                    }

                    // Layers are stored at scale one: the live scale is computed at runtime from the camera view.
                    // Only the generated layers are reset; other children keep their authored size.
                    foreach (Transform layerTransform in root.transform)
                    {
                        if (IsBackgroundLayerName(layerTransform.name)) layerTransform.localScale = Vector3.one;
                    }

                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    if (exists) PrefabUtility.UnloadPrefabContents(root);
                    else Object.DestroyImmediate(root);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[screens] Block background prefabs are built in " + BackgroundPrefabFolder);
        }

        /// <summary>Scrolling layers owned by the block background builder (everything else in the prefab is kept).</summary>
        static bool IsBackgroundLayerName(string name)
        {
            return name == "BG_Far_Nebula" || name == "BG_Near_Planets" || name.StartsWith("BG_Near_Asteroids");
        }

        /// <summary>Sprite with the given name sliced out of a multi-sprite texture (an atlas or a sliced sheet).</summary>
        static Sprite LoadSheetSprite(string path, string spriteName)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var sprite = asset as Sprite;
                if (sprite != null && sprite.name == spriteName) return sprite;
            }
            return null;
        }

        /// <summary>One scrolling layer of a block background prefab: its own speed and report zoom, no shared config.</summary>
        static BackgroundLayer AddBackgroundLayer(Transform parent, string name, Sprite sprite, Material material,
            BackgroundSlot slot, int order, Vector2 speed, float reportZoom, bool fillView = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var spriteRenderer = go.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.sharedMaterial = material;
            spriteRenderer.sortingOrder = order;

            var layer = go.AddComponent<BackgroundLayer>();
            layer.material = material;
            layer.slot = slot;
            layer.scrollSpeed = speed;
            layer.tileScale = 2f;
            layer.overscanTiles = 1f;
            layer.reportZoom = reportZoom;
            layer.fillView = fillView;
            return layer;
        }

        /// <summary>
        /// Fills the active scene with the block select screen: four scrolling strips of level buttons.
        /// Separated from <see cref="BuildLevelSelect"/> so the screen can be rebuilt in a scene opened
        /// additively without touching the scenes already open.
        /// </summary>
        public static void FillLevelSelectScene()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);

            CreateCamera();
            var canvas = CreateCanvas("LevelSelect");
            var screen = canvas.gameObject.AddComponent<LevelSelectScreen>();
            screen.config = config;

            var digits = new Sprite[10];
            for (int d = 0; d < digits.Length; d++) digits[d] = LoadAtlasSprite(GameAtlas2Path, "level_digit_" + d);
            screen.digitSprites = digits;

            var stripsRoot = CreateChild(canvas, "Strips");
            Stretch(stripsRoot);

            // Level buttons: instances of the LevelButton prefab (icon, pressed state, digits, stars).
            // Sizes and positions of the inner parts live in the prefab; the screen reads them back.
            var levelButtonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LevelButtonPrefabPath);
            if (levelButtonPrefab == null)
            {
                Debug.LogError("[screens] prefab not found at " + LevelButtonPrefabPath + " — the level select is left empty.");
                return;
            }

            // Ten whole rows fit the screen: the same gap above the first row, between rows and below
            // the last one (the row after the screen starts exactly at the bottom edge). The content
            // carries every level of the block and scrolls under the viewport.
            float iconWidth = (RefWidth / Campaign.Blocks) * IconWidthShare;
            float rowGap = (RefHeight - VisibleRows * iconWidth) / (VisibleRows + 1f);
            float step = iconWidth + rowGap;
            float contentHeight = rowGap + step * Campaign.LevelsPerBlock;

            var strips = new List<LevelSelectScreen.BlockStrip>();

            for (int b = 0; b < Campaign.Blocks; b++)
            {
                var stripRt = CreateChild(stripsRoot, "Block_" + (b + 1));
                stripRt.anchorMin = new Vector2((float)b / Campaign.Blocks, 0f);
                stripRt.anchorMax = new Vector2((float)(b + 1) / Campaign.Blocks, 1f);
                stripRt.offsetMin = Vector2.zero;
                stripRt.offsetMax = Vector2.zero;

                // Each block has its own background picture, mapped by UV so the square texture is not
                // stretched: the whole picture fills the strip height and is cropped by width.
                float slice = (RefWidth / Campaign.Blocks) / RefHeight;

                string bgPath = BlockBackgroundPaths[Mathf.Min(b, BlockBackgroundPaths.Length - 1)];
                var backTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(bgPath);
                if (backTexture == null) Debug.LogError("[screens] texture not found at " + bgPath);

                var bgRt = CreateChild(stripRt, "Background");
                Stretch(bgRt);
                var background = bgRt.gameObject.AddComponent<RawImage>();
                background.texture = backTexture;
                background.color = Color.white;
                background.raycastTarget = false;
                background.uvRect = new Rect(0.5f - slice * 0.5f, 0f, slice, 1f);

                var shade = AddImage(stripRt, null, new Color(0f, 0f, 0f, 0.45f), false);
                shade.type = Image.Type.Simple;

                // Viewport clips the scrolling list at the strip edges; content sits at its top and moves down.
                var viewportRt = CreateChild(stripRt, "Viewport");
                Stretch(viewportRt);
                viewportRt.gameObject.AddComponent<RectMask2D>();

                var contentRt = CreateChild(viewportRt, "Content");
                contentRt.anchorMin = new Vector2(0f, 1f);
                contentRt.anchorMax = new Vector2(1f, 1f);
                contentRt.pivot = new Vector2(0.5f, 1f);
                contentRt.anchoredPosition = Vector2.zero;
                contentRt.sizeDelta = new Vector2(0f, contentHeight);

                var icons = new Image[Campaign.LevelsPerBlock];
                for (int i = 0; i < Campaign.LevelsPerBlock; i++)
                {
                    // Rows are laid out from the top of the content: the icon keeps 64% of the strip width
                    // and its own height, and the gap above the first row equals the gap between rows.
                    float side = (1f - IconWidthShare) * 0.5f;

                    var iconGo = (GameObject)PrefabUtility.InstantiatePrefab(levelButtonPrefab, contentRt);
                    iconGo.name = "Level_" + (i + 1);

                    var iconRt = (RectTransform)iconGo.transform;
                    iconRt.anchorMin = new Vector2(side, 1f);
                    iconRt.anchorMax = new Vector2(1f - side, 1f);
                    iconRt.pivot = new Vector2(0.5f, 0.5f);
                    iconRt.anchoredPosition = new Vector2(0f, -(rowGap + iconWidth * 0.5f + step * i));
                    iconRt.sizeDelta = new Vector2(0f, iconWidth);

                    icons[i] = iconGo.GetComponent<Image>();
                }

                // Overlay over the whole strip for a block closed in the config: shown and hidden at runtime by
                // LevelSelectScreen.ApplyVisuals, so opening a block in GameConfig removes it without a scene edit.
                var comingSoon = AddText(stripRt, "ComingSoon", ComingSoonText, LoadLiberation(), null, ComingSoonSize,
                    ComingSoonColor, TextAlignmentOptions.Center);
                var comingRt = comingSoon.rectTransform;
                comingRt.anchorMin = comingRt.anchorMax = new Vector2(0.5f, 0.5f);
                comingRt.pivot = new Vector2(0.5f, 0.5f);
                comingRt.anchoredPosition = Vector2.zero;
                comingRt.sizeDelta = new Vector2(ComingSoonWidth, ComingSoonHeight);
                comingRt.localRotation = Quaternion.Euler(0f, 0f, -90f);

                // Thin black seam between the strips.
                if (b < Campaign.Blocks - 1)
                {
                    var seam = CreateChild(stripRt, "Separator");
                    seam.anchorMin = new Vector2(1f, 0f);
                    seam.anchorMax = new Vector2(1f, 1f);
                    seam.pivot = new Vector2(0.5f, 0.5f);
                    seam.anchoredPosition = Vector2.zero;
                    seam.sizeDelta = new Vector2(SeparatorWidth, 0f);
                    AddImage(seam, null, Color.black, false);
                }

                strips.Add(new LevelSelectScreen.BlockStrip
                {
                    rect = stripRt,
                    background = background,
                    shade = shade,
                    viewport = viewportRt,
                    content = contentRt,
                    icons = icons,
                    comingSoon = comingSoon.gameObject
                });
            }

            screen.strips = strips.ToArray();
        }

        /// <summary>Title goes first (the game starts there), then the block select, the game, the statistics and the sandbox.</summary>
        public static void ApplyBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(TitleScenePath, true),
                new EditorBuildSettingsScene(LevelSelectScenePath, true),
                new EditorBuildSettingsScene(MainScenePath, true),
                new EditorBuildSettingsScene(TopScoresScenePath, true),
                new EditorBuildSettingsScene(TestScenePath, true)
            };
        }

        // ------------------------------------------------------------------ helpers

        static GameObject CreateCamera()
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.position = new Vector3(0f, 0f, -10f);

            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;

            go.AddComponent<AudioListener>();
            return go;
        }

        static RectTransform CreateCanvas(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            return (RectTransform)go.transform;
        }

        static RectTransform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>Places a child relative to the top center of its parent: X from the middle, Y down from the top edge.</summary>
        static void PlaceTop(RectTransform rt, float x, float topOffset, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, -topOffset);
            rt.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Puts a child in the middle of its parent at a pixel position and size (reference 1080x2400 layout).</summary>
        static void Place(RectTransform rt, float x, float y, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Thin horizontal line between the sections of the statistics screen.</summary>
        static void AddDivider(RectTransform parent, string name, float y, Color color)
        {
            var rt = CreateChild(parent, name);
            Place(rt, 0f, y, 700f, 3f);
            AddImage(rt, null, new Color(color.r, color.g, color.b, 0.45f), false);
        }

        static Image AddImage(RectTransform rt, Sprite sprite, Color color, bool preserveAspect)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.preserveAspect = preserveAspect;
            image.raycastTarget = false;
            return image;
        }

        static TextMeshProUGUI AddText(RectTransform parent, string name, string text, TMP_FontAsset font,
            Material material, float size, Color color, TextAlignmentOptions alignment)
        {
            var rt = CreateChild(parent, name);
            var label = rt.gameObject.AddComponent<TextMeshProUGUI>();

            label.font = font;
            if (material != null) label.fontSharedMaterial = material;

            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;

            return label;
        }

        static TMP_FontAsset LoadFont(string path)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (font == null) Debug.LogError("[screens] font not found at " + path);
            return font;
        }

        static TMP_FontAsset LoadLiberation()
        {
            return LoadFont(LiberationPath);
        }

        /// <summary>Outline material for the Latin title font: white glyphs with the same blue outline as the score.</summary>
        static Material EnsureTitleMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(TitleOutlinePath);
            if (existing != null) return existing;

            var font = LoadLiberation();
            if (font == null) return null;

            Material baseMaterial = null;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(LiberationPath))
            {
                if (asset is Material material)
                {
                    baseMaterial = material;
                    break;
                }
            }

            if (baseMaterial == null) baseMaterial = font.material;
            if (baseMaterial == null)
            {
                Debug.LogError("[screens] no base material on LiberationSans SDF");
                return null;
            }

            var mat = new Material(baseMaterial);
            mat.name = "Title_Outline";
            mat.SetColor("_FaceColor", Color.white);
            mat.SetFloat("_OutlineWidth", 0.25f);
            mat.SetFloat("_OutlineSoftness", 0.15f);
            mat.SetFloat("_FaceDilate", 0.15f);
            mat.SetColor("_OutlineColor", new Color(0.031f, 0.062f, 0.745f, 1f));
            mat.EnableKeyword("OUTLINE_ON");

            AssetDatabase.CreateAsset(mat, TitleOutlinePath);
            return mat;
        }

        static Sprite LoadAtlasSprite(string path, string spriteName)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Sprite sprite && sprite.name == spriteName) return sprite;
            }

            Debug.LogError("[screens] sprite '" + spriteName + "' not found in " + path);
            return null;
        }
    }
}
