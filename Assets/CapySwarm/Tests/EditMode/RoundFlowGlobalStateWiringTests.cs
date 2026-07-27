namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.TestTools;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Services;
    using CapySwarm.Types;

    /// <summary>
    /// The persistence/progression seam at <c>RoundFlowOrchestrator.EndRound</c>.
    /// Must be null-tolerant: the deterministic gameplay harness (DemoLab, PlayMode gameplay-suite)
    /// constructs a bare <see cref="RoundFlowOrchestrator"/> with no live
    /// <see cref="GlobalState"/> in the scene and must stay green with zero persistence side
    /// effects.
    /// </summary>
    [TestFixture]
    public class RoundFlowGlobalStateWiringTests
    {
        private string _tempDir;
        private GameObject _globalStateGO;

        [SetUp]
        public void SetUp()
        {
            // Defensive: see GlobalStateTests.SetUp for the full explanation - a stray singleton
            // from another fixture (or a lagging OnDestroy) must never leak into this one.
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_roundflow_globalstate_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (_globalStateGO != null) UnityEngine.Object.DestroyImmediate(_globalStateGO);
            // Belt-and-suspenders symmetric to SetUp's defensive clear (see its comment).
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        [Test]
        public void EndRound_WithNoGlobalStateInScene_DoesNotThrow()
        {
            Assert.IsNull(GlobalState.Instance, "precondition: no GlobalState instance should exist in this test process");

            var ctx = BuildContext();
            var orchestrator = new RoundFlowOrchestrator();

            Assert.DoesNotThrow(() => orchestrator.EndRound(ctx));
            Assert.IsTrue(ctx.State.IsGameOver);
        }

        [Test]
        public void EndRound_WithLiveGlobalState_AppliesRoundResultsAndPersists()
        {
            _globalStateGO = new GameObject("GlobalState");
            var globalState = _globalStateGO.AddComponent<GlobalState>();
            // Force lazy init deterministically - see GlobalState.State's doc comment: Awake()
            // DOES fire here, but it calls DontDestroyOnLoad, which throws outside Play Mode and
            // silently aborts the rest of Awake() - touching State runs the same idempotent
            // EnsureInitialized() through the (Application.isPlaying-guarded) getter path instead.
            _ = globalState.State;
            Assert.AreSame(globalState, GlobalState.Instance);

            var ctx = BuildContext();
            ctx.State.CoinsCollected = 25;
            var orchestrator = new RoundFlowOrchestrator();

            orchestrator.EndRound(ctx);

            Assert.AreEqual(25, GlobalState.Instance.State.Coins);
            Assert.IsTrue(GlobalState.Instance.State.EndlessBestScores.ContainsKey(ArenaId.Mall));
            Assert.AreEqual(25, SaveService.Load().Coins, "EndRound's GlobalState wiring must persist through the temp-dir seam");
        }

        // The no-GlobalState case surfaces a warning instead of silently
        // skipping persistence (the null-tolerant ?. behavior itself is unchanged and intentional).
        [Test]
        public void EndRound_WithNoGlobalStateInScene_LogsWarning()
        {
            LogAssert.Expect(LogType.Warning, "[RoundFlow] No GlobalState — round results not persisted");

            var ctx = BuildContext();
            var orchestrator = new RoundFlowOrchestrator();

            orchestrator.EndRound(ctx);
        }

        // ApplyRoundResults itself documents that it is NOT
        // idempotent - EndRound's own state.IsGameOver guard is what prevents a second call from
        // ever reaching it for the same round.
        [Test]
        public void EndRound_CalledTwiceForSameRound_AppliesResultsOnlyOnce()
        {
            _globalStateGO = new GameObject("GlobalState");
            var globalState = _globalStateGO.AddComponent<GlobalState>();
            _ = globalState.State;

            var ctx = BuildContext();
            ctx.State.CoinsCollected = 25;
            var orchestrator = new RoundFlowOrchestrator();

            orchestrator.EndRound(ctx);
            orchestrator.EndRound(ctx); // second call: state.IsGameOver is already true, must no-op

            Assert.AreEqual(25, GlobalState.Instance.State.Coins, "a second EndRound for the same round must not re-award coins");
            Assert.AreEqual(1, GlobalState.Instance.State.EndlessBestScores[ArenaId.Mall].Count,
                "a second EndRound for the same round must not re-record the score");
        }

        private GameContext BuildContext()
        {
            return new GameContext
            {
                PlayerHerd = null,
                BotManager = null,
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    MaxHerdSize = 5,
                    BotsDefeated = 2,
                },
            };
        }
    }
}
