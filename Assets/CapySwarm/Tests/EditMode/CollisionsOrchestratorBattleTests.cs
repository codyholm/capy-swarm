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

        //
        // CheckHerdProximityCues is private -- exercised through the PUBLIC CheckPlayerCollisions
        // entry point (frame step 10) exactly like production code reaches it, rather than via
        // reflection. This also implicitly covers CheckBotBattles' unrelated pickup/battle checks

        [Test]
        public void ProximityCue_BotWithinWiderRadius_PlayerBigger_ShowsSafeCue()
        {
            var (ctx, bot) = SetupProximity(playerSize: 6, botSize: 3, extraDistancePx: 10f);

            new CollisionsOrchestrator().CheckPlayerCollisions(ctx);

            var ring = FindProximityCueRing(bot);
            Assert.IsNotNull(ring, "a bot within the wider proximity radius must have its cue ring built.");
            Assert.IsTrue(ring.enabled, "the cue ring must show while the bot is within proximity range.");
            Assert.Less(ring.color.r, 0.9f, "player-bigger (safe) tint must not read as the danger red.");
            Assert.Greater(ring.color.g, 0.5f, "player-bigger (safe) tint should read green-dominant.");
        }

        [Test]
        public void ProximityCue_BotWithinWiderRadius_BotBigger_ShowsDangerCue()
        {
            var (ctx, bot) = SetupProximity(playerSize: 3, botSize: 6, extraDistancePx: 10f);

            new CollisionsOrchestrator().CheckPlayerCollisions(ctx);

            var ring = FindProximityCueRing(bot);
            Assert.IsNotNull(ring);
            Assert.IsTrue(ring.enabled);
            Assert.Greater(ring.color.r, 0.5f, "bot-bigger (danger) tint should read red-dominant.");
            Assert.Less(ring.color.g, 0.5f, "bot-bigger (danger) tint must not read as the safe green.");
        }

        [Test]
        public void ProximityCue_EqualSize_ShowsDangerCue()
        {
            // Mirrors BattleHelper.PlayerHasSizeAdvantage's equal-size = false rule -- equal is
            // mutually dangerous (both lose 1 on contact), not a player advantage.
            var (ctx, bot) = SetupProximity(playerSize: 4, botSize: 4, extraDistancePx: 10f);

            new CollisionsOrchestrator().CheckPlayerCollisions(ctx);

            var ring = FindProximityCueRing(bot);
            Assert.Greater(ring.color.r, 0.5f, "equal size must read danger, not safe.");
        }

        [Test]
        public void ProximityCue_BotBeyondWiderRadius_CueStaysHidden()
        {
            // Follower-less (size 1) herds deliberately: CheckHerdProximityCues correctly checks
            // EVERY segment pair (AnyPointsWithinRadius over the full GetSegmentPositions lists), not
            // just leader-to-leader. A multi-follower bot's formation math offsets each follower
            // laterally from ITS OWN leader by GetLateralSpacing() px along "right" -- and SpawnBotAt
            // (BotManager.cs) never calls SetDirection, so a spawned bot keeps HerdState's default
            // forward (0,1), making "right" the PURE X axis, i.e. the exact axis this test separates
            // the herds along. A ~20px leader-to-leader margin beyond the threshold is comfortably
            // smaller than a real sprite's lateral spacing (renderedWidth * 0.40), so one follower
            // legitimately crosses into range while the leaders themselves stay clear -- correct
            // production behavior, not a bug, but it makes leader-only distance math the wrong tool
            // for asserting "nothing in either herd is within range." Single-segment herds have no
            // followers to pull closer, so leader-to-leader distance is the ONLY distance that matters.
            var (ctx, bot) = SetupProximity(playerSize: 1, botSize: 1,
                extraDistancePx: GameConstants.ProximityCueRangePx + 20f);

            new CollisionsOrchestrator().CheckPlayerCollisions(ctx);

            var ring = FindProximityCueRing(bot);
            Assert.IsNotNull(ring, "the ring is still built eagerly on first check (mirrors EnsureShieldBubblesBuilt).");
            Assert.IsFalse(ring.enabled, "a bot beyond the wider proximity radius must not show the cue.");
        }

        [Test]
        public void ProximityCue_BotMovesOutOfRange_CueClearsNextCheck()
        {
            var (ctx, bot) = SetupProximity(playerSize: 4, botSize: 4, extraDistancePx: 10f);
            var collisions = new CollisionsOrchestrator();
            collisions.CheckPlayerCollisions(ctx);
            Assert.IsTrue(FindProximityCueRing(bot).enabled, "sanity check: starts in range.");

            bot.SetLeaderPosition(new Vector2(CenterX + 10000f, CenterY));
            collisions.CheckPlayerCollisions(ctx);

            Assert.IsFalse(FindProximityCueRing(bot).enabled, "moving out of range must clear the cue on the next check.");
        }

        [Test]
        public void ProximityCue_HiddenBot_NeverCued()
        {
            var (ctx, bot) = SetupProximity(playerSize: 4, botSize: 4, extraDistancePx: 10f);
            bot.Visible = false;

            Assert.DoesNotThrow(() => new CollisionsOrchestrator().CheckPlayerCollisions(ctx));

            Assert.IsNull(FindProximityCueRing(bot),
                "a hidden (defeated/respawning) bot must never have its cue ring built at all.");
        }

        private (GameContext ctx, HerdView bot) SetupProximity(int playerSize, int botSize, float extraDistancePx)
        {
            var playerHerd = BuildPlayerHerd(playerSize - 1, new Vector2(CenterX, CenterY));
            var botManager = BuildBotManager();
            var bot = SpawnBot(botManager, new Vector2(CenterX, CenterY), EnemyType.Hedgehog, botSize);
            var pool = BuildPool();
            var ctx = BuildContext(playerHerd, botManager, pool, elapsed: 1f, hasShield: false);

            float contactRadius = playerHerd.EffectiveCollisionRadius + bot.EffectiveCollisionRadius;
            bot.SetLeaderPosition(new Vector2(CenterX + contactRadius + extraDistancePx, CenterY));
            return (ctx, bot);
        }

        private static SpriteRenderer FindProximityCueRing(HerdView view)
        {
            var ringTransform = view.transform.Find("HeroBody/ProximityCueRing");
            return ringTransform != null ? ringTransform.GetComponent<SpriteRenderer>() : null;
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
    }
}
