namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using CapySwarm.Game;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class DemoRuntimeCoreTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private readonly List<string> _lines = new List<string>();
        private readonly List<string> _tempFiles = new List<string>();
        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
            _lines.Clear();
            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            CapyTestLog.PrintAction = line => _lines.Add(line);
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => "--demo --demo_seed=42 --demo_run_seconds=12");

            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);

            for (int i = 0; i < _tempFiles.Count; i++)
            {
                if (File.Exists(_tempFiles[i]))
                    File.Delete(_tempFiles[i]);
            }
            _tempFiles.Clear();

            DemoMode.ArgsProvider = null;
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = null;
            DemoReport.Enable(null);
        }

        [Test]
        public void StartRound_DemoSeed_ProducesIdenticalInitialBotAndFoodPositions()
        {
            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");

            DemoRoundSpawnSnapshot first = StartRoundAndCaptureFirstSpawns(controller);
            DemoRng.Reset();
            DemoRoundSpawnSnapshot second = StartRoundAndCaptureFirstSpawns(controller);

            Assert.AreEqual(first.BotPosition.x, second.BotPosition.x, 1e-4f);
            Assert.AreEqual(first.BotPosition.y, second.BotPosition.y, 1e-4f);
            Assert.AreEqual(first.FoodPosition.x, second.FoodPosition.x, 1e-4f);
            Assert.AreEqual(first.FoodPosition.y, second.FoodPosition.y, 1e-4f);
        }

        [Test]
        public void FixedUpdate_WhenDemoGameOverBeforeDemoTick_EndsRunOnceAndWritesReport()
        {
            string reportPath = TempReportPath("gameover");
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => $"--demo --demo_seed=42 --demo_run_seconds=12 --demo_report_path={reportPath}");

            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");

            controller.StartRound(ArenaId.Mall, GameMode.Endless);
            controller.Context.State.IsGameOver = true;

            InvokeFixedUpdate(controller);
            InvokeFixedUpdate(controller);

            Assert.IsTrue(controller.Context.DemoRunEnded, "early game-over should end the demo run.");
            Assert.IsTrue(File.Exists(reportPath), "early game-over should write the demo report.");
            Assert.AreEqual(1, CountLines(" event=summary "));
            Assert.AreEqual(1, CountLines(" event=report "));
        }

        [Test]
        public void RunStart_CaptureDirFlag_StillReportsCaptureDisabled_UntilM4()
        {
            string captureDir = Path.Combine(Path.GetTempPath(), $"capy-demo-report-capture-{Guid.NewGuid():N}");
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => $"--demo --demo_seed=42 --demo_run_seconds=12 --demo_capture_dir={captureDir}");

            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");

            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            string runStartLine = null;
            for (int i = 0; i < _lines.Count; i++)
            {
                if (_lines[i].Contains(" event=run_start "))
                {
                    runStartLine = _lines[i];
                    break;
                }
            }

            Assert.IsNotNull(runStartLine, "StartRound should emit a run_start log line.");
            StringAssert.Contains("capture_enabled=false", runStartLine,
                "DemoCaptureController is not wired in Unity yet (earlier); run_start must never promise " +
                "screenshots that cannot happen, even when --demo_capture_dir is supplied.");
        }

        private static DemoRoundSpawnSnapshot StartRoundAndCaptureFirstSpawns(GameController controller)
        {
            controller.StartRound(ArenaId.Mall, GameMode.Endless);
            var ctx = controller.Context;

            Assert.IsNotNull(ctx?.BotManager, "StartRound should create a BotManager.");
            Assert.Greater(ctx.BotManager.Count, 0, "Mall endless should spawn initial bots.");
            Assert.IsNotNull(ctx.Pickups, "StartRound should wire the pickup pool.");

            Vector2? firstFood = null;
            var active = ctx.Pickups.Active;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i] != null && active[i].Type == PickupType.Food)
                {
                    firstFood = active[i].PositionPx;
                    break;
                }
            }

            Assert.IsTrue(firstFood.HasValue, "StartRound should spawn initial food.");
            return new DemoRoundSpawnSnapshot(ctx.BotManager.Bots[0].LeaderPosition, firstFood.Value);
        }

        private string TempReportPath(string label)
        {
            string path = Path.Combine(Path.GetTempPath(), $"capy-demo-report-{label}-{Guid.NewGuid():N}.json");
            _tempFiles.Add(path);
            return path;
        }

        private int CountLines(string marker)
        {
            int count = 0;
            for (int i = 0; i < _lines.Count; i++)
            {
                if (_lines[i].Contains(marker))
                    count++;
            }
            return count;
        }

        private static void InvokeFixedUpdate(GameController controller)
        {
            var method = typeof(GameController).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "GameController.FixedUpdate should exist.");
            method.Invoke(controller, null);
        }

        private T FindInScene<T>() where T : Component
        {
            foreach (var root in _scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            return null;
        }

        private readonly struct DemoRoundSpawnSnapshot
        {
            public Vector2 BotPosition { get; }
            public Vector2 FoodPosition { get; }

            public DemoRoundSpawnSnapshot(Vector2 botPosition, Vector2 foodPosition)
            {
                BotPosition = botPosition;
                FoodPosition = foodPosition;
            }
        }
    }
}
