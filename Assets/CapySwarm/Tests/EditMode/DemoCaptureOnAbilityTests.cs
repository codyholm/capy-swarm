namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using NUnit.Framework;
    using UnityEditor.SceneManagement;
    using UnityEngine.SceneManagement;
    using CapySwarm.Game;
    using CapySwarm.Types;

    /// <summary>
    /// Demo-path only — wires
    /// <c>--demo_capture_on_ability</c> (<see cref="DemoMode.GetCaptureOnAbilityRaw"/>) to
    /// <see cref="DemoCaptureController.CaptureNow"/>. Driven the same
    /// way <see cref="DemoAbilityAutomationTests"/> drives its sibling demo flags: load the real Game
    /// scene once (additive, EditMode), call <c>StartRound</c> directly, invoke the private
    /// <c>FixedUpdate</c> via reflection.
    ///
    /// Asserts via <see cref="GameController.DemoCapture"/>'s <c>CaptureIndex</c>/
    /// <c>PeriodicCaptureCount</c> (the same graphics-device-free observable
    /// <see cref="DemoCaptureControllerTests"/> already uses), not a literal PNG on disk —
    /// <c>DemoCaptureController.CaptureFrame</c>'s <c>SystemInfo.graphicsDeviceType</c> guard
    /// skips real rendering under this session's batchmode <c>-nographics</c>, so <c>CaptureIndex</c>
    /// incrementing (which happens in the caller, before that guard) is what proves
    /// <c>CaptureNow</c> was actually invoked, independent of whether a real graphics device exists.
    /// </summary>
    [TestFixture]
    public sealed class DemoCaptureOnAbilityTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private Scene _scene;
        private string _captureDir;

        [SetUp]
        public void SetUp()
        {
            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            CapyTestLog.PrintAction = _ => { };

            _captureDir = Path.Combine(Path.GetTempPath(), $"capy-capture-on-ability-{Guid.NewGuid():N}");
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);

            if (Directory.Exists(_captureDir))
                Directory.Delete(_captureDir, recursive: true);

            DemoMode.ArgsProvider = null;
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = null;
            DemoReport.Enable(null);
        }

        [Test]
        public void MatchingForcedAbility_CaseInsensitive_TriggersCaptureNow_WithoutConsumingPeriodicBudget()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => $"--demo --demo_seed=42 --demo_run_seconds=12 --demo_arena=mall --demo_mode=endless " +
                      $"--demo_capture_dir={_captureDir} " +
                      "--demo_force_ability=HerdRoar --demo_force_ability_tier=1 " +
                      "--demo_capture_on_ability=herdroar"); // lowercase: proves the case-insensitive match

            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");
            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            Assert.IsNotNull(controller.DemoCapture, "--demo_capture_dir must build a DemoCaptureController.");
            Assert.AreEqual(0, controller.DemoCapture.CaptureIndex, "no capture should have fired before the ability casts.");

            InvokeFixedUpdate(controller); // ApplyForcedAbility already reset HerdRoar's cooldown at bootstrap; casts this tick.

            Assert.AreEqual(1, controller.DemoCapture.CaptureIndex,
                "the matching ability cast must trigger exactly one CaptureNow.");
            Assert.AreEqual(0, controller.DemoCapture.PeriodicCaptureCount,
                "event-triggered capture must NOT consume the periodic --demo_capture_every/--demo_capture_count budget.");
        }

        [Test]
        public void NonMatchingForcedAbility_DoesNotTriggerCapture()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => $"--demo --demo_seed=42 --demo_run_seconds=12 --demo_arena=mall --demo_mode=endless " +
                      $"--demo_capture_dir={_captureDir} " +
                      "--demo_force_ability=HerdRoar --demo_force_ability_tier=1 " +
                      "--demo_capture_on_ability=SnackToss"); // a DIFFERENT ability than the one forced

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            InvokeFixedUpdate(controller);

            Assert.AreEqual(0, controller.DemoCapture.CaptureIndex,
                "casting an ability other than --demo_capture_on_ability must not trigger a capture.");
        }

        [Test]
        public void NoDemoCaptureDir_LeavesDemoCaptureNull_AndCastHandlerIsANoOp()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 --demo_arena=mall --demo_mode=endless " +
                      "--demo_force_ability=HerdRoar --demo_force_ability_tier=1 " +
                      "--demo_capture_on_ability=herdroar"); // no --demo_capture_dir at all

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);
            Assert.IsNull(controller.DemoCapture, "without --demo_capture_dir, no DemoCaptureController should exist.");

            Assert.DoesNotThrow(() => InvokeFixedUpdate(controller),
                "the ability-cast capture handler must be a safe no-op when DemoCapture is null.");
        }

        // ==================== helpers ====================

        private static void InvokeFixedUpdate(GameController controller)
        {
            var method = typeof(GameController).GetMethod("FixedUpdate",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(method, "GameController.FixedUpdate should exist.");
            method.Invoke(controller, null);
        }

        private T FindInScene<T>() where T : UnityEngine.Component
        {
            foreach (var root in _scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            return null;
        }
    }
}
