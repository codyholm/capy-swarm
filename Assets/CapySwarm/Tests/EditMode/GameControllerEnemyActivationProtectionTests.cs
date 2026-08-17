namespace CapySwarm.Tests
{
    using System.Reflection;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;
    using NUnit.Framework;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    [TestFixture]
    public sealed class GameControllerEnemyActivationProtectionTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private Scene _scene;
        private GameController _controller;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            DemoMode.ArgsProvider = null;
            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            CapyTestLog.PrintAction = _ => { };

            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _controller = FindInScene<GameController>();
            Assert.IsNotNull(_controller, "scene root 'Game' must carry a GameController");
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);

            DemoMode.ArgsProvider = null;
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = null;
            DemoReport.Enable(null);

            if (GlobalState.Instance != null)
                Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
        }

        [Test]
        public void FixedUpdate_TicksProtectionAfterElapsedTimeBeforeConsumers()
        {
            _controller.StartRound(ArenaId.Mall, GameMode.Endless);
            GameContext ctx = _controller.Context;
            HerdView bot = ctx.BotManager.Bots[0];
            bot.Visible = false;
            ctx.State.ElapsedTime = 0f;
            ctx.PendingBotRespawns.Add((bot, Time.fixedDeltaTime));

            InvokeFixedUpdate(_controller);

            Assert.AreEqual(Time.fixedDeltaTime, ctx.State.ElapsedTime, 0.0001f,
                "elapsed time must advance before the due-respawn consumer reads it");
            Assert.AreEqual(0, ctx.PendingBotRespawns.Count);
            Assert.IsTrue(bot.Visible);
            Assert.IsTrue(bot.IsSpawnProtected);

            bot.TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds - (Time.fixedDeltaTime * 0.5f));
            Assert.IsTrue(bot.IsSpawnProtected,
                "the pre-consumer tick must not consume time from a protection window created by respawn later in the same step");
            bot.TickSpawnProtection(Time.fixedDeltaTime * 0.5f);
            Assert.IsFalse(bot.IsSpawnProtected);
        }

        [Test]
        public void StartRound_InitialBotsUseSpawnBotAtActivationFunnel()
        {
            _controller.StartRound(ArenaId.Mall, GameMode.Endless);

            Assert.AreEqual(GameConstants.EndlessInitialBotCount, _controller.Context.BotManager.Count);
            AssertProtectedRange(_controller.Context.BotManager, 0);
        }

        [Test]
        public void StartRound_ArcadeUsesLegacyArenaFoodAndBotSpeedMultipliers()
        {
            _controller.StartRound(ArenaId.Mall, GameMode.Arcade);
            GameContext ctx = _controller.Context;

            Assert.AreEqual(1f, ctx.ArenaBotSpeedMultiplier, 0.0001f);
            Assert.AreEqual(
                SpawnController.GetFoodSpawnIntervalSeconds(GameConstants.FoodSpawnRatePerSecond, 1f),
                ctx.GetPickupStreamDefinition(PickupStreamId.Food).CadenceSeconds,
                0.0001f);
        }

        [Test]
        public void StartRound_EndlessUsesCandidateArenaFoodAndBotSpeedMultipliers()
        {
            _controller.StartRound(ArenaId.Mall, GameMode.Endless);
            GameContext ctx = _controller.Context;

            Assert.AreEqual(0.95f, ctx.ArenaBotSpeedMultiplier, 0.0001f);
            Assert.AreEqual(
                SpawnController.GetFoodSpawnIntervalSeconds(GameConstants.FoodSpawnRatePerSecond, 1.10f),
                ctx.GetPickupStreamDefinition(PickupStreamId.Food).CadenceSeconds,
                0.0001f);
        }

        [Test]
        public void StartRound_DemoFlagAndForcedTargetsUseSpawnBotAtActivationFunnel()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 " +
                      "--demo_spawn_enemy=lion --demo_spawn_enemy_count=2 " +
                      "--demo_force_ability=SnackToss --demo_force_ability_tier=1");

            _controller.StartRound(ArenaId.Mall, GameMode.Endless);

            int expectedMinimum = GameConstants.EndlessInitialBotCount + 2 + 4;
            Assert.GreaterOrEqual(_controller.Context.BotManager.Count, expectedMinimum,
                "the demo flag and forced-ability automation must both add their requested target herds");
            AssertProtectedRange(_controller.Context.BotManager, 0);
        }

        [Test]
        public void FixedUpdate_LaterDifficultySpawnUsesSpawnBotAtActivationFunnel()
        {
            _controller.StartRound(ArenaId.Mall, GameMode.Endless);
            GameContext ctx = _controller.Context;
            ctx.BotManager.TickSpawnProtections(GameConstants.EnemyActivationProtectionSeconds);
            int previousCount = ctx.BotManager.Count;
            float spawnInterval = ctx.State.ArenaConfig?.Tuning?.EndlessBotSpawnIntervalOverride
                ?? GameConstants.EndlessBotSpawnInterval;
            ctx.State.ElapsedTime = spawnInterval;

            InvokeFixedUpdate(_controller);

            Assert.AreEqual(previousCount + 1, ctx.BotManager.Count);
            AssertProtectedRange(ctx.BotManager, previousCount);
        }

        [Test]
        public void DemoLabSpawnRoutes_UseSpawnBotAtActivationFunnel()
        {
            _controller.StartRound(ArenaId.Mall, GameMode.Endless);
            BotManager manager = _controller.Context.BotManager;
            manager.TickSpawnProtections(GameConstants.EnemyActivationProtectionSeconds);

            int previousCount = manager.Count;
            Assert.IsTrue(_controller.RequestDemoSpawnEnemy(EnemyType.Hedgehog, 2));
            AssertProtectedRange(manager, previousCount);
            manager.TickSpawnProtections(GameConstants.EnemyActivationProtectionSeconds);

            previousCount = manager.Count;
            Assert.IsTrue(_controller.RequestDemoSpawnAllEnemies());
            AssertProtectedRange(manager, previousCount);
            manager.TickSpawnProtections(GameConstants.EnemyActivationProtectionSeconds);

            previousCount = manager.Count;
            Assert.IsTrue(_controller.RequestDemoSpawnCombatTargets());
            AssertProtectedRange(manager, previousCount);
        }

        private static void AssertProtectedRange(BotManager manager, int startIndex)
        {
            Assert.Greater(manager.Count, startIndex, "the route must append at least one bot");
            for (int i = startIndex; i < manager.Count; i++)
            {
                Assert.IsTrue(manager.Bots[i].Visible, $"bot {i} must be visible on activation");
                Assert.IsTrue(manager.Bots[i].IsSpawnProtected,
                    $"bot {i} must receive protection through the SpawnBotAt activation funnel");
            }
        }

        private static void InvokeFixedUpdate(GameController controller)
        {
            MethodInfo method = typeof(GameController).GetMethod(
                "FixedUpdate",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            method.Invoke(controller, null);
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
    }
}
