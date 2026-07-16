namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using System.Reflection;
    using CapySwarm.Testing;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.Types;
    using CapySwarm.UI;
    using TMPro;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UI;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using SetUp = NUnit.Framework.SetUpAttribute;
    using TearDown = NUnit.Framework.TearDownAttribute;

    /// <summary>
    /// <see cref="ProgressionHelper.ArenaOrder"/>, forced-Endless mode on enable, and Settings opening
    /// <see cref="MainMenuControllerTests"/>'s SetUp/TearDown — redirect SavePathProvider before
    /// anything touches <see cref="GlobalState.Instance"/>).
    ///
    /// NOTE (same EditMode/PlayMode trap MainMenuControllerTests documents): the Play button
    /// (<see cref="ArenaSelectController"/>'s <c>OnPlayRequested</c>), the bottom nav's Home tab, and
    /// <c>SceneTransition.EnsureInstance().TransitionTo(...)</c>, which reaches
    /// <c>SceneManager.LoadScene</c> — an API that throws outside real Play Mode. Those real-
    /// navigation call sites are proven in <see cref="ArenaSelectPlayModeTests"/> instead; this
    /// EditMode suite covers everything reachable without ever firing that call (carousel math,
    /// mode-forcing, Settings modal handling).
    /// </summary>
    [TestSuite]
    public class ArenaSelectControllerTests
    {
        private string _tempDir;
        private GameObject _controllerGo;
        private GameObject _cardGo;
        private GameObject _navGo;
        private GameObject _modeToggleGo;
        private GameObject _globalStateGo;
        private GameObject _modalRootGo;
        private GameObject _settingsModalTemplateGo;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_arenaselect_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);

            // ArenaSelectController reads/writes GlobalState.Instance (mode force-set, selected-arena
            // resolution) — build a real singleton instance up front (MainMenuControllerTests'
            // "Update_ReducedMotion" convention) rather than leaving Instance null, since several
            // assertions below need to observe the mutation.
            _globalStateGo = new GameObject("GlobalStateHost");
            var globalState = _globalStateGo.AddComponent<GlobalState>();
            // the lazy EnsureInitialized() seam reachable from State's getter rather than trust Awake
            // having already run, matching GlobalState/HerdView's own documented belt-and-suspenders.
            _ = globalState.State;
        }

        [TearDown]
        public void TearDown()
        {
            if (_controllerGo != null) UnityEngine.Object.DestroyImmediate(_controllerGo);
            if (_cardGo != null) UnityEngine.Object.DestroyImmediate(_cardGo);
            if (_navGo != null) UnityEngine.Object.DestroyImmediate(_navGo);
            if (_modeToggleGo != null) UnityEngine.Object.DestroyImmediate(_modeToggleGo);
            if (_globalStateGo != null) UnityEngine.Object.DestroyImmediate(_globalStateGo);
            if (_modalRootGo != null) UnityEngine.Object.DestroyImmediate(_modalRootGo);
            if (_settingsModalTemplateGo != null) UnityEngine.Object.DestroyImmediate(_settingsModalTemplateGo);
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        private (ArenaSelectController controller, ArenaCard card, Button prevButton, Button nextButton,
            TextMeshProUGUI indexText, TextMeshProUGUI statusText, BottomNavBar navBar,
            Button homeButton, Button skinsButton, Button settingsButton, ModeToggle modeToggle,
            RectTransform modalRoot, TextMeshProUGUI coinsLabel, TextMeshProUGUI rankLabel) Build()
        {
            (ArenaCard card, _) = BuildArenaCard();

            var prevGo = new GameObject("PrevButton", typeof(RectTransform), typeof(Image), typeof(Button));
            var prevButton = prevGo.GetComponent<Button>();
            prevButton.targetGraphic = prevGo.GetComponent<Image>();

            var nextGo = new GameObject("NextButton", typeof(RectTransform), typeof(Image), typeof(Button));
            var nextButton = nextGo.GetComponent<Button>();
            nextButton.targetGraphic = nextGo.GetComponent<Image>();

            var indexGo = new GameObject("IndexText", typeof(RectTransform));
            var indexText = indexGo.AddComponent<TextMeshProUGUI>();

            var statusGo = new GameObject("StatusText", typeof(RectTransform));
            var statusText = statusGo.AddComponent<TextMeshProUGUI>();

            _navGo = new GameObject("BottomNavBar");
            var (homeButton, homePanel, homeLabel) = CreateTab(_navGo.transform, "HomeTab");
            var (skinsButton, skinsPanel, skinsLabel) = CreateTab(_navGo.transform, "SkinsTab");
            var (settingsButton, settingsPanel, settingsLabel) = CreateTab(_navGo.transform, "SettingsTab");
            var navBar = _navGo.AddComponent<BottomNavBar>();
            var navSo = new SerializedObject(navBar);
            navSo.FindProperty("_homeButton").objectReferenceValue = homeButton;
            navSo.FindProperty("_skinsButton").objectReferenceValue = skinsButton;
            navSo.FindProperty("_settingsButton").objectReferenceValue = settingsButton;
            navSo.FindProperty("_homePanel").objectReferenceValue = homePanel;
            navSo.FindProperty("_skinsPanel").objectReferenceValue = skinsPanel;
            navSo.FindProperty("_settingsPanel").objectReferenceValue = settingsPanel;
            navSo.FindProperty("_homeLabel").objectReferenceValue = homeLabel;
            navSo.FindProperty("_skinsLabel").objectReferenceValue = skinsLabel;
            navSo.FindProperty("_settingsLabel").objectReferenceValue = settingsLabel;
            navSo.ApplyModifiedPropertiesWithoutUndo();
            InvokePrivate(navBar, "Awake");

            _modeToggleGo = new GameObject("ModeToggle");
            var (arcadeButton, arcadePanel) = CreateModePill(_modeToggleGo.transform, "ArcadePill");
            var (endlessButton, endlessPanel) = CreateModePill(_modeToggleGo.transform, "EndlessPill");
            var modeToggle = _modeToggleGo.AddComponent<ModeToggle>();
            var modeSo = new SerializedObject(modeToggle);
            modeSo.FindProperty("_arcadeButton").objectReferenceValue = arcadeButton;
            modeSo.FindProperty("_endlessButton").objectReferenceValue = endlessButton;
            modeSo.FindProperty("_arcadePanel").objectReferenceValue = arcadePanel;
            modeSo.FindProperty("_endlessPanel").objectReferenceValue = endlessPanel;
            modeSo.ApplyModifiedPropertiesWithoutUndo();
            InvokePrivate(modeToggle, "Awake");

            _modalRootGo = new GameObject("ModalRoot", typeof(RectTransform));
            var modalRoot = (RectTransform)_modalRootGo.transform;

            // Stand-in for the real SettingsModal.prefab asset — see MainMenuControllerTests' identical
            // note (SettingsModalPrefabTests owns the real asset's wiring coverage).
            _settingsModalTemplateGo = new GameObject("SettingsModalTemplate");
            _settingsModalTemplateGo.AddComponent<SettingsModal>();

            _controllerGo = new GameObject("ArenaSelectController");
            _controllerGo.SetActive(false);

            var coinsLabelGo = new GameObject("CoinsLabel", typeof(RectTransform));
            coinsLabelGo.transform.SetParent(_controllerGo.transform, false);
            var coinsLabel = coinsLabelGo.AddComponent<TextMeshProUGUI>();

            var rankLabelGo = new GameObject("RankLabel", typeof(RectTransform));
            rankLabelGo.transform.SetParent(_controllerGo.transform, false);
            var rankLabel = rankLabelGo.AddComponent<TextMeshProUGUI>();

            var controller = _controllerGo.AddComponent<ArenaSelectController>();
            var so = new SerializedObject(controller);
            so.FindProperty("_arenaCard").objectReferenceValue = card;
            so.FindProperty("_prevButton").objectReferenceValue = prevButton;
            so.FindProperty("_nextButton").objectReferenceValue = nextButton;
            so.FindProperty("_indexText").objectReferenceValue = indexText;
            so.FindProperty("_statusText").objectReferenceValue = statusText;
            so.FindProperty("_coinsLabel").objectReferenceValue = coinsLabel;
            so.FindProperty("_rankLabel").objectReferenceValue = rankLabel;
            so.FindProperty("_bottomNav").objectReferenceValue = navBar;
            so.FindProperty("_modeToggle").objectReferenceValue = modeToggle;
            so.FindProperty("_settingsModalPrefab").objectReferenceValue = _settingsModalTemplateGo;
            so.FindProperty("_modalRoot").objectReferenceValue = modalRoot;
            so.ApplyModifiedPropertiesWithoutUndo();
            _controllerGo.SetActive(true);
            // This non-ExecuteInEditMode component does not receive lifecycle messages from
            // SetActive in EditMode, so the fixture must simulate the runtime sequence explicitly.
            InvokePrivate(controller, "Awake");
            InvokePrivate(controller, "OnEnable");

            return (controller, card, prevButton, nextButton, indexText, statusText, navBar,
                homeButton, skinsButton, settingsButton, modeToggle, modalRoot, coinsLabel, rankLabel);
        }

        private (ArenaCard, GameObject) BuildArenaCard()
        {
            _cardGo = new GameObject("ArenaCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel));
            var framePanel = _cardGo.GetComponent<GlowPanel>();
            framePanel.ApplyStyle(GlowStyle.None);

            var bgGo = new GameObject("CardBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgGo.transform.SetParent(_cardGo.transform, false);
            var cardBackground = bgGo.AddComponent<BackgroundGradient>();

            var nameGo = new GameObject("NameText", typeof(RectTransform));
            nameGo.transform.SetParent(_cardGo.transform, false);
            var nameText = nameGo.AddComponent<TextMeshProUGUI>();

            var diffGo = new GameObject("DifficultyText", typeof(RectTransform));
            diffGo.transform.SetParent(_cardGo.transform, false);
            var difficultyText = diffGo.AddComponent<TextMeshProUGUI>();

            var bestGo = new GameObject("BestScoreText", typeof(RectTransform));
            bestGo.transform.SetParent(_cardGo.transform, false);
            var bestScoreText = bestGo.AddComponent<TextMeshProUGUI>();

            var lockGo = new GameObject("LockOverlay", typeof(RectTransform));
            lockGo.transform.SetParent(_cardGo.transform, false);
            var lockTextGo = new GameObject("LockText", typeof(RectTransform));
            lockTextGo.transform.SetParent(lockGo.transform, false);
            var lockText = lockTextGo.AddComponent<TextMeshProUGUI>();

            var buttonGo = new GameObject("PlayButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.transform.SetParent(_cardGo.transform, false);
            var playButton = buttonGo.GetComponent<Button>();
            playButton.targetGraphic = buttonGo.GetComponent<Image>();

            var card = _cardGo.AddComponent<ArenaCard>();
            var so = new SerializedObject(card);
            so.FindProperty("_framePanel").objectReferenceValue = framePanel;
            so.FindProperty("_cardBackground").objectReferenceValue = cardBackground;
            so.FindProperty("_nameText").objectReferenceValue = nameText;
            so.FindProperty("_difficultyText").objectReferenceValue = difficultyText;
            so.FindProperty("_bestScoreText").objectReferenceValue = bestScoreText;
            so.FindProperty("_lockOverlay").objectReferenceValue = lockGo;
            so.FindProperty("_lockText").objectReferenceValue = lockText;
            so.FindProperty("_playButton").objectReferenceValue = playButton;
            so.ApplyModifiedPropertiesWithoutUndo();
            InvokePrivate(card, "Awake");

            return (card, _cardGo);
        }

        private static (Button, GlowPanel, TextMeshProUGUI) CreateTab(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button));
            go.transform.SetParent(parent, false);
            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(GlowStyle.None);
            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var label = labelGo.AddComponent<TextMeshProUGUI>();

            return (button, panel, label);
        }

        private static (Button, GlowPanel) CreateModePill(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Button));
            go.transform.SetParent(parent, false);
            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(GlowStyle.None);
            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            return (button, panel);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            AssertThat(method).IsNotNull();
            method.Invoke(target, null);
        }

        [TestCase]
        public void OnEnable_ForcesEndlessMode_OnGlobalStateAndModeToggle()
        {
            GlobalState.Instance.SelectedMode = GameMode.Arcade; // simulate a stale Arcade selection.
            var (_, _, _, _, _, _, _, _, _, _, modeToggle, _, _, _) = Build();

            AssertThat(GlobalState.Instance.SelectedMode).IsEqual(GameMode.Endless);
            AssertThat(modeToggle.CurrentMode).IsEqual(GameMode.Endless);
        }

        [TestCase]
        public void OnEnable_ResolvesInitialIndex_FromGlobalStateSelectedArenaId()
        {
            GlobalState.Instance.SelectedArenaId = ArenaId.PoolParty;
            var (_, card, _, _, indexText, _, _, _, _, _, _, _, _, _) = Build();

            int expectedIndex = ArenaSelectFlow.IndexOfArena(ArenaId.PoolParty);
            AssertThat(card.CurrentArenaId).IsEqual(ArenaId.PoolParty);
            AssertString(indexText.text).IsEqual($"{expectedIndex + 1} / {ProgressionHelper.ArenaOrder.Length}");
        }

        [TestCase]
        public void NextButton_AdvancesCarousel_WrappingPastTheLastArena()
        {
            GlobalState.Instance.SelectedArenaId = ProgressionHelper.ArenaOrder[ProgressionHelper.ArenaOrder.Length - 1];
            var (_, card, _, nextButton, indexText, _, _, _, _, _, _, _, _, _) = Build();

            nextButton.onClick.Invoke();

            AssertThat(card.CurrentArenaId).IsEqual(ProgressionHelper.ArenaOrder[0]);
            AssertString(indexText.text).IsEqual($"1 / {ProgressionHelper.ArenaOrder.Length}");
        }

        [TestCase]
        public void PrevButton_RetreatsCarousel_WrappingBeforeTheFirstArena()
        {
            GlobalState.Instance.SelectedArenaId = ProgressionHelper.ArenaOrder[0];
            var (_, card, prevButton, _, indexText, _, _, _, _, _, _, _, _, _) = Build();

            prevButton.onClick.Invoke();

            AssertThat(card.CurrentArenaId).IsEqual(ProgressionHelper.ArenaOrder[ProgressionHelper.ArenaOrder.Length - 1]);
            AssertString(indexText.text).IsEqual($"{ProgressionHelper.ArenaOrder.Length} / {ProgressionHelper.ArenaOrder.Length}");
        }

        [TestCase]
        public void HandleSwipe_AcceptedLeftAndRightDeltas_ReuseCarouselNavigation()
        {
            GlobalState.Instance.SelectedArenaId = ProgressionHelper.ArenaOrder[0];
            var (controller, card, _, _, indexText, _, _, _, _, _, _, _, _, _) = Build();

            controller.HandleSwipe(new Vector2(-100f, 0f));

            AssertThat(card.CurrentArenaId).IsEqual(ProgressionHelper.ArenaOrder[1]);
            AssertString(indexText.text).IsEqual($"2 / {ProgressionHelper.ArenaOrder.Length}");

            controller.HandleSwipe(new Vector2(100f, 0f));

            AssertThat(card.CurrentArenaId).IsEqual(ProgressionHelper.ArenaOrder[0]);
            AssertString(indexText.text).IsEqual($"1 / {ProgressionHelper.ArenaOrder.Length}");
        }

        [TestCase]
        public void HandleSwipe_RejectedDeltas_DoNotChangeTheVisibleArena()
        {
            GlobalState.Instance.SelectedArenaId = ProgressionHelper.ArenaOrder[0];
            var (controller, card, _, _, indexText, _, _, _, _, _, _, _, _, _) = Build();

            controller.HandleSwipe(new Vector2(59.999f, 0f));
            controller.HandleSwipe(new Vector2(120f, 60f));
            controller.HandleSwipe(Vector2.zero);

            AssertThat(card.CurrentArenaId).IsEqual(ProgressionHelper.ArenaOrder[0]);
            AssertString(indexText.text).IsEqual($"1 / {ProgressionHelper.ArenaOrder.Length}");
        }

        [TestCase]
        public void TransitionLock_BlocksArrowButtonsAndSwipesBeforeCarouselMutation()
        {
            GlobalState.Instance.SelectedArenaId = ProgressionHelper.ArenaOrder[0];
            var (controller, card, prevButton, nextButton, indexText, _, _, _, _, _, _, _, _, _) = Build();
            typeof(ArenaSelectController)
                .GetField("_transitionLocked", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(controller, true);

            nextButton.onClick.Invoke();
            prevButton.onClick.Invoke();
            controller.HandleSwipe(new Vector2(-100f, 0f));

            AssertThat(card.CurrentArenaId).IsEqual(ProgressionHelper.ArenaOrder[0]);
            AssertString(indexText.text).IsEqual($"1 / {ProgressionHelper.ArenaOrder.Length}");
        }

        [TestCase]
        public void Carousel_ShowsLockedArenaWithRequirementText_AndDisablesPlay()
        {
            GlobalState.Instance.SelectedArenaId = ArenaId.Mall;
            var (_, card, _, nextButton, _, _, _, _, _, _, _, _, _, _) = Build(); // Mall -> Ohio (locked on a fresh save).

            nextButton.onClick.Invoke();

            AssertThat(card.CurrentArenaId).IsEqual(ArenaId.Ohio);
            var playButton = (Button)_cardGo.transform.Find("PlayButton").GetComponent<Button>();
            AssertBool(playButton.interactable).IsFalse();
            var lockOverlay = _cardGo.transform.Find("LockOverlay").gameObject;
            AssertBool(lockOverlay.activeSelf).IsTrue();
        }

        /// would stay showing Endless's unlock state (interactable) until the next Prev/Next press
        /// happened to refresh it, even though the mode already flipped to Arcade underneath it.</summary>
        [TestCase]
        public void ModeToggle_ModeChanged_ImmediatelyRefreshesTheVisibleCardsUnlockState()
        {
            GlobalState.Instance.SelectedArenaId = ArenaId.Ohio;
            // Ohio unlocked under Endless (Battle progression) but NOT under Arcade — independent tracks.
            ProgressionHelper.RecordScore(GlobalState.Instance.State, ArenaId.Mall, GameMode.Endless, 200);

            var (_, card, _, _, _, _, _, _, _, _, modeToggle, _, _, _) = Build();
            var playButton = (Button)_cardGo.transform.Find("PlayButton").GetComponent<Button>();

            AssertThat(card.CurrentArenaId).IsEqual(ArenaId.Ohio);
            AssertBool(playButton.interactable).IsTrue(); // Endless: unlocked via the recorded Mall score.

            modeToggle.SetMode(GameMode.Arcade);

            AssertBool(playButton.interactable).IsFalse(); // Arcade: no Arcade score recorded, so still locked.
        }

        // overlay and reverts the nav tab back to Home (mirrors MainMenuControllerTests' identical
        // treatment).
        [TestCase]
        public void SettingsTab_OpensSettingsModal_AsChildOfModalRoot_AndRevertsActiveTabBackToHome()
        {
            var (_, _, _, _, _, _, navBar, _, _, settingsButton, _, modalRoot, _, _) = Build();

            settingsButton.onClick.Invoke();

            // AssertBool(x != null) rather than AssertThat(unityObject).IsNotNull() — see
            // MainMenuControllerTests' identical note.
            AssertBool(modalRoot.GetComponentInChildren<SettingsModal>(true) != null).IsTrue();
            AssertInt(navBar.ActiveTabIndex).IsEqual(BottomNavBar.HomeTabIndex);
        }

        [TestCase]
        public void SettingsTab_PressedTwiceWhileOpen_DoesNotOpenASecondModal()
        {
            var (_, _, _, _, _, _, _, _, _, settingsButton, _, modalRoot, _, _) = Build();

            settingsButton.onClick.Invoke();
            settingsButton.onClick.Invoke();

            AssertInt(modalRoot.GetComponentsInChildren<SettingsModal>(true).Length).IsEqual(1);
        }

        [TestCase]
        public void OnEnable_MissingGlobalState_ShowsZeroCoinsAndBronzeRank()
        {
            UnityEngine.Object.DestroyImmediate(_globalStateGo);
            _globalStateGo = null;
            GlobalState.ResetForTests();

            var (_, _, _, _, _, _, _, _, _, _, _, _, coinsLabel, rankLabel) = Build();
            RankInfo bronze = RankHelper.RankTiers[PlayerRank.Bronze];

            AssertString(coinsLabel.text).IsEqual(ExpectedCoinsText(0));
            AssertString(rankLabel.text).IsEqual(ExpectedRankText(bronze));
            AssertUsesSharedEmojiSpriteAsset(coinsLabel);
            AssertUsesSharedEmojiSpriteAsset(rankLabel);
        }

        [TestCase]
        public void OnEnable_ProjectsSavedCoinsAndBestScoreRank()
        {
            RankInfo legendary = RankHelper.RankTiers[PlayerRank.Legendary];
            GlobalState.Instance.AddCoins(12345);
            GlobalState.Instance.UpdateBestScore(legendary.MinScore);

            var (_, _, _, _, _, _, _, _, _, _, _, _, coinsLabel, rankLabel) = Build();

            AssertString(coinsLabel.text).IsEqual(ExpectedCoinsText(12345));
            AssertString(rankLabel.text).IsEqual(ExpectedRankText(legendary));
        }

        [TestCase]
        public void CoinsChanged_RefreshesCurrentBalanceThroughEmojiProjection()
        {
            var (_, _, _, _, _, _, _, _, _, _, _, _, coinsLabel, _) = Build();

            GlobalState.Instance.AddCoins(345);

            AssertString(coinsLabel.text).IsEqual(ExpectedCoinsText(345));
            AssertBool(coinsLabel.text.Contains("💰")).IsFalse();
            AssertUsesSharedEmojiSpriteAsset(coinsLabel);
        }

        [TestCase]
        public void BestScoreChanged_RefreshesRankAtEveryRankBoundary()
        {
            var (_, _, _, _, _, _, _, _, _, _, _, _, _, rankLabel) = Build();

            foreach (PlayerRank playerRank in Enum.GetValues(typeof(PlayerRank)))
            {
                RankInfo expected = RankHelper.RankTiers[playerRank];
                if (expected.MinScore > 0)
                    GlobalState.Instance.UpdateBestScore(expected.MinScore);

                AssertString(rankLabel.text).IsEqual(ExpectedRankText(expected));
                AssertBool(rankLabel.text.Contains(expected.Emoji)).IsFalse();
            }

            AssertUsesSharedEmojiSpriteAsset(rankLabel);
        }

        [TestCase]
        public void OnDisable_UnsubscribesUntilReEnableRefreshesAndResubscribes()
        {
            var (controller, _, _, _, _, _, _, _, _, _, _, _, coinsLabel, rankLabel) = Build();
            string coinsBeforeDisable = coinsLabel.text;
            string rankBeforeDisable = rankLabel.text;

            _controllerGo.SetActive(false);
            InvokePrivate(controller, "OnDisable");
            GlobalState.Instance.AddCoins(50);
            GlobalState.Instance.UpdateBestScore(RankHelper.RankTiers[PlayerRank.Gold].MinScore);

            AssertString(coinsLabel.text).IsEqual(coinsBeforeDisable);
            AssertString(rankLabel.text).IsEqual(rankBeforeDisable);

            _controllerGo.SetActive(true);
            InvokePrivate(controller, "OnEnable");

            AssertString(coinsLabel.text).IsEqual(ExpectedCoinsText(50));
            AssertString(rankLabel.text).IsEqual(ExpectedRankText(RankHelper.RankTiers[PlayerRank.Gold]));

            GlobalState.Instance.AddCoins(25);
            GlobalState.Instance.UpdateBestScore(RankHelper.RankTiers[PlayerRank.Diamond].MinScore);

            AssertString(coinsLabel.text).IsEqual(ExpectedCoinsText(75));
            AssertString(rankLabel.text).IsEqual(ExpectedRankText(RankHelper.RankTiers[PlayerRank.Diamond]));
        }

        private static string ExpectedCoinsText(int coins)
        {
            return EmojiTextUtil.Sanitize($"💰 {coins}");
        }

        private static string ExpectedRankText(RankInfo rank)
        {
            return EmojiTextUtil.Sanitize($"{rank.Emoji} {rank.Label}");
        }

        private static void AssertUsesSharedEmojiSpriteAsset(TextMeshProUGUI label)
        {
            ThemePalette palette = ThemePalette.Load();
            AssertBool(palette != null).IsTrue();
            AssertBool(palette.EmojiSpriteAsset != null).IsTrue();
            AssertBool(label.spriteAsset == palette.EmojiSpriteAsset).IsTrue();
        }

        // navigation are NOT tested here — all three reach
        // SceneTransition.EnsureInstance().TransitionTo(...) -> SceneManager.LoadScene, which throws
        // outside real Play Mode (the exact trap MainMenuControllerTests documents for OnTapToStart).
        // See ArenaSelectPlayModeTests for the real, unambiguous proof of all three.
    }
}
