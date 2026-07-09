using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif
using CapySwarm.Game;
using CapySwarm.Services;
using CapySwarm.Types;
using CapySwarm.UI;

namespace CapySwarm.Tests
{
    [TestFixture]
    public sealed class UiCaptureHarness
    {
        private const string EnvVarName = "CAPY_UI_ARGS";

        // 1080x1920 remains the default design/portrait resolution. Batchmode PlayMode reports a small
        // landscape Screen (empirically 640x480) that -screen-width/-height do NOT override, so the
        // requested dimensions reach the UI through the capture camera's render target instead — see
        // EnsureCaptureSurface.
        private const int DefaultCaptureWidth = 1080;
        private const int DefaultCaptureHeight = 1920;
        private const int CaptureCanvasSortingOrder = short.MaxValue;

        // Frames the capture surface is allowed to settle before anything measures or renders: one for
        // CanvasScaler to recompute off the new rendering size and resize the root canvas rect, one for
        // the Update-polled SafeAreaFitter and the layout it feeds to observe that rect. Zero is
        // empirically not enough — EnsureCaptureSurface's assertion then catches MainMenu still scaling
        // at the 640x480 factor — so this is a real requirement rather than defensive padding. Whether
        // one would do has not been measured; two is what is verified.
        private const int CaptureSurfaceSettleFrames = 2;

        private const string CaptureDirPrefix = "--ui_capture_dir=";
        private const string WaitFramesPrefix = "--ui_capture_wait_frames=";
        private const string CaptureWidthPrefix = "--ui_capture_width=";
        private const string CaptureHeightPrefix = "--ui_capture_height=";
        private const string NoCleanFlag = "--ui_capture_no_clean";
        private const string ArenaSelectOnlyFlag = "--ui_capture_arena_select_only";
        private const string ArenaSelectScorePrefix = "--ui_capture_arena_select_score=";
        private const string ReducedMotionFlag = "--ui_capture_reduced_motion";
        private const string ShowSpriteShowcaseFlag = "--ui_capture_show_sprite_showcase";

        private const string MainMenuScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";
        private const string ArenaSelectScenePath = "Assets/CapySwarm/Content/Scenes/ArenaSelect.unity";
        private const string SkinsShopScenePath = "Assets/CapySwarm/Content/Scenes/SkinsShop.unity";
        private const string GameScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private const string SettingsModalPrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/SettingsModal.prefab";
        private const string TutorialOverlayPrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/TutorialOverlay.prefab";
        private const string ConfirmModalPrefabPath = "Assets/CapySwarm/Content/Prefabs/UI/ConfirmModal.prefab";

        private string _outDir;
        private int _waitFrames;
        private int _captureWidth;
        private int _captureHeight;
        private string _tempSaveDir;
        private GlobalState _createdGlobalState;

        // Active capture surface: the render target the capture camera is pointed at, plus the scene
        // whose canvases are currently retargeted onto that camera. One scene at a time.
        private RenderTexture _captureSurface;
        private string _surfaceScenePath;
        private Camera _surfaceCamera;
        private int _surfacePreviousCullingMask;
        private readonly List<CaptureCanvasState> _surfaceCanvases = new List<CaptureCanvasState>();

        internal readonly struct CaptureProfile
        {
            public CaptureProfile(
                string outDir,
                int waitFrames,
                bool clean,
                int width,
                int height,
                bool arenaSelectOnly,
                bool reducedMotion,
                bool showSpriteShowcase,
                int? arenaSelectScore)
            {
                OutDir = outDir;
                WaitFrames = waitFrames;
                Clean = clean;
                Width = width;
                Height = height;
                ArenaSelectOnly = arenaSelectOnly;
                ReducedMotion = reducedMotion;
                ShowSpriteShowcase = showSpriteShowcase;
                ArenaSelectScore = arenaSelectScore;
            }

            public string OutDir { get; }
            public int WaitFrames { get; }
            public bool Clean { get; }
            public int Width { get; }
            public int Height { get; }
            public bool ArenaSelectOnly { get; }
            public bool ReducedMotion { get; }
            public bool ShowSpriteShowcase { get; }
            public int? ArenaSelectScore { get; }
        }

        private readonly struct CaptureCanvasState
        {
            public CaptureCanvasState(Canvas canvas)
            {
                Canvas = canvas;
                RenderMode = canvas.renderMode;
                WorldCamera = canvas.worldCamera;
                PlaneDistance = canvas.planeDistance;
                OverrideSorting = canvas.overrideSorting;
                SortingOrder = canvas.sortingOrder;
            }

            public Canvas Canvas { get; }
            public RenderMode RenderMode { get; }
            public Camera WorldCamera { get; }
            public float PlaneDistance { get; }
            public bool OverrideSorting { get; }
            public int SortingOrder { get; }
        }

        [Test]
        public void ParseCaptureProfile_DefaultsToFull1080x1920Gallery()
        {
            CaptureProfile profile = ParseCaptureProfile("--ui_capture_dir=/tmp/capy-ui-default");

            Assert.AreEqual("/tmp/capy-ui-default", profile.OutDir);
            Assert.AreEqual(2, profile.WaitFrames);
            Assert.IsTrue(profile.Clean);
            Assert.AreEqual(1080, profile.Width);
            Assert.AreEqual(1920, profile.Height);
            Assert.IsFalse(profile.ArenaSelectOnly);
            Assert.IsFalse(profile.ReducedMotion);
            Assert.IsFalse(profile.ShowSpriteShowcase);
            Assert.IsNull(profile.ArenaSelectScore);
        }

        [Test]
        public void ParseCaptureProfile_ReadsFocusedDimensionsAndExistingOptions()
        {
            CaptureProfile profile = ParseCaptureProfile(
                "--ui_capture_dir=/tmp/capy-ui-focused --ui_capture_wait_frames=4 " +
                "--ui_capture_no_clean --ui_capture_width=750 --ui_capture_height=1334 " +
                "--ui_capture_arena_select_only --ui_capture_reduced_motion " +
                "--ui_capture_show_sprite_showcase --ui_capture_arena_select_score=2900");

            Assert.AreEqual("/tmp/capy-ui-focused", profile.OutDir);
            Assert.AreEqual(4, profile.WaitFrames);
            Assert.IsFalse(profile.Clean);
            Assert.AreEqual(750, profile.Width);
            Assert.AreEqual(1334, profile.Height);
            Assert.IsTrue(profile.ArenaSelectOnly);
            Assert.IsTrue(profile.ReducedMotion);
            Assert.IsTrue(profile.ShowSpriteShowcase);
            Assert.AreEqual(2900, profile.ArenaSelectScore);
        }

        [Test]
        public void ParseCaptureProfile_AcceptsZeroArenaSelectScore()
        {
            CaptureProfile profile = ParseCaptureProfile(
                "--ui_capture_dir=/tmp/capy-ui-zero --ui_capture_arena_select_score=0");

            Assert.AreEqual(0, profile.ArenaSelectScore);
        }

        [TestCase("--ui_capture_width=")]
        [TestCase("--ui_capture_width=0")]
        [TestCase("--ui_capture_width=-1")]
        [TestCase("--ui_capture_width=wide")]
        [TestCase("--ui_capture_height=0")]
        [TestCase("--ui_capture_arena_select_score=")]
        [TestCase("--ui_capture_arena_select_score=-1")]
        [TestCase("--ui_capture_arena_select_score=score")]
        public void ParseCaptureProfile_RejectsInvalidNumericOptions(string invalidArg)
        {
            Assert.Throws<ArgumentException>(() =>
                ParseCaptureProfile($"--ui_capture_dir=/tmp/capy-ui-invalid {invalidArg}"));
        }

        [UnityTest]
        [Explicit("Run via capture_ui.sh (-testFilter UiCaptureHarness); needs a graphics device, so it never runs in the -nographics gate.")]
        public IEnumerator CaptureAllScreens()
        {
            string rawArgs = Environment.GetEnvironmentVariable(EnvVarName);
            if (string.IsNullOrWhiteSpace(rawArgs))
            {
                Assert.Ignore($"{EnvVarName} is unset; capture_ui.sh owns this harness.");
                yield break;
            }

            CaptureProfile profile = ParseCaptureProfile(rawArgs);
            _outDir = profile.OutDir;
            _waitFrames = profile.WaitFrames;
            _captureWidth = profile.Width;
            _captureHeight = profile.Height;
            Assert.IsFalse(string.IsNullOrWhiteSpace(_outDir),
                $"{EnvVarName} must include {CaptureDirPrefix}<absolute dir>.");

            // The harness owns its out dir directly (no DemoCaptureController.Initialize to validate it):
            // the captures go through the stateless DemoCaptureController.TryCaptureCameraToPng primitive,
            // which has no demo-session bookkeeping to satisfy.
            Directory.CreateDirectory(_outDir);
            if (profile.Clean)
                DeleteExistingCaptures(_outDir);

            Time.timeScale = 1f;

            if (profile.ArenaSelectOnly)
            {
                yield return CaptureFocusedArenaSelect(profile);
                Debug.Log($"UiCaptureHarness: done, focused Arena Select capture in {_outDir}");
                yield break;
            }

            yield return BootstrapIsolatedGalleryState(profile.ReducedMotion);

            // --- Menu/overlay captures (full screen list) ---
            yield return CaptureMenuScene(MainMenuScenePath, "main_menu");
            yield return CapturePrefabOverMainMenu(SettingsModalPrefabPath, "settings_modal", null);
            yield return CaptureTutorialPages();
            yield return CapturePrefabOverMainMenu(ConfirmModalPrefabPath, "confirm_modal", go =>
            {
                var modal = go.GetComponent<ConfirmModal>();
                Assert.IsNotNull(modal, "ConfirmModal.prefab must carry a ConfirmModal component.");
                modal.Setup("Quit Game?", "Your current progress will be lost.", "Quit", "Cancel");
            });

            yield return CaptureArenaSelectWalk(GameMode.Arcade);
            yield return CaptureArenaSelectWalk(GameMode.Endless);
            yield return CaptureDeterministicSkinsShop();

            // --- In-Game-scene overlays: load once, freeze the sim, drive each overlay, tear down ---
            yield return CaptureGameSceneOverlays();

            Debug.Log($"UiCaptureHarness: done, captures in {_outDir}");
        }

        /// <summary>Cleanup must run on FAILURE paths too: a mid-list Assert would otherwise leave
        /// the additive Game scene loaded, timeScale possibly frozen at 0 (pause capture), the capture
        /// surface still retargeting a live scene's canvases, and the created GlobalState/save override
        /// alive. A menu scene stays resident underneath the Game unload, so this always leaves a valid
        /// active scene.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;

            ReleaseCaptureSurface();
            if (_captureSurface != null)
            {
                _captureSurface.Release();
                UnityEngine.Object.Destroy(_captureSurface);
                _captureSurface = null;
            }

            Scene game = SceneManager.GetSceneByPath(GameScenePath);
            if (game.IsValid() && game.isLoaded)
                yield return SceneManager.UnloadSceneAsync(game);

            if (_createdGlobalState != null)
            {
                UnityEngine.Object.Destroy(_createdGlobalState.gameObject);
                _createdGlobalState = null;
                yield return null;
            }

            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();

            if (!string.IsNullOrEmpty(_tempSaveDir) && Directory.Exists(_tempSaveDir))
                Directory.Delete(_tempSaveDir, recursive: true);
            _tempSaveDir = null;
        }

        /// <summary>Creates the full gallery's isolated save and state before any scene can read a
        /// developer-machine save. Normal and Reduced Motion galleries share the same progression
        /// seed; only the requested motion flag differs.</summary>
        private IEnumerator BootstrapIsolatedGalleryState(bool reducedMotion)
        {
            Assert.IsNull(GlobalState.Instance,
                "the full UI gallery must own the GlobalState singleton it seeds and tears down.");

            _tempSaveDir = Path.Combine(
                Path.GetTempPath(),
                "capy_ui_gallery_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempSaveDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempSaveDir);

            _createdGlobalState = new GameObject("UiCaptureGalleryGlobalState").AddComponent<GlobalState>();
            yield return null;
            Assert.AreSame(_createdGlobalState, GlobalState.Instance,
                "the full-gallery GlobalState must become the active singleton.");

            GamePersistentState state = _createdGlobalState.State;
            state.Coins = 350;
            state.Skins = SaveLogic.ReconcileSkins(new[] { "banana" });
            state.SelectedSkinId = "default";
            if (reducedMotion)
                _createdGlobalState.SetReducedMotionMode(true);

            Assert.AreEqual(350, state.Coins);
            Assert.AreEqual("default", state.SelectedSkinId);
            Assert.AreEqual(reducedMotion, state.ReducedMotionMode);
            Assert.IsTrue(state.Skins.Find(skin => skin.Id == "default").Unlocked);
            Assert.IsTrue(state.Skins.Find(skin => skin.Id == "banana").Unlocked);
            Assert.IsFalse(state.Skins.Find(skin => skin.Id == "frog").Unlocked);
            Assert.IsFalse(state.Skins.Find(skin => skin.Id == "crown").Unlocked);
            Assert.IsFalse(state.Skins.Find(skin => skin.Id == "astronaut").Unlocked);
        }

        // ==================== menu scenes ====================

        private IEnumerator CaptureMenuScene(string scenePath, string screenName)
        {
            Assert.IsTrue(File.Exists(scenePath), $"scene missing at {scenePath} (run its SceneBuilder).");
            yield return SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
            yield return null;

            yield return EnsureCaptureSurface(scenePath);
            yield return WaitFrames();
            CaptureScreen(screenName, scenePath);
        }

        private IEnumerator CaptureDeterministicSkinsShop()
        {
            Assert.IsTrue(File.Exists(SkinsShopScenePath),
                $"scene missing at {SkinsShopScenePath} (run SkinsShopSceneBuilder).");
            yield return SceneManager.LoadSceneAsync(SkinsShopScenePath, LoadSceneMode.Single);
            yield return null;
            yield return EnsureCaptureSurface(SkinsShopScenePath);
            yield return WaitFrames();

            SkinCard[] cards = UnityEngine.Object.FindObjectsByType<SkinCard>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            Assert.AreEqual(10, cards.Length, "Skins Shop must render the complete ten-skin roster.");
            AssertSkinCardState(
                cards,
                "default",
                StyleFactory.SkinVisualState.Equipped,
                interactable: false,
                expectedLabel: "EQUIPPED");
            AssertSkinCardState(
                cards,
                "banana",
                StyleFactory.SkinVisualState.Unlocked,
                interactable: true,
                expectedLabel: "EQUIP");
            AssertSkinCardState(
                cards,
                "frog",
                StyleFactory.SkinVisualState.Purchasable,
                interactable: true,
                expectedLabel: EmojiTextUtil.Sanitize("BUY 100 💰"));
            AssertSkinCardState(
                cards,
                "crown",
                StyleFactory.SkinVisualState.Locked,
                interactable: false,
                expectedLabel: EmojiTextUtil.Sanitize("BUY 800 💰"));
            AssertSkinCardState(
                cards,
                "astronaut",
                StyleFactory.SkinVisualState.Locked,
                interactable: false,
                expectedLabel: EmojiTextUtil.Sanitize("BUY 1200 💰"));

            CaptureScreen("skins_shop", SkinsShopScenePath);
        }

        private static void AssertSkinCardState(
            SkinCard[] cards,
            string skinId,
            StyleFactory.SkinVisualState expectedState,
            bool interactable,
            string expectedLabel)
        {
            SkinCard card = Array.Find(cards, candidate => candidate.CurrentSkinId == skinId);
            Assert.IsNotNull(card, $"Skins Shop must generate the '{skinId}' card.");

            Button actionButton = GetPrivateField<Button>(card, "_actionButton");
            TextMeshProUGUI actionLabel = GetPrivateField<TextMeshProUGUI>(card, "_actionButtonText");
            GlowPanel framePanel = GetPrivateField<GlowPanel>(card, "_framePanel");
            GlowPanel actionPanel = GetPrivateField<GlowPanel>(card, "_actionButtonPanel");
            Image previewBacking = GetPrivateField<Image>(card, "_previewBacking");
            Image previewImage = GetPrivateField<Image>(card, "_previewImage");
            TextMeshProUGUI previewFallback = GetPrivateField<TextMeshProUGUI>(card, "_previewFallbackText");
            Assert.AreEqual(interactable, actionButton.interactable, $"{skinId} action interactivity.");
            Assert.AreEqual(expectedLabel, actionLabel.text, $"{skinId} action label.");
            Assert.IsTrue(framePanel.CurrentStyle.Equals(StyleFactory.SkinStyle(expectedState)),
                $"{skinId} frame must show {expectedState}.");
            Assert.IsTrue(actionPanel.CurrentStyle.Equals(StyleFactory.SkinButtonStyle(expectedState)),
                $"{skinId} action chip must show {expectedState}.");

            SkinsShopController controller = UnityEngine.Object.FindFirstObjectByType<SkinsShopController>();
            Assert.IsNotNull(controller, "Skins Shop must have a controller.");
            ArtCatalog catalog = GetPrivateField<ArtCatalog>(controller, "_artCatalog");
            Assert.IsNotNull(catalog, "Skins Shop controller must use the production ArtCatalog.");
            CapySkin skin = GlobalState.Instance.State.Skins.Find(candidate => candidate.Id == skinId);
            Assert.IsNotNull(skin, $"Global state must contain skin '{skinId}'.");
            CharacterAnimationSet animationSet = catalog.GetCharacterAnimationSet(skin.SpriteFramesPath);
            Assert.IsNotNull(animationSet, $"ArtCatalog must resolve '{skin.SpriteFramesPath}'.");
            IReadOnlyList<Sprite> rightFrames = animationSet.GetWalkFrames(AnimDirection.Right);
            Assert.Greater(rightFrames.Count, 0, $"{skinId} must have a right-facing preview frame.");
            Assert.AreSame(rightFrames[0], previewImage.sprite,
                $"{skinId} preview must use its first right-facing frame.");
            Assert.IsTrue(previewImage.enabled, $"{skinId} preview image must be visible.");
            Assert.IsFalse(previewFallback.enabled, $"{skinId} preview fallback must stay hidden.");

            bool isOwned = expectedState == StyleFactory.SkinVisualState.Equipped
                || expectedState == StyleFactory.SkinVisualState.Unlocked;
            Assert.AreEqual(isOwned ? Color.white : Color.black, previewImage.color,
                $"{skinId} preview color must match ownership.");
            Assert.AreEqual(isOwned ? Color.clear : ThemePalette.Load().NeonCyanMuted, previewBacking.color,
                $"{skinId} preview backing must match ownership.");
        }

        private IEnumerator CapturePrefabOverMainMenu(string prefabPath, string screenName, Action<GameObject> configure)
        {
            if (!SceneManager.GetSceneByPath(MainMenuScenePath).IsValid())
            {
                Assert.IsTrue(File.Exists(MainMenuScenePath), $"scene missing at {MainMenuScenePath} (run MainMenuSceneBuilder).");
                yield return SceneManager.LoadSceneAsync(MainMenuScenePath, LoadSceneMode.Single);
                yield return null;
            }

            // Before Instantiate, not after: the overlay's own SafeAreaFitter and CappedScrollPanel size
            // themselves from the root canvas rect during OnEnable, so the surface has to be the true
            // capture size by then or the panel keeps a 640x480 height for the rest of the run.
            yield return EnsureCaptureSurface(MainMenuScenePath);

            GameObject prefab = LoadPrefab(prefabPath);
            Assert.IsNotNull(prefab, $"prefab missing at {prefabPath}.");

            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            Assert.IsNotNull(canvas, "MainMenu.unity must contain a Canvas to host the overlay prefab.");

            GameObject instance = UnityEngine.Object.Instantiate(prefab, canvas.transform, false);
            configure?.Invoke(instance);

            yield return WaitFrames();
            CaptureScreen(screenName, MainMenuScenePath);

            UnityEngine.Object.Destroy(instance);
            yield return null;
        }

        /// <summary>Captures tutorial pages 1 AND 2 (page 2 = the food/growth rules screen); the
        /// Next press is driven through the private button field via the sibling tests' reflection
        /// idiom.</summary>
        private IEnumerator CaptureTutorialPages()
        {
            if (!SceneManager.GetSceneByPath(MainMenuScenePath).IsValid())
            {
                Assert.IsTrue(File.Exists(MainMenuScenePath), $"scene missing at {MainMenuScenePath} (run MainMenuSceneBuilder).");
                yield return SceneManager.LoadSceneAsync(MainMenuScenePath, LoadSceneMode.Single);
                yield return null;
            }

            yield return EnsureCaptureSurface(MainMenuScenePath);

            GameObject prefab = LoadPrefab(TutorialOverlayPrefabPath);
            Assert.IsNotNull(prefab, $"prefab missing at {TutorialOverlayPrefabPath}.");
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            Assert.IsNotNull(canvas, "MainMenu.unity must contain a Canvas to host the tutorial overlay.");

            GameObject instance = UnityEngine.Object.Instantiate(prefab, canvas.transform, false);
            var overlay = instance.GetComponent<TutorialOverlay>();
            Assert.IsNotNull(overlay, "TutorialOverlay.prefab must carry a TutorialOverlay component.");

            yield return WaitFrames();
            CaptureScreen("tutorial_page1", MainMenuScenePath);

            GetPrivateButton(overlay, "_nextButton").onClick.Invoke();
            yield return WaitFrames();
            Assert.AreEqual(1, overlay.CurrentPage, "the Next press must advance the tutorial to page 2 (index 1).");
            CaptureScreen("tutorial_page2", MainMenuScenePath);

            UnityEngine.Object.Destroy(instance);
            yield return null;
        }

        /// <summary>For the given mode, walks EVERY arena in <see cref="ProgressionHelper.ArenaOrder"/>
        /// via the controller's next button and captures
        /// <c>ui_arena_select_&lt;mode&gt;_&lt;arena&gt;.png</c> per stop. Arcade card rendering requires
        /// <see cref="GlobalState"/> (ArenaCard falls back to Endless rules when the singleton is
        /// absent). Full-gallery setup supplies one isolated deterministic state shared by both
        /// arena walks.</summary>
        private IEnumerator CaptureArenaSelectWalk(GameMode mode)
        {
            Assert.AreSame(_createdGlobalState, GlobalState.Instance,
                "full-gallery setup must own GlobalState before the arena walk begins.");

            Assert.IsTrue(File.Exists(ArenaSelectScenePath), $"scene missing at {ArenaSelectScenePath} (run ArenaSelectSceneBuilder).");
            yield return SceneManager.LoadSceneAsync(ArenaSelectScenePath, LoadSceneMode.Single);
            yield return null;
            yield return EnsureCaptureSurface(ArenaSelectScenePath);

            var controller = UnityEngine.Object.FindFirstObjectByType<ArenaSelectController>();
            Assert.IsNotNull(controller, "ArenaSelect.unity must contain an ArenaSelectController.");
            // The ModeToggle container ships HIDDEN in this scene (mode switching is dev-menu-only;
            // ArenaSelectSceneBuilder authors it inactive), so the lookup must include inactive
            // objects. SetMode works on the inactive component: it writes GlobalState.SelectedMode
            // and fires ModeChanged, which is all the card refresh needs.
            var toggle = UnityEngine.Object.FindFirstObjectByType<ModeToggle>(FindObjectsInactive.Include);
            Assert.IsNotNull(toggle, "ArenaSelect.unity must contain a ModeToggle (hidden container).");
            toggle.SetMode(mode);
            yield return null;

            Button nextButton = GetPrivateButton(controller, "_nextButton");
            string modeStr = mode.ToString().ToLowerInvariant();
            ArenaId[] order = ProgressionHelper.ArenaOrder;

            yield return WaitFrames();
            for (int i = 0; i < order.Length; i++)
            {
                if (i > 0)
                {
                    nextButton.onClick.Invoke();
                    yield return WaitFrames();
                }
                CaptureScreen($"arena_select_{modeStr}_{order[i].ToString().ToLowerInvariant()}", ArenaSelectScenePath);
            }
        }

        private IEnumerator CaptureFocusedArenaSelect(CaptureProfile profile)
        {
            _tempSaveDir = Path.Combine(
                Path.GetTempPath(),
                "capy_ui_capture_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempSaveDir);

            // AddCoins/UpdateBestScore save synchronously, so the override must be installed before
            // GlobalState.Awake loads or writes anything. A unique directory keeps this visual seed
            // deterministic and isolated from the player's real save.
            SavePathProvider.SetOverrideDirectoryForTests(_tempSaveDir);
            Assert.IsNull(GlobalState.Instance,
                "focused UI capture must own the GlobalState singleton it seeds and tears down.");

            _createdGlobalState = new GameObject("UiCaptureFocusedGlobalState").AddComponent<GlobalState>();
            yield return null;
            Assert.AreSame(_createdGlobalState, GlobalState.Instance,
                "focused UI capture GlobalState must become the active singleton.");

            if (profile.ReducedMotion)
                _createdGlobalState.SetReducedMotionMode(true);

            if (profile.ShowSpriteShowcase)
            {
                // Both writes are load-bearing: the flag is what makes the showcase card exist as the
                // appended seventh entry, and the anchor is what makes it the card this single frame
                // shows. Without the anchor the capture renders Mall and still exits 0.
                _createdGlobalState.ShowSpriteShowcase = true;
                _createdGlobalState.SelectedArenaId = ArenaId.SpriteShowcase;
                Assert.IsTrue(ProgressionHelper.DevFlags.ShowSpriteShowcase,
                    "GlobalState must have published itself into the dev-flag seam before Arena Select reads it.");
            }

            int seedScore = profile.ArenaSelectScore ??
                RankHelper.RankTiers[PlayerRank.Legendary].MinScore;
            _createdGlobalState.AddCoins(12345);
            if (seedScore > 0)
            {
                Assert.IsTrue(_createdGlobalState.UpdateBestScore(seedScore),
                    "the unique focused-capture save must accept the requested seed score.");
            }
            Assert.AreEqual(12345, _createdGlobalState.State.Coins);
            Assert.AreEqual(seedScore, _createdGlobalState.State.BestScore);
            if (!profile.ArenaSelectScore.HasValue)
            {
                Assert.AreEqual(PlayerRank.Legendary,
                    RankHelper.GetRankFromScore(_createdGlobalState.State.BestScore).Rank,
                    "omitting the focused score must preserve the established Legendary default.");
            }

            yield return CaptureMenuScene(ArenaSelectScenePath, "arena_select");

            if (profile.ShowSpriteShowcase)
            {
                var controller = UnityEngine.Object.FindFirstObjectByType<ArenaSelectController>();
                Assert.IsNotNull(controller, "ArenaSelect.unity must contain an ArenaSelectController.");
                ArenaId[] visible = GetPrivateField<ArenaId[]>(controller, "_visibleArenas");
                CollectionAssert.Contains(visible, ArenaId.SpriteShowcase,
                    "the dev flag must add the showcase card to the captured carousel.");
            }
        }

        // ==================== in-game overlays ====================

        private IEnumerator CaptureGameSceneOverlays()
        {
            Assert.IsTrue(File.Exists(GameScenePath), $"scene missing at {GameScenePath} (run GameSceneBuilder).");
            yield return SceneManager.LoadSceneAsync(GameScenePath, LoadSceneMode.Additive);
            yield return null; // let GameController.Start() -> StartRound bootstrap the round

            var controller = UnityEngine.Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(controller, "the loaded Game scene must contain a GameController.");
            // Freeze the live sim so overlays are captured over a still frame, not mid-motion. Disabling
            // the MonoBehaviour stops FixedUpdate; Awake/OnEnable/Start already ran and are headless-safe.
            // BEFORE the capture surface, not after: the surface spends real frames settling, and a live
            // round would advance during them — these shots must show the same round-start moment they
            // always did, not a further-simulated one.
            controller.enabled = false;

            // Hands the surface from the still-resident menu scene to the Game scene: the menu's
            // canvases go back to Overlay, which a camera-targeted render target never sees.
            yield return EnsureCaptureSurface(GameScenePath);

            // Goal chips first: they render live from the fresh Endless round's ActiveGoals and are the
            // default HUD state. The onboarding overlay auto-shows on some round-start paths — prove
            // the HUD shot is clean rather than assume.
            var onboarding = UnityEngine.Object.FindFirstObjectByType<InGameOnboardingOverlay>();
            Assert.IsNotNull(onboarding, "the Game scene must contain an InGameOnboardingOverlay.");
            if (onboarding.IsShown)
                onboarding.Dismiss();
            yield return WaitFrames();
            CaptureScreen("goal_chips", GameScenePath);

            // In-game onboarding overlay.
            onboarding.Show();
            yield return WaitFrames();
            CaptureScreen("in_game_onboarding", GameScenePath);
            onboarding.Dismiss();
            yield return null;

            // Pause menu (Open drives Time.timeScale=0 via the still-referenced controller).
            var pause = UnityEngine.Object.FindFirstObjectByType<PauseMenu>();
            Assert.IsNotNull(pause, "the Game scene must contain a PauseMenu.");
            pause.Open();
            yield return WaitFrames();
            CaptureScreen("pause_menu", GameScenePath);
            pause.Close();
            Time.timeScale = 1f;
            yield return null;

            // Ability choice overlay — SnackToss/ThunderLash/BubbleGuard, Endless round state.
            var abilityOverlay = UnityEngine.Object.FindFirstObjectByType<AbilityChoiceOverlayController>();
            Assert.IsNotNull(abilityOverlay, "the Game scene must contain an AbilityChoiceOverlayController.");
            var choices = new List<AbilityId> { AbilityId.SnackToss, AbilityId.ThunderLash, AbilityId.BubbleGuard };
            abilityOverlay.ShowChoices(choices, new RoundState { Mode = GameMode.Endless }, AbilityChoiceOverlayOptions.Default);
            // Drive the unscaled entrance clock past the 3-card stagger (0.15s) so every card is fully
            // revealed, without approaching the 20s interactive auto-pick deadline.
            abilityOverlay.TickUnscaled(0.2f);
            yield return WaitFrames();
            CaptureScreen("ability_choice_overlay", GameScenePath);
            abilityOverlay.HideOverlay();
            yield return null;

            // Unity-era addition: the EVOLUTION card state of the same overlay. A RoundState with
            // SnackToss already at tier 2 makes its 2->3 pick cross a stage boundary, rendering the
            // evolution treatment on that card (AbilityChoiceOverlayController.ApplyCardContent).
            var evoState = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.Apply(evoState, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(evoState, AbilityId.SnackToss);
            Assert.AreEqual(2, AbilityChoiceSystem.GetTier(evoState, AbilityId.SnackToss),
                "setup sanity: SnackToss must be at tier 2 so the next pick crosses the evolution boundary.");
            abilityOverlay.ShowChoices(choices, evoState, AbilityChoiceOverlayOptions.Default);
            abilityOverlay.TickUnscaled(0.2f);
            yield return WaitFrames();
            CaptureScreen("ability_choice_overlay_evolution", GameScenePath);
            abilityOverlay.HideOverlay();
            yield return null;

            // Results overlay — fixed representative stats so captures stay deterministic and comparable.
            var results = UnityEngine.Object.FindFirstObjectByType<ResultsOverlay>();
            Assert.IsNotNull(results, "the Game scene must contain a ResultsOverlay.");
            var state = new RoundState
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Endless,
                IsGameOver = true,
                FinalScore = 1240,
                MaxHerdSize = 18,
                BotsDefeated = 7,
                CoinsCollected = 12,
                ElapsedTime = 96f,
            };
            var summary = new RoundResultSummary
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Endless,
                FinalScore = 1240,
                IsNewArenaBest = true,
                IsTop3 = true,
                UpdatedTopScores = new List<int> { 1240, 980, 610 },
            };
            results.ApplyRoundResultsForTests(state, summary);
            // Let the unscaled count-up land on the final score before capturing/asserting.
            yield return new WaitForSecondsRealtime(1.1f);

            Assert.IsTrue(results.IsShown, "the results panel must be shown after applying the synthetic summary.");
            StringAssert.Contains("1240", results.ScoreTextValue, "results score must reflect the representative stats.");
            Assert.AreEqual("+12 coins", results.CoinsTextValue);
            Assert.AreEqual("Max Herd: 18", results.MaxHerdTextValue);
            Assert.AreEqual("Bots Defeated: 7", results.BotsDefeatedTextValue);

            AssertPopulatedResultsLayout(results);
            CaptureScreen("results_overlay", GameScenePath);
        }

        private void AssertPopulatedResultsLayout(ResultsOverlay results)
        {
            const float layoutTolerance = 0.5f;

            CappedScrollPanel cappedPanel =
                results.GetComponentInChildren<CappedScrollPanel>(true);
            Assert.IsNotNull(cappedPanel, "Results must contain its live capped scroll panel.");

            RectTransform safeRegion =
                GetPrivateField<RectTransform>(cappedPanel, "_safeRegion");
            GlowPanel panel = GetPrivateField<GlowPanel>(cappedPanel, "_panel");
            RectTransform panelRect = (RectTransform)panel.transform;
            ScrollRect scrollRect = GetPrivateField<ScrollRect>(cappedPanel, "_scrollRect");
            RectTransform scrollContent =
                GetPrivateField<RectTransform>(cappedPanel, "_scrollContent");
            RectTransform viewport = scrollRect.viewport;
            Assert.IsNotNull(viewport, "Results capped panel must have a live scroll viewport.");

            Button[] actions =
            {
                GetPrivateField<Button>(results, "_playAgainButton"),
                GetPrivateField<Button>(results, "_changeArenaButton"),
                GetPrivateField<Button>(results, "_homeButton"),
                GetPrivateField<Button>(results, "_shopButton"),
            };

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollContent);
            Canvas.ForceUpdateCanvases();

            Bounds safeBounds =
                CappedScrollPanel.CalculateOwnRectBounds(safeRegion, safeRegion);
            Bounds panelBounds =
                CappedScrollPanel.CalculateOwnRectBounds(safeRegion, panelRect);
            Bounds viewportBounds =
                CappedScrollPanel.CalculateOwnRectBounds(viewport, viewport);
            Bounds contentBounds =
                CappedScrollPanel.CalculateOwnRectBounds(scrollContent, scrollContent);
            string captureDescription = $"populated Results at {_captureWidth}x{_captureHeight}";

            Assert.Greater(panelBounds.size.x, 0f, $"{captureDescription} must have a positive card width.");
            Assert.Greater(panelBounds.size.y, 0f, $"{captureDescription} must have a positive card height.");
            Assert.Greater(viewportBounds.size.x, 0f, $"{captureDescription} must have a positive viewport width.");
            Assert.Greater(viewportBounds.size.y, 0f, $"{captureDescription} must have a positive viewport height.");
            Assert.Greater(contentBounds.size.x, 0f, $"{captureDescription} must have a positive content width.");
            Assert.Greater(contentBounds.size.y, 0f, $"{captureDescription} must have a positive content height.");

            Assert.LessOrEqual(
                panelBounds.size.x,
                MenuSurfaceLayout.ResultsMaxWidth + layoutTolerance,
                $"{captureDescription} card must respect the shared Results width cap.");
            Assert.GreaterOrEqual(
                panelBounds.min.x,
                safeBounds.min.x + MenuSurfaceLayout.SafeEdgeMargin - layoutTolerance,
                $"{captureDescription} card must preserve the shared left safe-edge margin.");
            Assert.LessOrEqual(
                panelBounds.max.x,
                safeBounds.max.x - MenuSurfaceLayout.SafeEdgeMargin + layoutTolerance,
                $"{captureDescription} card must preserve the shared right safe-edge margin.");
            Assert.GreaterOrEqual(
                panelBounds.min.y,
                safeBounds.min.y + MenuSurfaceLayout.SafeEdgeMargin - layoutTolerance,
                $"{captureDescription} card must preserve the shared bottom safe-edge margin.");
            Assert.LessOrEqual(
                panelBounds.max.y,
                safeBounds.max.y - MenuSurfaceLayout.SafeEdgeMargin + layoutTolerance,
                $"{captureDescription} card must preserve the shared top safe-edge margin.");

            Transform actionsParent = actions[0].transform.parent;
            int priorSiblingIndex = -1;
            foreach (Button action in actions)
            {
                Assert.IsTrue(
                    action.gameObject.activeInHierarchy,
                    $"{captureDescription} must keep {action.name} active.");
                Assert.AreSame(
                    actionsParent,
                    action.transform.parent,
                    $"{captureDescription} actions must remain in one ordered group.");
                Assert.Greater(
                    action.transform.GetSiblingIndex(),
                    priorSiblingIndex,
                    $"{captureDescription} must preserve Play Again, Change Arena, Home, Shop order.");
                priorSiblingIndex = action.transform.GetSiblingIndex();

                RectTransform actionRect = (RectTransform)action.transform;
                Bounds actionBounds =
                    CappedScrollPanel.CalculateOwnRectBounds(scrollContent, actionRect);
                Assert.GreaterOrEqual(
                    actionBounds.min.x,
                    contentBounds.min.x - layoutTolerance,
                    $"{captureDescription} {action.name} left edge must belong to scroll content.");
                Assert.LessOrEqual(
                    actionBounds.max.x,
                    contentBounds.max.x + layoutTolerance,
                    $"{captureDescription} {action.name} right edge must belong to scroll content.");
                Assert.GreaterOrEqual(
                    actionBounds.min.y,
                    contentBounds.min.y - layoutTolerance,
                    $"{captureDescription} {action.name} bottom edge must belong to scroll content.");
                Assert.LessOrEqual(
                    actionBounds.max.y,
                    contentBounds.max.y + layoutTolerance,
                    $"{captureDescription} {action.name} top edge must belong to scroll content.");
            }

            RectTransform shopRect = (RectTransform)actions[actions.Length - 1].transform;
            float originalScrollPosition = scrollRect.verticalNormalizedPosition;
            try
            {
                cappedPanel.EnsureVisible(shopRect);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(scrollContent);
                Canvas.ForceUpdateCanvases();

                Bounds visibleShopBounds =
                    CappedScrollPanel.CalculateOwnRectBounds(viewport, shopRect);
                viewportBounds =
                    CappedScrollPanel.CalculateOwnRectBounds(viewport, viewport);
                Assert.GreaterOrEqual(
                    visibleShopBounds.min.y,
                    viewportBounds.min.y + MenuSurfaceLayout.FocusRevealMargin - layoutTolerance,
                    $"{captureDescription} ShopButton bottom edge must be revealed with focus margin.");
                Assert.LessOrEqual(
                    visibleShopBounds.max.y,
                    viewportBounds.max.y - MenuSurfaceLayout.FocusRevealMargin + layoutTolerance,
                    $"{captureDescription} ShopButton top edge must be revealed with focus margin.");
            }
            finally
            {
                scrollRect.verticalNormalizedPosition = originalScrollPosition;
                LayoutRebuilder.ForceRebuildLayoutImmediate(scrollContent);
                Canvas.ForceUpdateCanvases();
            }
        }

        // ==================== capture surface ====================

        /// <summary>
        /// Points the named scene's capture camera at a render target of the REQUESTED capture size and
        /// retargets that scene's ScreenSpaceOverlay canvases onto it, then lets real frames elapse
        /// before returning. Idempotent per scene; switching scenes releases the previous surface first.
        ///
        /// <c>CanvasScaler</c> derives its scale factor from <see cref="Canvas.renderingDisplaySize"/>,
        /// which is <c>Screen</c> for an Overlay canvas — batchmode's 640x480 — and the camera's pixel
        /// size for a ScreenSpaceCamera canvas, i.e. this render target. Establishing the surface
        /// therefore gives the root canvas its true rect (1080x1920 units at the design size), so
        /// responsive UI genuinely lays out for the requested resolution instead of being rasterized at
        /// the right scale around a 640x480 layout.
        ///
        /// Two orderings reach that, and only one of them is clean. Prefab overlays get the strong one:
        /// callers establish the surface BEFORE <c>Instantiate</c>, so the overlay's own
        /// <c>OnEnable</c> — where <see cref="CappedScrollPanel"/> sizes its panel — sees the true rect
        /// the first time it measures. A scene-loaded screen cannot have that: its UI already ran
        /// Awake/OnEnable at 640x480 while the scene was loading, so it relies on the RECOVERY path
        /// instead, the rect change propagating through <c>OnRectTransformDimensionsChange</c> during
        /// the settle frames below. Recovery works — the assertion at the end of this method is what
        /// proves it per scene rather than assuming it.
        ///
        /// Real frames rather than <c>Canvas.ForceUpdateCanvases</c>: the scale factor is applied from
        /// <c>Canvas.preWillRenderCanvases</c>, <see cref="SafeAreaFitter"/> re-derives its insets from
        /// <c>Update</c>, and components that cache a computed panel size (<see cref="CappedScrollPanel"/>)
        /// only recompute when the resulting rect change reaches them. None of that is reachable from a
        /// synchronous rebuild, which is why applying the target texture inside the render call could
        /// never move layout.
        /// </summary>
        private IEnumerator EnsureCaptureSurface(string scenePath)
        {
            if (_surfaceCamera != null && string.Equals(_surfaceScenePath, scenePath, StringComparison.Ordinal))
                yield break;

            ReleaseCaptureSurface();

            Camera camera = GetCaptureCamera(scenePath);
            if (_captureSurface == null)
            {
                _captureSurface = new RenderTexture(_captureWidth, _captureHeight, 24, RenderTextureFormat.ARGB32);
                _captureSurface.Create();
            }

            _surfaceScenePath = scenePath;
            _surfaceCamera = camera;
            _surfacePreviousCullingMask = camera.cullingMask;
            camera.targetTexture = _captureSurface;
            camera.cullingMask = ~0;

            // Scoped to THIS scene's own canvases: the Game scene is captured while a menu scene is
            // still resident, and retargeting that other scene's overlay canvas onto this camera would
            // draw it over the intended content. The menu keeps its Overlay mode, which a
            // camera-targeted RenderTexture never sees.
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                {
                    if (canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                        continue;

                    _surfaceCanvases.Add(RetargetCanvasForCapture(canvas, camera));
                }
            }

            for (int i = 0; i < CaptureSurfaceSettleFrames; i++)
                yield return null;

            // The acceptance property this whole mechanism exists for: the UI is LAID OUT against the
            // requested size. Checked on the scale factor, against a value derived from the scaler's own
            // reference resolution INDEPENDENTLY of anything the canvas currently believes — because the
            // two readings that look more direct are both circular. renderingDisplaySize is the target
            // camera's pixel size handed straight back, true from the instant the render target was
            // assigned above. And rect x scaleFactor cannot disagree either, since the Canvas maintains
            // rect = renderingDisplaySize / scaleFactor as an identity: a canvas still carrying the stale
            // 640x480 scale factor simply holds a proportionally huge rect, and the product is the
            // requested size regardless. The scale factor alone is rewritten only by
            // Canvas.preWillRenderCanvases, so comparing it to an outside expectation is the one check
            // here that stays false until real frames have actually elapsed.
            int verifiedRootCanvases = 0;
            for (int i = 0; i < _surfaceCanvases.Count; i++)
            {
                Canvas canvas = _surfaceCanvases[i].Canvas;
                if (canvas == null || canvas != canvas.rootCanvas)
                    continue;

                var scaler = canvas.GetComponent<CanvasScaler>();
                // Fail rather than skip on an unexpected configuration: a silently unchecked canvas is
                // the exact state this assertion exists to end.
                Assert.IsNotNull(scaler, $"root canvas '{canvas.name}' in {scenePath} has no CanvasScaler.");
                Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode,
                    $"root canvas '{canvas.name}' in {scenePath} uses an unexpected scale mode; " +
                    "ExpectedScaleFactor only models ScaleWithScreenSize/MatchWidthOrHeight.");
                Assert.AreEqual(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, scaler.screenMatchMode,
                    $"root canvas '{canvas.name}' in {scenePath} uses an unexpected screen match mode; " +
                    "ExpectedScaleFactor only models ScaleWithScreenSize/MatchWidthOrHeight.");

                float expected = ExpectedScaleFactor(scaler, _captureWidth, _captureHeight);
                Assert.AreEqual(expected, canvas.scaleFactor, expected * 0.001f,
                    $"canvas '{canvas.name}' in {scenePath} is scaling at {canvas.scaleFactor}, not the " +
                    $"{expected} its reference resolution {scaler.referenceResolution} implies for the " +
                    $"requested {_captureWidth}x{_captureHeight}. The layout did not consume the capture " +
                    "size — captures from it would not be honest evidence.");
                verifiedRootCanvases++;
            }

            // Without this the loop above passes vacuously on a scene whose canvases were all already
            // camera-space (or absent), silently restoring the very "looks fine, proves nothing" state
            // this method exists to end. Every capture scene is authored with a ScreenSpaceOverlay root.
            Assert.Greater(verifiedRootCanvases, 0,
                $"no root canvas was retargeted for {scenePath}, so nothing confirmed the capture size.");
        }

        /// <summary><c>CanvasScaler.HandleScaleWithScreenSize</c>'s MatchWidthOrHeight formula, evaluated
        /// for the REQUESTED capture size rather than for whatever the canvas currently believes it is
        /// rendering at. Restating the engine's own arithmetic is the point: an expectation read back off
        /// the canvas can only agree with the canvas, so it could never catch that state being stale.</summary>
        private static float ExpectedScaleFactor(CanvasScaler scaler, int width, int height)
        {
            Vector2 reference = scaler.referenceResolution;
            float logWidth = Mathf.Log(width / reference.x, 2f);
            float logHeight = Mathf.Log(height / reference.y, 2f);
            float weighted = Mathf.Lerp(logWidth, logHeight, scaler.matchWidthOrHeight);
            return Mathf.Pow(2f, weighted);
        }

        /// <summary>Restores whatever the active capture surface changed. Safe to call when the surface's
        /// scene has already been unloaded — a destroyed camera and destroyed canvases both compare null.
        /// The render target itself is reused across scenes and outlives this; only
        /// <see cref="TearDown"/> disposes it.</summary>
        private void ReleaseCaptureSurface()
        {
            if (_surfaceCamera != null)
            {
                _surfaceCamera.targetTexture = null;
                _surfaceCamera.cullingMask = _surfacePreviousCullingMask;
            }

            for (int i = _surfaceCanvases.Count - 1; i >= 0; i--)
                RestoreCanvasAfterCapture(_surfaceCanvases[i]);

            _surfaceCanvases.Clear();
            _surfaceCamera = null;
            _surfaceScenePath = null;
        }

        // ==================== capture primitive ====================

        /// <summary>Renders the active capture surface's camera to <c>ui_&lt;screenName&gt;.png</c> via the
        /// shared <see cref="DemoCaptureController.TryCaptureCameraToPng"/> primitive. The primitive swaps in
        /// its own temporary render target of the SAME dimensions, so the camera's pixel size — and
        /// therefore the layout established by <see cref="EnsureCaptureSurface"/> — is unchanged across the
        /// render.
        ///
        /// Depends on two restore semantics inside <c>DemoCaptureController.RenderCameraToPngBytes</c>,
        /// named here because they live in another file and nothing there points back: it restores the
        /// camera's PREVIOUS <c>targetTexture</c> rather than clearing it, which is the only reason this
        /// surface survives repeated captures instead of snapping back to <c>Screen</c> after the first
        /// shot; and its <c>ResetAspect()</c> returns the camera to an aspect derived from whatever
        /// target it now has — the persistent surface, not batchmode's landscape Screen. If either is
        /// ever changed to clear-and-forget, every capture after the first in a scene silently reverts
        /// to a 640x480 layout, and <see cref="EnsureCaptureSurface"/>'s assertion will not catch it
        /// because that runs once per scene, not once per shot.</summary>
        private void CaptureScreen(string screenName, string scenePath)
        {
            Assert.AreEqual(scenePath, _surfaceScenePath,
                $"capture of '{screenName}' needs {scenePath}'s capture surface; EnsureCaptureSurface must run after the scene loads.");
            Assert.IsNotNull(_surfaceCamera, $"the capture surface for {scenePath} lost its camera before '{screenName}'.");

            string path = Path.Combine(_outDir, $"ui_{screenName}.png");
            Canvas.ForceUpdateCanvases();
            bool captured = DemoCaptureController.TryCaptureCameraToPng(
                _surfaceCamera, path, _captureWidth, _captureHeight);

            // Name a render failure at its source (the primitive returns false for a null camera / no
            // graphics device / no pixels / write failure), then confirm the acceptance property: a
            // real, non-empty PNG on disk per screen — never a zero-PNG run that still prints "done".
            Assert.IsTrue(captured,
                $"DemoCaptureController.TryCaptureCameraToPng returned false for {path} — no frame rendered.");
            var info = new FileInfo(path);
            Assert.IsTrue(info.Exists && info.Length > 0,
                $"capture produced no PNG (or an empty one) at {path}.");
        }

        // ==================== helpers ====================

        /// <summary>Finds the capture camera WITHIN the named scene's own root hierarchy (not via
        /// <c>Camera.main</c>): the Game scene is loaded additively over a still-resident menu scene,
        /// so a global camera lookup could return the wrong scene's camera and render the wrong
        /// content. Mirrors the editor <c>SceneScreenshotTool</c>'s per-scene root search.</summary>
        private static Camera GetCaptureCamera(string scenePath)
        {
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            Assert.IsTrue(scene.IsValid() && scene.isLoaded, $"scene not loaded for capture: {scenePath}.");

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Camera camera = root.GetComponentInChildren<Camera>(true);
                if (camera != null)
                    return camera;
            }

            Assert.Fail($"no Camera found in scene '{scenePath}'.");
            return null;
        }

        private static Button GetPrivateButton(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} field not found (private wiring renamed?).");
            var button = field.GetValue(target) as Button;
            Assert.IsNotNull(button, $"{target.GetType().Name}.{fieldName} must be wired.");
            return button;
        }

        private static T GetPrivateField<T>(object target, string fieldName) where T : class
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} field not found.");
            var value = field.GetValue(target) as T;
            Assert.IsNotNull(value, $"{target.GetType().Name}.{fieldName} must be wired.");
            return value;
        }

        private IEnumerator WaitFrames()
        {
            for (int i = 0; i < _waitFrames; i++)
                yield return null;
        }

        private static GameObject LoadPrefab(string path)
        {
#if UNITY_EDITOR
            // Capture is an editor-only dev tool (runs in batchmode Editor, never a built player), so
            // the prefabs — outside Resources/ — are loaded via AssetDatabase.
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
#else
            return null;
#endif
        }

        internal static CaptureProfile ParseCaptureProfile(string rawArgs)
        {
            string outDir = null;
            int waitFrames = 2;
            bool clean = true;
            int width = DefaultCaptureWidth;
            int height = DefaultCaptureHeight;
            bool arenaSelectOnly = false;
            bool reducedMotion = false;
            bool showSpriteShowcase = false;
            int? arenaSelectScore = null;

            foreach (string arg in rawArgs.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (arg.StartsWith(CaptureDirPrefix, StringComparison.Ordinal))
                    outDir = arg.Substring(CaptureDirPrefix.Length).Trim();
                else if (arg.StartsWith(WaitFramesPrefix, StringComparison.Ordinal))
                {
                    if (int.TryParse(arg.Substring(WaitFramesPrefix.Length).Trim(), out int value) && value >= 0)
                        waitFrames = value;
                }
                else if (arg.StartsWith(CaptureWidthPrefix, StringComparison.Ordinal))
                    width = ParsePositiveDimension(arg, CaptureWidthPrefix);
                else if (arg.StartsWith(CaptureHeightPrefix, StringComparison.Ordinal))
                    height = ParsePositiveDimension(arg, CaptureHeightPrefix);
                else if (string.Equals(arg, NoCleanFlag, StringComparison.Ordinal))
                    clean = false;
                else if (string.Equals(arg, ArenaSelectOnlyFlag, StringComparison.Ordinal))
                    arenaSelectOnly = true;
                else if (arg.StartsWith(ArenaSelectScorePrefix, StringComparison.Ordinal))
                    arenaSelectScore = ParseNonNegativeInt(arg, ArenaSelectScorePrefix);
                else if (string.Equals(arg, ReducedMotionFlag, StringComparison.Ordinal))
                    reducedMotion = true;
                else if (string.Equals(arg, ShowSpriteShowcaseFlag, StringComparison.Ordinal))
                    showSpriteShowcase = true;
            }

            waitFrames = Mathf.Clamp(waitFrames, 0, 120);
            return new CaptureProfile(
                outDir,
                waitFrames,
                clean,
                width,
                height,
                arenaSelectOnly,
                reducedMotion,
                showSpriteShowcase,
                arenaSelectScore);
        }

        private static int ParsePositiveDimension(string arg, string prefix)
        {
            string rawValue = arg.Substring(prefix.Length).Trim();
            if (!int.TryParse(rawValue, out int value) || value <= 0)
                throw new ArgumentException($"{prefix}<value> must be a positive integer, got '{rawValue}'.");
            return value;
        }

        private static int ParseNonNegativeInt(string arg, string prefix)
        {
            string rawValue = arg.Substring(prefix.Length).Trim();
            if (!int.TryParse(rawValue, out int value) || value < 0)
                throw new ArgumentException(
                    $"{prefix}<value> must be a nonnegative integer, got '{rawValue}'.");
            return value;
        }

        private static CaptureCanvasState RetargetCanvasForCapture(Canvas canvas, Camera camera)
        {
            var state = new CaptureCanvasState(canvas);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            canvas.overrideSorting = true;
            canvas.sortingOrder = CaptureCanvasSortingOrder;
            return state;
        }

        private static void RestoreCanvasAfterCapture(CaptureCanvasState state)
        {
            Canvas canvas = state.Canvas;
            if (canvas == null)
                return;

            canvas.renderMode = state.RenderMode;
            canvas.worldCamera = state.WorldCamera;
            canvas.planeDistance = state.PlaneDistance;
            canvas.overrideSorting = state.OverrideSorting;
            canvas.sortingOrder = state.SortingOrder;
        }

        /// <summary>Deletes only <c>ui_*.png</c> at the out dir's top level (--clean semantics)
        /// — never recurses, never touches non-capture files.</summary>
        private static void DeleteExistingCaptures(string dir)
        {
            if (!Directory.Exists(dir))
                return;

            foreach (string file in Directory.GetFiles(dir, "ui_*.png", SearchOption.TopDirectoryOnly))
            {
                try { File.Delete(file); }
                catch (Exception ex) { Debug.LogWarning($"UiCaptureHarness: could not delete '{file}': {ex.Message}"); }
            }
        }
    }
}
