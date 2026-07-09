using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CapySwarm.Game;
using CapySwarm.Types;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Demo-path only — PlayMode counterpart of
    /// <see cref="DemoCaptureOnAbilityTests"/>: drives a real fixed-update loop (rather than reflection)
    /// so <c>--demo_capture_on_ability</c> fires through the actual per-frame <c>FixedUpdate</c> order,
    /// same as <see cref="AbilityVisualCaptureTests"/>/<see cref="DemoSpawnFlagsPlayModeTests"/>.
    ///
    /// This session's FAST gate runs PlayMode with <c>-nographics</c>, under which
    /// <c>SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null</c> — <see cref="DemoCaptureController"/>'s
    /// own graphics-device guard then skips the real <c>Camera.Render()</c>/PNG write before
    /// ever reaching it, by design (that guard is what keeps a headless gate run from segfaulting).
    /// So "a forced ability produces one extra PNG" is verified here via
    /// <see cref="GameController.DemoCapture"/>'s <c>CaptureIndex</c> — incremented in
    /// <c>DemoCaptureController.CaptureCurrent</c> BEFORE the graphics guard runs, so it is a real,
    /// graphics-independent proof that <c>CaptureNow</c> was invoked for the matching cast. A literal
    /// PNG on disk requires a real graphics device and is exercised instead by
    /// <c>capture_ability.sh</c>'s own shell-level acceptance run (via <c>gameplay_suite.sh</c>, which
    /// drops <c>-nographics</c> whenever a capture flag is active).
    /// </summary>
    [TestFixture]
    public sealed class DemoCaptureOnAbilityPlayModeTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private string _captureDir;

        [SetUp]
        public void SetUp()
        {
            _captureDir = Path.Combine(Path.GetTempPath(), $"capy-capture-on-ability-pm-{Guid.NewGuid():N}");
        }

        [TearDown]
        public void TearDown()
        {
            DemoMode.ArgsProvider = null;

            if (Directory.Exists(_captureDir))
                Directory.Delete(_captureDir, recursive: true);

            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            if (gameScene.IsValid())
                SceneManager.UnloadSceneAsync(gameScene);
        }

        [UnityTest]
        public IEnumerator ForcedAbilityCast_TriggersExactlyOneEventCapture()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => $"--demo --demo_seed=42 --demo_run_seconds=12 --demo_arena=mall --demo_mode=endless " +
                      $"--demo_capture_dir={_captureDir} " +
                      "--demo_force_ability=HerdRoar --demo_force_ability_tier=1 " +
                      "--demo_capture_on_ability=herdroar");

            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null; // let GameController.Start() run (StartRound bootstraps the round).

            var controller = UnityEngine.Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(controller, "the loaded Game scene must contain a GameController.");
            Assert.IsNotNull(controller.DemoCapture, "--demo_capture_dir must build a DemoCaptureController.");

            yield return new WaitForFixedUpdate(); // HerdRoar's cooldown was reset at bootstrap; casts this tick.

            Assert.AreEqual(1, controller.DemoCapture.CaptureIndex,
                "the forced HerdRoar cast must trigger exactly one event capture.");
            Assert.AreEqual(0, controller.DemoCapture.PeriodicCaptureCount,
                "the event capture must not consume the periodic capture budget.");
        }
    }
}
