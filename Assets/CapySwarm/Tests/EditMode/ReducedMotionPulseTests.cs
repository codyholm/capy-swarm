namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Services;
    using CapySwarm.Types;
    using CapySwarm.UI;

    [TestFixture]
    public sealed class ReducedMotionPulseTests
    {
        private const string BotPrefabPath = "Assets/CapySwarm/Content/Prefabs/Herd/Bot.prefab";
        private const string FoodPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Food.prefab";
        private const string CoinPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Coin.prefab";
        private const float CenterX = 4860f;
        private const float CenterY = 4860f;

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _tempDir;
        private GameObject _globalStateGo;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_reduced_motion_pulse_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    UnityEngine.Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();

            if (_globalStateGo != null)
                UnityEngine.Object.DestroyImmediate(_globalStateGo);
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PlayerFoodTick_RequestsPulseOnlyWhenAnimationIsAllowed(bool reducedMotion)
        {
            SetReducedMotion(reducedMotion);
            GameContext ctx = BuildContext(out HerdView herd, out _);
            ctx.FoodEatenThisRound = GameConstants.FoodPerSegment - 1;
            int sizeBefore = herd.TotalSize;
            int requestsBefore = herd.PulseLeaderRequests;

            new CollisionsOrchestrator().ApplyPlayerFoodTick(ctx, herd.LeaderPosition);

            AssertPulseRequestDelta(herd, requestsBefore, reducedMotion);
            Assert.AreEqual(sizeBefore + GameConstants.FoodGrowthAmount, herd.TotalSize,
                "food growth must remain unchanged when decorative motion is disabled");
            Assert.AreEqual(0, ctx.FoodEatenThisRound,
                "food growth cadence must still reset after the threshold is reached");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PlayerCoinPickup_RequestsPulseOnlyWhenAnimationIsAllowed(bool reducedMotion)
        {
            SetReducedMotion(reducedMotion);
            GameContext ctx = BuildContext(out HerdView herd, out PickupPool pool);
            Pickup coin = pool.Acquire(PickupType.Coin, PickupSource.Ambient, herd.LeaderPosition);
            int requestsBefore = herd.PulseLeaderRequests;

            new CollisionsOrchestrator().CheckPlayerCollisions(ctx);

            AssertPulseRequestDelta(herd, requestsBefore, reducedMotion);
            Assert.AreEqual(1, ctx.State.CoinPickupsCollected,
                "coin pickup progress must remain unchanged when decorative motion is disabled");
            Assert.AreEqual(1, ctx.State.CoinsCollected,
                "coin round total must remain unchanged when decorative motion is disabled");
            Assert.IsFalse(IsActive(pool, coin),
                "the collected coin must still return to the pickup pool");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BotFoodPickup_RequestsPulseOnlyWhenAnimationIsAllowed(bool reducedMotion)
        {
            SetReducedMotion(reducedMotion);
            GameContext ctx = BuildContext(out _, out PickupPool pool);
            BotManager botManager = BuildBotManager();
            HerdView bot = SpawnBot(botManager, new Vector2(CenterX, CenterY), EnemyType.Hedgehog, size: 2);
            ctx.BotManager = botManager;
            Pickup food = pool.Acquire(PickupType.Food, PickupSource.Ambient, bot.LeaderPosition);
            int sizeBefore = bot.TotalSize;
            int requestsBefore = bot.PulseLeaderRequests;

            new CollisionsOrchestrator().CheckBotFoodCollisions(ctx);

            AssertPulseRequestDelta(bot, requestsBefore, reducedMotion);
            Assert.AreEqual(sizeBefore + GameConstants.FoodGrowthAmount, bot.TotalSize,
                "bot growth must remain unchanged when decorative motion is disabled");
            Assert.IsFalse(IsActive(pool, food),
                "the consumed food must still return to the pickup pool");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BattleWinExchange_RequestsPulseOnlyWhenAnimationIsAllowed(bool reducedMotion)
        {
            SetReducedMotion(reducedMotion);
            var (ctx, player, bot) = SetupBattle(playerSize: 4, botSize: 3);
            int requestsBefore = player.PulseLeaderRequests;

            new CollisionsOrchestrator().CheckBotBattles(ctx, player.LeaderPosition);

            AssertPulseRequestDelta(player, requestsBefore, reducedMotion);
            Assert.AreEqual(5, player.TotalSize,
                "the player must still gain the exchanged segment when decorative motion is disabled");
            Assert.AreEqual(2, bot.TotalSize,
                "the bot must still lose the exchanged segment when decorative motion is disabled");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FullDefeat_RequestsWinAndDefeatPulsesOnlyWhenAnimationIsAllowed(bool reducedMotion)
        {
            SetReducedMotion(reducedMotion);
            var (ctx, player, bot) = SetupBattle(playerSize: 3, botSize: 2);
            int requestsBefore = player.PulseLeaderRequests;
            int coinsBefore = ctx.Pickups.ActiveCount(PickupType.Coin);

            new CollisionsOrchestrator().CheckBotBattles(ctx, player.LeaderPosition);

            int expectedRequests = reducedMotion ? 0 : 2;
            Assert.AreEqual(requestsBefore + expectedRequests, player.PulseLeaderRequests,
                "a defeating exchange requests both its regular win pulse and full-defeat pulse only when animation is allowed");
            Assert.AreEqual(4, player.TotalSize,
                "the player must still grow from the defeating exchange when decorative motion is disabled");
            Assert.AreEqual(1, bot.TotalSize,
                "the bot must still reach the defeated size when decorative motion is disabled");
            Assert.AreEqual(1, ctx.State.BotsDefeated,
                "the defeated-bot total must remain unchanged when decorative motion is disabled");
            Assert.IsFalse(bot.Visible,
                "the defeated bot must still be hidden pending respawn");
            Assert.AreEqual(1, ctx.PendingBotRespawns.Count,
                "the defeated bot must still receive a respawn schedule");
            Assert.AreEqual(coinsBefore + BattleHelper.GetDefeatCoins(2), ctx.Pickups.ActiveCount(PickupType.Coin),
                "the full defeat must still spawn its reward coins");
        }

        private void SetReducedMotion(bool enabled)
        {
            _globalStateGo = new GameObject("GlobalStateHost");
            var globalState = _globalStateGo.AddComponent<GlobalState>();
            globalState.State.ReducedMotionMode = enabled;

            Assert.AreEqual(!enabled, AnimationSettings.ShouldAnimate,
                "the test must exercise AnimationSettings through the GlobalState accessibility setting");
        }

        private (GameContext ctx, HerdView player, HerdView bot) SetupBattle(int playerSize, int botSize)
        {
            GameContext ctx = BuildContext(out HerdView player, out PickupPool pool);
            player.SetLeaderPosition(new Vector2(CenterX, CenterY));
            while (player.TotalSize < playerSize)
                player.Grow(1);

            BotManager botManager = BuildBotManager();
            HerdView bot = SpawnBot(botManager, player.LeaderPosition, EnemyType.Hedgehog, botSize);
            bot.TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds);
            ctx.BotManager = botManager;
            ctx.Pickups = pool;
            ctx.State.ElapsedTime = 1f;
            ctx.State.MaxHerdSize = player.TotalSize;
            return (ctx, player, bot);
        }

        private GameContext BuildContext(out HerdView herd, out PickupPool pool)
        {
            herd = BuildPlayerHerd(new Vector2(CenterX, CenterY));
            pool = BuildPool();
            return new GameContext
            {
                PlayerHerd = herd,
                Pickups = pool,
                UsePhysicsObstacles = false,
                BoundsUnits = ArenaDefinition.DefaultWorldBoundsUnits,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    ElapsedTime = 0f,
                    LivesRemaining = 3,
                    MaxHerdSize = herd.TotalSize,
                    ArenaConfig = new ArenaConfig
                    {
                        Id = ArenaId.Mall,
                        Width = 9720f,
                        Height = 9720f,
                        ObstacleConfigs = new List<ObstacleConfig>(),
                    },
                },
            };
        }

        private HerdView BuildPlayerHerd(Vector2 positionPx)
        {
            var go = new GameObject("PlayerHerd");
            _spawned.Add(go);
            var herd = go.AddComponent<HerdView>();
            herd.SetDirection(new Vector2(1f, 0f));
            herd.State.SetFootprints(64f, 64f);
            herd.SetLeaderPosition(positionPx);
            return herd;
        }

        private BotManager BuildBotManager()
        {
            var botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            Assert.IsNotNull(botPrefab, $"missing {BotPrefabPath}");
            var container = new GameObject("Bots");
            _spawned.Add(container);
            var botManager = new BotManager(botPrefab, container.transform, (_, _, _, _) => null);
            botManager.SetBoundsUnits(ArenaDefinition.DefaultWorldBoundsUnits);
            return botManager;
        }

        private HerdView SpawnBot(BotManager botManager, Vector2 positionPx, EnemyType enemyType, int size)
        {
            botManager.SpawnBotAt(positionPx, speedMultiplier: 1f, arenaBotSpeedMultiplier: 1f, enemyType);
            HerdView bot = botManager.Bots[botManager.Count - 1];
            Assert.IsNotNull(bot, "SpawnBotAt must add a bot to the manager");
            while (bot.TotalSize > size && bot.FollowerCount > 0)
                bot.Shrink(1);
            while (bot.TotalSize < size)
                bot.Grow(1);
            return bot;
        }

        private PickupPool BuildPool()
        {
            var go = new GameObject("Pickups");
            _spawned.Add(go);
            var pool = go.AddComponent<PickupPool>();
            Pickup food = AssetDatabase.LoadAssetAtPath<Pickup>(FoodPrefabPath);
            Pickup coin = AssetDatabase.LoadAssetAtPath<Pickup>(CoinPrefabPath);
            Assert.IsNotNull(food, $"missing {FoodPrefabPath}");
            Assert.IsNotNull(coin, $"missing {CoinPrefabPath}");
            pool.Configure(food, coin, null, null);
            return pool;
        }

        private static void AssertPulseRequestDelta(HerdView herd, int requestsBefore, bool reducedMotion)
        {
            Assert.AreEqual(requestsBefore + (reducedMotion ? 0 : 1), herd.PulseLeaderRequests,
                "reduced motion must suppress only the leader pulse request");
        }

        private static bool IsActive(PickupPool pool, Pickup pickup)
        {
            var active = pool.Active;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i] == pickup)
                    return true;
            }
            return false;
        }
    }
}
