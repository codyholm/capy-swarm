namespace CapySwarm.Tests
{
    using System.Collections;
    using System.IO;
    using System.Reflection;
    using NUnit.Framework;
    using TMPro;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.InputSystem;
    using UnityEngine.InputSystem.LowLevel;
    using UnityEngine.InputSystem.UI;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using UnityEngine.UI;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.Types;
    using CapySwarm.UI;

    /// <summary>
    /// The real, unambiguous, Play-Mode-correct proof that ArenaSelect's two real navigation call
    /// sites actually navigate — the Play button (unlocked arena) to <c>Game.unity</c>, and the
    /// bottom nav's Home tab back to <c>MainMenu.unity</c>. Both reach
    /// <c>SceneTransition.EnsureInstance().TransitionTo(...)</c> -&gt; <c>SceneManager.LoadScene</c>,
    /// which throws outside real Play Mode — the same genuine EditMode/PlayMode incompatibility
    /// <see cref="MainMenuPlayModeTests"/> documents for <c>MainMenuController.OnTapToStart</c>; this
    /// suite sidesteps it the identical way, loading the REAL ArenaSelect.unity scene under REAL Play
    /// Mode. Loaded directly (not via Bootstrap.unity), so <c>GlobalState.Instance</c> is null here —
    /// <see cref="ArenaSelectController"/>'s own null-guards fall back to "Mall, index 0, always
    /// unlocked" in that case (see its OnEnable/RefreshCard), which is exactly what these tests rely
    /// on (Mall's Play button must be interactable with no GlobalState present).
    /// </summary>
    [TestFixture]
    public class ArenaSelectPlayModeTests
    {
        private const string ArenaSelectScenePath = "Assets/CapySwarm/Content/Scenes/ArenaSelect.unity";
        private const string GameScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const string MainMenuScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";
        private const string SkinsShopScenePath = "Assets/CapySwarm/Content/Scenes/SkinsShop.unity";

        private Mouse _mouse;
        private Mouse _previousMouse;
        private InputSettings.BackgroundBehavior _previousBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _previousEditorInputBehaviorInPlayMode;
        private string _tempDir;

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            _previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            _previousEditorInputBehaviorInPlayMode = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;

            _previousMouse = Mouse.current;
            _mouse = InputSystem.AddDevice<Mouse>();
            _mouse.MakeCurrent();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_arenaselect_playmode_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
            yield break;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            if (_mouse != null && _mouse.added)
            {
                InputSystem.ResetDevice(_mouse);
                InputSystem.RemoveDevice(_mouse);
            }
            if (_previousMouse != null && _previousMouse.added)
                _previousMouse.MakeCurrent();

            _mouse = null;
            _previousMouse = null;
            InputSystem.settings.backgroundBehavior = _previousBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _previousEditorInputBehaviorInPlayMode;

            if (SceneTransition.Instance != null)
                Object.Destroy(SceneTransition.Instance.gameObject);
            if (GlobalState.Instance != null)
                Object.Destroy(GlobalState.Instance.gameObject);
            yield return null;
            SceneTransition.ResetForTests();
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);

            // ArenaSelect/Game/MainMenu/SkinsShop are loaded Single below (each replaces the other) —
            // whichever is resident when this test ends is the sole loaded scene, so unloading it
            // needs the same "create a scratch scene first" dance MainMenuPlayModeTests/SceneTransitionPlayModeTests
            // use (Unity refuses to unload the very last loaded scene).
            Scene resident = SceneManager.GetSceneByPath(SkinsShopScenePath);
            if (!resident.IsValid())
                resident = SceneManager.GetSceneByPath(GameScenePath);
            if (!resident.IsValid())
                resident = SceneManager.GetSceneByPath(MainMenuScenePath);
            if (!resident.IsValid())
                resident = SceneManager.GetSceneByPath(ArenaSelectScenePath);

            if (resident.IsValid())
            {
                Scene scratch = SceneManager.CreateScene("ArenaSelectPlayModeTests_Scratch");
                SceneManager.SetActiveScene(scratch);
                yield return SceneManager.UnloadSceneAsync(resident);
            }
        }

        private IEnumerator LoadArenaSelect()
        {
            Assert.IsTrue(System.IO.File.Exists(ArenaSelectScenePath), $"ArenaSelect scene missing at {ArenaSelectScenePath} (run ArenaSelectSceneBuilder.BuildAll).");
            yield return SceneManager.LoadSceneAsync(ArenaSelectScenePath, LoadSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator PlayButton_OnUnlockedMallCard_NavigatesToGame_ForReal()
        {
            yield return LoadArenaSelect();

            var controller = Object.FindFirstObjectByType<ArenaSelectController>();
            Assert.IsNotNull(controller, "ArenaSelect.unity must contain an ArenaSelectController.");

            var card = (ArenaCard)typeof(ArenaSelectController)
                .GetField("_arenaCard", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(controller);
            Assert.IsNotNull(card, "ArenaSelectController._arenaCard must be wired.");

            var playButton = (Button)typeof(ArenaCard)
                .GetField("_playButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(card);
            Assert.IsNotNull(playButton, "ArenaCard._playButton must be wired.");
            Assert.IsTrue(playButton.interactable, "Mall (the default index-0 card with no GlobalState present) must be unlocked/playable.");

            var prevButton = (Button)typeof(ArenaSelectController)
                .GetField("_prevButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(controller);
            var nextButton = (Button)typeof(ArenaSelectController)
                .GetField("_nextButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(controller);
            Assert.IsNotNull(prevButton, "ArenaSelectController._prevButton must be wired.");
            Assert.IsNotNull(nextButton, "ArenaSelectController._nextButton must be wired.");
            Assert.IsTrue(prevButton.interactable && nextButton.interactable, "carousel arrows must start interactable.");

            playButton.onClick.Invoke();

            // SceneTransition's fade keeps this scene resident (and its buttons
            // clickable) for a moment after Play fires — the arrows must already be disabled by the
            // time this frame's click handler returns, closing the "fast Next/Prev + a second Play
            // during the fade overwrites GlobalState.SelectedArenaId" window BEFORE the fade even
            // starts, not just eventually.
            Assert.IsFalse(prevButton.interactable, "Play must disable the Prev arrow immediately, before the fade completes.");
            Assert.IsFalse(nextButton.interactable, "Play must disable the Next arrow immediately, before the fade completes.");

            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + 0.3f);

            Assert.AreEqual(SceneNames.Game, SceneManager.GetActiveScene().name,
                "clicking Play on the unlocked Mall card should have navigated to Game.unity for real.");
        }

        [UnityTest]
        public IEnumerator HomeTab_NavigatesBackToMainMenu_ForReal()
        {
            yield return LoadArenaSelect();

            var navBar = Object.FindFirstObjectByType<BottomNavBar>();
            Assert.IsNotNull(navBar, "ArenaSelect.unity must contain a BottomNavBar.");

            var homeButton = (Button)typeof(BottomNavBar)
                .GetField("_homeButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(navBar);
            Assert.IsNotNull(homeButton, "BottomNavBar._homeButton must be wired.");

            homeButton.onClick.Invoke();

            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + 0.3f);

            Assert.AreEqual(SceneNames.MainMenu, SceneManager.GetActiveScene().name,
                "tapping ArenaSelect's Home tab should have navigated back to MainMenu.unity for real (unlike MainMenu's own Home tab, which is a genuine no-op).");
        }

        /// <summary>The Skins nav tab no longer stubs (ArenaSelectControllerTests'
        /// own EditMode suite documents why the real proof has to live here instead).</summary>
        [UnityTest]
        public IEnumerator SkinsTab_NavigatesToSkinsShop_ForReal()
        {
            yield return LoadArenaSelect();

            var navBar = Object.FindFirstObjectByType<BottomNavBar>();
            Assert.IsNotNull(navBar, "ArenaSelect.unity must contain a BottomNavBar.");

            var skinsButton = (Button)typeof(BottomNavBar)
                .GetField("_skinsButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(navBar);
            Assert.IsNotNull(skinsButton, "BottomNavBar._skinsButton must be wired.");

            skinsButton.onClick.Invoke();

            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + 0.3f);

            Assert.AreEqual(SceneNames.SkinsShop, SceneManager.GetActiveScene().name,
                "tapping ArenaSelect's Skins tab should have navigated to SkinsShop.unity for real, not stayed on ArenaSelect or shown a stub.");
        }

        [UnityTest]
        public IEnumerator PointerInput_DragAndTapHandOff_WrapsAndLocksSelectionDuringPlayTransition()
        {
            yield return LoadArenaSelect();
            yield return null;

            var controller = Object.FindFirstObjectByType<ArenaSelectController>();
            Assert.IsNotNull(controller, "ArenaSelect.unity must contain an ArenaSelectController.");

            InputSystemUIInputModule inputModule = EventSystem.current?.currentInputModule as InputSystemUIInputModule;
            Assert.IsNotNull(inputModule, "ArenaSelect.unity must drive uGUI through an active InputSystemUIInputModule.");

            // Resolved by component rather than GameObject.Find("Content"): the scene contains several
            // objects named "Content" (dropdown templates, scroll containers), and a global name lookup
            // returns whichever the engine encounters first — an order that changes whenever the scene
            // is regenerated. The relay component is unique, so find it and pin its host's identity.
            var swipeHandler = Object.FindFirstObjectByType<ArenaSwipeHandler>();
            Assert.IsNotNull(swipeHandler, "ArenaSelect.unity must carry its serialized swipe relay.");
            GameObject content = swipeHandler.gameObject;
            Assert.AreEqual("Content", content.name, "the swipe relay must sit on the Content root.");
            Assert.IsNotNull(content.GetComponent<SafeAreaFitter>(),
                "the swipe relay's host must be the real safe-area Content root.");
            Assert.AreSame(controller, GetPrivateField<ArenaSelectController>(swipeHandler, "_controller"),
                "the scene-authored swipe relay must reference the scene controller.");

            ArenaCard card = GetPrivateField<ArenaCard>(controller, "_arenaCard");
            Button nextButton = GetPrivateField<Button>(controller, "_nextButton");
            TextMeshProUGUI indexText = GetPrivateField<TextMeshProUGUI>(controller, "_indexText");
            Assert.AreSame(content, ExecuteEvents.GetEventHandler<IDragHandler>(nextButton.gameObject),
                "a drag beginning over the real Next Button must resolve to the Content relay through uGUI hierarchy handoff.");

            yield return SendDrag(nextButton.gameObject, new Vector2(-100f, 0f));

            Assert.AreEqual(ProgressionHelper.ArenaOrder[1], card.CurrentArenaId,
                "a real leftward pointer drag beginning over a Button must navigate Next once.");
            Assert.AreEqual($"2 / {ProgressionHelper.ArenaOrder.Length}", indexText.text);

            yield return SendTap(nextButton.gameObject);

            Assert.AreEqual(ProgressionHelper.ArenaOrder[2], card.CurrentArenaId,
                "a true tap must remain the real Next Button action instead of being consumed as a swipe.");

            int currentIndex = ArenaSelectFlow.IndexOfArena(card.CurrentArenaId);
            for (int i = currentIndex; i < ProgressionHelper.ArenaOrder.Length - 1; i++)
                yield return SendDrag(nextButton.gameObject, new Vector2(-100f, 0f));

            Assert.AreEqual(ProgressionHelper.ArenaOrder[ProgressionHelper.ArenaOrder.Length - 1], card.CurrentArenaId);

            yield return SendDrag(nextButton.gameObject, new Vector2(-100f, 0f));
            Assert.AreEqual(ProgressionHelper.ArenaOrder[0], card.CurrentArenaId,
                "leftward Next swipe must wrap from the last arena to the first.");

            yield return SendDrag(nextButton.gameObject, new Vector2(100f, 0f));
            Assert.AreEqual(ProgressionHelper.ArenaOrder[ProgressionHelper.ArenaOrder.Length - 1], card.CurrentArenaId,
                "rightward Previous swipe must wrap from the first arena to the last.");

            yield return SendDrag(nextButton.gameObject, new Vector2(-100f, 0f));
            Assert.AreEqual(ProgressionHelper.ArenaOrder[0], card.CurrentArenaId);

            var globalStateGo = new GameObject("ArenaSelectPlayModeTests_GlobalState");
            var globalState = globalStateGo.AddComponent<GlobalState>();
            _ = globalState.State;
            Button playButton = GetPrivateField<Button>(card, "_playButton");
            Assert.IsTrue(playButton.interactable, "the first arena must be playable before transition locking is exercised.");

            yield return SendTap(playButton.gameObject);

            int indexAtTransition = GetPrivateField<int>(controller, "_currentIndex");
            ArenaId displayedAtTransition = card.CurrentArenaId;
            ArenaId selectedForTransition = globalState.SelectedArenaId;

            yield return SendDrag(nextButton.gameObject, new Vector2(-100f, 0f));

            Assert.AreEqual(indexAtTransition, GetPrivateField<int>(controller, "_currentIndex"),
                "swipe input after Play must not mutate the controller's current arena during the transition.");
            Assert.AreEqual(displayedAtTransition, card.CurrentArenaId,
                "swipe input after Play must not mutate the displayed recycled card during the transition.");
            Assert.AreEqual(selectedForTransition, globalState.SelectedArenaId,
                "swipe input after Play must not overwrite the arena already selected for the transition.");
        }

        private IEnumerator SendTap(GameObject target)
        {
            Vector2 position = GetScreenCenter(target);
            QueueMouse(position, pressed: false);
            yield return null;
            QueueMouse(position, pressed: true);
            yield return null;
            QueueMouse(position, pressed: false);
            yield return null;
        }

        private IEnumerator SendDrag(GameObject target, Vector2 delta)
        {
            Vector2 pressPosition = GetScreenCenter(target);
            QueueMouse(pressPosition, pressed: false);
            yield return null;
            QueueMouse(pressPosition, pressed: true);
            yield return null;
            QueueMouse(pressPosition + delta, pressed: true);
            yield return null;
            QueueMouse(pressPosition + delta, pressed: false);
            yield return null;
        }

        private void QueueMouse(Vector2 position, bool pressed)
        {
            var state = new MouseState { position = position };
            if (pressed)
                state = state.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(_mouse, state);
        }

        private static Vector2 GetScreenCenter(GameObject target)
        {
            var rectTransform = target.GetComponent<RectTransform>();
            Assert.IsNotNull(rectTransform, $"{target.name} must have a RectTransform for pointer input.");
            return RectTransformUtility.WorldToScreenPoint(null, rectTransform.TransformPoint(rectTransform.rect.center));
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} must exist.");
            return (T)field.GetValue(target);
        }
    }
}
