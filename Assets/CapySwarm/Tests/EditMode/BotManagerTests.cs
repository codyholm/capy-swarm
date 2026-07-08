namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Config;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class BotManagerTests
    {
        private static readonly Func<float, List<Vector2>, float, float, Vector2?> NullSpawn =
            (clearance, avoid, avoidRadius, margin) => null;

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
        public void InitialGenericBotCount_SpriteShowcaseEndless_IsZero()
        {
            var state = new RoundState
            {
                ArenaId = ArenaId.SpriteShowcase,
                Mode = GameMode.Endless,
                ArenaConfig = new ArenaConfig { Id = ArenaId.SpriteShowcase }
            };

            int botCount = BotManager.GetInitialBotCountForState(state);

            Assert.AreEqual(0, botCount);
        }

        [Test]
        public void InitialBotCount_NormalEndless_UsesEndlessInitialCount()
        {
            var state = new RoundState
            {
                ArenaId = ArenaId.Mall,
                Mode = GameMode.Endless,
                ArenaConfig = new ArenaConfig { Id = ArenaId.Mall }
            };

            int botCount = BotManager.GetInitialBotCountForState(state);

            Assert.AreEqual(GameConstants.EndlessInitialBotCount, botCount);
        }
    }
}
