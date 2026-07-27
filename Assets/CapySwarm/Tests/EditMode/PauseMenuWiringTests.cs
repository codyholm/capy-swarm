namespace CapySwarm.Tests
{
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.UI;
    using CapySwarm.Game;
    using CapySwarm.UI;

    [TestFixture]
    public sealed class PauseMenuWiringTests
    {
        private GameObject _go;
        private GameController _controller;
        private PauseMenu _pause;
        private GameObject _panel;
        private GameObject _settingsModalTemplateGo;
        private GameObject _tutorialOverlayTemplateGo;

        [SetUp]
        public void SetUp()
        {
            // Other tests in the suite may have left timeScale at 0; start from the gameplay default.
            Time.timeScale = 1f;

            _go = new GameObject("PauseMenuWiring");
            _controller = _go.AddComponent<GameController>();
            _pause = _go.AddComponent<PauseMenu>();

            _panel = new GameObject("PausePanel");
            _panel.SetActive(false);

            SetField(_pause, "_controller", _controller);
            SetField(_pause, "_panelRoot", _panel);

            // Stand-in for the real SettingsModal.prefab asset — see MainMenuControllerTests' identical
            // note (SettingsModalPrefabTests owns the real asset's wiring coverage).
            _settingsModalTemplateGo = new GameObject("SettingsModalTemplate");
            var settingsModalTemplate = _settingsModalTemplateGo.AddComponent<SettingsModal>();
            SetField(_pause, "_settingsModalPrefab", _settingsModalTemplateGo);

            // The Settings template's OWN nested TutorialOverlay prefab
            // reference, so the three-deep Pause->Settings->Tutorial chain tests below can exercise
            // it. Bare stand-in (no internal wiring needed): these tests only reach TutorialOverlay
            // via RequestClose()/HasActiveNestedOverlay, never a button click on the clone itself.
            _tutorialOverlayTemplateGo = new GameObject("TutorialOverlayTemplate");
            _tutorialOverlayTemplateGo.AddComponent<TutorialOverlay>();
            SetField(settingsModalTemplate, "_tutorialOverlayPrefab", _tutorialOverlayTemplateGo);
        }

        [TearDown]
        public void TearDown()
        {
            // Restore the global timeScale so a left-over 0f never bleeds into the rest of the suite.
            Time.timeScale = 1f;
            if (_panel != null) Object.DestroyImmediate(_panel);
            if (_settingsModalTemplateGo != null) Object.DestroyImmediate(_settingsModalTemplateGo);
            if (_tutorialOverlayTemplateGo != null) Object.DestroyImmediate(_tutorialOverlayTemplateGo);
            if (_go != null) Object.DestroyImmediate(_go);
            _panel = null;
            _go = null;
            _controller = null;
            _pause = null;
            _settingsModalTemplateGo = null;
            _tutorialOverlayTemplateGo = null;
        }

        // ==================== pause freezes gameplay; resume restores it ====================

        [Test]
        public void Open_SetsTimeScaleZero_AndShowsPanel()
        {
            _pause.Open();

            Assert.AreEqual(0f, Time.timeScale, "Opening pause must freeze gameplay via Time.timeScale = 0.");
            Assert.IsTrue(_panel.activeSelf, "Opening pause must reveal the pause panel.");
            Assert.IsTrue(_pause.IsOpen, "Opening pause must flip IsOpen to true.");
        }

        [Test]
        public void Close_RestoresTimeScaleOne_AndHidesPanel()
        {
            _pause.Open();
            _pause.Close();

            Assert.AreEqual(1f, Time.timeScale, "Closing pause must restore Time.timeScale = 1.");
            Assert.IsFalse(_panel.activeSelf, "Closing pause must hide the pause panel.");
            Assert.IsFalse(_pause.IsOpen, "Closing pause must flip IsOpen back to false.");
        }

        // ==================== overlays respond while gameplay is frozen (unscaled time) ====================

        [Test]
        public void OpenClose_ExecuteWhileTimeScaleZero_UnscaledTimeContract()
        {
            Time.timeScale = 0f;

            _pause.Open();
            Assert.IsTrue(_pause.IsOpen, "Open must still take effect while gameplay is frozen.");
            Assert.IsTrue(_panel.activeSelf, "The panel must still show while gameplay is frozen.");

            _pause.Close();
            Assert.IsFalse(_pause.IsOpen, "Close (Resume) must still respond while gameplay is frozen.");
            Assert.IsFalse(_panel.activeSelf, "The panel must still hide while gameplay is frozen.");
            Assert.AreEqual(1f, Time.timeScale,
                "Close must restore timeScale = 1 even though it was frozen when Close ran.");
        }

        // ==================== settings ====================

        [Test]
        public void SettingsButtonPressed_NoCanvasAncestor_FallsBackToPauseMenusOwnTransform_AndKeepsThePauseMenuVisible()
        {
            // This fixture's PauseMenu host has no Canvas ancestor (matches the real Game.unity
            // hierarchy only in that respect) — OnSettingsButtonPressed's GetComponentInParent<Canvas>()
            // lookup finds nothing, so it falls back to instantiating under PauseMenu's own transform.
            // See SettingsButtonPressed_WithACanvasAncestor_... below for the real-scene raycast fix
            // this fallback exists alongside.
            _pause.Open();

            InvokePrivate(_pause, "OnSettingsButtonPressed");

            var modal = _go.GetComponentInChildren<SettingsModal>(true);
            Assert.IsNotNull(modal, "With no Canvas ancestor, Settings must fall back to instantiating the SettingsModal prefab as a child of PauseMenu's own transform.");
            Assert.IsTrue(_pause.IsOpen, "Opening Settings from pause must not close the pause menu underneath it.");
            Assert.IsTrue(_panel.activeSelf, "The pause panel must stay visible while Settings is open on top of it.");
            Assert.AreEqual(0f, Time.timeScale, "The game must stay paused while Settings is open.");
        }

        [Test]
        public void SettingsButtonPressed_WithACanvasAncestor_InstantiatesAsTheLastSiblingOfTheCanvasRoot_NotNestedUnderPauseMenu()
        {
            // GameSceneBuilder.BuildHud constructs PauseMenu BEFORE TopBar/
            // Results/the ability overlay/DemoLab panel, so a modal nested under PauseMenu's OWN
            // transform (the old behavior) still sat in an EARLIER canvas subtree than those later HUD
            // siblings — Unity draws and raycasts later siblings on top, so TopBar's pause button
            // stayed clickable over the modal. Reproduces that ordering with a stand-in "already-built"
            // HUD sibling under a real Canvas ancestor, and pins the fix: the modal must land under the
            // Canvas root, as its LAST child — after that prior sibling, not before it.
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var priorHudSiblingGo = new GameObject("PriorHudSibling", typeof(RectTransform));
            priorHudSiblingGo.transform.SetParent(canvasGo.transform, false);
            _go.transform.SetParent(canvasGo.transform, false);

            try
            {
                _pause.Open();
                InvokePrivate(_pause, "OnSettingsButtonPressed");

                Assert.IsNull(_go.GetComponentInChildren<SettingsModal>(true),
                    "With a Canvas ancestor present, the modal must NOT nest under PauseMenu's own transform — that would leave it in an earlier, lower-raycast-priority subtree than later HUD siblings.");

                var modal = canvasGo.GetComponentInChildren<SettingsModal>(true);
                Assert.IsNotNull(modal, "The modal must instantiate under the Canvas root instead.");
                Assert.AreEqual(canvasGo.transform, modal.transform.parent, "The modal's parent must be the Canvas root.");
                Assert.AreEqual(canvasGo.transform.childCount - 1, modal.transform.GetSiblingIndex(),
                    "The modal must be the LAST sibling under the Canvas root — later than the pre-existing HUD sibling — so it draws/raycasts on top of it.");
                Assert.IsTrue(_pause.IsOpen, "Opening Settings from pause must still not close the pause menu underneath it.");
                Assert.AreEqual(0f, Time.timeScale, "The game must stay paused while Settings is open.");
            }
            finally
            {
                _go.transform.SetParent(null, false);
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void SettingsButtonPressed_Twice_DoesNotOpenASecondModal()
        {
            _pause.Open();

            InvokePrivate(_pause, "OnSettingsButtonPressed");
            InvokePrivate(_pause, "OnSettingsButtonPressed");

            Assert.AreEqual(1, _go.GetComponentsInChildren<SettingsModal>(true).Length,
                "a second press while the modal is already open must be a no-op guard.");
        }

        [Test]
        public void SettingsModalClosed_ClearsTheGuard_SoPressingSettingsAgainOpensAFreshModal()
        {
            _pause.Open();
            InvokePrivate(_pause, "OnSettingsButtonPressed");
            var firstModal = _go.GetComponentInChildren<SettingsModal>(true);
            // Close() is private — invoke via reflection (SettingsModalTests owns Close()'s own coverage).
            InvokePrivate(firstModal, "Close");

            InvokePrivate(_pause, "OnSettingsButtonPressed");

            Assert.AreEqual(1, _go.GetComponentsInChildren<SettingsModal>(true).Length);
        }

        [Test]
        public void SettingsModalClosed_WhilePauseMenuStillOpen_LeavesTheGameFrozen()
        {
            // The recurring adversarial bug class this project guards against: a nested modal's own
            // Close() must never touch Time.timeScale — only PauseMenu.Close() (Resume) may restore it.
            // SettingsModal.Close() has no _controller reference and never calls SetPaused, so this is
            // pinning that contract rather than exercising new production code.
            _pause.Open();
            InvokePrivate(_pause, "OnSettingsButtonPressed");
            var modal = _go.GetComponentInChildren<SettingsModal>(true);

            InvokePrivate(modal, "Close");

            Assert.IsTrue(_pause.IsOpen, "Closing the nested Settings modal must not close the pause menu underneath it.");
            Assert.AreEqual(0f, Time.timeScale, "The game must stay paused after Settings closes — Resume is the only path back to timeScale = 1.");
        }

        [Test]
        public void Close_WhileSettingsModalOpen_DismissesTheModalOnly_LeavesTheGameFrozen()
        {
            // Mirror direction of the test above: PauseMenu.Close()
            // is public and directly callable (Resume button, or the shell's own Escape routing) — the
            // bug this pins is calling it while a nested Settings modal is still open. Before the fix,
            // this unconditionally hid the pause panel and resumed gameplay (Time.timeScale = 1) while
            // the modal stayed alive, orphaned on top of a now-live, running game.
            _pause.Open();
            InvokePrivate(_pause, "OnSettingsButtonPressed");
            var modal = _go.GetComponentInChildren<SettingsModal>(true);
            Assert.IsNotNull(modal, "setup sanity: the modal must be open before exercising Close()'s guard.");

            _pause.Close();

            Assert.IsTrue(_pause.IsOpen, "Close() while a nested modal is open must dismiss the modal, not the pause menu underneath it.");
            Assert.IsTrue(_panel.activeSelf, "The pause panel must stay visible — Close() must not have resumed gameplay.");
            Assert.AreEqual(0f, Time.timeScale, "The game must stay paused — dismissing the modal is not the same as Resume.");
            Assert.IsTrue(modal == null, "The modal itself must be dismissed/destroyed by this call — Escape/Close dismisses the topmost overlay first.");
        }

        [Test]
        public void Close_WhileSettingsModalOpen_CalledAgain_ThenActuallyResumes()
        {
            // Continuation of the test above: once the modal is gone, Close() must fall through to its
            // normal Resume behavior on the NEXT call — dismissing the modal is not a permanent block.
            _pause.Open();
            InvokePrivate(_pause, "OnSettingsButtonPressed");

            _pause.Close(); // dismisses the modal only (see test above)
            _pause.Close(); // now resumes for real

            Assert.IsFalse(_pause.IsOpen, "A second Close() call, with no modal left to dismiss, must resume gameplay as normal.");
            Assert.IsFalse(_panel.activeSelf, "The pause panel must hide once actually resumed.");
            Assert.AreEqual(1f, Time.timeScale, "Time.timeScale must be restored to 1 once actually resumed.");
        }

        // ==================== three-deep: Pause -> Settings -> Tutorial ====================
        // The same escape-bug class recurring one level deeper once
        // TutorialOverlay could stack on top of Settings. Close()/Escape must peel the TOPMOST
        // overlay first — Tutorial, THEN Settings, THEN Pause — one layer per call, mirroring the
        // two-deep chain above exactly.

        private SettingsModal OpenSettingsThenTutorial()
        {
            _pause.Open();
            InvokePrivate(_pause, "OnSettingsButtonPressed");
            var modal = _go.GetComponentInChildren<SettingsModal>(true);
            Assert.IsNotNull(modal, "setup sanity: Settings must be open before opening the Tutorial on top of it.");
            InvokePrivate(modal, "OnHowToPlayPressed");
            Assert.IsTrue(modal.HasActiveNestedOverlay, "setup sanity: the Tutorial must be open before exercising the three-deep guard.");
            return modal;
        }

        [Test]
        public void Close_WhileTutorialOpenOnTopOfSettings_DismissesOnlyTheTutorial_LeavesSettingsAndPauseAlive()
        {
            var modal = OpenSettingsThenTutorial();

            _pause.Close();

            Assert.IsFalse(modal.HasActiveNestedOverlay, "The first Close() call must dismiss ONLY the Tutorial.");
            Assert.IsNotNull(_go.GetComponentInChildren<SettingsModal>(true), "Settings itself must still be alive — only its nested Tutorial was dismissed.");
            Assert.IsTrue(_pause.IsOpen, "The pause menu must still be open underneath both overlays.");
            Assert.IsTrue(_panel.activeSelf, "The pause panel must stay visible — dismissing the Tutorial is not Resume.");
            Assert.AreEqual(0f, Time.timeScale, "The game must still be paused after dismissing just the Tutorial.");
        }

        [Test]
        public void Close_CalledAgain_AfterTutorialDismissed_DismissesSettingsOnly_LeavesPauseAlive()
        {
            var modal = OpenSettingsThenTutorial();

            _pause.Close(); // dismisses the Tutorial only (see test above)
            _pause.Close(); // now dismisses Settings, now that its nested overlay is gone

            Assert.IsTrue(modal == null, "The second Close() call must dismiss Settings now that the Tutorial is gone.");
            Assert.IsTrue(_pause.IsOpen, "The pause menu must still be open underneath.");
            Assert.IsTrue(_panel.activeSelf, "The pause panel must stay visible — dismissing Settings is not Resume either.");
            Assert.AreEqual(0f, Time.timeScale, "The game must still be paused after dismissing Settings.");
        }

        [Test]
        public void Close_CalledAThirdTime_AfterSettingsAndTutorialBothDismissed_ActuallyResumes()
        {
            OpenSettingsThenTutorial();

            _pause.Close(); // dismisses the Tutorial
            _pause.Close(); // dismisses Settings
            _pause.Close(); // nothing left to dismiss — now resumes for real

            Assert.IsFalse(_pause.IsOpen, "The third Close() call, with both overlays already gone, must resume gameplay as normal.");
            Assert.IsFalse(_panel.activeSelf, "The pause panel must hide once actually resumed.");
            Assert.AreEqual(1f, Time.timeScale, "Time.timeScale must be restored to 1 once actually resumed.");
        }

        // ==================== helper: invoke a private method (no prod test-hook) ====================

        private static void InvokePrivate(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method, $"Private method '{methodName}' not found on {target.GetType().Name} — rename/refactor?");
            method.Invoke(target, null);
        }

        // ==================== helper: wire a private serialized field (no prod test-hook) ====================

        private static void SetField(object obj, string name, object value)
        {
            FieldInfo field = obj.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Private field '{name}' not found on {obj.GetType().Name} — rename/refactor?");
            field.SetValue(obj, value);
        }
    }
}
