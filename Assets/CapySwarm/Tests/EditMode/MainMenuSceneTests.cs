namespace CapySwarm.Tests
{
    using System.IO;
    using System.Linq;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;
    using CapySwarm.UI;

    /// <summary>
    /// The <c>MainMenu.unity</c> scene authored by
    /// <see cref="Editor.Build.MainMenuSceneBuilder"/> loads headless without exceptions, carries the
    /// expected root hierarchy, has every <see cref="MainMenuController"/>/<see cref="BottomNavBar"/>
    /// serialized reference wired, and has no missing-script GameObjects. Mirrors
    /// <c>GameSceneTests</c>' conventions exactly.
    /// </summary>
    [TestFixture]
    public sealed class MainMenuSceneTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";

        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(File.Exists(ScenePath), $"MainMenu scene missing at {ScenePath} (run MainMenuSceneBuilder.BuildAll).");
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);
        }

        [Test]
        public void MainMenuScene_HasExpectedRootHierarchy()
        {
            var roots = _scene.GetRootGameObjects().Select(g => g.name).ToArray();
            CollectionAssert.Contains(roots, "Camera");
            CollectionAssert.Contains(roots, "Canvas");
            CollectionAssert.Contains(roots, "EventSystem");
            CollectionAssert.Contains(roots, "MainMenuController");
        }

        [Test]
        public void MainMenuScene_HasCameraWithAudioListener()
        {
            var camera = FindInScene<Camera>();
            Assert.IsNotNull(camera, "scene must contain a Camera.");
            Assert.IsNotNull(camera.GetComponent<AudioListener>(),
                "the Camera must carry an AudioListener — a standalone Single-loaded scene with none " +
                "leaves AudioManager silent (same trap GameSceneBuilder's Camera fixes).");
        }

        [Test]
        public void MainMenuScene_HasEventSystem()
        {
            Assert.IsNotNull(FindInScene<UnityEngine.EventSystems.EventSystem>(),
                "scene must contain an EventSystem for uGUI input to work at all.");
        }

        [Test]
        public void MainMenuScene_HasBackgroundGradient()
        {
            var gradient = FindInScene<BackgroundGradient>();
            Assert.IsNotNull(gradient, "scene must contain a BackgroundGradient.");
            Assert.IsNotNull(gradient.GetComponent<Image>(), "BackgroundGradient must carry an Image.");
        }

        [Test]
        public void MainMenuScene_HasSafeAreaFitter()
        {
            Assert.IsNotNull(FindInScene<SafeAreaFitter>(), "scene must contain a SafeAreaFitter on its content root.");
        }

        [Test]
        public void MainMenuScene_HasPatternOverlay_TiledOnBackgroundWithLabModulateAlpha()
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
        public void MainMenuScene_HasAmbientParticles_WithParticleSpriteWired()
        {
            var particles = FindInScene<AmbientParticlesUI>();
            Assert.IsNotNull(particles, "scene must contain an AmbientParticlesUI.");

            var so = new SerializedObject(particles);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CapySwarm/Content/Art/UI/Particles/circle_05.png"),
                so.FindProperty("_particleSprite").objectReferenceValue,
                "AmbientParticlesUI._particleSprite must be wired to the circle_05 sprite.");
        }

        [Test]
        public void MainMenuScene_BackgroundPatternAndParticles_AreOrderedBelowContent()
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
        public void MainMenuScene_MainMenuControllerReferences_AreAllWired()
        {
            var controller = FindInScene<MainMenuController>();
            Assert.IsNotNull(controller, "scene root 'MainMenuController' must carry a MainMenuController.");

            var so = new SerializedObject(controller);
            Assert.IsNotNull(so.FindProperty("_tapArea").objectReferenceValue, "MainMenuController._tapArea not wired.");
            Assert.IsNotNull(so.FindProperty("_tapPrompt").objectReferenceValue, "MainMenuController._tapPrompt not wired.");
            Assert.IsNotNull(so.FindProperty("_versionLabel").objectReferenceValue, "MainMenuController._versionLabel not wired.");
            Assert.IsNotNull(so.FindProperty("_bottomNav").objectReferenceValue, "MainMenuController._bottomNav not wired.");
            Assert.IsNotNull(so.FindProperty("_settingsModalPrefab").objectReferenceValue, "MainMenuController._settingsModalPrefab not wired.");
            Assert.IsNotNull(so.FindProperty("_modalRoot").objectReferenceValue, "MainMenuController._modalRoot not wired.");
        }

        [Test]
        public void MainMenuScene_BottomNavBarReferences_AreAllWired()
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
        public void MainMenuScene_TapAreaAndNavTabs_MeetMinimumTouchTargetSize()
        {
            // 44px minimum (ThemePalette.MinTouchTargetPx) — spot-check the interactive
            // elements MainMenu itself ships as a permanent audit; TouchTargetAudit covers the
            // repository-wide scene and prefab sweep.
            float minSize = ThemePalette.Load().MinTouchTargetPx;

            // The 3 nav-tab buttons are HorizontalLayoutGroup-driven (childControlHeight/Width=true) —
            // their RectTransform.rect only reflects the CORRECT layout-computed size after a real
            // layout pass has run at least once. Opening a saved scene headlessly does not guarantee
            // that pass already happened (the same "reads as a near-zero/default size" trap seen
            // in GlowPanel's mesh geometry — see ThemeReferenceCaptureTool's Canvas.
            // ForceUpdateCanvases fix) — force it here rather than trust whatever the editor happened
            // to compute when the scene was last saved.
            Canvas.ForceUpdateCanvases();

            foreach (var button in _scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)))
            {
                var rect = ((RectTransform)button.transform).rect;
                Assert.GreaterOrEqual(rect.height, minSize, $"Button '{button.name}' height {rect.height}px is below the {minSize}px touch-target minimum.");
            }
        }

        [Test]
        public void MainMenuScene_NoGameObjectHasAMissingScript()
        {
            GameSceneTests.AssertNoMissingScripts(_scene);
        }

        // ==================== animated button wiring ====================

        [Test]
        public void MainMenuScene_EveryButton_HasAnimatedButton()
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
        public void MainMenuScene_TapArea_AnimatedButtonHasNoGlowPanelAndIsNotOwnerStyled()
        {
            var tapArea = FindButtonByName("TapArea");
            var so = new SerializedObject(tapArea.GetComponent<AnimatedButton>());

            Assert.IsNull(so.FindProperty("_glowPanel").objectReferenceValue,
                "TapArea has no GlowPanel — AnimatedButton._glowPanel must stay null.");
            Assert.IsFalse(so.FindProperty("_ownerStyled").boolValue,
                "TapArea is a plain-image button, not owner-styled.");
        }

        [Test]
        public void MainMenuScene_BottomNavTabs_AnimatedButtonIsOwnerStyledWithGlowPanelWired()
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
