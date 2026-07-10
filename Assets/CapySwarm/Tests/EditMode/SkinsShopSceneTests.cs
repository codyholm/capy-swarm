namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using NUnit.Framework;
    using TMPro;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.UI;

    /// <summary>
    /// The <c>SkinsShop.unity</c> scene authored by
    /// <see cref="Editor.Build.SkinsShopSceneBuilder"/> loads headless without exceptions, carries the
    /// expected root hierarchy, has every <see cref="SkinsShopController"/>/<see cref="BottomNavBar"/>
    /// serialized reference wired, and has no missing-script GameObjects. Mirrors
    /// <c>ArenaSelectSceneTests</c>'/<c>MainMenuSceneTests</c>' conventions exactly.
    /// </summary>
    [TestFixture]
    public sealed class SkinsShopSceneTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/SkinsShop.unity";
        private const string ArtCatalogPath = "Assets/CapySwarm/Content/Prefabs/ArtCatalog.asset";

        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(File.Exists(ScenePath), $"SkinsShop scene missing at {ScenePath} (run SkinsShopSceneBuilder.BuildAll).");
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);
        }

        [Test]
        public void SkinsShopScene_HasExpectedRootHierarchy()
        {
            var roots = _scene.GetRootGameObjects().Select(g => g.name).ToArray();
            CollectionAssert.Contains(roots, "Camera");
            CollectionAssert.Contains(roots, "Canvas");
            CollectionAssert.Contains(roots, "EventSystem");
            CollectionAssert.Contains(roots, "SkinsShopController");
        }

        [Test]
        public void SkinsShopScene_HasCameraWithAudioListener()
        {
            var camera = FindInScene<Camera>();
            Assert.IsNotNull(camera, "scene must contain a Camera.");
            Assert.IsNotNull(camera.GetComponent<AudioListener>(),
                "the Camera must carry an AudioListener — a standalone Single-loaded scene with none " +
                "leaves AudioManager silent (same trap GameSceneBuilder/MainMenuSceneBuilder's Camera fixes).");
        }

        [Test]
        public void SkinsShopScene_HasEventSystem()
        {
            Assert.IsNotNull(FindInScene<UnityEngine.EventSystems.EventSystem>(),
                "scene must contain an EventSystem for uGUI input to work at all.");
        }

        [Test]
        public void SkinsShopScene_HasBackgroundGradient()
        {
            var gradient = FindInScene<BackgroundGradient>();
            Assert.IsNotNull(gradient, "scene must contain a BackgroundGradient.");
            Assert.IsNotNull(gradient.GetComponent<Image>(), "BackgroundGradient must carry an Image.");
        }

        [Test]
        public void SkinsShopScene_HasSafeAreaFitter()
        {
            Assert.IsNotNull(FindInScene<SafeAreaFitter>(), "scene must contain a SafeAreaFitter on its content root.");
        }

        [Test]
        public void SkinsShopScene_HasPatternOverlay_TiledOnBackgroundWithLabModulateAlpha()
        {
            var background = FindInScene<BackgroundGradient>();
            Assert.IsNotNull(background, "scene must contain a BackgroundGradient.");

            Transform patternOverlay = background.transform.Find("PatternOverlay");
            Assert.IsNotNull(patternOverlay, "Background must have a PatternOverlay child.");
            Assert.IsTrue(patternOverlay.gameObject.activeSelf, "PatternOverlay must be active — always on, never gated.");

            var image = patternOverlay.GetComponent<Image>();
            Assert.IsNotNull(image, "PatternOverlay must carry an Image.");
            Assert.AreEqual(Image.Type.Tiled, image.type, "PatternOverlay must tile, not stretch.");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/UI/Patterns/pattern_34.png"), image.sprite,
                "PatternOverlay must use the pattern_34 sprite.");
            Assert.AreEqual(new Color(1f, 1f, 1f, 0.005f), image.color,
                "PatternOverlay must use the approved linear-space opacity.");
            Assert.IsFalse(image.raycastTarget, "PatternOverlay must not intercept input.");
        }

        [Test]
        public void SkinsShopScene_HasAmbientParticles_WithParticleSpriteWired()
        {
            var particles = FindInScene<AmbientParticlesUI>();
            Assert.IsNotNull(particles, "scene must contain an AmbientParticlesUI.");

            var so = new SerializedObject(particles);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/UI/Particles/circle_05.png"),
                so.FindProperty("_particleSprite").objectReferenceValue,
                "AmbientParticlesUI._particleSprite must be wired to the circle_05 sprite.");
        }

        [Test]
        public void SkinsShopScene_BackgroundPatternAndParticles_AreOrderedBelowContent()
        {
            GameObject canvas = FindGameObjectInScene("Canvas");
            Assert.IsNotNull(canvas, "scene must contain a Canvas.");

            var siblingNames = canvas.transform.Cast<Transform>().Select(t => t.name).ToList();
            int backgroundIndex = siblingNames.IndexOf("Background");
            int particlesIndex = siblingNames.IndexOf("AmbientParticles");
            int contentIndex = siblingNames.IndexOf("Content");

            Assert.IsTrue(backgroundIndex >= 0 && particlesIndex >= 0 && contentIndex >= 0,
                "Canvas must directly parent Background, AmbientParticles, and Content.");
            Assert.Less(backgroundIndex, particlesIndex, "AmbientParticles must render above Background.");
            Assert.Less(particlesIndex, contentIndex, "Content must render above AmbientParticles.");
        }

        [Test]
        public void SkinsShopScene_HasTwoColumnGridUsingSharedSkinCardMetrics()
        {
            var grid = FindInScene<GridLayoutGroup>();
            Assert.IsNotNull(grid, "scene must contain a two-column GridLayoutGroup for the skins grid.");
            Assert.AreEqual(GridLayoutGroup.Constraint.FixedColumnCount, grid.constraint);
            Assert.AreEqual(2, grid.constraintCount);
            Assert.AreEqual(
                new Vector2(MenuSurfaceLayout.SkinCardWidth, MenuSurfaceLayout.SkinCardHeight),
                grid.cellSize);
            Assert.AreEqual(
                new Vector2(MenuSurfaceLayout.SkinGridGap, MenuSurfaceLayout.SkinGridGap),
                grid.spacing);

            RectTransform gridRect = (RectTransform)grid.transform;
            const int columns = 2;
            int rows = (Skins.DefaultSkins.Count + columns - 1) / columns;
            Assert.AreEqual(10, Skins.DefaultSkins.Count);
            Assert.AreEqual(
                new Vector2(
                    columns * MenuSurfaceLayout.SkinCardWidth + (columns - 1) * MenuSurfaceLayout.SkinGridGap,
                    rows * MenuSurfaceLayout.SkinCardHeight + (rows - 1) * MenuSurfaceLayout.SkinGridGap),
                gridRect.sizeDelta);
        }

        [Test]
        public void SkinsShopScene_SkinsShopControllerReferences_AreAllWired()
        {
            var controller = FindInScene<SkinsShopController>();
            Assert.IsNotNull(controller, "scene root 'SkinsShopController' must carry a SkinsShopController.");

            var so = new SerializedObject(controller);
            Assert.IsNotNull(so.FindProperty("_coinsLabel").objectReferenceValue, "SkinsShopController._coinsLabel not wired.");
            Assert.IsNotNull(so.FindProperty("_skinsGrid").objectReferenceValue, "SkinsShopController._skinsGrid not wired.");
            Assert.IsNotNull(so.FindProperty("_skinCardPrefab").objectReferenceValue, "SkinsShopController._skinCardPrefab not wired.");
            Assert.AreSame(
                AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalogPath),
                so.FindProperty("_artCatalog").objectReferenceValue,
                "SkinsShopController._artCatalog must use the production ArtCatalog asset.");
            Assert.IsNotNull(so.FindProperty("_backButton").objectReferenceValue, "SkinsShopController._backButton not wired.");
            Assert.IsNotNull(so.FindProperty("_bottomNav").objectReferenceValue, "SkinsShopController._bottomNav not wired.");
            Assert.IsNotNull(so.FindProperty("_homeTabButton").objectReferenceValue, "SkinsShopController._homeTabButton not wired.");
            Assert.IsNotNull(so.FindProperty("_skinsTabButton").objectReferenceValue, "SkinsShopController._skinsTabButton not wired.");
            Assert.IsNotNull(so.FindProperty("_settingsTabButton").objectReferenceValue, "SkinsShopController._settingsTabButton not wired.");
            Assert.IsNotNull(so.FindProperty("_settingsModalPrefab").objectReferenceValue, "SkinsShopController._settingsModalPrefab not wired.");
            Assert.IsNotNull(so.FindProperty("_modalRoot").objectReferenceValue, "SkinsShopController._modalRoot not wired.");
            Assert.IsNotNull(so.FindProperty("_confirmModalPrefab").objectReferenceValue, "SkinsShopController._confirmModalPrefab not wired.");
        }

        [Test]
        public void SkinsShopScene_SkinCardPrefabReference_IsASkinCardPrefabAsset()
        {
            var controller = FindInScene<SkinsShopController>();
            var so = new SerializedObject(controller);
            var skinCardPrefab = (GameObject)so.FindProperty("_skinCardPrefab").objectReferenceValue;
            Assert.IsNotNull(skinCardPrefab.GetComponent<SkinCard>(), "SkinsShopController._skinCardPrefab must carry a SkinCard component.");
        }

        [Test]
        public void SkinsShopScene_ConfirmModalPrefabReference_IsAConfirmModalPrefabAsset()
        {
            var controller = FindInScene<SkinsShopController>();
            var so = new SerializedObject(controller);
            var confirmModalPrefab = (GameObject)so.FindProperty("_confirmModalPrefab").objectReferenceValue;
            Assert.IsNotNull(confirmModalPrefab.GetComponent<ConfirmModal>(), "SkinsShopController._confirmModalPrefab must carry a ConfirmModal component.");
        }

        [Test]
        public void SkinsShopScene_BottomNavBarReferences_AreAllWired()
        {
            var navBar = FindInScene<BottomNavBar>();
            Assert.IsNotNull(navBar, "scene must contain a BottomNavBar.");

            var so = new SerializedObject(navBar);
            Assert.IsNotNull(so.FindProperty("_homeButton").objectReferenceValue, "BottomNavBar._homeButton not wired.");
            Assert.IsNotNull(so.FindProperty("_skinsButton").objectReferenceValue, "BottomNavBar._skinsButton not wired.");
            Assert.IsNotNull(so.FindProperty("_settingsButton").objectReferenceValue, "BottomNavBar._settingsButton not wired.");
            Assert.IsNotNull(so.FindProperty("_homePanel").objectReferenceValue, "BottomNavBar._homePanel not wired.");
            Assert.IsNotNull(so.FindProperty("_skinsPanel").objectReferenceValue, "BottomNavBar._skinsPanel not wired.");
            Assert.IsNotNull(so.FindProperty("_settingsPanel").objectReferenceValue, "BottomNavBar._settingsPanel not wired.");
            Assert.IsNotNull(so.FindProperty("_homeLabel").objectReferenceValue, "BottomNavBar._homeLabel not wired.");
            Assert.IsNotNull(so.FindProperty("_skinsLabel").objectReferenceValue, "BottomNavBar._skinsLabel not wired.");
            Assert.IsNotNull(so.FindProperty("_settingsLabel").objectReferenceValue, "BottomNavBar._settingsLabel not wired.");
        }

        [Test]
        public void SkinsShopScene_BackButtonAndNavTabs_MeetMinimumTouchTargetSize()
        {
            // 44px minimum (ThemePalette.MinTouchTargetPx) — same permanent audit
            // convention as MainMenuSceneTests'/ArenaSelectSceneTests' equivalent test.
            float minSize = ThemePalette.Load().MinTouchTargetPx;

            Canvas.ForceUpdateCanvases();

            foreach (var button in _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)))
            {
                var rect = ((RectTransform)button.transform).rect;
                Assert.GreaterOrEqual(rect.height, minSize, $"Button '{button.name}' height {rect.height}px is below the {minSize}px touch-target minimum.");
            }
        }

        // ==================== emoji parity / tofu ====================

        [Test]
        public void SkinsShopScene_TitleText_MatchesLabStringWithEmojiRestored()
        {
            var titleText = _scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<TextMeshProUGUI>(true))
                .First(t => t.gameObject.name == "TitleText");

            Assert.AreEqual(EmojiTextUtil.Sanitize("👗 SKINS SHOP"), titleText.text);
        }

        [Test]
        public void SkinsShopScene_CoinsLabel_BakedTextMatchesLabString_NoRawEmojiLiteral()
        {
            var controller = FindInScene<SkinsShopController>();
            var so = new SerializedObject(controller);
            var coinsLabel = (TextMeshProUGUI)so.FindProperty("_coinsLabel").objectReferenceValue;

            Assert.AreEqual(EmojiTextUtil.Sanitize("💰 0"), coinsLabel.text,
                "CoinsLabel's design-time bake must go through EmojiTextUtil.Apply, not a raw '💰 0' " +
                "literal — a raw literal is exactly the QA-20 tofu bug (Edit-Mode captures never run " +
                "SkinsShopController.OnEnable, so this baked value is what actually renders).");
        }

        [Test]
        public void SkinsShopScene_CoinsLabel_RendersNoTofu_EveryCharacterResolvesInFontOrSpriteAsset()
        {
            // QA-20 pin: the coins label showed a literal missing-glyph tofu box under Edit-Mode
            // capture (see SkinsShopSceneBuilder.BuildCoinsLabel's doc). Mirrors
            // EmojiTextUtilTests.Apply_RendersEmojiBearingString_WithNoMissingGlyphWarnings's proof
            // technique exactly (log-warning capture + characterInfo.elementType), applied to the
            // REAL baked scene component rather than a scratch TMP object.
            var controller = FindInScene<SkinsShopController>();
            var so = new SerializedObject(controller);
            var coinsLabel = (TextMeshProUGUI)so.FindProperty("_coinsLabel").objectReferenceValue;

            Canvas.ForceUpdateCanvases();

            var warnings = new List<string>();
            void Handler(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Warning || type == LogType.Error)
                    warnings.Add(condition);
            }

            Application.logMessageReceived += Handler;
            try
            {
                coinsLabel.ForceMeshUpdate();
            }
            finally
            {
                Application.logMessageReceived -= Handler;
            }

            foreach (var warning in warnings)
            {
                bool isGlyphWarning = warning.Contains("was not found") || warning.Contains("missing") || warning.Contains("Missing");
                Assert.IsFalse(isGlyphWarning, $"CoinsLabel produced a missing-glyph warning: {warning}");
            }

            TMP_TextInfo textInfo = coinsLabel.textInfo;
            Assert.IsNotNull(textInfo);

            bool foundSpriteElement = false;
            for (int i = 0; i < textInfo.characterCount; i++)
            {
                var info = textInfo.characterInfo[i];
                if (info.elementType == TMP_TextElementType.Sprite)
                {
                    Assert.IsTrue(info.isVisible, "CoinsLabel's money-bag sprite glyph resolved but is not visible — tofu-equivalent failure.");
                    foundSpriteElement = true;
                }
            }
            Assert.IsTrue(foundSpriteElement, "CoinsLabel must submit a real sprite glyph for its money-bag icon (not tofu/plain text).");
        }

        [Test]
        public void SkinsShopScene_NoGameObjectHasAMissingScript()
        {
            GameSceneTests.AssertNoMissingScripts(_scene);
        }

        [Test]
        public void SkinsShopScene_IsRegisteredInBuildSettings()
        {
            bool registered = EditorBuildSettings.scenes.Any(s => s.path == ScenePath && s.enabled);
            Assert.IsTrue(registered, "SkinsShop.unity must be registered (and enabled) in EditorBuildSettings.");
        }

        // ==================== animated button wiring ====================

        [Test]
        public void SkinsShopScene_EveryButton_HasAnimatedButton()
        {
            var buttons = _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)).ToArray();
            Assert.IsTrue(buttons.Length > 0, "scene must contain at least one Button.");
            foreach (var button in buttons)
            {
                Assert.IsNotNull(button.GetComponent<AnimatedButton>(),
                    $"Button '{button.name}' must carry an AnimatedButton for shared press/release feedback.");
            }
        }

        [Test]
        public void SkinsShopScene_BackButton_AnimatedButtonHasGlowPanelWiredAndIsOwnerStyled()
        {
            var backButton = FindButtonByName("BackButton");
            var so = new SerializedObject(backButton.GetComponent<AnimatedButton>());

            Assert.AreSame(backButton.GetComponent<GlowPanel>(), so.FindProperty("_glowPanel").objectReferenceValue,
                "BackButton's AnimatedButton._glowPanel must reference its own GlowPanel.");
            Assert.IsTrue(so.FindProperty("_ownerStyled").boolValue,
                "BackButton is authored with the cyan btn_secondary family, which StyleFactory.ButtonStyle " +
                "doesn't know about (it only maps the gold btn_normal/hover/pressed/disabled family) — " +
                "AnimatedButton must drive scale/haptics only and never restyle this GlowPanel.");
        }

        [Test]
        public void SkinsShopScene_BottomNavTabs_AnimatedButtonIsOwnerStyledWithGlowPanelWired()
        {
            foreach (var tabName in new[] { "HomeTab", "SkinsTab", "SettingsTab" })
            {
                var tab = FindButtonByName(tabName);
                var so = new SerializedObject(tab.GetComponent<AnimatedButton>());

                Assert.AreSame(tab.GetComponent<GlowPanel>(), so.FindProperty("_glowPanel").objectReferenceValue,
                    $"{tabName}'s AnimatedButton._glowPanel must reference its own GlowPanel.");
                Assert.IsTrue(so.FindProperty("_ownerStyled").boolValue,
                    $"{tabName} is a BottomNavBar tab — its AnimatedButton must be owner-styled so BottomNavBar's own restyling wins.");
            }
        }

        [Test]
        public void SkinsShopScene_BackAndBottomTabs_HaveIndependentFocusIndicators()
        {
            foreach (string buttonName in new[] { "BackButton", "HomeTab", "SkinsTab", "SettingsTab" })
            {
                Button button = FindButtonByName(buttonName);
                Assert.AreEqual(Navigation.Mode.Explicit, button.navigation.mode,
                    $"{buttonName} must await runtime links without falling back to spatial navigation.");
                ScrollFocusTarget focusTarget = button.GetComponent<ScrollFocusTarget>();
                Assert.IsNotNull(focusTarget, $"{buttonName} must carry independent focus chrome.");

                var serialized = new SerializedObject(focusTarget);
                Assert.IsNull(serialized.FindProperty("_owner").objectReferenceValue);
                Assert.IsFalse(serialized.FindProperty("_applyGlowStyles").boolValue);
                var indicator = (GameObject)serialized.FindProperty("_focusIndicator").objectReferenceValue;
                Assert.IsNotNull(indicator);
                Assert.IsFalse(indicator.activeSelf);
                Assert.AreEqual(4, indicator.GetComponentsInChildren<Image>(true).Length);
            }
        }

        private Button FindButtonByName(string name)
        {
            return _scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Button>(true))
                .First(b => b.gameObject.name == name);
        }

        private T FindInScene<T>() where T : Component
        {
            foreach (var root in _scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }
            return null;
        }

        private GameObject FindGameObjectInScene(string name)
        {
            return _scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(transform => transform.name == name)
                ?.gameObject;
        }
    }
}
