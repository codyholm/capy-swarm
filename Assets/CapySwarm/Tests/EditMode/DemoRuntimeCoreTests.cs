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
        private readonly List<string> _tempDirs = new List<string>();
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

            for (int i = 0; i < _tempDirs.Count; i++)
            {
                if (Directory.Exists(_tempDirs[i]))
                    Directory.Delete(_tempDirs[i], recursive: true);
            }
            _tempDirs.Clear();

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
        public void StartRound_DemoSkinOverride_ChangesHeroOnly()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 --demo_skin=frog_suit");
            var controller = FindInScene<GameController>();

            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            CharacterAnimationSet heroSet = GetPrivateField<CharacterAnimationSet>(
                controller.PlayerHerd,
                "_heroAnimationSet");
            CharacterAnimationSet followerSet = GetPrivateField<CharacterAnimationSet>(
                controller.PlayerHerd,
                "_followerAnimationSet");
            Assert.AreEqual(
                "Assets/CapySwarm/Content/Art/Characters/Player/Skins/FrogSuit/FrogSuitAnimationSet.asset",
                UnityEditor.AssetDatabase.GetAssetPath(heroSet));
            Assert.AreEqual(
                "Assets/CapySwarm/Content/Art/Characters/Player/Base/CapybaraAnimationSet.asset",
                UnityEditor.AssetDatabase.GetAssetPath(followerSet));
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
        public void RunStart_CaptureDirFlag_ReportsCaptureEnabled()
        {
            // DemoCaptureController is real (InitializeDemoCapture) and does the real flag computation.
            // A valid --demo_capture_dir with no --demo_no_screenshots must report
            // capture_enabled=true (it was previously hard-parked at false).
            string captureDir = Path.Combine(Path.GetTempPath(), $"capy-demo-capture-{Guid.NewGuid():N}");
            _tempDirs.Add(captureDir);
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => $"--demo --demo_seed=42 --demo_run_seconds=12 --demo_capture_dir={captureDir}");

            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");

            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            string runStartLine = FindLine(" event=run_start ");
            Assert.IsNotNull(runStartLine, "StartRound should emit a run_start log line.");
            StringAssert.Contains("capture_enabled=true", runStartLine,
                "a valid --demo_capture_dir with no --demo_no_screenshots must report capture_enabled=true.");
        }

        [Test]
        public void RunStart_CaptureDirFlagWithNoScreenshots_ReportsCaptureDisabled()
        {
            string captureDir = Path.Combine(Path.GetTempPath(), $"capy-demo-capture-{Guid.NewGuid():N}");
            _tempDirs.Add(captureDir);
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => $"--demo --demo_seed=42 --demo_run_seconds=12 --demo_capture_dir={captureDir} --demo_no_screenshots");

            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");

            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            string runStartLine = FindLine(" event=run_start ");
            Assert.IsNotNull(runStartLine, "StartRound should emit a run_start log line.");
            StringAssert.Contains("capture_enabled=false", runStartLine,
                "--demo_no_screenshots must disable capture_enabled even with a capture dir supplied.");
        }

        [Test]
        public void RunStart_NoCaptureDir_ReportsCaptureDisabled()
        {
            // Default gameplay_suite.sh flow: no --demo_capture_dir is ever supplied — capture_enabled
            // must stay false (this is the ONLY path the default gate exercises).
            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");

            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            string runStartLine = FindLine(" event=run_start ");
            Assert.IsNotNull(runStartLine, "StartRound should emit a run_start log line.");
            StringAssert.Contains("capture_enabled=false", runStartLine,
                "no --demo_capture_dir means capture_enabled must stay false.");
        }

        private string FindLine(string marker)
        {
            for (int i = 0; i < _lines.Count; i++)
            {
                if (_lines[i].Contains(marker))
                    return _lines[i];
            }
            return null;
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
            string path = Path.Combine(Path.GetTempPath(), $"capy-demo-runtime-report-{label}-{Guid.NewGuid():N}.json");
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

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, fieldName);
            return (T)field.GetValue(target);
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
