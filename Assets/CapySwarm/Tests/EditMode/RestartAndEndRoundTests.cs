namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class RestartAndEndRoundTests
    {
        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";
        private const string BotPrefabPath = "Assets/CapySwarm/Content/Prefabs/Herd/Bot.prefab";

        private readonly List<Object> _spawned = new List<Object>();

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

        // ==================== restart must not stack arenas ====================

        [Test]
        public void LoadArena_SecondCall_FreesPreviousArenaInstance()
        {
            var registry = AssetDatabase.LoadAssetAtPath<ArenaRegistry>(RegistryPath);
            Assert.IsNotNull(registry, $"missing {RegistryPath}");
            var orchestrator = new RoundFlowOrchestrator();

            LoadedArena first = orchestrator.LoadArena(registry, ArenaId.Mall);
            Assert.IsNotNull(first?.Instance, "first LoadArena should instantiate the Mall arena");
            _spawned.Add(first.Instance);

            LoadedArena second = orchestrator.LoadArena(registry, ArenaId.Mall);
            Assert.IsNotNull(second?.Instance, "second LoadArena should instantiate a fresh Mall arena");
            _spawned.Add(second.Instance);

            Assert.IsTrue(first.Instance == null,
                "the previous arena instance must be freed on the next LoadArena (restart must not stack arenas)");
            Assert.IsTrue(second.Instance != null,
                "the new arena instance must be live after the second LoadArena");
        }

        // ==================== restart must reset the player herd ====================

        [Test]
        public void ResetToStartingSize_AfterGrowth_ResetsToHeroOnly()
        {
            var view = BuildPlayerHerd(initialFollowerCount: 0);
            view.Grow(5);
            Assert.AreEqual(6, view.TotalSize, "grow 5 → hero + 5 followers");

            view.ResetToStartingSize();

            Assert.AreEqual(1, view.TotalSize, "reset should return the herd to hero-only (starting size)");
            Assert.AreEqual(0, view.FollowerCount, "reset should clear followers grown during the round");
            Assert.AreEqual(Vector2.zero, view.TargetDirection, "reset should zero the movement direction");
        }

        [Test]
        public void ResetToStartingSize_AfterGrowth_ResetsToAuthoredInitialFollowerCount()
        {
            var view = BuildPlayerHerd(initialFollowerCount: 3);
            view.Grow(6);
            // The herd is larger than the authored starting size (Awake may build with the
            // SerializedObject-set _initialFollowerCount=3, then Grow(6) → 9 followers; or build
            // with 0 then Grow(6) → 6 — either way it's BEYOND the authored 3). Robust to Awake
            // timing: assert > authored, not an exact pre-reset total.
            Assert.Greater(view.FollowerCount, 3, "herd should grow beyond the authored count before reset");
            Assert.Greater(view.TotalSize, 4, "herd should be larger than the starting size before reset");

            view.ResetToStartingSize();

            Assert.AreEqual(4, view.TotalSize, "reset should return to the authored starting size (hero + 3)");
            Assert.AreEqual(3, view.FollowerCount, "reset should restore the authored initial follower count");
        }

        // ==================== game-over movement stop ====================

        [Test]
        public void EndRound_ZeroesPlayerHerdDirection()
        {
            var herd = BuildPlayerHerd(initialFollowerCount: 0);
            herd.SetDirection(new Vector2(1f, 0f));
            Assert.AreNotEqual(Vector2.zero, herd.TargetDirection, "precondition: herd is moving");

            var ctx = BuildContext(playerHerd: herd, botManager: null);
            var orchestrator = new RoundFlowOrchestrator();

            orchestrator.EndRound(ctx);

            Assert.IsTrue(ctx.State.IsGameOver, "EndRound should flag game over");
            Assert.AreEqual(Vector2.zero, herd.TargetDirection,
                "EndRound should zero the player herd direction so it stops drifting under results");
        }

        [Test]
        public void EndRound_ZeroesBotHerdDirections()
        {
            var botManager = BuildBotManagerWithOneBot(out HerdView bot);
            bot.SetDirectionGameplay(new Vector2(1f, 0f));
            Assert.AreNotEqual(Vector2.zero, bot.TargetDirection, "precondition: bot is moving");

            var ctx = BuildContext(playerHerd: null, botManager: botManager);
            var orchestrator = new RoundFlowOrchestrator();

            orchestrator.EndRound(ctx);

            Assert.AreEqual(Vector2.zero, bot.TargetDirection,
                "EndRound should zero bot herd directions so they stop drifting under results");
        }

        // ==================== helpers ====================

        private HerdView BuildPlayerHerd(int initialFollowerCount)
        {
            var go = new GameObject("PlayerHerd");
            _spawned.Add(go);
            var view = go.AddComponent<HerdView>();

            if (initialFollowerCount != 0)
            {
                // Author _initialFollowerCount (the starting size ResetToStartingSize targets) via
                // SerializedObject — Awake already ran with 0, so the body is built for 0 followers;
                // the field value is what the reset targets, which is what these tests exercise.
                var so = new SerializedObject(view);
                so.FindProperty("_initialFollowerCount").intValue = initialFollowerCount;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            view.SetDirection(new Vector2(1f, 0f)); // forces EnsureInitialized
            view.State.SetFootprints(64f, 64f);
            return view;
        }

        private BotManager BuildBotManagerWithOneBot(out HerdView bot)
        {
            var botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            Assert.IsNotNull(botPrefab, $"missing {BotPrefabPath}");
            var container = new GameObject("Bots");
            _spawned.Add(container);

            var bm = new BotManager(
                botPrefab,
                container.transform,
                (clearance, avoidPoints, avoidRadius, margin) => (Vector2?)new Vector2(100f, 100f));
            bm.SetBoundsUnits(ArenaDefinition.DefaultWorldBoundsUnits);
            bm.SpawnBotAt(new Vector2(100f, 100f), 1f, 1f, null);
            Assert.AreEqual(1, bm.Count, "one bot should be spawned");
            bot = bm.Bots[0];
            Assert.IsNotNull(bot, "the spawned bot should have a HerdView");
            return bm;
        }

        private GameContext BuildContext(HerdView playerHerd, BotManager botManager)
        {
            return new GameContext
            {
                PlayerHerd = playerHerd,
                BotManager = botManager,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    MaxHerdSize = 0,
                    ArenaConfig = new ArenaConfig
                    {
                        Id = ArenaId.Mall,
                        Width = 9720f,
                        Height = 9720f,
                    },
                },
            };
        }
    }
}
