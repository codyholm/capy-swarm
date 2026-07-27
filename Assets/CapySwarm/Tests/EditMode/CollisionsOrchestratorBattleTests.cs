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
    /// <see cref="CollisionsOrchestrator"/> end-to-end through the ORCHESTRATOR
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
            DemoRng.Reset();
            DemoRng.ResetDelegates();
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
            // player 3 > bot 2 -> player +1, bot -1 -> bot 1 (defeated).
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 3, botSize: 2, botType: EnemyType.Hedgehog);
            for (int i = 0; i < GameConstants.AmbientCoinMaxCount; i++)
            {
                SpawnController.SpawnPickup(
                    ctx.Pickups,
                    PickupType.Coin,
                    PickupSource.Ambient,
                    new Vector2(100f, 100f));
            }
            int ambientBefore = ctx.ActiveCount(PickupType.Coin, PickupSource.Ambient);
            int rewardsBefore = ctx.ActiveCount(PickupType.Coin, PickupSource.BattleReward);

            new CollisionsOrchestrator().CheckBotBattles(ctx, playerHerd.LeaderPosition);

            Assert.AreEqual(4, playerHerd.TotalSize, "defeat: player still grows on the defeating hit (3 -> 4)");
            Assert.AreEqual(1, bot.TotalSize, "defeat: bot reaches size 1 (defeated)");
            Assert.IsFalse(bot.Visible, "defeated bot is hidden (Visible=false) pending respawn");
            Assert.AreEqual(1, ctx.PendingBotRespawns.Count, "defeated bot is scheduled for respawn");
            Assert.AreSame(bot, ctx.PendingBotRespawns[0].view, "the scheduled bot is the defeated one");
            Assert.AreEqual(ambientBefore, ctx.ActiveCount(PickupType.Coin, PickupSource.Ambient),
                "a full ambient supply must not suppress earned rewards");
            Assert.AreEqual(
                rewardsBefore + BattleHelper.GetDefeatCoins(2),
                ctx.ActiveCount(PickupType.Coin, PickupSource.BattleReward),
                "defeat spawns BattleHelper.GetDefeatCoins(botSizeBefore) reward coins");

            for (int i = 0; i < ctx.Pickups.Active.Count; i++)
            {
                Pickup pickup = ctx.Pickups.Active[i];
                if (pickup.Type != PickupType.Coin || pickup.Source != PickupSource.BattleReward)
                    continue;

                Vector2 offset = pickup.PositionPx - bot.LeaderPosition;
                Assert.That(offset.x, Is.InRange(-20f, 20f));
                Assert.That(offset.y, Is.InRange(-20f, 20f));
            }
        }

        [Test]
        public void RewardBatch_UsesSeededOffsetsAroundDefeatPosition()
        {
            PickupPool pool = BuildPool();
            GameContext ctx = BuildContext(null, null, pool, elapsed: 0f, hasShield: false);
            Vector2 defeatPosition = new Vector2(300f, 700f);
            var expectedRng = new System.Random(42);
            Vector2 expectedOffset = new Vector2(
                -20f + ((float)expectedRng.NextDouble() * 40f),
                -20f + ((float)expectedRng.NextDouble() * 40f));
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            DemoRng.SeedAction = _ => { };
            DemoRng.Initialize(42);

            RewardBatchOutcome outcome = SpawningOrchestrator.SpawnBattleRewardCoins(
                ctx, defeatPosition, 1);

            Assert.AreEqual(1, outcome.Requested);
            Assert.AreEqual(1, outcome.Spawned);
            Assert.AreEqual(0, outcome.OverflowForfeited);
            Assert.AreEqual(0, outcome.ActiveBefore);
            Assert.AreEqual(1, outcome.ActiveAfter);
            Pickup reward = FindActive(pool, PickupType.Coin, PickupSource.BattleReward);
            Assert.AreEqual(defeatPosition + expectedOffset, reward.PositionPx);
        }

        [Test]
        public void RewardBatch_AtHardCapForfeitsStableOldestAndSpawnsNewest()
        {
            PickupPool pool = BuildPool();
            GameContext ctx = BuildContext(null, null, pool, elapsed: 0f, hasShield: false);
            Pickup firstOldest = null;
            Pickup secondOldest = null;
            for (int i = 0; i < GameConstants.RewardCoinHardCap; i++)
            {
                Pickup reward = SpawnController.SpawnPickup(
                    pool, PickupType.Coin, PickupSource.BattleReward, new Vector2(i, 0f));
                reward.AgeSeconds = i < 2 ? 100f : 10f;
                if (i == 0) firstOldest = reward;
                if (i == 1) secondOldest = reward;
            }

            RewardBatchOutcome outcome = SpawningOrchestrator.SpawnBattleRewardCoins(
                ctx, new Vector2(500f, 500f), 1);

            Assert.AreEqual(1, outcome.Requested);
            Assert.AreEqual(1, outcome.Spawned);
            Assert.AreEqual(1, outcome.OverflowForfeited);
            Assert.AreEqual(GameConstants.RewardCoinHardCap, outcome.ActiveBefore);
            Assert.AreEqual(GameConstants.RewardCoinHardCap, outcome.ActiveAfter);
            Assert.AreSame(firstOldest, pool.Active[pool.Active.Count - 1],
                "equal-age ties must select the first active reward and append its reused instance last");
            Assert.AreEqual(0f, firstOldest.AgeSeconds);
            Assert.AreEqual(100f, secondOldest.AgeSeconds,
                "strict-greater oldest selection must preserve the later equal-age reward");
        }

        [Test]
        public void RewardBatch_CrossingHardCapReconcilesWithoutDirectCurrencyCredit()
        {
            PickupPool pool = BuildPool();
            GameContext ctx = BuildContext(null, null, pool, elapsed: 0f, hasShield: false);
            ctx.State.CoinPickupsCollected = 7;
            ctx.State.CoinsCollected = 9;
            for (int i = 0; i < GameConstants.RewardCoinHardCap - 2; i++)
            {
                Pickup reward = SpawnController.SpawnPickup(
                    pool, PickupType.Coin, PickupSource.BattleReward, new Vector2(i, 0f));
                reward.AgeSeconds = i;
            }

            RewardBatchOutcome outcome = SpawningOrchestrator.SpawnBattleRewardCoins(
                ctx, new Vector2(500f, 500f), 5);

            Assert.AreEqual(5, outcome.Requested);
            Assert.AreEqual(5, outcome.Spawned);
            Assert.AreEqual(3, outcome.OverflowForfeited);
            Assert.AreEqual(GameConstants.RewardCoinHardCap - 2, outcome.ActiveBefore);
            Assert.AreEqual(GameConstants.RewardCoinHardCap, outcome.ActiveAfter);
            Assert.AreEqual(
                outcome.ActiveBefore + outcome.Spawned - outcome.OverflowForfeited,
                outcome.ActiveAfter);
            Assert.AreEqual(7, ctx.State.CoinPickupsCollected);
            Assert.AreEqual(9, ctx.State.CoinsCollected,
                "ground overflow must never convert forfeited rewards into currency");
        }

        [Test]
        public void RewardExpiry_UsesAgeAndStrictDistanceBoundariesWithoutTouchingAmbient()
        {
            HerdView player = BuildPlayerHerd(1, new Vector2(CenterX, CenterY));
            PickupPool pool = BuildPool();
            GameContext ctx = BuildContext(player, null, pool, elapsed: 0f, hasShield: false);
            ctx.ConfigurePickupStreams();

            Pickup expires = AcquireCoin(
                pool, PickupSource.BattleReward,
                player.LeaderPosition + new Vector2(GameConstants.RewardCoinExpiryProtectedRangePx + 1f, 0f),
                GameConstants.RewardCoinExpiryMinimumAgeSeconds);
            Pickup exactRange = AcquireCoin(
                pool, PickupSource.BattleReward,
                player.LeaderPosition + new Vector2(GameConstants.RewardCoinExpiryProtectedRangePx, 0f),
                GameConstants.RewardCoinExpiryMinimumAgeSeconds);
            Pickup young = AcquireCoin(
                pool, PickupSource.BattleReward,
                player.LeaderPosition + new Vector2(GameConstants.RewardCoinExpiryProtectedRangePx + 1f, 0f),
                GameConstants.RewardCoinExpiryMinimumAgeSeconds - 1.01f);
            Pickup reachesThresholdAfterAging = AcquireCoin(
                pool, PickupSource.BattleReward,
                player.LeaderPosition + new Vector2(GameConstants.RewardCoinExpiryProtectedRangePx + 1f, 0f),
                GameConstants.RewardCoinExpiryMinimumAgeSeconds - 1f);
            Pickup nearby = AcquireCoin(
                pool, PickupSource.BattleReward, player.LeaderPosition,
                GameConstants.RewardCoinExpiryMinimumAgeSeconds + 10f);
            Pickup ambient = AcquireCoin(
                pool, PickupSource.Ambient,
                player.LeaderPosition + new Vector2(GameConstants.RewardCoinExpiryProtectedRangePx + 1f, 0f),
                GameConstants.RewardCoinExpiryMinimumAgeSeconds + 10f);

            new SpawningOrchestrator().UpdateSpawning(ctx, 1f);

            Assert.IsFalse(pool.IsActive(expires));
            Assert.IsFalse(pool.IsActive(reachesThresholdAfterAging),
                "aging to exactly 60 seconds must make a distant reward expire");
            Assert.IsTrue(pool.IsActive(exactRange));
            Assert.IsTrue(pool.IsActive(young));
            Assert.IsTrue(pool.IsActive(nearby));
            Assert.IsTrue(pool.IsActive(ambient));
        }

        [Test]
        public void RewardExpiry_WithoutPlayerPreservesOldDistantReward()
        {
            PickupPool pool = BuildPool();
            GameContext ctx = BuildContext(null, null, pool, elapsed: 0f, hasShield: false);
            ctx.ConfigurePickupStreams();
            Pickup reward = AcquireCoin(
                pool, PickupSource.BattleReward, new Vector2(5000f, 5000f),
                GameConstants.RewardCoinExpiryMinimumAgeSeconds + 10f);

            new SpawningOrchestrator().UpdateSpawning(ctx, 0f);

            Assert.IsTrue(pool.IsActive(reward));
        }


        [Test]
        public void Battle_Defeat_FiresBotDefeatedWithTheDefeatedBotsLeaderPosition()
        {
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 3, botSize: 2, botType: EnemyType.Hedgehog);
            var collisions = new CollisionsOrchestrator();
            Vector2? firedPosition = null;
            collisions.BotDefeated = pos => firedPosition = pos;

            collisions.CheckBotBattles(ctx, playerHerd.LeaderPosition);

            Assert.IsTrue(firedPosition.HasValue, "BotDefeated must fire on a battle-resolved defeat.");
            Assert.AreEqual(bot.LeaderPosition, firedPosition.Value,
                "BotDefeated must carry the defeated bot's LeaderPosition (GAMEPLAY PX space).");
        }

        [Test]
        public void Battle_NonDefeat_DoesNotFireBotDefeated()
        {
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 4, botSize: 3, botType: EnemyType.Hedgehog); // survives (3->2).
            var collisions = new CollisionsOrchestrator();
            bool fired = false;
            collisions.BotDefeated = _ => fired = true;

            collisions.CheckBotBattles(ctx, playerHerd.LeaderPosition);

            Assert.IsFalse(fired, "BotDefeated must not fire when the bot survives the battle.");
        }

        [Test]
        public void Battle_Defeat_WithNoBotDefeatedHandlerWired_DoesNotThrow()
        {
            // Headless/EditMode convention: BotDefeated is left unset unless a test wires it, mirroring
            // how GameController is the only real production wirer -- this class must stay usable without it.
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 3, botSize: 2, botType: EnemyType.Hedgehog);
            var collisions = new CollisionsOrchestrator();

            Assert.DoesNotThrow(() => collisions.CheckBotBattles(ctx, playerHerd.LeaderPosition));
        }

        [Test]
        public void AbilityDefeat_FiresBotDefeatedWithTheDefeatedBotsLeaderPosition()
        {
            var botManager = BuildBotManager();
            var bot = SpawnBot(botManager, new Vector2(CenterX, CenterY), EnemyType.Hedgehog, size: 2);
            var pool = BuildPool();
            var ctx = BuildContext(playerHerd: null, botManager, pool, elapsed: 1f, hasShield: false);
            var collisions = new CollisionsOrchestrator();
            Vector2? firedPosition = null;
            collisions.BotDefeated = pos => firedPosition = pos;

            collisions.HandleAbilityDefeat(ctx, bot, botSizeBeforeDefeat: 2, AbilityId.SnackToss, damage: 5);

            Assert.IsTrue(firedPosition.HasValue, "BotDefeated must fire on an ability-caused defeat too.");
            Assert.AreEqual(bot.LeaderPosition, firedPosition.Value);
        }

        [Test]
        public void Battle_Defeat_RespawnScheduledTelemetryUsesCurrentFrameAndElapsedTime()
        {
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 3, botSize: 2, botType: EnemyType.Hedgehog);
            ctx.DemoFrameCount = 864;
            ctx.State.ElapsedTime = 14.4f;
            var logLines = new List<string>();

            CapyTestLog.PrintAction = logLines.Add;
            CapyTestLog.Enable();
            try
            {
                new CollisionsOrchestrator().CheckBotBattles(ctx, playerHerd.LeaderPosition);

                string scheduledLine = logLines.Find(line => line.Contains("event=respawn_scheduled"));
                Assert.IsNotNull(scheduledLine, "a real battle defeat must emit respawn_scheduled telemetry");
                StringAssert.Contains($"frame={ctx.DemoFrameCount}", scheduledLine);
                StringAssert.Contains($"t_seconds={ctx.State.ElapsedTime}", scheduledLine);
                Assert.IsFalse(bot.Visible, "the telemetry must come from the real hidden-and-scheduled defeat path");
                Assert.AreEqual(1, ctx.PendingBotRespawns.Count);
                Assert.AreSame(bot, ctx.PendingBotRespawns[0].view);
            }
            finally
            {
                CapyTestLog.Disable();
                CapyTestLog.PrintAction = null;
            }
        }

        // ============================== DefeatBurst hook ==============================

        [Test]
        public void Battle_Defeat_FiresBotDefeatedWithTheDefeatedBotsLeaderPosition()
        {
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 3, botSize: 2, botType: EnemyType.Hedgehog);
            var collisions = new CollisionsOrchestrator();
            Vector2? firedPosition = null;
            collisions.BotDefeated = pos => firedPosition = pos;

            collisions.CheckBotBattles(ctx, playerHerd.LeaderPosition);

            Assert.IsTrue(firedPosition.HasValue, "BotDefeated must fire on a battle-resolved defeat.");
            Assert.AreEqual(bot.LeaderPosition, firedPosition.Value,
                "BotDefeated must carry the defeated bot's LeaderPosition (GAMEPLAY PX space).");
        }

        [Test]
        public void Battle_NonDefeat_DoesNotFireBotDefeated()
        {
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 4, botSize: 3, botType: EnemyType.Hedgehog); // survives (3->2).
            var collisions = new CollisionsOrchestrator();
            bool fired = false;
            collisions.BotDefeated = _ => fired = true;

            collisions.CheckBotBattles(ctx, playerHerd.LeaderPosition);

            Assert.IsFalse(fired, "BotDefeated must not fire when the bot survives the battle.");
        }

        [Test]
        public void Battle_Defeat_WithNoBotDefeatedHandlerWired_DoesNotThrow()
        {
            // Headless/EditMode convention: BotDefeated is left unset unless a test wires it, mirroring
            // how GameController is the only real production wirer -- this class must stay usable without it.
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 3, botSize: 2, botType: EnemyType.Hedgehog);
            var collisions = new CollisionsOrchestrator();

            Assert.DoesNotThrow(() => collisions.CheckBotBattles(ctx, playerHerd.LeaderPosition));
        }

        [Test]
        public void AbilityDefeat_FiresBotDefeatedWithTheDefeatedBotsLeaderPosition()
        {
            var botManager = BuildBotManager();
            var bot = SpawnBot(botManager, new Vector2(CenterX, CenterY), EnemyType.Hedgehog, size: 2);
            var pool = BuildPool();
            var ctx = BuildContext(playerHerd: null, botManager, pool, elapsed: 1f, hasShield: false);
            var collisions = new CollisionsOrchestrator();
            Vector2? firedPosition = null;
            collisions.BotDefeated = pos => firedPosition = pos;

            collisions.HandleAbilityDefeat(ctx, bot, botSizeBeforeDefeat: 2, AbilityId.SnackToss, damage: 5);

            Assert.IsTrue(firedPosition.HasValue, "BotDefeated must fire on an ability-caused defeat too.");
            Assert.AreEqual(bot.LeaderPosition, firedPosition.Value);
            Assert.AreEqual(
                BattleHelper.GetDefeatCoins(2),
                ctx.ActiveCount(PickupType.Coin, PickupSource.BattleReward),
                "ability defeats must use the shared reward ground-lifecycle route");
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

        [Test]
        public void Battle_ProtectedContactSeparatesThenStopsBeforeResolutionOrTelemetry()
        {
            var playerHerd = BuildPlayerHerd(3, new Vector2(CenterX, CenterY));
            var botManager = BuildBotManager();
            var unprotectedBot = SpawnBot(botManager, playerHerd.LeaderPosition, EnemyType.Hedgehog, size: 3);
            unprotectedBot.TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds);
            var protectedBot = SpawnBot(botManager, playerHerd.LeaderPosition, EnemyType.Hedgehog, size: 3);
            var pool = BuildPool();
            var ctx = BuildContext(playerHerd, botManager, pool, elapsed: 1f, hasShield: false);
            var collisions = new CollisionsOrchestrator();
            bool defeatVisualRequested = false;
            collisions.BotDefeated = _ => defeatVisualRequested = true;
            Vector2 playerPositionBefore = playerHerd.LeaderPosition;
            var logLines = new List<string>();

            DemoReport.Enable("protected-contact-test");
            DemoReport.Begin("mall", "endless", seed: 1, runSeconds: 1);
            CapyTestLog.PrintAction = logLines.Add;
            CapyTestLog.Enable();
            try
            {
                collisions.CheckBotBattles(ctx, playerPositionBefore);

                Assert.AreNotEqual(playerPositionBefore, playerHerd.LeaderPosition,
                    "protected contact must still separate the player herd");
                Assert.AreEqual(4, playerHerd.TotalSize);
                Assert.AreEqual(3, protectedBot.TotalSize);
                Assert.AreEqual(3, unprotectedBot.TotalSize,
                    "the protected contact is terminal for this scan; a later overlapping bot must not resolve");
                Assert.AreEqual(0f, ctx.State.LastBotBattleTime,
                    "protected contact must not consume battle cooldown");
                Assert.AreEqual(0, ctx.State.BotsDefeated);
                Assert.AreEqual(0, ctx.PendingBotRespawns.Count);
                Assert.IsTrue(protectedBot.Visible);
                Assert.IsTrue(unprotectedBot.Visible);
                Assert.IsFalse(defeatVisualRequested);
                Assert.AreEqual(0, DemoReport.GetCounter("total_battles"));
                Assert.AreEqual(0, logLines.Count,
                    "protected contact must emit neither battle_contact nor battle telemetry");
            }
            finally
            {
                CapyTestLog.Disable();
                CapyTestLog.PrintAction = null;
                DemoReport.Enable(null);
            }
        }

        [Test]
        public void Battle_ExactProtectionExpiryMakesNextContactResolveNormally()
        {
            var (ctx, playerHerd, bot) = SetupBattle(playerSize: 4, botSize: 3, botType: EnemyType.Hedgehog);
            var collisions = new CollisionsOrchestrator();
            bot.BeginSpawnProtection();
            float finalStep = Time.fixedDeltaTime * 0.5f;

            collisions.CheckBotBattles(ctx, playerHerd.LeaderPosition);
            Assert.AreEqual(4, playerHerd.TotalSize);
            Assert.AreEqual(3, bot.TotalSize);
            Assert.AreEqual(0f, ctx.State.LastBotBattleTime);

            bot.TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds - finalStep);
            Assert.IsTrue(bot.IsSpawnProtected);
            playerHerd.SetLeaderPosition(bot.LeaderPosition);
            collisions.CheckBotBattles(ctx, playerHerd.LeaderPosition);
            Assert.AreEqual(4, playerHerd.TotalSize);
            Assert.AreEqual(3, bot.TotalSize);

            bot.TickSpawnProtection(finalStep);
            Assert.IsFalse(bot.IsSpawnProtected);
            playerHerd.SetLeaderPosition(bot.LeaderPosition);
            collisions.CheckBotBattles(ctx, playerHerd.LeaderPosition);

            Assert.AreEqual(5, playerHerd.TotalSize, "the first contact at exact expiry resolves normally");
            Assert.AreEqual(2, bot.TotalSize);
            Assert.AreEqual(ctx.State.ElapsedTime, ctx.State.LastBotBattleTime);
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
            bot.TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds);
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

        private static Pickup AcquireCoin(
            PickupPool pool,
            PickupSource source,
            Vector2 position,
            float age)
        {
            Pickup coin = SpawnController.SpawnPickup(pool, PickupType.Coin, source, position);
            coin.AgeSeconds = age;
            return coin;
        }

        private static Pickup FindActive(
            PickupPool pool,
            PickupType type,
            PickupSource source)
        {
            for (int i = 0; i < pool.Active.Count; i++)
            {
                Pickup pickup = pool.Active[i];
                if (pickup.Type == type && pickup.Source == source)
                    return pickup;
            }

            return null;
        }
    }
}
