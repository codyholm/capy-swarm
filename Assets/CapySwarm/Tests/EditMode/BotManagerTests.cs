namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Config;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class BotManagerTests
    {
        private const string BotPrefabPath = "Assets/CapySwarm/Content/Prefabs/Herd/Bot.prefab";

        private static readonly Func<float, List<Vector2>, float, float, Vector2?> NullSpawn =
            (clearance, avoid, avoidRadius, margin) => null;

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    UnityEngine.Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();
        }

        // ==================== CONSTRUCTOR TESTS ====================

        [Test]
        public void Constructor_WithNullBotScene_ThrowsArgumentNullException()
        {
            var ex = Assert.Throws<ArgumentNullException>(() => new BotManager(null, null, NullSpawn));
            Assert.AreEqual("botScene", ex.ParamName);
        }

        [Test]
        public void Constructor_WithNullContainer_ThrowsArgumentNullException()
        {
            // Ordered guards (botScene → container → getSpawnPoint): pass a valid botScene so
            // validation reaches the container guard this test actually covers.
            var botScene = new GameObject("botScene");
            try
            {
                var ex = Assert.Throws<ArgumentNullException>(() => new BotManager(botScene, null, NullSpawn));
                Assert.AreEqual("container", ex.ParamName);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(botScene);
            }
        }

        [Test]
        public void Constructor_WithNullGetSpawnPoint_ThrowsArgumentNullException()
        {
            // Valid botScene + container so validation reaches the getSpawnPoint guard.
            var botScene = new GameObject("botScene");
            var container = new GameObject("container").transform;
            try
            {
                var ex = Assert.Throws<ArgumentNullException>(() => new BotManager(botScene, container, null));
                Assert.AreEqual("getSpawnPoint", ex.ParamName);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(container.gameObject);
                UnityEngine.Object.DestroyImmediate(botScene);
            }
        }

        [Test]
        public void Constructor_AllNullParams_FirstNullParamThrows()
        {
            Assert.Throws<ArgumentNullException>(() => new BotManager(null, null, null));
        }

        // ==================== STATIC/PURE LOGIC TESTS ====================

        [Test]
        public void InitialBotCount_EndlessNullCapOverride_UsesGlobalInitialCount()
        {
            var state = new RoundState
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Endless,
                ArenaConfig = new ArenaConfig
                {
                    Id = ArenaId.Mall,
                    Tuning = new ArenaTuning { EndlessMaxBotCountOverride = null },
                },
            };

            int botCount = BotManager.GetInitialBotCountForState(state);

            Assert.AreEqual(GameConstants.EndlessInitialBotCount, botCount);
        }

        [Test]
        public void InitialBotCount_EndlessCapBelowDefault_UsesAuthoredCap()
        {
            var state = new RoundState
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Endless,
                ArenaConfig = new ArenaConfig
                {
                    Id = ArenaId.Mall,
                    Tuning = new ArenaTuning { EndlessMaxBotCountOverride = 2 },
                },
            };

            int botCount = BotManager.GetInitialBotCountForState(state);

            Assert.AreEqual(2, botCount);
        }

        [Test]
        public void InitialBotCount_EndlessZeroCap_DisablesBots()
        {
            var state = new RoundState
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Endless,
                ArenaConfig = new ArenaConfig
                {
                    Id = ArenaId.Mall,
                    Tuning = new ArenaTuning { EndlessMaxBotCountOverride = 0 },
                },
            };

            int botCount = BotManager.GetInitialBotCountForState(state);

            Assert.AreEqual(0, botCount);
        }

        [Test]
        public void InitialBotCount_ArcadeZeroOverride_DisablesBots()
        {
            var state = new RoundState
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Arcade,
                ArenaConfig = new ArenaConfig
                {
                    Id = ArenaId.Mall,
                    Tuning = new ArenaTuning { ArcadeBotCountOverride = 0 },
                },
            };

            int botCount = BotManager.GetInitialBotCountForState(state);

            Assert.AreEqual(0, botCount);
        }

        [TestCase(GameMode.Arcade)]
        [TestCase(GameMode.Endless)]
        public void InitialBotCount_SpriteShowcaseAuthoredTuning_DisablesBots(GameMode mode)
        {
            var state = new RoundState
            {
                ArenaId = ArenaId.SpriteShowcase,
                Mode = mode,
                ArenaConfig = new ArenaConfig
                {
                    Id = ArenaId.SpriteShowcase,
                    Tuning = new ArenaTuning
                    {
                        ArcadeBotCountOverride = 0,
                        EndlessMaxBotCountOverride = 0,
                    },
                },
            };

            int botCount = BotManager.GetInitialBotCountForState(state);

            Assert.AreEqual(0, botCount);
        }

        // ==================== ACTIVATION CONTRACTS ====================

        [Test]
        public void SpawnBotAt_ActivatesProtectionAndFade()
        {
            var manager = BuildManager(NullSpawn);

            manager.SpawnBotAt(new Vector2(200f, 300f), 1f, 1f, EnemyType.Hedgehog);

            Assert.AreEqual(1, manager.Count);
            HerdView bot = manager.Bots[0];
            Assert.IsTrue(bot.Visible, "a newly activated bot must render during its protected fade");
            Assert.IsTrue(bot.IsSpawnProtected, "SpawnBotAt must start the activation-protection clock");
        }

        [Test]
        public void SpawnInitialBots_UseCommonActivation()
        {
            var manager = BuildManager((clearance, avoid, avoidRadius, margin) => new Vector2(300f, 400f));
            RoundState state = BuildEndlessState();

            manager.SpawnInitialBots(state, Vector2.zero, 1f);

            Assert.AreEqual(GameConstants.EndlessInitialBotCount, manager.Count);
            AssertAllProtectedAndVisible(manager.Bots);
        }

        [Test]
        public void SpawnAdditionalBot_UsesCommonActivation()
        {
            var manager = BuildManager((clearance, avoid, avoidRadius, margin) => new Vector2(500f, 600f));

            manager.SpawnAdditionalBot(BuildEndlessState(), Vector2.zero, 1f);

            Assert.AreEqual(1, manager.Count);
            AssertAllProtectedAndVisible(manager.Bots);
        }

        [Test]
        public void InitialAndRespawnBots_UseArenaInclusiveStartingSizeRange()
        {
            var manager = BuildManager((clearance, avoid, avoidRadius, margin) => new Vector2(500f, 600f));
            RoundState state = BuildEndlessState();
            state.ArenaConfig.Tuning = new ArenaTuning
            {
                EndlessBotStartingSizeMinOverride = 5,
                EndlessBotStartingSizeMaxOverride = 5,
            };

            manager.SpawnInitialBots(state, Vector2.zero, 1f);

            Assert.AreEqual(GameConstants.EndlessInitialBotCount, manager.Count);
            for (int i = 0; i < manager.Count; i++)
                Assert.AreEqual(5, manager.Bots[i].TotalSize, $"initial bot {i}");

            HerdView bot = manager.Bots[0];
            bot.Grow(3);
            manager.RespawnBot(bot, Vector2.zero);

            Assert.AreEqual(5, bot.TotalSize, "respawn must use the same authored inclusive range");
        }

        [Test]
        public void ArcadeBots_IgnoreEndlessStartingSizeOverridesForInitialAndRespawn()
        {
            var manager = BuildManager((clearance, avoid, avoidRadius, margin) => new Vector2(500f, 600f));
            RoundState state = BuildEndlessState();
            state.Mode = GameMode.Arcade;
            state.ArenaConfig.Tuning = new ArenaTuning
            {
                EndlessBotStartingSizeMinOverride = 1,
                EndlessBotStartingSizeMaxOverride = 1,
            };

            manager.SpawnInitialBots(state, Vector2.zero, 1f);

            Assert.AreEqual(GameConstants.ArcadeBaseBotCount, manager.Count);
            for (int i = 0; i < manager.Count; i++)
                AssertGlobalStartingSize(manager.Bots[i].TotalSize, $"initial Arcade bot {i}");

            HerdView bot = manager.Bots[0];
            bot.Grow(10);
            manager.RespawnBot(bot, Vector2.zero);

            AssertGlobalStartingSize(bot.TotalSize, "respawned Arcade bot");
        }

        [Test]
        public void RespawnBot_ActivatesWhenPlacementFails()
        {
            var manager = BuildManager(NullSpawn);
            var retainedPosition = new Vector2(725f, 825f);
            manager.SpawnBotAt(retainedPosition, 1f, 1f, EnemyType.Lion);
            HerdView bot = manager.Bots[0];
            float originalEffectiveSpeed = bot.EffectiveMoveSpeedPx;
            Assert.AreEqual(GameConstants.BotSpeed * GameConstants.BaseEnemySpeedMultiplier,
                originalEffectiveSpeed, 0.001f, "the captured baseline must be the normal spawned speed");
            bot.SetSpeedMultiplier(0.4f);
            Assert.AreEqual(originalEffectiveSpeed * 0.4f, bot.EffectiveMoveSpeedPx, 0.001f,
                "the setup must reproduce a pre-defeat slow");
            manager.TickSpawnProtections(GameConstants.EnemyActivationProtectionSeconds);
            bot.Visible = false;

            manager.RespawnBot(bot, Vector2.zero);

            Assert.AreEqual(retainedPosition, bot.LeaderPosition,
                "failed placement must reactivate the bot at its retained position");
            Assert.AreEqual(originalEffectiveSpeed, bot.EffectiveMoveSpeedPx, 0.001f,
                "failed placement must still restore the normal speed before activation");
            Assert.IsTrue(bot.Visible);
            Assert.IsTrue(bot.IsSpawnProtected);
            bot.TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds * 0.5f);
            Assert.IsTrue(bot.IsSpawnProtected, "respawn must replace the old clock with a full window");
            bot.TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds * 0.5f);
            Assert.IsFalse(bot.IsSpawnProtected);
        }

        [Test]
        public void TickSpawnProtections_UsesInjectedTimeWithoutRefresh()
        {
            var manager = BuildManager(NullSpawn);
            manager.SpawnBotAt(new Vector2(100f, 100f), 1f, 1f, EnemyType.Hedgehog);
            manager.SpawnBotAt(new Vector2(200f, 200f), 1f, 1f, EnemyType.Koala);
            HerdView visibleBot = manager.Bots[0];
            HerdView hiddenBot = manager.Bots[1];
            hiddenBot.Visible = false;

            float halfWindow = GameConstants.EnemyActivationProtectionSeconds * 0.5f;
            manager.TickSpawnProtections(halfWindow);
            Assert.IsTrue(visibleBot.IsSpawnProtected);
            Assert.IsTrue(hiddenBot.IsSpawnProtected, "hidden defeated bots must keep exhausting their old clock");

            visibleBot.SetLeaderPosition(new Vector2(300f, 300f));
            visibleBot.SetDirectionGameplay(Vector2.right);
            visibleBot.SetMoveSpeedPx(123f);
            visibleBot.Visible = true;
            Assert.IsTrue(visibleBot.IsSpawnProtected,
                "ordinary position, movement, and visibility calls must not replace protection");

            manager.TickSpawnProtections(halfWindow);
            Assert.IsFalse(visibleBot.IsSpawnProtected);
            Assert.IsFalse(hiddenBot.IsSpawnProtected);

            visibleBot.SetLeaderPosition(new Vector2(400f, 400f));
            visibleBot.SetDirectionGameplay(Vector2.left);
            visibleBot.Visible = false;
            visibleBot.Visible = true;
            Assert.IsFalse(visibleBot.IsSpawnProtected,
                "ordinary state changes must not reactivate an exhausted clock");
        }

        private BotManager BuildManager(Func<float, List<Vector2>, float, float, Vector2?> getSpawnPoint)
        {
            GameObject botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            Assert.IsNotNull(botPrefab, $"missing {BotPrefabPath}");
            var container = new GameObject("BotManagerTests_Bots");
            _spawned.Add(container);
            var manager = new BotManager(botPrefab, container.transform, getSpawnPoint);
            manager.SetBoundsUnits(ArenaDefinition.DefaultWorldBoundsUnits);
            return manager;
        }

        private static RoundState BuildEndlessState()
        {
            return new RoundState
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Endless,
                CurrentSpeedMultiplier = 1f,
                ArenaConfig = new ArenaConfig
                {
                    Id = ArenaId.Mall,
                    Width = 9720f,
                    Height = 9720f,
                    EnemyTypes = new[] { EnemyType.Hedgehog },
                },
            };
        }

        [Test]
        public void HideAllBots_SuppressesRenderingWithoutTouchingSimulationState()
        {
            var manager = BuildManager((clearance, avoid, avoidRadius, margin) => new Vector2(300f, 400f));
            manager.SpawnInitialBots(BuildEndlessState(), Vector2.zero, 1f);
            Assert.Greater(manager.Count, 0, "precondition: the fixture must spawn enemies to hide");
            var positionsBefore = new Vector2[manager.Count];
            var sizesBefore = new int[manager.Count];
            for (int i = 0; i < manager.Count; i++)
            {
                positionsBefore[i] = manager.Bots[i].LeaderPosition;
                sizesBefore[i] = manager.Bots[i].TotalSize;
            }

            manager.HideAllBots();

            for (int i = 0; i < manager.Count; i++)
            {
                Assert.IsFalse(manager.Bots[i].Visible, $"bot {i} must stop rendering when hidden");
                Assert.AreEqual(positionsBefore[i], manager.Bots[i].LeaderPosition,
                    $"bot {i} must keep its position while hidden");
                Assert.AreEqual(sizesBefore[i], manager.Bots[i].TotalSize,
                    $"bot {i} must keep its herd size while hidden");
            }
        }

        [Test]
        public void RevealAllBots_RestoresRenderingThroughTheCommonActivation()
        {
            var manager = BuildManager((clearance, avoid, avoidRadius, margin) => new Vector2(300f, 400f));
            manager.SpawnInitialBots(BuildEndlessState(), Vector2.zero, 1f);
            int spawnedCount = manager.Count;
            manager.HideAllBots();

            manager.RevealAllBots();

            Assert.AreEqual(spawnedCount, manager.Count, "revealing must not create or drop enemies");
            AssertAllProtectedAndVisible(manager.Bots);
        }

        private static void AssertAllProtectedAndVisible(IReadOnlyList<HerdView> bots)
        {
            for (int i = 0; i < bots.Count; i++)
            {
                Assert.IsTrue(bots[i].Visible, $"bot {i} must be visible immediately on activation");
                Assert.IsTrue(bots[i].IsSpawnProtected, $"bot {i} must receive the common protection window");
            }
        }

        private static void AssertGlobalStartingSize(int size, string label)
        {
            Assert.GreaterOrEqual(size, GameConstants.BotStartingSizeMin, $"{label} below global minimum");
            Assert.LessOrEqual(size, GameConstants.BotStartingSizeMax, $"{label} above global maximum");
        }
    }
}
