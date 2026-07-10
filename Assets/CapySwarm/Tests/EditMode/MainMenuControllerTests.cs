namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using System.Reflection;
    using CapySwarm.Testing;
    using CapySwarm.Game;
    using CapySwarm.Services;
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
    /// TEMPORARY real navigation bridge to Game, not a stub — see that method's doc), the Skins stub
    /// (SkinsShop doesn't exist yet), Settings opening the real <see cref="SettingsModal"/> overlay
    /// the reduced-motion pulse gate. SetUp/TearDown mirrors AnimationSettingsFoundationTests'
    /// convention (redirect SavePathProvider to a temp dir before anything touches
    /// GlobalState.Instance.State).
    /// </summary>
    [TestSuite]
    public class MainMenuControllerTests
    {
        private string _tempDir;
        private GameObject _controllerGo;
        private GameObject _navGo;
        private GameObject _modalRootGo;
        private GameObject _settingsModalTemplateGo;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            if (SceneTransition.Instance != null)
                UnityEngine.Object.DestroyImmediate(SceneTransition.Instance.gameObject);
            SceneTransition.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_mainmenu_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (_controllerGo != null) UnityEngine.Object.DestroyImmediate(_controllerGo);
            if (_navGo != null) UnityEngine.Object.DestroyImmediate(_navGo);
            if (_modalRootGo != null) UnityEngine.Object.DestroyImmediate(_modalRootGo);
            if (_settingsModalTemplateGo != null) UnityEngine.Object.DestroyImmediate(_settingsModalTemplateGo);
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            if (SceneTransition.Instance != null)
                UnityEngine.Object.DestroyImmediate(SceneTransition.Instance.gameObject);
            SceneTransition.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        private (MainMenuController controller, Button tapArea, TextMeshProUGUI statusText, BottomNavBar navBar,
            Button homeButton, Button skinsButton, Button settingsButton, RectTransform modalRoot) Build()
        {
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

            _controllerGo = new GameObject("MainMenuController");
            var tapAreaGo = new GameObject("TapArea", typeof(RectTransform), typeof(Image), typeof(Button));
            tapAreaGo.transform.SetParent(_controllerGo.transform, false);
            var tapArea = tapAreaGo.GetComponent<Button>();
            tapArea.targetGraphic = tapAreaGo.GetComponent<Image>();

            var tapPromptGo = new GameObject("TapPrompt", typeof(RectTransform));
            tapPromptGo.transform.SetParent(_controllerGo.transform, false);
            var tapPrompt = tapPromptGo.AddComponent<TextMeshProUGUI>();

            var statusGo = new GameObject("StatusText", typeof(RectTransform));
            statusGo.transform.SetParent(_controllerGo.transform, false);
            var statusText = statusGo.AddComponent<TextMeshProUGUI>();

            var versionGo = new GameObject("VersionLabel", typeof(RectTransform));
            versionGo.transform.SetParent(_controllerGo.transform, false);
            var versionLabel = versionGo.AddComponent<TextMeshProUGUI>();

            _modalRootGo = new GameObject("ModalRoot", typeof(RectTransform));
            var modalRoot = (RectTransform)_modalRootGo.transform;

            // Stand-in for the real SettingsModal.prefab asset (SettingsModalPrefabBuilder's own
            // wiring is covered by SettingsModalPrefabTests) — Instantiate only needs SOMETHING
            // carrying a SettingsModal component for MainMenuController's guard/Closed-reset behavior
            // to be exercised here.
            _settingsModalTemplateGo = new GameObject("SettingsModalTemplate");
            _settingsModalTemplateGo.AddComponent<SettingsModal>();

            var controller = _controllerGo.AddComponent<MainMenuController>();
            var so = new SerializedObject(controller);
            so.FindProperty("_tapArea").objectReferenceValue = tapArea;
            so.FindProperty("_tapPrompt").objectReferenceValue = tapPrompt;
            so.FindProperty("_versionLabel").objectReferenceValue = versionLabel;
            so.FindProperty("_statusText").objectReferenceValue = statusText;
            so.FindProperty("_bottomNav").objectReferenceValue = navBar;
            so.FindProperty("_settingsModalPrefab").objectReferenceValue = _settingsModalTemplateGo;
            so.FindProperty("_modalRoot").objectReferenceValue = modalRoot;
            so.ApplyModifiedPropertiesWithoutUndo();
            InvokePrivate(controller, "Awake");
            InvokePrivate(controller, "OnEnable");

            return (controller, tapArea, statusText, navBar, homeButton, skinsButton, settingsButton, modalRoot);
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

        private static void InvokePrivate(object target, string methodName)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            AssertThat(method).IsNotNull();
            method.Invoke(target, null);
        }

        // NOT tested here. A real attempt hit a genuine EditMode/PlayMode incompatibility: Unity's
        // EditMode test harness drives a MonoBehaviour's coroutine SYNCHRONOUSLY to completion within
        // the triggering call (unlike genuine Play Mode, which suspends across real frames), which
        // reaches SceneTransition's SceneManager.LoadScene call — an API that unconditionally THROWS
        // InvalidOperationException outside Play Mode ("please use EditorSceneManager.OpenScene()
        // instead"), and unwinding that exception left SceneTransition.Instance observably null by the
        // time a same-method assertion could check it (confirmed via a real batchmode run — a first
        // draft of this test tried LogAssert.Expect-ing the exception away, still flaked). This is
        // purely a headless-EditMode-test artifact, never reachable in a real build (OnTapToStart only
        // ever fires from a live Play Mode button click). The real, unambiguous, Play-Mode-correct
        // proof lives in MainMenuPlayModeTests.TapToStart_NavigatesToGame_ForReal (loads MainMenu.unity,
        // clicks the real tap area, asserts the active scene becomes Game).

        [TestCase]
        public void HomeTab_IsAGenuineNoOp_NoStatusTextChange()
        {
            var (_, _, statusText, navBar, homeButton, _, _, _) = Build();
            statusText.text = "untouched";

            homeButton.onClick.Invoke();

            AssertString(statusText.text).IsEqual("untouched");
            AssertInt(navBar.ActiveTabIndex).IsEqual(BottomNavBar.HomeTabIndex);
        }

        // SceneTransition.EnsureInstance().TransitionTo(...) -> SceneManager.LoadScene, which throws
        // outside real Play Mode (the exact trap this class's own note above documents for
        // OnTapToStart, and ArenaSelectControllerTests documents for its Home tab/Play button). See
        // MainMenuPlayModeTests.SkinsTab_NavigatesToSkinsShop_ForReal for the real, unambiguous proof.

        // overlay and reverts the nav tab back to Home (Settings is a modal, never a "current page",
        // same convention the stub used to document).
        [TestCase]
        public void SettingsTab_OpensSettingsModal_AsChildOfModalRoot_AndRevertsActiveTabBackToHome()
        {
            var (_, _, _, navBar, _, _, settingsButton, modalRoot) = Build();

            settingsButton.onClick.Invoke();

            // AssertBool(x != null) rather than AssertThat(unityObject).IsNotNull(): UnityEngine.Object
            // subclasses' implicit bool conversion steals overload resolution away from
            // AssertThat(object) here — see EmojiTextUtilTests'/SceneTransitionFoundationTests'
            // identical note.
            AssertBool(modalRoot.GetComponentInChildren<SettingsModal>(true) != null).IsTrue();
            AssertInt(navBar.ActiveTabIndex).IsEqual(BottomNavBar.HomeTabIndex);
        }

        [TestCase]
        public void SettingsTab_PressedTwiceWhileOpen_DoesNotOpenASecondModal()
        {
            var (_, _, _, _, _, _, settingsButton, modalRoot) = Build();

            settingsButton.onClick.Invoke();
            settingsButton.onClick.Invoke();

            AssertInt(modalRoot.GetComponentsInChildren<SettingsModal>(true).Length).IsEqual(1);
        }

        [TestCase]
        public void SettingsModalClosed_ClearsTheGuard_SoPressingSettingsAgainOpensAFreshModal()
        {
            var (_, _, _, _, _, _, settingsButton, modalRoot) = Build();

            settingsButton.onClick.Invoke();
            var firstModal = modalRoot.GetComponentInChildren<SettingsModal>(true);
            // Close() is private — invoke via reflection, matching this suite's own InvokePrivate
            // convention for Awake/OnEnable (SettingsModalTests owns the deeper Close() coverage).
            InvokePrivate(firstModal, "Close");

            settingsButton.onClick.Invoke();

            AssertInt(modalRoot.GetComponentsInChildren<SettingsModal>(true).Length).IsEqual(1);
        }

        [TestCase]
        public void Awake_SetsVersionLabelFromApplicationVersion()
        {
            var (controller, _, _, _, _, _, _, _) = Build();
            var versionLabel = (TextMeshProUGUI)_controllerGo.transform.Find("VersionLabel").GetComponent<TextMeshProUGUI>();
            AssertString(versionLabel.text).IsEqual(Application.version);
        }

        [TestCase]
        public void OnEnable_SetsHomeAsTheInitialActiveTab()
        {
            var (_, _, _, navBar, _, _, _, _) = Build();
            AssertInt(navBar.ActiveTabIndex).IsEqual(BottomNavBar.HomeTabIndex);
        }

        [TestCase]
        public void Update_ReducedMotion_HoldsTapPromptFullyOpaque_NoPulse()
        {
            var (controller, _, _, _, _, _, _, _) = Build();
            var stateGo = new GameObject("GlobalStateHost");
            try
            {
                var state = stateGo.AddComponent<GlobalState>();
                state.State.ReducedMotionMode = true;

                var tapPrompt = _controllerGo.transform.Find("TapPrompt").GetComponent<TextMeshProUGUI>();
                tapPrompt.color = new Color(1f, 1f, 1f, 0.42f); // simulate a mid-pulse alpha before the reduced-motion check runs.

                InvokePrivate(controller, "Update");

                AssertFloat(tapPrompt.color.a).IsEqual(1f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(stateGo);
            }
        }
    }
}
