namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;

    /// <summary>
    ///
    /// <see cref="GameContext.PendingBotRespawns"/> was a <c>Dictionary&lt;HerdView, float&gt;</c>, whose
    /// iteration order followed <c>UnityEngine.Object.GetHashCode()</c> (instance-ID) buckets —
    /// non-deterministic across runs (the exact class the codebase eliminated elsewhere via
    /// <c>List&lt;(HerdView, float)&gt;</c>, so <see cref="BotAIOrchestrator.ProcessPendingBotRespawns"/>
    /// respawns bots in the order they were defeated. This test pins that order: three bots scheduled
    /// (same dueTime, simultaneous readiness) in a chosen insertion order respawn in THAT order.
    /// </summary>
    [TestFixture]
    public sealed class RespawnOrderTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private bool _origCapyEnabled;
        private System.Action<string> _origPrintAction;

        [TearDown]
        public void TearDown()
        {
            CapyTestLog.PrintAction = _origPrintAction ?? (_ => { });
            CapyTestLog.Disable();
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
            // Three bots with distinct enemy types. HerdIds are assigned sequentially at construction
            // (an order we do NOT control and do NOT assert against); what we assert is the INSERTION
            // order into PendingBotRespawns, which must drive respawn processing.
            var lion = MakeBot(EnemyType.Lion);
            var hedgehog = MakeBot(EnemyType.Hedgehog);
            var koala = MakeBot(EnemyType.Koala);

            // Schedule in a deliberately chosen insertion order: lion, hedgehog, koala.
            var ctx = new GameContext
            {
                PlayerHerd = null,                       // playerPos falls back to zero
                BotManager = null,                        // RespawnBot no-ops (we observe order via the log)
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
            _origCapyEnabled = CapyTestLog.IsEnabled;
            _origPrintAction = CapyTestLog.PrintAction;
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
        }

        private HerdView MakeBot(EnemyType type)
        {
            var go = new GameObject($"Bot_{type}");
            _spawned.Add(go);
            var view = go.AddComponent<HerdView>();
            view.SetEnemyType(type); // also forces EnsureInitialized
            view.Visible = false;   // model a defeated (hidden) bot
            return view;
        }
    }
}
