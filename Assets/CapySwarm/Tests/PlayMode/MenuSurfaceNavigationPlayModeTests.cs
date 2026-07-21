namespace CapySwarm.Tests
{
    using System.Collections;
    using System.IO;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.InputSystem;
    using UnityEngine.InputSystem.LowLevel;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using UnityEngine.UI;
    using TMPro;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.Types;
    using CapySwarm.UI;

    /// <summary>Real Input System navigation proof for the responsive menu focus scopes.</summary>
    [TestFixture]
    public sealed class MenuSurfaceNavigationPlayModeTests
    {
        private const string MainMenuScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";
        private const string SkinsShopScenePath = "Assets/CapySwarm/Content/Scenes/SkinsShop.unity";
        private const string GameScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const int CloseDeliveryMaxFrames = 10;

        private Keyboard _keyboard;
        private bool _createdKeyboard;
        private Gamepad _gamepad;
        private Gamepad _previousGamepad;
        private InputSettings.BackgroundBehavior _previousBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _previousEditorInputBehavior;
        private string _tempDirectory;
        private GameObject _globalStateObject;
        private SettingsModal _settingsModal;
        private Button _settingsTab;
        private SkinsShopController _skinsShopController;
        private ResultsOverlay _resultsOverlay;
        private GameObject _resultsPanelRoot;

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            _previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            _previousEditorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;

            _keyboard = Keyboard.current;
            if (_keyboard == null)
            {
                _keyboard = InputSystem.AddDevice<Keyboard>();
                _createdKeyboard = true;
            }
            _previousGamepad = Gamepad.current;
            _gamepad = InputSystem.AddDevice<Gamepad>();

            if (GlobalState.Instance != null)
                Object.Destroy(GlobalState.Instance.gameObject);
            yield return null;
            GlobalState.ResetForTests();

            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "capy_menu_surface_navigation_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDirectory);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDirectory);
            _globalStateObject = new GameObject("MenuSurfaceNavigation_GlobalState");
            GlobalState globalState = _globalStateObject.AddComponent<GlobalState>();
            _ = globalState.State;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            if (_keyboard != null && _keyboard.added)
                InputSystem.ResetDevice(_keyboard);
            if (_gamepad != null && _gamepad.added)
                InputSystem.ResetDevice(_gamepad);

            if (_createdKeyboard && _keyboard != null && _keyboard.added)
                InputSystem.RemoveDevice(_keyboard);
            else if (_keyboard != null && _keyboard.added)
                _keyboard.MakeCurrent();
            if (_gamepad != null && _gamepad.added)
                InputSystem.RemoveDevice(_gamepad);
            if (_previousGamepad != null && _previousGamepad.added)
                _previousGamepad.MakeCurrent();

            _keyboard = null;
            _createdKeyboard = false;
            _gamepad = null;
            _previousGamepad = null;
            InputSystem.settings.backgroundBehavior = _previousBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _previousEditorInputBehavior;

            foreach (string scenePath in new[] { MainMenuScenePath, SkinsShopScenePath, GameScenePath })
            {
                Scene loadedScene = SceneManager.GetSceneByPath(scenePath);
                if (!loadedScene.IsValid() || !loadedScene.isLoaded)
                    continue;

                if (SceneManager.GetActiveScene() == loadedScene)
                {
                    Scene scratch = SceneManager.CreateScene(
                        "MenuSurfaceNavigation_Scratch_" + System.Guid.NewGuid().ToString("N"));
                    SceneManager.SetActiveScene(scratch);
                }
                yield return SceneManager.UnloadSceneAsync(loadedScene);
            }

            if (GlobalState.Instance != null)
                Object.Destroy(GlobalState.Instance.gameObject);
            yield return null;
            GlobalState.ResetForTests();
            _globalStateObject = null;
            _settingsModal = null;
            _settingsTab = null;
            _skinsShopController = null;
            _resultsOverlay = null;
            _resultsPanelRoot = null;

            SavePathProvider.ResetForTests();
            if (!string.IsNullOrEmpty(_tempDirectory) && Directory.Exists(_tempDirectory))
                Directory.Delete(_tempDirectory, recursive: true);
            _tempDirectory = null;
        }

        [UnityTest]
        public IEnumerator Settings_KeyboardTraversesDownAndBackThenSubmitsMusicToggle()
        {
            yield return LoadMainMenuAndOpenSettings();
            Selectable[] order = GetSettingsOrder();
            RectTransform viewport = FindViewport();
            AssertSelected(order[0], viewport);

            for (int i = 1; i < order.Length; i++)
            {
                yield return PressKeyboard(Key.DownArrow);
                AssertSelected(order[i], viewport);
            }
            for (int i = order.Length - 2; i >= 0; i--)
            {
                yield return PressKeyboard(Key.UpArrow);
                AssertSelected(order[i], viewport);
            }

            Toggle music = (Toggle)order[0];
            bool wasEnabled = music.isOn;
            yield return PressKeyboard(Key.Enter);

            Assert.AreNotEqual(wasEnabled, music.isOn,
                "Enter on the selected Music row must retain native Toggle submit semantics.");
            Assert.AreSame(music.gameObject, EventSystem.current.currentSelectedGameObject);
        }

        [UnityTest]
        public IEnumerator Settings_GamepadTraversesExactOrderAndSubmitsCloseThenRestoresSelection()
        {
            yield return LoadMainMenuAndOpenSettings();
            Selectable[] order = GetSettingsOrder();
            RectTransform viewport = FindViewport();
            AssertSelected(order[0], viewport);

            for (int i = 1; i < order.Length; i++)
            {
                yield return PressGamepad(GamepadButton.DpadDown);
                AssertSelected(order[i], viewport);
            }

            yield return PressGamepad(GamepadButton.South);
            yield return WaitForSettingsToClose();

            Assert.IsTrue(_settingsModal == null, "button-south on Close must dismiss Settings.");
            Assert.AreSame(_settingsTab.gameObject, EventSystem.current.currentSelectedGameObject,
                "closing the focus scope must restore the still-active Settings tab selection.");
        }

        [UnityTest]
        public IEnumerator Settings_CloseWithInactivePriorSelectionClearsOwnedSelection()
        {
            yield return LoadMainMenuAndOpenSettings();
            Button close = GetPrivateField<Button>(_settingsModal, "_closeButton");
            EventSystem.current.SetSelectedGameObject(close.gameObject);
            AssertSelected(close, FindViewport());
            _settingsTab.gameObject.SetActive(false);

            close.onClick.Invoke();
            yield return WaitForSettingsToClose();

            Assert.IsNull(EventSystem.current.currentSelectedGameObject,
                "an inactive prior target must not be restored after Settings releases its owned selection.");
        }

        [UnityTest]
        public IEnumerator SettingsTutorial_MixedDevicesNavigateSubmitAndRestoreHowToPlayFocus()
        {
            yield return LoadMainMenuAndOpenSettings();
            Selectable[] settingsOrder = GetSettingsOrder();
            Button howToPlay = (Button)settingsOrder[9];

            for (int i = 1; i <= 9; i++)
                yield return PressKeyboard(Key.DownArrow);
            AssertSelected(howToPlay, FindViewport());

            yield return PressKeyboard(Key.Enter);
            yield return null;

            TutorialOverlay tutorial = Object.FindFirstObjectByType<TutorialOverlay>();
            Assert.IsNotNull(tutorial, "How to Play submit must instantiate TutorialOverlay.prefab.");
            Button prev = GetPrivateField<Button>(tutorial, "_prevButton");
            Button next = GetPrivateField<Button>(tutorial, "_nextButton");
            Button close = GetPrivateField<Button>(tutorial, "_closeButton");
            Assert.AreSame(next.gameObject, EventSystem.current.currentSelectedGameObject,
                "Tutorial must claim focus on its enabled forward action after activation settles.");

            yield return PressKeyboard(Key.Enter);
            Assert.AreEqual(1, tutorial.CurrentPage,
                "keyboard submit must advance the Tutorial page.");

            yield return PressGamepad(GamepadButton.South);
            yield return PressGamepad(GamepadButton.South);
            Assert.AreEqual(tutorial.PageCount - 1, tutorial.CurrentPage,
                "gamepad submit must reach the final Tutorial page.");
            Assert.AreSame(close.gameObject, EventSystem.current.currentSelectedGameObject,
                "when Next disables on the final page, focus must move to Close.");

            yield return PressGamepad(GamepadButton.DpadUp);
            Assert.AreSame(prev.gameObject, EventSystem.current.currentSelectedGameObject);
            yield return PressGamepad(GamepadButton.DpadDown);
            Assert.AreSame(close.gameObject, EventSystem.current.currentSelectedGameObject);
            yield return PressGamepad(GamepadButton.South);
            yield return null;

            Assert.IsTrue(tutorial == null, "gamepad submit on Close must destroy Tutorial.");
            Assert.IsNotNull(_settingsModal, "closing Tutorial must leave Settings open.");
            Assert.AreSame(howToPlay.gameObject, EventSystem.current.currentSelectedGameObject,
                "Tutorial must restore the Settings control that opened it.");
        }

        [UnityTest]
        public IEnumerator SkinsShop_MixedDevicesEnterTraverseSubmitAndRecoverFocusAfterRegeneration()
        {
            yield return LoadSkinsShopWithAvailableActions();
            SkinCard[] cards = GetShopCards();
            SkinCard frog = System.Array.Find(cards, card => card.CurrentSkinId == "frog");
            Assert.IsNotNull(frog);
            Assert.IsTrue(frog.ActionButton.interactable);
            AssertFocused(frog.ActionButton);

            yield return PressKeyboard(Key.Enter);
            Assert.AreEqual("frog", GlobalState.Instance.State.SelectedSkinId,
                "keyboard submit must retain the existing equip action.");

            cards = GetShopCards();
            SkinCard defaultCard = System.Array.Find(cards, card => card.CurrentSkinId == "default");
            Assert.IsNotNull(defaultCard);
            Assert.IsTrue(defaultCard.ActionButton.interactable);
            AssertFocused(defaultCard.ActionButton);

            Button currentAction = defaultCard.ActionButton;
            foreach (string skinId in new[] { "banana", "sunglasses", "bee", "frog_suit" })
            {
                SkinCard nextCard = System.Array.Find(cards, card => card.CurrentSkinId == skinId);
                Assert.IsNotNull(nextCard, $"expected first-column card '{skinId}'.");
                Assert.AreSame(
                    nextCard.ActionButton,
                    currentAction.navigation.selectOnDown,
                    $"down from {currentAction.name} must reach '{skinId}'.");
                yield return PressGamepad(GamepadButton.DpadDown);
                AssertFocused(nextCard.ActionButton);
                currentAction = nextCard.ActionButton;
            }

            Button back = GetPrivateField<Button>(_skinsShopController, "_backButton");
            Button home = GetPrivateField<Button>(_skinsShopController, "_homeTabButton");
            Button skins = GetPrivateField<Button>(_skinsShopController, "_skinsTabButton");
            Button settings = GetPrivateField<Button>(_skinsShopController, "_settingsTabButton");
            Assert.AreSame(back, currentAction.navigation.selectOnDown,
                "down from the final first-column row must reach Back.");
            yield return PressGamepad(GamepadButton.DpadDown);
            AssertFocused(back);
            yield return PressGamepad(GamepadButton.DpadDown);
            AssertFocused(home);
            yield return PressGamepad(GamepadButton.DpadRight);
            AssertFocused(skins);
            yield return PressGamepad(GamepadButton.DpadRight);
            AssertFocused(settings);
            yield return PressGamepad(GamepadButton.DpadUp);
            AssertFocused(back);
            Button lastAvailableCard = back.navigation.selectOnUp as Button;
            Assert.IsNotNull(lastAvailableCard);
            yield return PressGamepad(GamepadButton.DpadUp);
            AssertFocused(lastAvailableCard);
            yield return PressGamepad(GamepadButton.South);

            ConfirmModal confirmModal = Object.FindFirstObjectByType<ConfirmModal>();
            Assert.IsNotNull(confirmModal,
                "gamepad submit on an affordable card must retain the purchase-confirm path.");
            Button confirmButton = GetPrivateField<Button>(confirmModal, "_confirmButton");
            Button cancelButton = GetPrivateField<Button>(confirmModal, "_cancelButton");
            AssertFocused(confirmButton);

            yield return PressGamepad(GamepadButton.DpadLeft);
            AssertFocused(cancelButton);
            yield return PressGamepad(GamepadButton.South);
            yield return null;

            Assert.IsTrue(confirmModal == null, "gamepad submit must close the purchase confirmation.");
            AssertFocused(lastAvailableCard);
        }

        [UnityTest]
        public IEnumerator Results_KeyboardTraversesExactOrderAndSubmitsPlayAgain()
        {
            yield return LoadGameAndShowResults();
            Button[] order = GetResultsOrder();
            RectTransform viewport = FindResultsViewport();
            AssertSelected(order[0], viewport);
            AssertResultRowsUseCompactDynamicFontCards();

            for (int i = 1; i < order.Length; i++)
            {
                yield return PressKeyboard(Key.DownArrow);
                AssertSelected(order[i], viewport);
            }
            for (int i = order.Length - 2; i >= 0; i--)
            {
                yield return PressKeyboard(Key.UpArrow);
                AssertSelected(order[i], viewport);
            }

            yield return PressKeyboard(Key.Enter);
            AssertResultsRestartReleasedSelection();
        }

        [UnityTest]
        public IEnumerator Results_GamepadTraversesExactOrderAndSubmitsPlayAgain()
        {
            yield return LoadGameAndShowResults();
            Button[] order = GetResultsOrder();
            RectTransform viewport = FindResultsViewport();
            AssertSelected(order[0], viewport);

            for (int i = 1; i < order.Length; i++)
            {
                yield return PressGamepad(GamepadButton.DpadDown);
                AssertSelected(order[i], viewport);
            }
            for (int i = order.Length - 2; i >= 0; i--)
            {
                yield return PressGamepad(GamepadButton.DpadUp);
                AssertSelected(order[i], viewport);
            }

            yield return PressGamepad(GamepadButton.South);
            AssertResultsRestartReleasedSelection();
        }

        private IEnumerator LoadMainMenuAndOpenSettings()
        {
            Assert.IsTrue(File.Exists(MainMenuScenePath), $"MainMenu scene missing at {MainMenuScenePath}.");
            yield return SceneManager.LoadSceneAsync(MainMenuScenePath, LoadSceneMode.Single);
            yield return null;

            BottomNavBar navigation = Object.FindFirstObjectByType<BottomNavBar>();
            Assert.IsNotNull(navigation, "MainMenu must contain BottomNavBar.");
            _settingsTab = GetPrivateField<Button>(navigation, "_settingsButton");
            EventSystem eventSystem = EventSystem.current;
            Assert.IsNotNull(eventSystem, "MainMenu must contain its real EventSystem.");
            Assert.IsNotNull(eventSystem.currentInputModule as UnityEngine.InputSystem.UI.InputSystemUIInputModule,
                "MainMenu EventSystem must use InputSystemUIInputModule.");

            eventSystem.SetSelectedGameObject(_settingsTab.gameObject);
            _settingsTab.onClick.Invoke();
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;

            _settingsModal = Object.FindFirstObjectByType<SettingsModal>();
            Assert.IsNotNull(_settingsModal, "the real Settings tab must instantiate SettingsModal.prefab.");
        }

        private IEnumerator LoadGameAndShowResults()
        {
            Assert.IsTrue(File.Exists(GameScenePath), $"Game scene missing at {GameScenePath}.");
            GlobalState.Instance.State.HasSeenInGameOnboarding = true;
            yield return SceneManager.LoadSceneAsync(GameScenePath, LoadSceneMode.Single);
            yield return null;

            EventSystem eventSystem = EventSystem.current;
            Assert.IsNotNull(eventSystem, "Game must contain its real EventSystem.");
            Assert.IsNotNull(eventSystem.currentInputModule as UnityEngine.InputSystem.UI.InputSystemUIInputModule,
                "Game EventSystem must use InputSystemUIInputModule.");
            eventSystem.SetSelectedGameObject(null);

            _resultsOverlay = Object.FindFirstObjectByType<ResultsOverlay>();
            Assert.IsNotNull(_resultsOverlay, "the real Game scene must contain ResultsOverlay.");
            _resultsPanelRoot = GetPrivateField<GameObject>(_resultsOverlay, "_panelRoot");
            Assert.IsFalse(_resultsPanelRoot.activeSelf, "Results panel must start hidden.");

            var state = new RoundState
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Endless,
                FinalScore = 250,
                MaxHerdSize = 7,
                BotsDefeated = 4,
                CoinsCollected = 30,
            };
            var summary = new RoundResultSummary
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Endless,
                FinalScore = 250,
                IsNewArenaBest = true,
                IsTop3 = true,
                IsNewGlobalBest = true,
            };
            _resultsOverlay.ApplyRoundResultsForTests(state, summary);
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.IsTrue(_resultsOverlay.IsShown);
        }

        private IEnumerator LoadSkinsShopWithAvailableActions()
        {
            Assert.IsTrue(File.Exists(SkinsShopScenePath),
                $"Skins Shop scene missing at {SkinsShopScenePath}.");
            GlobalState.Instance.State.Coins = 10000;
            GlobalState.Instance.State.Skins = SaveLogic.ReconcileSkins(new[] { "frog" });
            GlobalState.Instance.State.SelectedSkinId = "default";

            yield return SceneManager.LoadSceneAsync(SkinsShopScenePath, LoadSceneMode.Single);
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;

            _skinsShopController = Object.FindFirstObjectByType<SkinsShopController>();
            Assert.IsNotNull(_skinsShopController, "the real Skins Shop scene must contain its controller.");
            Assert.IsNotNull(EventSystem.current, "the real Skins Shop scene must contain its EventSystem.");
            Assert.IsNotNull(EventSystem.current.currentInputModule as UnityEngine.InputSystem.UI.InputSystemUIInputModule,
                "Skins Shop EventSystem must use InputSystemUIInputModule.");
        }

        private SkinCard[] GetShopCards()
        {
            RectTransform grid = GetPrivateField<RectTransform>(_skinsShopController, "_skinsGrid");
            return grid.GetComponentsInChildren<SkinCard>(true);
        }

        private Selectable[] GetSettingsOrder()
        {
            return new Selectable[]
            {
                GetPrivateField<Toggle>(_settingsModal, "_musicToggle"),
                GetPrivateField<Toggle>(_settingsModal, "_soundToggle"),
                GetPrivateField<Toggle>(_settingsModal, "_hapticsToggle"),
                GetPrivateField<Slider>(_settingsModal, "_joystickSizeSlider"),
                GetPrivateField<TMP_Dropdown>(_settingsModal, "_joystickModeDropdown"),
                GetPrivateField<Toggle>(_settingsModal, "_reducedMotionToggle"),
                GetPrivateField<Button>(_settingsModal, "_showSpriteShowcaseButton"),
                GetPrivateField<Button>(_settingsModal, "_unlockAllArenasButton"),
                GetPrivateField<Button>(_settingsModal, "_addCoinsButton"),
                GetPrivateField<Button>(_settingsModal, "_howToPlayButton"),
                GetPrivateField<Button>(_settingsModal, "_closeButton"),
            };
        }

        private Button[] GetResultsOrder()
        {
            return new[]
            {
                GetPrivateField<Button>(_resultsOverlay, "_playAgainButton"),
                GetPrivateField<Button>(_resultsOverlay, "_changeArenaButton"),
                GetPrivateField<Button>(_resultsOverlay, "_homeButton"),
                GetPrivateField<Button>(_resultsOverlay, "_shopButton"),
            };
        }

        private RectTransform FindViewport()
        {
            Transform found = _settingsModal.transform.Find("SafeRegion/Panel/Content/ScrollViewport");
            Assert.IsNotNull(found, "Settings scroll viewport hierarchy changed.");
            return (RectTransform)found;
        }

        private RectTransform FindResultsViewport()
        {
            Transform found = _resultsPanelRoot.transform.Find(
                "SafeRegion/ResultsCard/Content/ScrollViewport");
            Assert.IsNotNull(found, "Results scroll viewport hierarchy changed.");
            return (RectTransform)found;
        }

        private void AssertResultRowsUseCompactDynamicFontCards()
        {
            TMP_FontAsset expectedFont = GetPrivateField<TMP_FontAsset>(
                _resultsOverlay,
                "_dynamicLabelFont");
            foreach (string fieldName in new[] { "_missionsContainer", "_achievementsContainer" })
            {
                Transform container = GetPrivateField<Transform>(_resultsOverlay, fieldName);
                Assert.Greater(container.childCount, 0, $"{fieldName} must receive a formatted row.");
                foreach (Transform row in container)
                {
                    LayoutElement layout = row.GetComponent<LayoutElement>();
                    Assert.IsNotNull(layout, $"{fieldName}/{row.name} must carry LayoutElement.");
                    Assert.GreaterOrEqual(layout.minHeight, ThemePalette.Load().MinTouchTargetPx);
                    Image background = row.GetComponent<Image>();
                    Assert.IsNotNull(background, $"{fieldName}/{row.name} must carry its dark row background.");
                    Assert.AreEqual(StyleFactory.Panel().Fill, background.color);
                    TextMeshProUGUI label = row.GetComponentInChildren<TextMeshProUGUI>();
                    Assert.IsNotNull(label);
                    Assert.AreSame(expectedFont, label.font);
                    Assert.IsFalse(string.IsNullOrEmpty(label.text));
                }
            }
        }

        private void AssertResultsRestartReleasedSelection()
        {
            Assert.IsFalse(_resultsOverlay.IsShown,
                "Submit on Play Again must retain the existing restart path and hide Results.");
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            Assert.IsTrue(
                selected == null || !selected.transform.IsChildOf(_resultsPanelRoot.transform),
                "closing Results must not leave an owned stale selection inside the hidden panel.");
        }

        private static void AssertSelected(Selectable expected, RectTransform viewport)
        {
            Assert.AreSame(expected.gameObject, EventSystem.current.currentSelectedGameObject,
                $"expected {expected.name} to own EventSystem selection.");
            ScrollFocusTarget focusTarget = expected.GetComponent<ScrollFocusTarget>();
            Assert.IsNotNull(focusTarget, $"{expected.name} must carry ScrollFocusTarget.");
            GameObject indicator = GetPrivateField<GameObject>(focusTarget, "_focusIndicator");
            Assert.IsTrue(indicator.activeSelf, $"{expected.name} focus indicator must be visible.");

            RectTransform expectedRect = (RectTransform)expected.transform;
            ScrollRect scrollRect = viewport.GetComponent<ScrollRect>();
            if (expectedRect.IsChildOf(scrollRect.content))
            {
                Bounds targetBounds = CappedScrollPanel.CalculateOwnRectBounds(viewport, expectedRect);
                Bounds viewportBounds = CappedScrollPanel.CalculateOwnRectBounds(viewport, viewport);
                float margin = MenuSurfaceLayout.FocusRevealMargin;
                Assert.LessOrEqual(targetBounds.max.y, viewportBounds.max.y - margin + 0.5f,
                    $"{expected.name} top edge must be fully revealed with focus margin.");
                Assert.GreaterOrEqual(targetBounds.min.y, viewportBounds.min.y + margin - 0.5f,
                    $"{expected.name} bottom edge must be fully revealed with focus margin.");

                Bounds indicatorBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                    viewport,
                    indicator.transform);
                Assert.LessOrEqual(indicatorBounds.max.y, viewportBounds.max.y + 0.5f,
                    $"{expected.name} focus indicator top edge must remain visible.");
                Assert.GreaterOrEqual(indicatorBounds.min.y, viewportBounds.min.y - 0.5f,
                    $"{expected.name} focus indicator bottom edge must remain visible.");
            }
        }

        private static void AssertFocused(Selectable expected)
        {
            Assert.AreSame(expected.gameObject, EventSystem.current.currentSelectedGameObject,
                $"expected {expected.name} to own EventSystem selection.");
            ScrollFocusTarget focusTarget = expected.GetComponent<ScrollFocusTarget>();
            Assert.IsNotNull(focusTarget, $"{expected.name} must carry ScrollFocusTarget.");
            GameObject indicator = GetPrivateField<GameObject>(focusTarget, "_focusIndicator");
            Assert.IsTrue(indicator.activeSelf,
                $"{expected.name} focus indicator must remain visible independently of owner paint.");
        }

        private IEnumerator PressKeyboard(Key key)
        {
            _keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        private IEnumerator PressGamepad(GamepadButton button)
        {
            _gamepad.MakeCurrent();
            InputSystem.QueueStateEvent(_gamepad, new GamepadState().WithButton(button));
            yield return null;
            InputSystem.QueueStateEvent(_gamepad, new GamepadState());
            yield return null;
        }

        private IEnumerator WaitForSettingsToClose()
        {
            for (int frame = 0; frame < CloseDeliveryMaxFrames && _settingsModal != null; frame++)
                yield return null;
            Assert.IsTrue(_settingsModal == null,
                $"Settings did not close within {CloseDeliveryMaxFrames} frames.");
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} must exist.");
            return (T)field.GetValue(target);
        }
    }
}
