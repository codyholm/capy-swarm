using System;
using System.IO;
using System.Reflection;
using System.Text.Json;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CapySwarm.Config;
using CapySwarm.Game;
using CapySwarm.Game.Orchestrators;
using CapySwarm.Types;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Drives the real GameController fixed-step order through a fatal obstacle collision. The
    /// terminal report must be written from that same step, and a later fixed step must not collect
    /// pickups or revise the fields captured by FinalScore.
    /// </summary>
    [TestFixture]
    public sealed class GameControllerTerminalStateTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private Scene _scene;
        private string _reportPath;

        [SetUp]
        public void SetUp()
        {
            _reportPath = Path.Combine(
                Path.GetTempPath(), $"capy-terminal-state-{Guid.NewGuid():N}.json");
            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            CapyTestLog.PrintAction = _ => { };
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);

            if (File.Exists(_reportPath))
                File.Delete(_reportPath);

            DemoMode.ArgsProvider = null;
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = null;
            DemoReport.Enable(null);
            DemoReport.ResetDelegates();
        }

        [Test]
        public void FatalObstacle_StopsFollowingFixedStepWork_AndFreezesTerminalReport()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => $"--demo --demo_seed=42 --demo_run_seconds=50 " +
                      $"--demo_report_path={_reportPath} --demo_arena=mall --demo_mode=endless " +
                      "--demo_allow_early_end");

            GameController controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");
            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            GameContext context = controller.Context;
            Vector2 contactPosition = new Vector2(
                context.State.ArenaConfig.Width * 0.5f,
                context.State.ArenaConfig.Height * 0.5f);
            controller.PlayerHerd.ResetToStartingSize();
            controller.PlayerHerd.SetLeaderPosition(contactPosition);
            context.Pickups.ReleaseAll();
            context.UsePhysicsObstacles = false;
            context.State.LivesRemaining = 1;
            context.State.ElapsedTime = GameConstants.ObstacleHitCooldown + 1f;
            context.State.LastObstacleHitTime = -GameConstants.ObstacleHitCooldown;
            context.State.ArenaConfig.ObstacleConfigs.Add(new ObstacleConfig
            {
                Id = "terminal-test-obstacle",
                Type = ObstacleType.Plant,
                X = contactPosition.x,
                Y = contactPosition.y,
                Radius = 1f,
            });

            InvokeFixedUpdate(controller);

            Assert.IsTrue(context.State.IsGameOver, "the fatal obstacle must end the live round.");
            Assert.AreEqual(0, context.State.LivesRemaining);
            Assert.IsTrue(context.State.FinalScore.HasValue);
            Assert.IsTrue(File.Exists(_reportPath), "the same fixed step must write the terminal report.");

            int terminalPlayerSize = controller.PlayerHerd.TotalSize;
            int terminalBotCount = context.BotManager.Count;
            int terminalScore = context.State.FinalScore.Value;

            Pickup food = SpawnController.SpawnPickup(
                context.Pickups,
                PickupType.Food,
                PickupSource.Ambient,
                contactPosition);
            Pickup energy = SpawnController.SpawnPickup(
                context.Pickups,
                PickupType.Energy,
                PickupSource.Ambient,
                contactPosition);
            Assert.IsNotNull(food);
            Assert.IsNotNull(energy);

            InvokeFixedUpdate(controller);

            Assert.IsTrue(context.Pickups.IsActive(food), "food must not be collected after game over.");
            Assert.IsTrue(context.Pickups.IsActive(energy), "energy must not be collected after game over.");
            Assert.AreEqual(terminalPlayerSize, controller.PlayerHerd.TotalSize);
            Assert.AreEqual(0, context.State.LivesRemaining);

            using (JsonDocument report = JsonDocument.Parse(File.ReadAllText(_reportPath)))
            {
                JsonElement root = report.RootElement;
                Assert.AreEqual("game_over", root.GetProperty("end_reason").GetString());
                Assert.AreEqual(terminalPlayerSize, root.GetProperty("final_player_size").GetInt32());
                Assert.AreEqual(terminalBotCount, root.GetProperty("final_bot_count").GetInt32());

                JsonElement summary = root.GetProperty("final_summary");
                Assert.AreEqual(terminalPlayerSize, summary.GetProperty("player_size").GetInt32());
                Assert.AreEqual(terminalPlayerSize, summary.GetProperty("max_herd_size").GetInt32());
                Assert.AreEqual(terminalBotCount, summary.GetProperty("bot_count").GetInt32());
                Assert.AreEqual(context.State.BotsDefeated, summary.GetProperty("bots_defeated").GetInt32());
                Assert.AreEqual(terminalScore, summary.GetProperty("score").GetInt32());
                Assert.AreEqual(0, summary.GetProperty("lives_remaining").GetInt32());
                Assert.AreEqual(0, summary.GetProperty("coin_pickups_collected").GetInt32());
                Assert.AreEqual(0, summary.GetProperty("coins_collected").GetInt32());
                Assert.AreEqual(context.State.ElapsedTime, summary.GetProperty("elapsed_seconds").GetSingle(), 0.0001f);
            }
        }

        private T FindInScene<T>() where T : Component
        {
            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            return null;
        }

        private static void InvokeFixedUpdate(GameController controller)
        {
            MethodInfo method = typeof(GameController).GetMethod(
                "FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "GameController.FixedUpdate should exist.");
            method.Invoke(controller, null);
        }
    }
}
