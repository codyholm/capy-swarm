using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CapySwarm.Game;
using CapySwarm.Game.Orchestrators;
using CapySwarm.UI;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Closes a verified test gap: the GLUE in
    /// <c>GameController.FixedUpdate</c> that copies the REAL scene <see cref="TouchJoystick"/>'s
    /// <c>IsActive</c>/<c>Direction</c> into
    /// <see cref="InputOrchestrator.ExternalActive"/>/<see cref="InputOrchestrator.ExternalDirection"/>
    /// every frame had zero coverage. This test drives the REAL <see cref="TouchJoystick"/> component
    /// that lives in the loaded Game scene (the one GameController's serialized `_joystick` field
    /// points at), then lets GameController's OWN FixedUpdate copy + tick run untouched.
    ///
    /// Simulating a "held" joystick uses <see cref="TouchJoystick.SetPressedStateForTests"/>, the
    /// internal test seam that bypasses the real routed-input path entirely (that path is covered
    /// separately, via <c>JoystickRoutedInputTests</c>). This keeps the FixedUpdate copy-glue covered
    /// in isolation, independent of whether the real EventSystem/GraphicRaycaster/OnScreenStick chain
    /// is wired correctly.
    /// </summary>
    [TestFixture]
    public sealed class InputOrchestratorWiringTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private GameController _controller;
        private TouchJoystick _joystick;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null; // let GameController.Start() run (StartRound bootstraps the round).

            _controller = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(_controller, "the loaded Game scene must contain a GameController.");

            _joystick = Object.FindFirstObjectByType<TouchJoystick>();
            Assert.IsNotNull(_joystick, "the Game scene must contain the TouchJoystick GameController._joystick points at.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            if (gameScene.IsValid())
                yield return SceneManager.UnloadSceneAsync(gameScene);
        }

        [UnityTest]
        public IEnumerator HeldJoystick_WiresIntoInputOrchestratorExternalState_AndMovesTheRealPlayerHerd()
        {
            var knownDirection = new Vector2(1f, 0f);
            _joystick.SetPressedStateForTests(true, knownDirection);

            Vector2 startPx = _controller.PlayerHerd.LeaderPosition;

            const int frames = 30; // 0.5s at the project's 60Hz fixed timestep.
            for (int i = 0; i < frames; i++)
                yield return new WaitForFixedUpdate();

            Assert.IsTrue(_controller.Input.ExternalActive,
                "GameController.FixedUpdate must copy TouchJoystick.IsActive into InputOrchestrator.ExternalActive every frame.");
            Assert.AreEqual(knownDirection, _controller.Input.ExternalDirection,
                "GameController.FixedUpdate must copy TouchJoystick.Direction into InputOrchestrator.ExternalDirection every frame.");

            Vector2 deltaPx = _controller.PlayerHerd.LeaderPosition - startPx;
            Assert.Greater(deltaPx.x, 5f,
                "a held joystick pushed right must move the REAL player herd through the REAL GameController " +
                "-> InputOrchestrator -> HerdView wiring — the path the demo autopilot never exercises.");
        }

        [UnityTest]
        public IEnumerator UnpressedJoystick_LeavesInputOrchestratorExternalInactive()
        {
            // Baseline/regression guard: an untouched joystick (the harness's own steady-state — no
            // pointer ever lands on it) must resolve to ExternalActive=false, so the keyboard-fallback
            // branch (or demo autopilot) is what actually drives the herd, never a phantom external push.
            yield return new WaitForFixedUpdate();

            Assert.IsFalse(_controller.Input.ExternalActive,
                "an unpressed TouchJoystick must leave InputOrchestrator.ExternalActive false.");
            Assert.AreEqual(Vector2.zero, _controller.Input.ExternalDirection);
        }
    }
}
