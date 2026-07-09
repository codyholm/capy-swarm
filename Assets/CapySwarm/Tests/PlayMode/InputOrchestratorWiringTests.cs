using System.Collections;
using System.Reflection;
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
    /// Closes a verified test gap (adversarial test review finding #7, 2026-07-09): the GLUE in
    /// <c>GameController.FixedUpdate</c> (GameController.cs:174-178) that copies the REAL scene
    /// <see cref="VirtualJoystick"/>'s <c>IsActive</c>/<c>Direction</c> into
    /// <see cref="InputOrchestrator.ExternalActive"/>/<see cref="InputOrchestrator.ExternalDirection"/>
    /// every frame had zero coverage — <see cref="InputOrchestratorMovementTests"/> covers the
    /// orchestrator class in isolation, but nothing proved GameController actually wires a real joystick
    /// press into it end-to-end. This test drives the REAL <see cref="VirtualJoystick"/> component that
    /// lives in the loaded Game scene (the one GameController's serialized `_joystick` field points at),
    /// then lets GameController's OWN FixedUpdate copy + tick run untouched.
    ///
    /// Simulating a "held" joystick without fighting uGUI screen-space/canvas coordinate math: this
    /// reflectively sets VirtualJoystick's private `_isPressed`/`_currentDirection` fields directly —
    /// the same instance-field-injection technique GameplayHarnessTests already uses (via reflection)
    /// for static test-reset plumbing. `IsActive`/`Direction` are plain read-only pass-through
    /// properties over those two fields (see VirtualJoystick.cs), so this is equivalent to a real touch
    /// having landed and stayed pressed, without depending on canvas render mode / screen resolution /
    /// EventSystem raycasting (all of which are irrelevant to what THIS wiring seam does with the
    /// resulting IsActive/Direction values).
    /// </summary>
    [TestFixture]
    public sealed class InputOrchestratorWiringTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private GameController _controller;
        private VirtualJoystick _joystick;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null; // let GameController.Start() run (StartRound bootstraps the round).

            _controller = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(_controller, "the loaded Game scene must contain a GameController.");

            _joystick = Object.FindFirstObjectByType<VirtualJoystick>();
            Assert.IsNotNull(_joystick, "the Game scene must contain the requirement VirtualJoystick GameController._joystick points at.");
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
            SetPrivateField(_joystick, "_isPressed", true);
            SetPrivateField(_joystick, "_currentDirection", knownDirection);

            Vector2 startPx = _controller.PlayerHerd.LeaderPosition;

            const int frames = 30; // 0.5s at the project's 60Hz fixed timestep.
            for (int i = 0; i < frames; i++)
                yield return new WaitForFixedUpdate();

            Assert.IsTrue(_controller.Input.ExternalActive,
                "GameController.FixedUpdate must copy VirtualJoystick.IsActive into InputOrchestrator.ExternalActive every frame.");
            Assert.AreEqual(knownDirection, _controller.Input.ExternalDirection,
                "GameController.FixedUpdate must copy VirtualJoystick.Direction into InputOrchestrator.ExternalDirection every frame.");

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
                "an unpressed VirtualJoystick must leave InputOrchestrator.ExternalActive false.");
            Assert.AreEqual(Vector2.zero, _controller.Input.ExternalDirection);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} should exist for this test seam.");
            field.SetValue(target, value);
        }
    }
}
