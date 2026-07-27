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
    /// Pending-bot-respawn processing order is deterministic (insertion order).
    ///
    /// <see cref="GameContext.PendingBotRespawns"/> was a <c>Dictionary&lt;HerdView, float&gt;</c>, whose
    /// iteration order followed <c>UnityEngine.Object.GetHashCode()</c> (instance-ID) buckets —
    /// non-deterministic across runs (the exact class the codebase eliminated elsewhere via
    /// HerdState's stable HerdId). It was restructured into an insertion-ordered
    /// <c>List&lt;(HerdView, float)&gt;</c>, so <see cref="BotAIOrchestrator.ProcessPendingBotRespawns"/>
    /// respawns bots in the order they were defeated. This test pins that order: three bots scheduled
    /// (same dueTime, simultaneous readiness) in a chosen insertion order respawn in THAT order.
    /// </summary>
    [TestFixture]
    public sealed class RespawnOrderTests
    {
        private const string BotPrefabPath = "Assets/CapySwarm/Content/Prefabs/Herd/Bot.prefab";

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private System.Action<string> _origPrintAction;

        [SetUp]
        public void SetUp()
        {
            _origPrintAction = CapyTestLog.PrintAction;
            DemoReport.Enable("respawn-order-tests.json");
            DemoReport.Begin("mall", "endless", 42, 12);
        }

        [TearDown]
        public void TearDown()
        {
            CapyTestLog.PrintAction = _origPrintAction ?? (_ => { });
            CapyTestLog.Disable();
            DemoReport.Enable(null);
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();
        }

        [Test]
        public void ProcessPendingBotRespawns_RespawnsInInsertionOrder()
        {
            BotManager manager = BuildManager();
            HerdView lion = SpawnBot(manager, EnemyType.Lion, new Vector2(100f, 200f));
            HerdView hedgehog = SpawnBot(manager, EnemyType.Hedgehog, new Vector2(300f, 400f));
            HerdView koala = SpawnBot(manager, EnemyType.Koala, new Vector2(500f, 600f));
            manager.TickSpawnProtections(GameConstants.EnemyActivationProtectionSeconds);
            Vector2[] retainedPositions = { lion.LeaderPosition, hedgehog.LeaderPosition, koala.LeaderPosition };
            lion.Visible = false;
            hedgehog.Visible = false;
            koala.Visible = false;

            // Schedule in a deliberately chosen insertion order: lion, hedgehog, koala.
            var ctx = new GameContext
            {
                PlayerHerd = null,                       // playerPos falls back to zero
                BotManager = manager,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    ElapsedTime = 5f,                     // all three are due at t=5 (simultaneous readiness)
                    ArenaConfig = new ArenaConfig { Id = ArenaId.Mall, Width = 9720f, Height = 9720f },
                },
            };
            ctx.PendingBotRespawns.Add((lion, 5f));
            ctx.PendingBotRespawns.Add((hedgehog, 5f));
            ctx.PendingBotRespawns.Add((koala, 5f));

            // Capture the CAPYTEST respawned lines (emitted in processing order).
            var captured = new List<string>();
            CapyTestLog.PrintAction = line => captured.Add(line);
            CapyTestLog.Enable();

            new BotAIOrchestrator().ProcessPendingBotRespawns(ctx);

            // Extract enemy_type from each captured line; assert it matches the insertion order.
            var order = new List<string>();
            foreach (var line in captured)
            {
                int idx = line.IndexOf("enemy_type=");
                Assert.GreaterOrEqual(idx, 0, $"respawned line missing enemy_type: {line}");
                string val = line.Substring(idx + "enemy_type=".Length);
                int space = val.IndexOf(' ');
                if (space >= 0) val = val.Substring(0, space);
                order.Add(val);
            }

            Assert.AreEqual(new[] { "lion", "hedgehog", "koala" }, order.ToArray(),
                "respawns must process in INSERTION order (the defeat schedule), not instance-ID/HashCode order");
            Assert.AreEqual(0, ctx.PendingBotRespawns.Count, "all ready bots must be removed from the pending list");
            Assert.AreEqual(3, DemoReport.GetCounter("total_respawns"),
                "respawn counting must happen immediately after each manager activation");

            HerdView[] bots = { lion, hedgehog, koala };
            for (int i = 0; i < bots.Length; i++)
            {
                Assert.AreEqual(retainedPositions[i], bots[i].LeaderPosition,
                    "failed placement must retain the existing position");
                Assert.IsTrue(bots[i].Visible, $"bot {i} must be visible immediately after reactivation");
                Assert.IsTrue(bots[i].IsSpawnProtected, $"bot {i} must receive a fresh protection window");
                bots[i].TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds * 0.5f);
                Assert.IsTrue(bots[i].IsSpawnProtected, $"bot {i} must receive the full window");
                bots[i].TickSpawnProtection(GameConstants.EnemyActivationProtectionSeconds * 0.5f);
                Assert.IsFalse(bots[i].IsSpawnProtected);
            }
        }

        [Test]
        public void ProcessPendingBotRespawns_WithoutManagerPreservesReadyEntriesAndDoesNotCount()
        {
            var botObject = new GameObject("UnmanagedBot");
            _spawned.Add(botObject);
            HerdView bot = botObject.AddComponent<HerdView>();
            bot.SetEnemyType(EnemyType.Lion);
            bot.Visible = false;
            var ctx = new GameContext
            {
                BotManager = null,
                State = new RoundState { ElapsedTime = 5f },
            };
            ctx.PendingBotRespawns.Add((bot, 5f));
            var captured = new List<string>();
            CapyTestLog.PrintAction = line => captured.Add(line);
            CapyTestLog.Enable();

            new BotAIOrchestrator().ProcessPendingBotRespawns(ctx);

            Assert.AreEqual(1, ctx.PendingBotRespawns.Count,
                "without a manager, ready entries must remain pending for a later real activation");
            Assert.IsFalse(bot.Visible);
            Assert.AreEqual(0, captured.Count);
            Assert.AreEqual(0, DemoReport.GetCounter("total_respawns"));
        }

        private BotManager BuildManager()
        {
            GameObject botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            Assert.IsNotNull(botPrefab, $"missing {BotPrefabPath}");
            var container = new GameObject("RespawnOrder_Bots");
            _spawned.Add(container);
            var manager = new BotManager(botPrefab, container.transform, (clearance, avoid, avoidRadius, margin) => null);
            manager.SetBoundsUnits(ArenaDefinition.DefaultWorldBoundsUnits);
            return manager;
        }

        private static HerdView SpawnBot(BotManager manager, EnemyType type, Vector2 position)
        {
            manager.SpawnBotAt(position, 1f, 1f, type);
            return manager.Bots[manager.Count - 1];
        }
    }
}
