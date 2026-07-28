using System.IO;
using System.Linq;
using TMPro;
using CapySwarm.Editor.Import;
using CapySwarm.Game;
using CapySwarm.Types;
using CapySwarm.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors <c>Assets/CapySwarm/Content/Scenes/ArenaSelect.unity</c> PROGRAMMATICALLY, same full-scene-rebuild-
    /// every-call pattern as <see cref="MainMenuSceneBuilder"/>/
    /// <see cref="GameSceneBuilder"/>/<see cref="BootstrapSceneBuilder"/>.
    ///
    /// Hierarchy:
    ///   Camera        — orthographic + AudioListener (standalone scene loaded Single)
    ///   Canvas        — Screen-Space Overlay, CanvasScaler 1080x1920 match 0.5
    ///     Background  — full-rect BackgroundGradient (ThemePalette.ArenaSelectGradientTop/Bottom)
    ///       PatternOverlay — tiled pattern_34 sprite, always active, above the gradient
    ///     AmbientParticles  — AmbientParticlesUI (circle_05 sprite), above Background, below Content
    ///     Content     — SafeAreaFitter + transparent swipe surface
    ///       PlayerStatusHeader — fixed coins/rank row
    ///       ArenaCard       — GlowPanel-backed card (name/difficulty/lock overlay/Play button)
    ///       PrevButton/NextButton — arrow carousel navigation
    ///       IndexText       — "N / 6"
    ///       StatusText      — empty placeholder label, no remaining writer
    ///       ModeToggle      — HIDDEN container (2 pills, Arcade/Battle) — Battle force-set regardless
    ///       BottomNavBar    — 3 GlowPanel-backed tabs (Home/Skins/Settings)
    ///   EventSystem   — InputSystemUIInputModule
    ///
    /// GlobalState/AudioManager are NOT built here (DontDestroyOnLoad singletons from Bootstrap.unity).
    ///
    /// Headless entry:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Build.ArenaSelectSceneBuilder.BuildAll
    /// </summary>
    public static class ArenaSelectSceneBuilder
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/ArenaSelect.unity";
        private const float BottomNavHeight = 140f;
        private const string PosterShaderPath = "Assets/CapySwarm/Content/Art/UI/Shaders/CapyArenaPoster.shader";

        // One thumbnail per shipping arena. SpriteShowcase intentionally has no thumbnail entry here —
        // ArenaCard disables the thumbnail image for an arena with no wired sprite, so the dev card
        // renders without new art. Direct serialized sprite refs, same rationale as
        // ArenaCard.ArenaThumbEntry's doc: menu scenes don't carry ArtCatalog and six fixed sprites
        // don't justify plumbing it in.
        private static readonly (ArenaId Id, string Path)[] ThumbnailAssets =
        {
            (ArenaId.Mall, "Assets/CapySwarm/Content/Art/UI/ArenaThumbs/arena_mall.png"),
            (ArenaId.Ohio, "Assets/CapySwarm/Content/Art/UI/ArenaThumbs/arena_ohio.png"),
            (ArenaId.PoolParty, "Assets/CapySwarm/Content/Art/UI/ArenaThumbs/arena_pool_party.png"),
            (ArenaId.Backrooms, "Assets/CapySwarm/Content/Art/UI/ArenaThumbs/arena_backrooms.png"),
            (ArenaId.NightMarket, "Assets/CapySwarm/Content/Art/UI/ArenaThumbs/arena_night_market.png"),
            (ArenaId.VolcanoValley, "Assets/CapySwarm/Content/Art/UI/ArenaThumbs/arena_volcano_valley.png"),
        };

        [MenuItem("CapySwarm/Rebuild Arena Select Scene")]
        public static void BuildAllMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Arena Select Scene", "Built ArenaSelect.unity.", "OK");
        }

        public static void BuildAll()
        {
            EnsureFolder("Assets/CapySwarm/Content/Scenes");

            var palette = ThemePalette.Load();
            if (palette == null)
                throw new FileNotFoundException("ArenaSelectSceneBuilder: ThemePalette.Load() returned null — run ThemePaletteGenerator.GenerateFoundationAssets first.");
            TMP_FontAsset font = palette.KenneyFuture;
            if (font == null)
                throw new FileNotFoundException("ArenaSelectSceneBuilder: ThemePalette.KenneyFuture is unset.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildCamera();
            RectTransform canvasRt = BuildCanvas();
            RectTransform backgroundRt = BuildBackground(canvasRt, palette);

            // Loaded here, close to point of use — same ordering convention as settingsModalPrefab
            // below (these are plain project assets, not scene-authored, so the load itself is safe at
            // any point, but every other builder loads its non-scene assets right where they're used).
            Sprite patternSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/UI/Patterns/pattern_34.png");
            if (patternSprite == null)
                throw new FileNotFoundException("ArenaSelectSceneBuilder: pattern_34 sprite missing at Assets/CapySwarm/Content/Art/UI/Patterns/pattern_34.png.");
            BuildPatternOverlay(backgroundRt, patternSprite);

            Sprite particleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/UI/Particles/circle_05.png");
            if (particleSprite == null)
                throw new FileNotFoundException("ArenaSelectSceneBuilder: circle_05 sprite missing at Assets/CapySwarm/Content/Art/UI/Particles/circle_05.png.");
            BuildAmbientParticles(canvasRt, particleSprite);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            contentGo.transform.SetParent(canvasRt, false);
            var contentRt = (RectTransform)contentGo.transform;
            StretchFull(contentRt);
            var swipeSurface = contentGo.GetComponent<Image>();
            swipeSurface.color = Color.clear;
            swipeSurface.raycastTarget = true;
            contentGo.AddComponent<SafeAreaFitter>();
            var swipeHandler = contentGo.AddComponent<ArenaSwipeHandler>();

            (TextMeshProUGUI coinsLabel, RankBadge rankBadge) = BuildPlayerStatusHeader(contentRt, font, palette);
            ArenaCard arenaCard = BuildArenaCard(contentRt, font, palette);
            (Button prevButton, Button nextButton) = BuildArrows(contentRt, font);
            TextMeshProUGUI indexText = BuildIndexText(contentRt, font);
            BuildStatusText(contentRt, font, palette);
            ModeToggle modeToggle = BuildModeToggle(contentRt, font, palette);
            BottomNavBar bottomNav = BuildBottomNavBar(contentRt, font, palette);

            BuildEventSystem();

            // Loaded here (well after NewScene above), close to its point of use — see
            // MainMenuSceneBuilder's identical note on this asset load's ordering.
            GameObject settingsModalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                SettingsModalPrefabBuilder.PrefabPath);
            if (settingsModalPrefab == null)
                throw new FileNotFoundException(
                    $"ArenaSelectSceneBuilder: SettingsModal prefab missing at {SettingsModalPrefabBuilder.PrefabPath} — run SettingsModalPrefabBuilder.BuildAll first.");

            var controllerGo = new GameObject("ArenaSelectController");
            var controller = controllerGo.AddComponent<ArenaSelectController>();
            var so = new SerializedObject(controller);
            so.FindProperty("_arenaCard").objectReferenceValue = arenaCard;
            so.FindProperty("_prevButton").objectReferenceValue = prevButton;
            so.FindProperty("_nextButton").objectReferenceValue = nextButton;
            so.FindProperty("_indexText").objectReferenceValue = indexText;
            so.FindProperty("_bottomNav").objectReferenceValue = bottomNav;
            so.FindProperty("_modeToggle").objectReferenceValue = modeToggle;
            so.FindProperty("_settingsModalPrefab").objectReferenceValue = settingsModalPrefab;
            so.FindProperty("_modalRoot").objectReferenceValue = canvasRt;
            so.FindProperty("_coinsLabel").objectReferenceValue = coinsLabel;
            so.FindProperty("_rankBadge").objectReferenceValue = rankBadge;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);

            var swipeSo = new SerializedObject(swipeHandler);
            swipeSo.FindProperty("_controller").objectReferenceValue = controller;
            swipeSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(swipeHandler);

            RegisterSceneInBuildSettings();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("ArenaSelectSceneBuilder: BuildAll complete (ArenaSelect.unity).");
        }

        // ==================== camera / canvas / background ====================

        private static void BuildCamera()
        {
            var cameraGo = new GameObject("Camera");
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 10f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.cullingMask = 0; // pure UI scene.
            cameraGo.AddComponent<AudioListener>(); // standalone Single-loaded scene needs its own (GameSceneBuilder/MainMenuSceneBuilder's identical fix).
        }

        private static RectTransform BuildCanvas()
        {
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return (RectTransform)canvasGo.transform;
        }

        private static RectTransform BuildBackground(Transform canvasRt, ThemePalette palette)
        {
            var go = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(BackgroundGradient));
            go.transform.SetParent(canvasRt, false);
            var rt = (RectTransform)go.transform;
            StretchFull(rt);

            var gradient = go.GetComponent<BackgroundGradient>();
            gradient.Apply(palette.ArenaSelectGradientTop, palette.ArenaSelectGradientBottom);
            return rt;
        }

        private static void BuildPatternOverlay(Transform backgroundRt, Sprite patternSprite)
        {
            var go = new GameObject("PatternOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(backgroundRt, false);
            StretchFull((RectTransform)go.transform);

            var image = go.GetComponent<Image>();
            image.sprite = patternSprite;
            image.type = Image.Type.Tiled;
            image.color = new Color(1f, 1f, 1f, 0.005f);
            image.raycastTarget = false;
            EditorUtility.SetDirty(image);
        }

        private static void BuildAmbientParticles(Transform canvasRt, Sprite particleSprite)
        {
            var go = new GameObject("AmbientParticles", typeof(RectTransform));
            go.transform.SetParent(canvasRt, false);
            StretchFull((RectTransform)go.transform);

            var particles = go.AddComponent<AmbientParticlesUI>();
            var so = new SerializedObject(particles);
            so.FindProperty("_particleSprite").objectReferenceValue = particleSprite;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(particles);
        }

        // ==================== player status / arena card ====================

        private static (TextMeshProUGUI coins, RankBadge rankBadge) BuildPlayerStatusHeader(
            Transform contentRt, TMP_FontAsset font, ThemePalette palette)
        {
            var rootGo = new GameObject("PlayerStatusHeader", typeof(RectTransform));
            rootGo.transform.SetParent(contentRt, false);
            var rootRt = (RectTransform)rootGo.transform;
            rootRt.anchorMin = new Vector2(0.5f, 1f);
            rootRt.anchorMax = new Vector2(0.5f, 1f);
            rootRt.pivot = new Vector2(0.5f, 1f);
            rootRt.sizeDelta = new Vector2(920f, 80f);
            rootRt.anchoredPosition = new Vector2(0f, -32f);

            var coins = CreateText(rootRt, "CoinsLabel", string.Empty, 0f, 0f, 34f, font, TextAlignmentOptions.MidlineLeft);
            StretchHalf(coins.rectTransform, Vector2.zero, new Vector2(0.5f, 1f));
            coins.color = palette.CoinGold;
            coins.textWrappingMode = TextWrappingModes.NoWrap;
            EmojiTextUtil.Apply(coins, "💰 0");

            Sprite solidSprite = LoadRankBadgeSprite(RankBadgeSpriteGenerator.SolidSpriteName);
            Sprite glowSprite = LoadRankBadgeSprite(RankBadgeSpriteGenerator.GlowSpriteName);
            Sprite progressSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            if (progressSprite == null)
                throw new FileNotFoundException(
                    "ArenaSelectSceneBuilder: builtin UI sprite missing for the rank progress bar.");

            var badgeGo = new GameObject("RankBadge", typeof(RectTransform), typeof(RankBadge));
            badgeGo.transform.SetParent(rootRt, false);
            var badgeRt = (RectTransform)badgeGo.transform;
            StretchHalf(badgeRt, new Vector2(0.5f, 0f), Vector2.one);

            Image glow = CreateImage(badgeRt, "Glow", glowSprite);
            SetFixedRect(glow.rectTransform, new Vector2(40f, 0f), new Vector2(80f, 80f));

            Image outerHex = CreateImage(badgeRt, "OuterHex", solidSprite);
            SetFixedRect(outerHex.rectTransform, new Vector2(40f, 0f), new Vector2(64f, 64f));

            Image innerFace = CreateImage(badgeRt, "InnerFace", solidSprite);
            SetFixedRect(innerFace.rectTransform, new Vector2(40f, 0f), new Vector2(50f, 50f));
            innerFace.color = palette.DarkSurface;

            TextMeshProUGUI tierNumeral = CreateText(
                badgeRt, "TierNumeral", string.Empty, 64f, 40f, 24f, font,
                TextAlignmentOptions.Center);
            SetFixedRect(tierNumeral.rectTransform, new Vector2(40f, 0f), new Vector2(64f, 40f));
            tierNumeral.textWrappingMode = TextWrappingModes.NoWrap;

            TextMeshProUGUI rankName = CreateText(
                badgeRt, "RankName", string.Empty, 360f, 34f, 30f, font,
                TextAlignmentOptions.MidlineLeft);
            SetLeftFixedRect(rankName.rectTransform, new Vector2(88f, 13f), new Vector2(360f, 34f));
            rankName.textWrappingMode = TextWrappingModes.NoWrap;

            Image progressTrack = CreateImage(badgeRt, "ProgressTrack", progressSprite);
            SetLeftFixedRect(progressTrack.rectTransform, new Vector2(88f, -17f), new Vector2(210f, 3f));
            progressTrack.type = Image.Type.Simple;
            progressTrack.preserveAspect = false;

            Image progressFill = CreateImage(progressTrack.transform, "ProgressFill", progressSprite);
            StretchFull(progressFill.rectTransform);
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            progressFill.preserveAspect = false;

            var rankBadge = badgeGo.GetComponent<RankBadge>();
            var badgeSo = new SerializedObject(rankBadge);
            badgeSo.FindProperty("_glow").objectReferenceValue = glow;
            badgeSo.FindProperty("_outerHex").objectReferenceValue = outerHex;
            badgeSo.FindProperty("_innerFace").objectReferenceValue = innerFace;
            badgeSo.FindProperty("_tierNumeral").objectReferenceValue = tierNumeral;
            badgeSo.FindProperty("_rankName").objectReferenceValue = rankName;
            badgeSo.FindProperty("_progressTrack").objectReferenceValue = progressTrack;
            badgeSo.FindProperty("_progressFill").objectReferenceValue = progressFill;
            badgeSo.ApplyModifiedPropertiesWithoutUndo();
            rankBadge.SetRank(RankHelper.GetProgress(0));
            EditorUtility.SetDirty(rankBadge);

            return (coins, rankBadge);
        }

        private static Sprite LoadRankBadgeSprite(string spriteName)
        {
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(RankBadgeSpriteGenerator.AtlasPath)
                .OfType<Sprite>()
                .FirstOrDefault(candidate => candidate.name == spriteName);
            if (sprite == null)
            {
                throw new FileNotFoundException(
                    $"ArenaSelectSceneBuilder: sprite '{spriteName}' missing from " +
                    $"'{RankBadgeSpriteGenerator.AtlasPath}'. Run RankBadgeSpriteGenerator first.");
            }

            return sprite;
        }

        private static ArenaCard BuildArenaCard(Transform contentRt, TMP_FontAsset font, ThemePalette palette)
        {
            var go = new GameObject("ArenaCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel));
            go.transform.SetParent(contentRt, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(760f, 1100f);
            rt.anchoredPosition = new Vector2(0f, 40f);

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(StyleFactory.ArenaCardForArena(CapySwarm.Types.ArenaId.Mall, locked: false));

            // Card interior background — poster material assigned at runtime by ArenaCard.SetData.
            var bgGo = new GameObject("CardBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgGo.transform.SetParent(panel.ContentRect, false);
            StretchFull((RectTransform)bgGo.transform);
            var cardBackground = bgGo.GetComponent<Image>();
            // A null sprite makes uGUI emit an all-zero UV quad (GenerateSimpleSprite's fallback),
            // which would collapse the poster shader's procedural UV-space math to one flat color.
            // The poster shader never samples _MainTex, so the sprite's own pixels don't matter — only
            // a real, non-degenerate 0..1 UV span does. Simple (not Sliced) keeps that span uniform
            // across the whole rect; a plain builtin UI sprite is the build-safe source (no project
            // asset dependency), same convention SettingsModalPrefabBuilder already uses for uGUI
            // Image sprites elsewhere in this folder.
            cardBackground.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            cardBackground.type = Image.Type.Simple;
            cardBackground.color = Color.white;
            // Push behind the text/button children built below (later siblings render on top in uGUI).

            Shader posterShader = AssetDatabase.LoadAssetAtPath<Shader>(PosterShaderPath);
            if (posterShader == null)
                throw new FileNotFoundException(
                    $"ArenaSelectSceneBuilder: poster shader not found at '{PosterShaderPath}'.");

            // Thumbnail region: inserted immediately after CardBackground in sibling order, so it
            // renders above the poster background and below every text/lock/button sibling built
            // after it, with no extra SetSiblingIndex call needed.
            var thumbGo = new GameObject("ThumbnailImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            thumbGo.transform.SetParent(panel.ContentRect, false);
            var thumbRt = (RectTransform)thumbGo.transform;
            thumbRt.anchorMin = new Vector2(0.5f, 1f);
            thumbRt.anchorMax = new Vector2(0.5f, 1f);
            thumbRt.pivot = new Vector2(0.5f, 1f);
            thumbRt.sizeDelta = new Vector2(620f, 620f);
            thumbRt.anchoredPosition = new Vector2(0f, -200f);
            var thumbnailImage = thumbGo.GetComponent<Image>();
            thumbnailImage.preserveAspect = true;
            thumbnailImage.raycastTarget = false;
            // Authored disabled with no sprite: ArenaCard.SetData enables it once a real sprite
            // resolves, so leaving it enabled here would let a blank white 620x620 quad render for
            // one frame before the first SetData call.
            thumbnailImage.enabled = false;

            var thumbEntries = new ArenaCard.ArenaThumbEntry[ThumbnailAssets.Length];
            for (int i = 0; i < ThumbnailAssets.Length; i++)
            {
                (ArenaId id, string path) = ThumbnailAssets[i];
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null)
                    throw new FileNotFoundException(
                        $"ArenaSelectSceneBuilder: thumbnail sprite not found at '{path}' for {id} (run the arena thumbnail import first).");
                thumbEntries[i] = new ArenaCard.ArenaThumbEntry { Id = id, Sprite = sprite };
            }

            var nameText = CreateText(panel.ContentRect, "NameText", "Arena", 700f, 70f, palette.SizeScale.XL, font, TextAlignmentOptions.Center);
            nameText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            nameText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            nameText.rectTransform.anchoredPosition = new Vector2(0f, -60f);

            var difficultyText = CreateText(panel.ContentRect, "DifficultyText", "* EASY", 700f, 44f, palette.SizeScale.SM, font, TextAlignmentOptions.Center);
            difficultyText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            difficultyText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            difficultyText.rectTransform.anchoredPosition = new Vector2(0f, -110f);
            difficultyText.color = palette.NeonCyan;

            var bestScoreText = CreateText(panel.ContentRect, "BestScoreText", "BEST: 0", 700f, 40f, palette.SizeScale.SM, font, TextAlignmentOptions.Center);
            bestScoreText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            bestScoreText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            bestScoreText.rectTransform.anchoredPosition = new Vector2(0f, -152f);
            bestScoreText.color = Color.white;

            Button playButton = BuildPlayButton(panel.ContentRect, font, palette);

            (GameObject lockOverlay, TextMeshProUGUI lockText) = BuildLockOverlay(panel.ContentRect, font, palette);

            var arenaCard = go.AddComponent<ArenaCard>();
            var so = new SerializedObject(arenaCard);
            so.FindProperty("_framePanel").objectReferenceValue = panel;
            so.FindProperty("_cardBackground").objectReferenceValue = cardBackground;
            so.FindProperty("_posterShader").objectReferenceValue = posterShader;
            so.FindProperty("_thumbnailImage").objectReferenceValue = thumbnailImage;
            var thumbEntriesProp = so.FindProperty("_thumbEntries");
            thumbEntriesProp.arraySize = thumbEntries.Length;
            for (int i = 0; i < thumbEntries.Length; i++)
            {
                var element = thumbEntriesProp.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Id").enumValueIndex = (int)thumbEntries[i].Id;
                element.FindPropertyRelative("Sprite").objectReferenceValue = thumbEntries[i].Sprite;
            }
            so.FindProperty("_nameText").objectReferenceValue = nameText;
            so.FindProperty("_difficultyText").objectReferenceValue = difficultyText;
            so.FindProperty("_bestScoreText").objectReferenceValue = bestScoreText;
            so.FindProperty("_lockOverlay").objectReferenceValue = lockOverlay;
            so.FindProperty("_lockText").objectReferenceValue = lockText;
            so.FindProperty("_playButton").objectReferenceValue = playButton;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(arenaCard);

            return arenaCard;
        }

        private static Button BuildPlayButton(Transform parent, TMP_FontAsset font, ThemePalette palette)
        {
            var go = new GameObject("PlayButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button), typeof(AnimatedButton));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(360f, 120f);
            rt.anchoredPosition = new Vector2(0f, 60f);

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(palette.BtnNormal);

            var image = go.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None; // GlowPanel owns the visual, including the disabled/locked look via ArenaCard.SetData re-styling the frame.

            // ArenaCard restyles the card frame, not this Play panel — AnimatedButton owns its own
            // GlowPanel styling here (not owner-styled) so Play still gets its disabled look.
            var animatedButton = go.GetComponent<AnimatedButton>();
            var animatedSo = new SerializedObject(animatedButton);
            animatedSo.FindProperty("_glowPanel").objectReferenceValue = panel;
            animatedSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(animatedButton);

            var label = CreateText(panel.ContentRect, "Label", "PLAY", 0f, 0f, palette.SizeScale.MD, font, TextAlignmentOptions.Center);
            StretchFull(label.rectTransform);
            label.color = palette.ButtonFontColor;
            label.fontStyle = FontStyles.Bold;

            return button;
        }

        private static (GameObject overlay, TextMeshProUGUI text) BuildLockOverlay(Transform parent, TMP_FontAsset font, ThemePalette palette)
        {
            var go = new GameObject("LockOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            StretchFull((RectTransform)go.transform);

            var scrim = go.GetComponent<Image>();
            scrim.color = new Color(0f, 0f, 0f, 0.75f);
            scrim.raycastTarget = true; // locked cards must not let taps fall through to whatever is behind the scrim.

            var text = CreateText(go.transform, "LockText", string.Empty, 640f, 300f, palette.SizeScale.SM, font, TextAlignmentOptions.Center);
            text.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            text.rectTransform.anchoredPosition = Vector2.zero;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.color = Color.white;

            go.SetActive(false); // ArenaCard.SetData toggles this per-arena.
            return (go, text);
        }

        // ==================== arrows / index / status ====================

        private static (Button prev, Button next) BuildArrows(Transform contentRt, TMP_FontAsset font)
        {
            Button prev = CreateArrowButton(contentRt, "PrevButton", "<", new Vector2(0f, 0.5f), new Vector2(40f, 0f), font);
            Button next = CreateArrowButton(contentRt, "NextButton", ">", new Vector2(1f, 0.5f), new Vector2(-40f, 0f), font);
            return (prev, next);
        }

        private static Button CreateArrowButton(Transform parent, string name, string label, Vector2 anchor, Vector2 anchoredPosition, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(80f, 80f);
            rt.anchoredPosition = anchoredPosition;

            var image = go.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.16f);

            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            go.AddComponent<AnimatedButton>(); // no GlowPanel on this plain arrow — _glowPanel stays null, scale + haptics only.

            var text = CreateText(go.transform, "Label", label, 80f, 80f, 32f, font, TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);

            return button;
        }

        private static TextMeshProUGUI BuildIndexText(Transform contentRt, TMP_FontAsset font)
        {
            var text = CreateText(contentRt, "IndexText", "1 / 6", 200f, 44f, 20f, font, TextAlignmentOptions.Center);
            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, BottomNavHeight + 60f);
            return text;
        }

        private static TextMeshProUGUI BuildStatusText(Transform contentRt, TMP_FontAsset font, ThemePalette palette)
        {
            var text = CreateText(contentRt, "StatusText", string.Empty, 800f, 44f, palette.SizeScale.SM, font, TextAlignmentOptions.Center);
            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, BottomNavHeight + 16f);
            text.color = palette.NeonCyan;
            return text;
        }

        // ==================== mode toggle (hidden — Battle force-set) ====================

        private static ModeToggle BuildModeToggle(Transform contentRt, TMP_FontAsset font, ThemePalette palette)
        {
            var rootGo = new GameObject("ModeToggle", typeof(RectTransform));
            rootGo.transform.SetParent(contentRt, false);
            var rootRt = (RectTransform)rootGo.transform;
            rootRt.anchorMin = new Vector2(0.5f, 1f);
            rootRt.anchorMax = new Vector2(0.5f, 1f);
            rootRt.pivot = new Vector2(0.5f, 1f);
            rootRt.sizeDelta = new Vector2(320f, 70f);
            rootRt.anchoredPosition = new Vector2(0f, -20f);

            var layout = rootGo.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            (Button arcadeButton, GlowPanel arcadePanel) = CreateModePill(rootRt, "ArcadePill", "Arcade", font);
            (Button endlessButton, GlowPanel endlessPanel) = CreateModePill(rootRt, "EndlessPill", "Battle", font);

            var modeToggle = rootGo.AddComponent<ModeToggle>();
            var so = new SerializedObject(modeToggle);
            so.FindProperty("_arcadeButton").objectReferenceValue = arcadeButton;
            so.FindProperty("_endlessButton").objectReferenceValue = endlessButton;
            so.FindProperty("_arcadePanel").objectReferenceValue = arcadePanel;
            so.FindProperty("_endlessPanel").objectReferenceValue = endlessPanel;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(modeToggle);

            rootGo.SetActive(false);

            return modeToggle;
        }

        private static (Button, GlowPanel) CreateModePill(Transform parent, string name, string label, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button), typeof(AnimatedButton));
            go.transform.SetParent(parent, false);

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(GlowStyle.None);

            var image = go.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;

            // ModeToggle rewrites this pill's own GlowPanel style (selected/unselected) — owner-styled
            // so AnimatedButton never fights it, but still drives scale + haptics.
            var animatedButton = go.GetComponent<AnimatedButton>();
            var animatedSo = new SerializedObject(animatedButton);
            animatedSo.FindProperty("_glowPanel").objectReferenceValue = panel;
            animatedSo.FindProperty("_ownerStyled").boolValue = true;
            animatedSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(animatedButton);

            var text = CreateText(panel.ContentRect, "Label", label, 0f, 0f, 18f, font, TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);

            return (button, panel);
        }

        // ==================== bottom nav (mirrors MainMenuSceneBuilder's own — no shared base) ====================

        private static BottomNavBar BuildBottomNavBar(Transform contentRt, TMP_FontAsset font, ThemePalette palette)
        {
            var rootGo = new GameObject("BottomNavBar", typeof(RectTransform));
            rootGo.transform.SetParent(contentRt, false);
            var rootRt = (RectTransform)rootGo.transform;
            rootRt.anchorMin = new Vector2(0f, 0f);
            rootRt.anchorMax = new Vector2(1f, 0f);
            rootRt.pivot = new Vector2(0.5f, 0f);
            rootRt.sizeDelta = new Vector2(0f, BottomNavHeight);
            rootRt.anchoredPosition = Vector2.zero;

            var barImage = rootGo.AddComponent<Image>();
            barImage.color = palette.BottomNavBg;
            barImage.raycastTarget = false;

            var layout = rootGo.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 12, 12);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            (Button homeButton, GlowPanel homePanel, TextMeshProUGUI homeLabel) = CreateNavTab(rootRt, "HomeTab", "Home", font);
            (Button skinsButton, GlowPanel skinsPanel, TextMeshProUGUI skinsLabel) = CreateNavTab(rootRt, "SkinsTab", "Skins", font);
            (Button settingsButton, GlowPanel settingsPanel, TextMeshProUGUI settingsLabel) = CreateNavTab(rootRt, "SettingsTab", "Settings", font);

            var navBar = rootGo.AddComponent<BottomNavBar>();
            var so = new SerializedObject(navBar);
            so.FindProperty("_homeButton").objectReferenceValue = homeButton;
            so.FindProperty("_skinsButton").objectReferenceValue = skinsButton;
            so.FindProperty("_settingsButton").objectReferenceValue = settingsButton;
            so.FindProperty("_homePanel").objectReferenceValue = homePanel;
            so.FindProperty("_skinsPanel").objectReferenceValue = skinsPanel;
            so.FindProperty("_settingsPanel").objectReferenceValue = settingsPanel;
            so.FindProperty("_homeLabel").objectReferenceValue = homeLabel;
            so.FindProperty("_skinsLabel").objectReferenceValue = skinsLabel;
            so.FindProperty("_settingsLabel").objectReferenceValue = settingsLabel;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(navBar);

            return navBar;
        }

        private static (Button button, GlowPanel panel, TextMeshProUGUI label) CreateNavTab(Transform parent, string name, string label, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button), typeof(AnimatedButton));
            go.transform.SetParent(parent, false);

            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(GlowStyle.None);

            var image = go.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;

            // BottomNavBar rewrites this tab's own GlowPanel style (selected/unselected) — owner-styled
            // so AnimatedButton never fights it, but still drives scale + haptics.
            var animatedButton = go.GetComponent<AnimatedButton>();
            var animatedSo = new SerializedObject(animatedButton);
            animatedSo.FindProperty("_glowPanel").objectReferenceValue = panel;
            animatedSo.FindProperty("_ownerStyled").boolValue = true;
            animatedSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(animatedButton);

            var text = CreateText(panel.ContentRect, "Label", label, 0f, 0f, 22f, font, TextAlignmentOptions.Center);
            StretchFull(text.rectTransform);

            return (button, panel, text);
        }

        private static void BuildEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        // ==================== build settings ====================

        private static void RegisterSceneInBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath))
                return;
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ==================== small uGUI/TMP helpers (mirrors MainMenuSceneBuilder's) ====================

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchHalf(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Image CreateImage(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private static void SetFixedRect(RectTransform rt, Vector2 anchoredPosition, Vector2 size)
        {
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;
        }

        private static void SetLeftFixedRect(RectTransform rt, Vector2 anchoredPosition, Vector2 size)
        {
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float width, float height,
            float fontSize, TMP_FontAsset font, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.text = text;
            tmp.alignment = alignment;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
