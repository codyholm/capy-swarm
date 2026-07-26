namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using System.Reflection;
    using CapySwarm.Testing;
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
    /// <see cref="SettingsModal"/>: toggle bindings to the existing
    /// <see cref="GlobalState"/> setters, the joystick-size commit-on-release debounce (the recorded
    /// fsync-storm fix — see <see cref="SettingsModal"/>'s class doc), joystick mode dispatch, dev menu
    /// actions (unlock-all/add-coins/showcase toggle/how-to-play), and Close. Follows
    /// <see cref="ArenaSelectControllerTests"/>'s SetUp/TearDown convention (real GlobalState singleton
    /// + redirected SavePathProvider) since every toggle/commit path writes through it.
    /// </summary>
    [TestSuite]
    public class SettingsModalTests
    {
        private string _tempDir;
        private GameObject _modalGo;
        private GameObject _globalStateGo;
        private GameObject _tutorialOverlayTemplateGo;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_settingsmodal_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);

            _globalStateGo = new GameObject("GlobalStateHost");
            var globalState = _globalStateGo.AddComponent<GlobalState>();
            _ = globalState.State; // force EnsureInitialized (EditMode Awake is not reliable — see the memo).
        }

        [TearDown]
        public void TearDown()
        {
            if (_modalGo != null) UnityEngine.Object.DestroyImmediate(_modalGo);
            if (_tutorialOverlayTemplateGo != null) UnityEngine.Object.DestroyImmediate(_tutorialOverlayTemplateGo);
            if (_globalStateGo != null) UnityEngine.Object.DestroyImmediate(_globalStateGo);
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        private (SettingsModal modal, Toggle music, Toggle sound, Toggle haptics, Toggle reducedMotion, Toggle highContrast,
            GlowPanel musicPanel, Slider joystickSlider, Button closeButton, Button backgroundButton,
            Button unlockAllButton, Button addCoinsButton, Button showcaseButton, TextMeshProUGUI showcaseLabel,
            Button howToPlayButton) Build()
        {
            _modalGo = new GameObject("SettingsModal");

            var (music, musicPanel, musicLabel) = CreateToggleRow(_modalGo.transform, "MusicToggle");
            var (sound, _, soundLabel) = CreateToggleRow(_modalGo.transform, "SoundToggle");
            var (haptics, _, hapticsLabel) = CreateToggleRow(_modalGo.transform, "HapticsToggle");
            var (reducedMotion, _, reducedMotionLabel) = CreateToggleRow(_modalGo.transform, "ReducedMotionToggle");
            var (highContrast, _, highContrastLabel) = CreateToggleRow(_modalGo.transform, "HighContrastToggle");

            var sliderGo = new GameObject("JoystickSizeSlider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(_modalGo.transform, false);
            var slider = sliderGo.GetComponent<Slider>();
            slider.wholeNumbers = false;
            sliderGo.AddComponent<SliderReleaseRelay>();

            var joystickLabelGo = new GameObject("JoystickSizeLabel", typeof(RectTransform));
            joystickLabelGo.transform.SetParent(_modalGo.transform, false);
            var joystickLabel = joystickLabelGo.AddComponent<TextMeshProUGUI>();

            var closeButton = CreateButton(_modalGo.transform, "CloseButton");
            var backgroundButton = CreateButton(_modalGo.transform, "Background");

            var unlockAllButton = CreateButton(_modalGo.transform, "UnlockAllArenasButton");
            var addCoinsButton = CreateButton(_modalGo.transform, "AddCoinsButton");
            var showcaseButton = CreateButton(_modalGo.transform, "ShowSpriteShowcaseButton");
            var showcaseLabelGo = new GameObject("ShowSpriteShowcaseLabel", typeof(RectTransform));
            showcaseLabelGo.transform.SetParent(_modalGo.transform, false);
            var showcaseLabel = showcaseLabelGo.AddComponent<TextMeshProUGUI>();

            var howToPlayButton = CreateButton(_modalGo.transform, "HowToPlayButton");
            _tutorialOverlayTemplateGo = new GameObject("TutorialOverlayTemplate");
            _tutorialOverlayTemplateGo.AddComponent<TutorialOverlay>();

            var devMenuGo = new GameObject("DevMenuSection");
            devMenuGo.transform.SetParent(_modalGo.transform, false);

            var versionLabelGo = new GameObject("VersionLabel", typeof(RectTransform));
            versionLabelGo.transform.SetParent(_modalGo.transform, false);
            var versionLabel = versionLabelGo.AddComponent<TextMeshProUGUI>();

            var modal = _modalGo.AddComponent<SettingsModal>();
            var so = new SerializedObject(modal);
            so.FindProperty("_musicToggle").objectReferenceValue = music;
            so.FindProperty("_musicPanel").objectReferenceValue = musicPanel;
            so.FindProperty("_musicLabel").objectReferenceValue = musicLabel;
            so.FindProperty("_soundToggle").objectReferenceValue = sound;
            so.FindProperty("_soundLabel").objectReferenceValue = soundLabel;
            so.FindProperty("_hapticsToggle").objectReferenceValue = haptics;
            so.FindProperty("_hapticsLabel").objectReferenceValue = hapticsLabel;
            so.FindProperty("_reducedMotionToggle").objectReferenceValue = reducedMotion;
            so.FindProperty("_reducedMotionLabel").objectReferenceValue = reducedMotionLabel;
            so.FindProperty("_highContrastToggle").objectReferenceValue = highContrast;
            so.FindProperty("_highContrastLabel").objectReferenceValue = highContrastLabel;
            so.FindProperty("_joystickSizeSlider").objectReferenceValue = slider;
            so.FindProperty("_joystickSizeLabel").objectReferenceValue = joystickLabel;
            so.FindProperty("_closeButton").objectReferenceValue = closeButton;
            so.FindProperty("_backgroundButton").objectReferenceValue = backgroundButton;
            so.FindProperty("_versionLabel").objectReferenceValue = versionLabel;
            so.FindProperty("_devMenuSection").objectReferenceValue = devMenuGo;
            so.FindProperty("_unlockAllArenasButton").objectReferenceValue = unlockAllButton;
            so.FindProperty("_addCoinsButton").objectReferenceValue = addCoinsButton;
            so.FindProperty("_showSpriteShowcaseButton").objectReferenceValue = showcaseButton;
            so.FindProperty("_showSpriteShowcaseLabel").objectReferenceValue = showcaseLabel;
            so.FindProperty("_howToPlayButton").objectReferenceValue = howToPlayButton;
            so.FindProperty("_tutorialOverlayPrefab").objectReferenceValue = _tutorialOverlayTemplateGo;
            so.ApplyModifiedPropertiesWithoutUndo();
            InvokePrivate(modal, "Awake");

            return (modal, music, sound, haptics, reducedMotion, highContrast, musicPanel, slider,
                closeButton, backgroundButton, unlockAllButton, addCoinsButton, showcaseButton, showcaseLabel,
                howToPlayButton);
        }

        private static (Toggle, GlowPanel, TextMeshProUGUI) CreateToggleRow(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(GlowPanel), typeof(Toggle));
            go.transform.SetParent(parent, false);
            var panel = go.GetComponent<GlowPanel>();
            panel.ApplyStyle(GlowStyle.None);
            var toggle = go.GetComponent<Toggle>();
            toggle.targetGraphic = go.GetComponent<Image>();

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var label = labelGo.AddComponent<TextMeshProUGUI>();

            return (toggle, panel, label);
        }

        private static Button CreateButton(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            return button;
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            AssertThat(method).IsNotNull();
            method.Invoke(target, args);
        }

        // ==================== init from GlobalState ====================

        [TestCase]
        public void Awake_InitializesAllFiveTogglesFromGlobalState()
        {
            GlobalState.Instance.SetMusicEnabled(false);
            GlobalState.Instance.SetSoundEnabled(false);
            GlobalState.Instance.SetHapticsEnabled(false);
            GlobalState.Instance.SetReducedMotionMode(true);
            GlobalState.Instance.SetHighContrastMode(true);

            var (_, music, sound, haptics, reducedMotion, highContrast, _, _, _, _, _, _, _, _, _) = Build();

            AssertBool(music.isOn).IsFalse();
            AssertBool(sound.isOn).IsFalse();
            AssertBool(haptics.isOn).IsFalse();
            AssertBool(reducedMotion.isOn).IsTrue();
            AssertBool(highContrast.isOn).IsTrue();
        }

        [TestCase]
        public void Awake_SnapsJoystickSliderToPersistedBucket()
        {
            GlobalState.Instance.State.JoystickSize = 1.3f;
            var (_, _, _, _, _, _, _, slider, _, _, _, _, _, _, _) = Build();

            AssertFloat(slider.value).IsEqual(1.25f); // SaveLogic.SnapJoystickSize buckets 1.3 -> Large.
        }

        // ==================== toggles bind to the right GlobalState setter ====================

        [TestCase]
        public void EachToggle_UpdatesItsOwnCorrespondingGlobalStateSetting_NotACopyPastedSibling()
        {
            var (_, music, sound, haptics, reducedMotion, highContrast, _, _, _, _, _, _, _, _, _) = Build();

            music.isOn = false;
            AssertBool(GlobalState.Instance.State.MusicEnabled).IsFalse();
            AssertBool(GlobalState.Instance.State.SoundEnabled).IsTrue();

            sound.isOn = false;
            AssertBool(GlobalState.Instance.State.SoundEnabled).IsFalse();
            AssertBool(GlobalState.Instance.State.HapticsEnabled).IsTrue();

            haptics.isOn = false;
            AssertBool(GlobalState.Instance.State.HapticsEnabled).IsFalse();

            reducedMotion.isOn = true;
            AssertBool(GlobalState.Instance.State.ReducedMotionMode).IsTrue();
            AssertBool(GlobalState.Instance.State.HighContrastMode).IsFalse();

            highContrast.isOn = true;
            AssertBool(GlobalState.Instance.State.HighContrastMode).IsTrue();
        }

        [TestCase]
        public void MusicToggle_Off_RestylesItsPanelToSettingsToggleOff()
        {
            var (_, music, _, _, _, _, musicPanel, _, _, _, _, _, _, _, _) = Build();

            music.isOn = false;

            AssertBool(musicPanel.CurrentStyle.Equals(StyleFactory.SettingsToggleOff())).IsTrue();
        }

        // ==================== joystick size: commit-on-release, never per-tick ====================

        [TestCase]
        public void DraggingTheSlider_NeverWritesToGlobalState_OnlyUpdatesTheLiveLabel()
        {
            var (_, _, _, _, _, _, _, slider, _, _, _, _, _, _, _) = Build();
            float before = GlobalState.Instance.State.JoystickSize;

            slider.value = 0.8f;
            slider.value = 0.95f;
            slider.value = 1.1f;

            AssertFloat(GlobalState.Instance.State.JoystickSize).IsEqual(before);
        }

        [TestCase]
        public void ReleasingTheSlider_CommitsExactlyOnce_WithTheSnappedValue()
        {
            var (_, _, _, _, _, _, _, slider, _, _, _, _, _, _, _) = Build();
            slider.value = 0.9f; // between buckets — snaps to Medium (1.0) per SaveLogic.SnapJoystickSize.

            int saveCount = 0;
            GlobalState.Instance.SettingsChanged += () => saveCount++;

            var relay = slider.GetComponent<SliderReleaseRelay>();
            relay.OnPointerUp(null);

            AssertFloat(GlobalState.Instance.State.JoystickSize).IsEqual(1.0f);
            AssertInt(saveCount).IsEqual(1); // exactly one SetJoystickSize call, not one per drag tick.
        }

        [TestCase]
        public void ClosingAfterKeyboardStyleSliderChange_CommitsExactlyOnce()
        {
            var (modal, _, _, _, _, _, slider, _, _, _, _, _, _, _) = Build();
            slider.value = SaveLogic.LargeJoystickSize;

            int saveCount = 0;
            GlobalState.Instance.SettingsChanged += () => saveCount++;

            modal.RequestClose();

            AssertFloat(GlobalState.Instance.State.JoystickSize).IsEqual(SaveLogic.LargeJoystickSize);
            AssertInt(saveCount).IsEqual(1);
        }

        // ==================== joystick mode dispatch (pure — no dropdown UI needed) ====================

        [TestCase]
        public void JoystickModeChanged_DispatchesTheOrdinalMatchedMode()
        {
            var (modal, _, _, _, _, _, _, _, _, _, _, _, _, _, _) = Build();

            InvokePrivate(modal, "OnJoystickModeChanged", (int)VirtualJoystickMode.Fixed);

            AssertInt(GlobalState.Instance.State.JoystickMode).IsEqual((int)VirtualJoystickMode.Fixed);
        }

        // ==================== dev menu (runtime-visible, never compiled out) ====================

        [TestCase]
        public void UnlockAllArenasButton_UnlocksEveryArenaId()
        {
            var (_, _, _, _, _, _, _, _, _, _, unlockAllButton, _, _, _, _) = Build();

            unlockAllButton.onClick.Invoke();

            foreach (ArenaId arenaId in Enum.GetValues(typeof(ArenaId)))
                AssertBool(GlobalState.Instance.State.UnlockedArenaIds.Contains(arenaId)).IsTrue();
        }

        /// <summary>The test above only pins that the button writes to
        /// <see cref="GamePersistentState.UnlockedArenaIds"/> — it would still pass if that list were
        /// dead for gating purposes, which it was (<see cref="ArenaSelectFlow.IsArenaUnlocked"/> routed
        /// only through <see cref="ProgressionHelper"/>'s score-derived predicates). This pins the fix
        /// against the LIVE predicate the ArenaSelect carousel actually calls
        /// (<c>ArenaSelectController.cs</c>): on a fresh save, pressing "Unlock All Arenas" must make
        /// every carousel arena selectable in the player-facing (Battle/Endless) mode.</summary>
        [TestCase]
        public void UnlockAllArenasButton_MakesEveryCarouselArenaSelectable_ViaTheLiveGatingPredicate()
        {
            var (_, _, _, _, _, _, _, _, _, _, unlockAllButton, _, _, _, _) = Build();
            var state = GlobalState.Instance.State;
            // Precondition: everything past the always-free first arena starts locked on a fresh save
            // (ArenaOrder[0] is unconditionally unlocked, so it's excluded from this locked-check).
            for (int i = 1; i < ProgressionHelper.ArenaOrder.Length; i++)
                AssertBool(ArenaSelectFlow.IsArenaUnlocked(state, ProgressionHelper.ArenaOrder[i], GameMode.Endless)).IsFalse();

            unlockAllButton.onClick.Invoke();

            foreach (ArenaId arenaId in ProgressionHelper.ArenaOrder)
                AssertBool(ArenaSelectFlow.IsArenaUnlocked(state, arenaId, GameMode.Endless)).IsTrue();
        }

        [TestCase]
        public void AddCoinsButton_Adds10000Coins()
        {
            var (_, _, _, _, _, _, _, _, _, _, _, addCoinsButton, _, _, _) = Build();
            int before = GlobalState.Instance.State.Coins;

            addCoinsButton.onClick.Invoke();

            AssertInt(GlobalState.Instance.State.Coins).IsEqual(before + 10000);
        }

        [TestCase]
        public void ShowSpriteShowcaseButton_TogglesTheRuntimeOnlyDevFlag_AndUpdatesItsOwnLabel()
        {
            var (_, _, _, _, _, _, _, _, _, _, _, _, showcaseButton, showcaseLabel, _) = Build();
            AssertBool(GlobalState.Instance.ShowSpriteShowcase).IsFalse();

            showcaseButton.onClick.Invoke();

            AssertBool(GlobalState.Instance.ShowSpriteShowcase).IsTrue();
            AssertString(showcaseLabel.text).Contains("ON");

            showcaseButton.onClick.Invoke();

            AssertBool(GlobalState.Instance.ShowSpriteShowcase).IsFalse();
            AssertString(showcaseLabel.text).Contains("OFF");
        }

        // ==================== how to play (dev-menu-only entry point) ====================

        [TestCase]
        public void HowToPlayButton_OpensATutorialOverlay()
        {
            var (_, _, _, _, _, _, _, _, _, _, _, _, _, _, howToPlayButton) = Build();

            howToPlayButton.onClick.Invoke();

            AssertBool(_modalGo.GetComponentInChildren<TutorialOverlay>(true) != null).IsTrue();
        }

        [TestCase]
        public void HowToPlayButton_PressedTwiceWhileOpen_DoesNotOpenASecondOverlay()
        {
            var (_, _, _, _, _, _, _, _, _, _, _, _, _, _, howToPlayButton) = Build();

            howToPlayButton.onClick.Invoke();
            howToPlayButton.onClick.Invoke();

            AssertInt(_modalGo.GetComponentsInChildren<TutorialOverlay>(true).Length).IsEqual(1);
        }

        [TestCase]
        public void TutorialOverlayClosed_ClearsTheGuard_SoPressingHowToPlayAgainOpensAFreshOverlay()
        {
            var (_, _, _, _, _, _, _, _, _, _, _, _, _, _, howToPlayButton) = Build();

            howToPlayButton.onClick.Invoke();
            var firstOverlay = _modalGo.GetComponentInChildren<TutorialOverlay>(true);
            // Close() is private on TutorialOverlay — invoke via reflection, matching this suite's
            // own InvokePrivate convention for Awake (TutorialOverlayTests owns the deeper Close()
            // coverage; onClick.Invoke() isn't usable here either way, since the bare
            // TutorialOverlayTemplate stand-in has no wired CloseButton).
            InvokePrivate(firstOverlay, "Close");

            howToPlayButton.onClick.Invoke();

            AssertInt(_modalGo.GetComponentsInChildren<TutorialOverlay>(true).Length).IsEqual(1);
        }

        // ==================== cascade guard ====
        // Close() must never destroy this modal while a
        // Tutorial it opened is still alive on top of it (the Tutorial is a SIBLING, not a child, so
        // destroying this GameObject would NOT take it down) — regardless of caller (close button,
        // background tap, or PauseMenu's own cascade via RequestClose).

        [TestCase]
        public void Close_WhileTutorialOverlayOpen_DismissesOnlyTheTutorial_LeavesSettingsAlive()
        {
            var (modal, _, _, _, _, _, _, _, _, _, _, _, _, _, howToPlayButton) = Build();
            howToPlayButton.onClick.Invoke();
            AssertBool(modal.HasActiveNestedOverlay).IsTrue();

            InvokePrivate(modal, "Close");

            AssertBool(modal.HasActiveNestedOverlay).IsFalse();
            AssertBool(modal == null).IsFalse();
        }

        [TestCase]
        public void Close_CalledAgain_AfterTutorialDismissed_ActuallyClosesSettings()
        {
            var (modal, _, _, _, _, _, _, _, _, _, _, _, _, _, howToPlayButton) = Build();
            howToPlayButton.onClick.Invoke();

            InvokePrivate(modal, "Close"); // dismisses the Tutorial only (see test above)
            InvokePrivate(modal, "Close"); // now closes Settings for real, its nested overlay gone

            AssertBool(modal == null).IsTrue();
        }

        // ==================== close ====================

        [TestCase]
        public void CloseButton_FiresClosed_AndDestroysTheModal()
        {
            var (modal, _, _, _, _, _, _, _, closeButton, _, _, _, _, _, _) = Build();
            bool closedFired = false;
            modal.Closed += () => closedFired = true;

            closeButton.onClick.Invoke();

            AssertBool(closedFired).IsTrue();
            // Close() uses the Application.isPlaying-guarded Destroy/DestroyImmediate split (mirrors
            // GlobalState/AudioManager/SceneTransition) — DestroyImmediate takes effect synchronously
            // here since this test runs outside Play Mode. TearDown's own `_modalGo != null` check
            // already routes through Unity's fake-null equality, so no extra bookkeeping is needed
            // here to avoid a double-destroy.
            AssertBool(modal == null).IsTrue();
        }

        [TestCase]
        public void BackgroundTap_AlsoCloses_MatchingTheCloseButton()
        {
            var (modal, _, _, _, _, _, _, _, _, backgroundButton, _, _, _, _, _) = Build();
            bool closedFired = false;
            modal.Closed += () => closedFired = true;

            backgroundButton.onClick.Invoke();

            AssertBool(closedFired).IsTrue();
        }
    }
}
