namespace CapySwarm.Tests
{
    using System.Collections;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.InputSystem;
    using UnityEngine.InputSystem.LowLevel;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using UnityEngine.UI;
    using CapySwarm.Services;
    using CapySwarm.UI;

    /// <summary>
    /// The real, unambiguous, Play-Mode-correct proof that MainMenu's start inputs actually navigate
    /// to ArenaSelect. A first attempt tried to prove navigation in EditMode
    /// (MainMenuControllerTests) and hit a genuine EditMode/PlayMode incompatibility: Unity's
    /// EditMode test harness drives coroutines synchronously to completion within the triggering
    /// call, reaching a SceneManager.LoadScene call that unconditionally throws outside Play Mode.
    /// These tests load the real MainMenu scene under real Play Mode, where SceneTransition's
    /// coroutine-driven fade behaves exactly as it does for a player.
    /// </summary>
    [TestFixture]
    public class MainMenuPlayModeTests
    {
        private const string MainMenuScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";
        private const string ArenaSelectScenePath = "Assets/CapySwarm/Content/Scenes/ArenaSelect.unity";
        private const string SkinsShopScenePath = "Assets/CapySwarm/Content/Scenes/SkinsShop.unity";
        private const float MaxSceneLoadAllowanceSeconds = 10f;
        private const float NavigationTimeoutSeconds =
            SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + MaxSceneLoadAllowanceSeconds;

        private enum SubmitSource
        {
            Touch,
            Enter,
            Space,
            GamepadSouth,
        }

        private Keyboard _keyboard;
        private bool _createdKeyboard;
        private Gamepad _gamepad;
        private Gamepad _previousGamepad;
        private InputSettings.BackgroundBehavior _previousBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _previousEditorInputBehaviorInPlayMode;
        private GameObject _audioManagerGo;
        private AudioClip _buttonClickClip;
        private MainMenuController _controller;

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            _previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            _previousEditorInputBehaviorInPlayMode = InputSystem.settings.editorInputBehaviorInPlayMode;

            // Batchmode has no focused Game View, so keyboard events otherwise stay on the Editor side.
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
            yield break;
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
            InputSystem.settings.editorInputBehaviorInPlayMode = _previousEditorInputBehaviorInPlayMode;

            if (SceneTransition.Instance != null)
                Object.Destroy(SceneTransition.Instance.gameObject);
            if (AudioManager.Instance != null)
                Object.Destroy(AudioManager.Instance.gameObject);
            if (_buttonClickClip != null)
                Object.Destroy(_buttonClickClip);
            yield return null;
            SceneTransition.ResetForTests();
            AudioManager.ResetForTests();
            _audioManagerGo = null;
            _buttonClickClip = null;
            _controller = null;

            // MainMenu/ArenaSelect/SkinsShop are loaded Single below (each replaces the other) —
            // whichever is resident when this test ends is the sole loaded scene, so unloading it
            // needs the same "create a scratch scene first" dance SceneTransitionPlayModeTests uses
            // (Unity refuses to unload the very last loaded scene).
            Scene resident = SceneManager.GetSceneByPath(SkinsShopScenePath);
            if (!resident.IsValid())
                resident = SceneManager.GetSceneByPath(ArenaSelectScenePath);
            if (!resident.IsValid())
                resident = SceneManager.GetSceneByPath(MainMenuScenePath);

            if (resident.IsValid())
            {
                Scene scratch = SceneManager.CreateScene("MainMenuPlayModeTests_Scratch");
                SceneManager.SetActiveScene(scratch);
                yield return SceneManager.UnloadSceneAsync(resident);
            }
        }

        [UnityTest]
        public IEnumerator TapToStart_NavigatesToArenaSelect_ForReal()
        {
            yield return LoadMainMenu();

            GetTapArea().onClick.Invoke();

            yield return WaitForNavigation();

            AssertArenaSelectIsActive("tapping the tap-to-start area");
        }

        [UnityTest]
        public IEnumerator EnterKey_NavigatesToArenaSelect_ForReal()
        {
            yield return LoadMainMenu();

            Submit(SubmitSource.Enter);
            yield return WaitForSubmitsAndRelease(SubmitSource.Enter);
            yield return WaitForNavigation();

            AssertArenaSelectIsActive("pressing Enter");
        }

        [UnityTest]
        public IEnumerator SpaceKey_NavigatesToArenaSelect_ForReal()
        {
            yield return LoadMainMenu();

            Submit(SubmitSource.Space);
            yield return WaitForSubmitsAndRelease(SubmitSource.Space);
            yield return WaitForNavigation();

            AssertArenaSelectIsActive("pressing Space");
        }

        [UnityTest]
        public IEnumerator GamepadButtonSouth_NavigatesToArenaSelect_ForReal()
        {
            yield return LoadMainMenu();

            Submit(SubmitSource.GamepadSouth);
            yield return WaitForSubmitsAndRelease(SubmitSource.GamepadSouth);
            yield return WaitForNavigation();

            AssertArenaSelectIsActive("pressing gamepad button-south");
        }

        [UnityTest]
        public IEnumerator EnterKey_WithHomeTabSelected_InvokesOnlyHomeSubmit()
        {
            yield return LoadMainMenu();
            AudioManager audioManager = CreateAudioManagerWithButtonClick();

            SelectBottomNavButton("_homeButton");
            Submit(SubmitSource.Enter);
            DispatchSelectedSubmit();
            yield return WaitForSubmitsAndRelease(SubmitSource.Enter);

            Assert.AreEqual(SceneNames.MainMenu, SceneManager.GetActiveScene().name,
                "Enter owned by the selected Home tab must remain on MainMenu.");
            Assert.IsNull(SceneTransition.Instance,
                "Enter owned by the selected Home tab must not start ArenaSelect navigation.");
            Assert.AreEqual(1, GetPrivateField<int>(audioManager, "_nextSfxPoolIndex"),
                "the selected Home tab must play its one ButtonClick SFX without an additional start SFX.");
        }

        [UnityTest]
        public IEnumerator EnterKey_WithSkinsTabSelected_NavigatesOnlyToSkinsShop()
        {
            yield return LoadMainMenu();
            AudioManager audioManager = CreateAudioManagerWithButtonClick();
            int arenaSelectLoadCount = 0;

            void CountArenaSelectLoad(Scene scene, LoadSceneMode mode)
            {
                if (scene.name == SceneNames.ArenaSelect)
                    arenaSelectLoadCount++;
            }

            SceneManager.sceneLoaded += CountArenaSelectLoad;
            try
            {
                SelectBottomNavButton("_skinsButton");
                Submit(SubmitSource.Enter);
                DispatchSelectedSubmit();
                yield return WaitForSubmitsAndRelease(SubmitSource.Enter);
                yield return WaitForNavigation();

                Assert.AreEqual(SceneNames.SkinsShop, SceneManager.GetActiveScene().name,
                    "Enter owned by the selected Skins tab must navigate only to SkinsShop.");
                Assert.AreEqual(0, arenaSelectLoadCount,
                    "Enter owned by the selected Skins tab must not race an ArenaSelect scene load.");
                Assert.AreEqual(1, GetPrivateField<int>(audioManager, "_nextSfxPoolIndex"),
                    "the selected Skins tab must play its one ButtonClick SFX without an additional start SFX.");
            }
            finally
            {
                SceneManager.sceneLoaded -= CountArenaSelectLoad;
            }
        }

        [UnityTest]
        public IEnumerator SettingsModal_BlocksTouchSubmit()
        {
            yield return AssertSettingsBlocks(SubmitSource.Touch);
        }

        [UnityTest]
        public IEnumerator SettingsModal_BlocksEnterSubmit()
        {
            yield return AssertSettingsBlocks(SubmitSource.Enter);
        }

        [UnityTest]
        public IEnumerator SettingsModal_BlocksSpaceSubmit()
        {
            yield return AssertSettingsBlocks(SubmitSource.Space);
        }

        [UnityTest]
        public IEnumerator SettingsModal_BlocksGamepadButtonSouthSubmit()
        {
            yield return AssertSettingsBlocks(SubmitSource.GamepadSouth);
        }

        [UnityTest]
        public IEnumerator NestedTutorial_SettingsRemainsAuthoritative_AndSubmitAddsNoStartSideEffects()
        {
            yield return LoadMainMenu();
            AudioManager audioManager = CreateAudioManagerWithButtonClick();

            var navBar = Object.FindFirstObjectByType<BottomNavBar>();
            Assert.IsNotNull(navBar, "MainMenu.unity must contain a BottomNavBar.");
            GetPrivateField<Button>(navBar, "_settingsButton").onClick.Invoke();

            GameObject settingsModalObject = GetPrivateField<GameObject>(_controller, "_activeSettingsModal");
            Assert.IsNotNull(settingsModalObject, "the real Settings tab must open the Settings modal.");
            SettingsModal settingsModal = settingsModalObject.GetComponent<SettingsModal>();
            Assert.IsNotNull(settingsModal, "the real Settings modal prefab must carry SettingsModal.");
            GetPrivateField<Button>(settingsModal, "_howToPlayButton").onClick.Invoke();

            Assert.IsTrue(settingsModal.HasActiveNestedOverlay,
                "the real How to Play button must open the nested Tutorial before submit is exercised.");
            Assert.AreSame(settingsModalObject, GetPrivateField<GameObject>(_controller, "_activeSettingsModal"),
                "MainMenu's Settings reference must remain authoritative while its nested Tutorial is open.");

            int clickSfxCountBeforeSubmit = GetPrivateField<int>(audioManager, "_nextSfxPoolIndex");
            Assert.AreEqual(2, clickSfxCountBeforeSubmit,
                "opening Settings and then its nested Tutorial must produce exactly the two expected ButtonClick SFX requests.");

            Submit(SubmitSource.Enter);
            yield return WaitForSubmitsAndRelease(SubmitSource.Enter);

            int clickSfxCountAfterSubmit = GetPrivateField<int>(audioManager, "_nextSfxPoolIndex");
            Assert.AreEqual(0, clickSfxCountAfterSubmit - clickSfxCountBeforeSubmit,
                "submit rejected by the nested Settings/Tutorial stack must produce no additional ButtonClick SFX.");
            Assert.IsNull(SceneTransition.Instance,
                "submit rejected by the nested Settings/Tutorial stack must not create a scene transition.");
            Assert.AreEqual(SceneNames.MainMenu, SceneManager.GetActiveScene().name,
                "submit rejected by the nested Settings/Tutorial stack must remain on MainMenu.");
            Assert.AreSame(settingsModalObject, GetPrivateField<GameObject>(_controller, "_activeSettingsModal"),
                "the Settings reference must remain authoritative after rejecting submit.");
            Assert.IsTrue(settingsModal.HasActiveNestedOverlay,
                "rejecting submit must leave the nested Tutorial open and authoritative.");
        }

        [UnityTest]
        public IEnumerator RepeatedSubmitBeforeFadeCompletes_LoadsArenaSelectOnce_AndPlaysOneClickSfx()
        {
            yield return LoadMainMenu();
            AudioManager audioManager = CreateAudioManagerWithButtonClick();
            int arenaSelectLoadCount = 0;

            void CountArenaSelectLoad(Scene scene, LoadSceneMode mode)
            {
                if (scene.name == SceneNames.ArenaSelect)
                    arenaSelectLoadCount++;
            }

            SceneManager.sceneLoaded += CountArenaSelectLoad;
            try
            {
                Button tapArea = GetTapArea();
                tapArea.onClick.Invoke();
                tapArea.onClick.Invoke();
                Submit(SubmitSource.Enter);
                Submit(SubmitSource.GamepadSouth);
                yield return WaitForSubmitsAndRelease(SubmitSource.Enter, SubmitSource.GamepadSouth);
                yield return WaitForNavigation();

                AssertArenaSelectIsActive("repeated start input");
                Assert.AreEqual(1, arenaSelectLoadCount,
                    "repeated start input before the fade completes must request exactly one ArenaSelect scene load.");
                Assert.AreEqual(1, GetPrivateField<int>(audioManager, "_nextSfxPoolIndex"),
                    "repeated start input before the fade completes must play exactly one accepted ButtonClick SFX.");
            }
            finally
            {
                SceneManager.sceneLoaded -= CountArenaSelectLoad;
            }
        }

        /// <summary>The Skins nav tab reaches the real SkinsShop scene through the same real-scene
        /// PlayMode coverage used by start navigation.</summary>
        [UnityTest]
        public IEnumerator SkinsTab_NavigatesToSkinsShop_ForReal()
        {
            yield return LoadMainMenu();

            var navBar = Object.FindFirstObjectByType<BottomNavBar>();
            Assert.IsNotNull(navBar, "MainMenu.unity must contain a BottomNavBar.");

            GetPrivateField<Button>(navBar, "_skinsButton").onClick.Invoke();

            yield return WaitForNavigation();

            Assert.AreEqual(SceneNames.SkinsShop, SceneManager.GetActiveScene().name,
                "tapping MainMenu's Skins tab should navigate to SkinsShop.unity for real, not stay on MainMenu or show a stub.");
        }

        private IEnumerator LoadMainMenu()
        {
            Assert.IsTrue(System.IO.File.Exists(MainMenuScenePath),
                $"MainMenu scene missing at {MainMenuScenePath} (run MainMenuSceneBuilder.BuildAll).");
            yield return SceneManager.LoadSceneAsync(MainMenuScenePath, LoadSceneMode.Single);

            _controller = Object.FindFirstObjectByType<MainMenuController>();
            Assert.IsNotNull(_controller, "MainMenu.unity must contain a MainMenuController.");
        }

        private IEnumerator AssertSettingsBlocks(SubmitSource source)
        {
            yield return LoadMainMenu();

            var navBar = Object.FindFirstObjectByType<BottomNavBar>();
            Assert.IsNotNull(navBar, "MainMenu.unity must contain a BottomNavBar.");
            GetPrivateField<Button>(navBar, "_settingsButton").onClick.Invoke();

            var settingsModal = GetPrivateField<GameObject>(_controller, "_activeSettingsModal");
            Assert.IsNotNull(settingsModal, "the real Settings tab must open the Settings modal before submit is exercised.");

            Submit(source);
            if (source != SubmitSource.Touch)
                yield return WaitForSubmitsAndRelease(source);

            Assert.AreEqual(SceneNames.MainMenu, SceneManager.GetActiveScene().name,
                $"{source} submit must not leave MainMenu while Settings is open.");
            Assert.IsNull(SceneTransition.Instance,
                $"{source} submit must be rejected before creating a scene transition while Settings is open.");
            Assert.IsTrue(settingsModal != null,
                $"Settings must remain authoritative after rejecting {source} submit.");
        }

        private void Submit(SubmitSource source)
        {
            switch (source)
            {
                case SubmitSource.Touch:
                    GetTapArea().onClick.Invoke();
                    break;
                case SubmitSource.Enter:
                    _keyboard.MakeCurrent();
                    InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Enter));
                    break;
                case SubmitSource.Space:
                    _keyboard.MakeCurrent();
                    InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
                    break;
                case SubmitSource.GamepadSouth:
                    _gamepad.MakeCurrent();
                    InputSystem.QueueStateEvent(_gamepad, new GamepadState().WithButton(GamepadButton.South));
                    break;
                default:
                    Assert.Fail($"Unhandled submit source: {source}");
                    break;
            }
        }

        private IEnumerator WaitForSubmitsAndRelease(params SubmitSource[] sources)
        {
            yield return null;

            bool releaseKeyboard = false;
            bool releaseGamepad = false;
            for (int i = 0; i < sources.Length; i++)
            {
                switch (sources[i])
                {
                    case SubmitSource.Enter:
                        Assert.AreSame(_keyboard, Keyboard.current,
                            "the Keyboard receiving Enter must be the current Keyboard that MainMenuController polls.");
                        Assert.IsTrue(_keyboard.enterKey.isPressed,
                            "the queued Enter press must be processed for one real MainMenuController.Update frame.");
                        releaseKeyboard = true;
                        break;
                    case SubmitSource.Space:
                        Assert.AreSame(_keyboard, Keyboard.current,
                            "the Keyboard receiving Space must be the current Keyboard that MainMenuController polls.");
                        Assert.IsTrue(_keyboard.spaceKey.isPressed,
                            "the queued Space press must be processed for one real MainMenuController.Update frame.");
                        releaseKeyboard = true;
                        break;
                    case SubmitSource.GamepadSouth:
                        Assert.AreSame(_gamepad, Gamepad.current,
                            "the synthetic Gamepad must remain current when MainMenuController polls submit input.");
                        Assert.IsTrue(_gamepad.buttonSouth.isPressed,
                            "the queued button-south press must be processed for one real MainMenuController.Update frame.");
                        releaseGamepad = true;
                        break;
                }
            }

            if (releaseKeyboard)
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            if (releaseGamepad)
                InputSystem.QueueStateEvent(_gamepad, new GamepadState());
            yield return null;

            if (releaseKeyboard)
                Assert.IsFalse(_keyboard.enterKey.isPressed || _keyboard.spaceKey.isPressed,
                    "keyboard submit state must be released before the test continues.");
            if (releaseGamepad)
                Assert.IsFalse(_gamepad.buttonSouth.isPressed,
                    "gamepad submit state must be released before the test continues.");
        }

        private Button GetTapArea()
        {
            Button tapArea = GetPrivateField<Button>(_controller, "_tapArea");
            Assert.IsNotNull(tapArea, "MainMenuController._tapArea must be wired.");
            return tapArea;
        }

        private static void SelectBottomNavButton(string fieldName)
        {
            var navBar = Object.FindFirstObjectByType<BottomNavBar>();
            Assert.IsNotNull(navBar, "MainMenu.unity must contain a BottomNavBar.");

            Button button = GetPrivateField<Button>(navBar, fieldName);
            Assert.IsNotNull(button, $"BottomNavBar.{fieldName} must be wired.");

            EventSystem eventSystem = EventSystem.current;
            Assert.IsNotNull(eventSystem, "MainMenu.unity must contain the active EventSystem.");
            eventSystem.SetSelectedGameObject(button.gameObject);

            Assert.AreSame(button.gameObject, eventSystem.currentSelectedGameObject,
                $"{button.name} must become the current EventSystem selection.");
            Assert.AreSame(button.gameObject, ExecuteEvents.GetEventHandler<ISubmitHandler>(button.gameObject),
                $"{button.name} must resolve a real submit handler through its hierarchy.");
        }

        private static void DispatchSelectedSubmit()
        {
            EventSystem eventSystem = EventSystem.current;
            Assert.IsNotNull(eventSystem, "MainMenu.unity must contain the active EventSystem.");

            GameObject selected = eventSystem.currentSelectedGameObject;
            Assert.IsNotNull(selected, "a real MainMenu Button must be selected before dispatching submit.");
            Assert.IsTrue(ExecuteEvents.Execute<ISubmitHandler>(
                    selected,
                    new BaseEventData(eventSystem),
                    ExecuteEvents.submitHandler),
                $"{selected.name} must handle the explicitly dispatched UI submit.");
        }

        private AudioManager CreateAudioManagerWithButtonClick()
        {
            Assert.IsNull(AudioManager.Instance, "MainMenu test setup expects no pre-existing AudioManager singleton.");
            _audioManagerGo = new GameObject("MainMenuPlayModeTests_AudioManager");
            _audioManagerGo.SetActive(false);
            AudioManager audioManager = _audioManagerGo.AddComponent<AudioManager>();
            _buttonClickClip = AudioClip.Create("MainMenuPlayModeTests_ButtonClick", 441, 1, 44100, false);
            SetPrivateField(audioManager, "_sfxClips", new[]
            {
                new SfxClipEntry { Sfx = SFX.ButtonClick, Clip = _buttonClickClip },
            });
            SetPrivateField(audioManager, "_sfxPoolSize", 8);
            _audioManagerGo.SetActive(true);
            Assert.AreSame(audioManager, AudioManager.Instance,
                "activating the test AudioManager must initialize the singleton before submit.");
            return audioManager;
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} must exist.");
            return (T)field.GetValue(target);
        }

        private static void SetPrivateField<T>(object target, string fieldName, T value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} must exist.");
            field.SetValue(target, value);
        }

        private static IEnumerator WaitForNavigation()
        {
            SceneTransition transition = SceneTransition.Instance;
            Assert.IsNotNull(transition, "accepted navigation must create or reuse SceneTransition.");

            float deadline = Time.realtimeSinceStartup + NavigationTimeoutSeconds;
            while (transition.IsTransitioning && Time.realtimeSinceStartup < deadline)
                yield return null;

            if (transition.IsTransitioning)
            {
                Assert.Fail($"timed out after {NavigationTimeoutSeconds:0.0}s waiting for MainMenu navigation to settle " +
                    $"(active scene '{SceneManager.GetActiveScene().name}', SceneTransition.IsTransitioning=true).");
            }
        }

        private static void AssertArenaSelectIsActive(string action)
        {
            Assert.AreEqual(SceneNames.ArenaSelect, SceneManager.GetActiveScene().name,
                $"{action} should navigate to ArenaSelect.unity for real, not stay on MainMenu or show a stub.");
        }
    }
}
