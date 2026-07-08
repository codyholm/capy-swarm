namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;

    /// <summary>
    /// (not just <see cref="BattleHelper"/> in isolation). Mirrors the <see cref="BattleHelperTests"/>
    /// branches — player-bigger / equal / bot-bigger battle application, defeat → coins + respawn
    /// scheduling, shield grant + <c>TryAbsorbIncomingHit</c>, and obstacle bump → knockback — driving
    /// the orchestrator headless via a <see cref="GameContext"/> (the pattern the existing 2
    /// frame-order tests establish). Battle contact is arranged by placing the player + bot heroes at
    /// the same world point (distance 0 &lt; contactRadius), so <c>CheckBotBattles</c> resolves exactly
    /// one battle per call.
    /// </summary>
    [TestFixture]
    public sealed class CollisionsOrchestratorBattleTests
    {
        private const string BotPrefabPath = "Assets/CapySwarm/Content/Prefabs/Herd/Bot.prefab";
        private const string FoodPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Food.prefab";
        private const string CoinPrefabPath = "Assets/CapySwarm/Content/Prefabs/Pickups/Coin.prefab";
        private const float CenterX = 4860f;
        private const float CenterY = 4860f;

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();
        }

        // ============================== battle branches ==============================

        [Test]
        public void Battle_PlayerBigger_PlayerGrowsBotShrinks()
        {
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 4, botSize: 3, botType: EnemyType.Hedgehog);
            new CollisionsOrchestrator().CheckBotBattles(ctx, playerHerd.LeaderPosition);

            Assert.AreEqual(5, playerHerd.TotalSize, "player-bigger: player steals 1 (4 -> 5)");
            Assert.AreEqual(2, bot.TotalSize, "player-bigger: bot loses 1 (3 -> 2, not defeated)");
        }

        [Test]
        public void Battle_EqualSize_BothLoseOne()
        {
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 4, botSize: 4, botType: EnemyType.Hedgehog);
            new CollisionsOrchestrator().CheckBotBattles(ctx, playerHerd.LeaderPosition);

            Assert.AreEqual(3, playerHerd.TotalSize, "equal: player loses 1 (4 -> 3)");
            Assert.AreEqual(3, bot.TotalSize, "equal: bot loses 1 (4 -> 3)");
        }

        [Test]
        public void Battle_BotBigger_PlayerTakesHerdSizeScaledDamage_BotGrows()
        {
            // playerSize 8 (<=10) -> flat 5 damage; player 8 -> shrink min(5, followerCount 7) = 5 -> size 3 (>1, no life-loss).
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 8, botSize: 15, botType: EnemyType.Hedgehog);
            new CollisionsOrchestrator().CheckBotBattles(ctx, playerHerd.LeaderPosition);

            Assert.AreEqual(3, playerHerd.TotalSize,
                "bot-bigger: player takes CalculatePlayerBattleDamageByHerdSize(8)=5 damage (8 -> 3)");
            Assert.AreEqual(16, bot.TotalSize, "bot-bigger: bot gains 1 (15 -> 16)");
        }

        [Test]
        public void Battle_Defeat_SpawnsCoinsAndSchedulesRespawn()
        {
            // player 3 > bot 2 -> player +1, bot -1 -> bot 1 (defeated). GetDefeatCoins(2) = 2 coins.
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 3, botSize: 2, botType: EnemyType.Hedgehog);
            int coinsBefore = ctx.Pickups.ActiveCount(PickupType.Coin);

            new CollisionsOrchestrator().CheckBotBattles(ctx, playerHerd.LeaderPosition);

            Assert.AreEqual(4, playerHerd.TotalSize, "defeat: player still grows on the defeating hit (3 -> 4)");
            Assert.AreEqual(1, bot.TotalSize, "defeat: bot reaches size 1 (defeated)");
            Assert.IsFalse(bot.Visible, "defeated bot is hidden (Visible=false) pending respawn");
            Assert.AreEqual(1, ctx.PendingBotRespawns.Count, "defeated bot is scheduled for respawn");
            Assert.AreSame(bot, ctx.PendingBotRespawns[0].view, "the scheduled bot is the defeated one");
            Assert.AreEqual(coinsBefore + BattleHelper.GetDefeatCoins(2), ctx.Pickups.ActiveCount(PickupType.Coin),
                "defeat spawns BattleHelper.GetDefeatCoins(botSizeBefore) coins (1 for botSize 2)");
        }

        [Test]
        public void Battle_WithActiveShield_AbsorbsHit_NoShrink()
        {
            // bot-bigger (player -5) but player has an active shield -> TryAbsorbIncomingHit absorbs, no shrink.
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 8, botSize: 15, botType: EnemyType.Hedgehog, hasShield: true);
            new CollisionsOrchestrator().CheckBotBattles(ctx, playerHerd.LeaderPosition);

            Assert.AreEqual(8, playerHerd.TotalSize, "shield absorbs the battle hit: player does NOT shrink");
            Assert.AreEqual(16, bot.TotalSize, "the bot still grows (+1) even when the player's hit is absorbed");
            Assert.IsFalse(ctx.State.HasActiveShield, "the shield is consumed on absorb");
        }

        // ============================== obstacle bump → knockback ==============================

        [Test]
        public void ObstacleBump_ApplyKnockback_MovesPlayerAway()
        {
            // 4 followers (size 5): the obstacle penalty (3) shrinks to size 2 (>1), avoiding the
            // Endless life-loss safe-respawn path that would reposition the player and mask the knockback.
            var playerHerd = BuildPlayerHerd(4, new Vector2(CenterX, CenterY));
            var pool = BuildPool();
            var ctx = BuildContext(playerHerd, botManager: null, pool, elapsed: 1f, hasShield: false);
            var collisions = new CollisionsOrchestrator();

            // Obstacle collider at world origin -> UnitsToPx -> arena center (4860,4860) == player position.
            var obstacle = CreateObstacleColliderAt(Vector3.zero);
            Vector2 before = playerHerd.LeaderPosition;

            collisions.OnPlayerObstacleBumped(ctx, obstacle);

            Assert.AreNotEqual(before, playerHerd.LeaderPosition,
                "obstacle bump applies knockback (player moves away from the obstacle)");
            Assert.AreEqual(GameConstants.ObstacleCollisionBounce,
                Vector2.Distance(before, playerHerd.LeaderPosition), 0.5f,
                "knockback displaces the player by ObstacleCollisionBounce px (direction-agnostic: the " +
                "fallback uses -TargetDirection or (0,+1) depending on the player's last input)");
        }

        // ============================== harness ==============================

        private (GameContext ctx, HerdView player, HerdView bot) SetupBattle(
            int playerSize, int botSize, EnemyType botType, bool hasShield = false)
        {
            var playerHerd = BuildPlayerHerd(playerSize - 1, new Vector2(CenterX, CenterY));
            var botManager = BuildBotManager();
            var bot = SpawnBot(botManager, new Vector2(CenterX, CenterY), botType, botSize);
            var pool = BuildPool();
            var ctx = BuildContext(playerHerd, botManager, pool, elapsed: 1f, hasShield: hasShield);
            return (ctx, playerHerd, bot);
        }

        private GameContext BuildContext(HerdView playerHerd, BotManager botManager, PickupPool pool, float elapsed, bool hasShield)
        {
            var ctx = new GameContext
            {
                PlayerHerd = playerHerd,
                BotManager = botManager,
                Pickups = pool,
                UsePhysicsObstacles = true,
                BoundsUnits = ArenaDefinition.DefaultWorldBoundsUnits,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    ElapsedTime = elapsed,            // >= 1.0 so the first battle clears BotBattleCooldown
                    LivesRemaining = 3,
                    MaxHerdSize = playerHerd?.TotalSize ?? 1,
                    HasActiveShield = hasShield,
                    ArenaConfig = new ArenaConfig
                    {
                        Id = ArenaId.Mall,
                        Width = 9720f,
                        Height = 9720f,
                        ObstacleConfigs = new List<ObstacleConfig>(),
                    },
                },
            };
            return ctx;
        }

        private HerdView BuildPlayerHerd(int followerCount, Vector2 positionPx)
        {
            var go = new GameObject("PlayerHerd");
            _spawned.Add(go);
            var view = go.AddComponent<HerdView>();
            view.SetDirection(new Vector2(1f, 0f)); // forces EnsureInitialized
            view.State.SetFootprints(64f, 64f);
            view.SetLeaderPosition(positionPx);
            if (followerCount > 0)
                view.Grow(followerCount);
            return view;
        }

        private BotManager BuildBotManager()
        {
            var botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            Assert.IsNotNull(botPrefab, $"Bot prefab not found at {BotPrefabPath}.");
            var containerGo = new GameObject("Bots");
            _spawned.Add(containerGo);
            var bm = new BotManager(botPrefab, containerGo.transform, (_, _, _, _) => null);
            bm.SetBoundsUnits(ArenaDefinition.DefaultWorldBoundsUnits);
            return bm;
        }

        private HerdView SpawnBot(BotManager botManager, Vector2 positionPx, EnemyType enemyType, int size)
        {
            botManager.SpawnBotAt(positionPx, speedMultiplier: 1f, arenaBotSpeedMultiplier: 1f, enemyType);
            var bot = botManager.Bots[botManager.Count - 1];
            Assert.IsNotNull(bot, "SpawnBotAt must add a bot to the manager.");
            // SpawnBotAt rolled a random starting size; adjust to the exact target (like RespawnBot).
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
            var food = AssetDatabase.LoadAssetAtPath<Pickup>(FoodPrefabPath);
            var coin = AssetDatabase.LoadAssetAtPath<Pickup>(CoinPrefabPath);
            Assert.IsNotNull(food, $"missing {FoodPrefabPath}");
            Assert.IsNotNull(coin, $"missing {CoinPrefabPath}");
            pool.Configure(food, coin, null, null);
            return pool;
        }

        private Collider2D CreateObstacleColliderAt(Vector3 worldPos)
        {
            var go = new GameObject("Obstacle");
            _spawned.Add(go);
            go.transform.position = worldPos;
            return go.AddComponent<CircleCollider2D>();
        }
    }
}
