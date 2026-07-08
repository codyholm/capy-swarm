namespace CapySwarm.Tests
{
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.UI;

    [TestFixture]
    public sealed class PauseMenuWiringTests
    {
        private GameObject _go;
        private GameController _controller;
        private PauseMenu _pause;
        private GameObject _panel;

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
        }

        [TearDown]
        public void TearDown()
        {
            // Restore the global timeScale so a left-over 0f never bleeds into the rest of the suite.
            Time.timeScale = 1f;
            if (_panel != null) Object.DestroyImmediate(_panel);
            if (_go != null) Object.DestroyImmediate(_go);
            _panel = null;
            _go = null;
            _controller = null;
            _pause = null;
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

        // ==================== helper: wire a private serialized field (no prod test-hook) ====================

        private static void SetField(object obj, string name, object value)
        {
            FieldInfo field = obj.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Private field '{name}' not found on {obj.GetType().Name} — rename/refactor?");
            field.SetValue(obj, value);
        }
    }
}
