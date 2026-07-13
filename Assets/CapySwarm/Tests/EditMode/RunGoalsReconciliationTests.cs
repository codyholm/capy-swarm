namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Services;
    using CapySwarm.Types;

    /// <summary>
    /// <see cref="GlobalState.ApplyRoundResults"/> exactly once, with no double-count -- the bonus
    /// lands directly in <c>RoundState.CoinsCollected</c> (RunGoalsOrchestratorTests pins that part),
    /// and this file pins that the SAME field is what ApplyRoundResults banks, exactly once, and that
    /// the results-screen's independent Missions.GetCompletedMissions scan still reports the goal's
    /// source mission complete without any second coin-award path (Missions carry no reward field
    /// today -- RunGoalsOrchestrator's bonus is the only one). Same GlobalState/SavePathProvider
    /// isolation recipe as GlobalStateTests.
    /// </summary>
    [TestFixture]
    public class RunGoalsReconciliationTests
    {
        private string _tempDir;
        private GameObject _go;
        private GlobalState _state;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_rungoals_reconciliation_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) UnityEngine.Object.DestroyImmediate(_go);
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        private GlobalState CreateGlobalState()
        {
            _go = new GameObject("GlobalState");
            _state = _go.AddComponent<GlobalState>();
            _ = _state.State; // force lazy init deterministically, same as GlobalStateTests.
            return _state;
        }

        [Test]
        public void ApplyRoundResults_BanksTheGoalCompletionBonusExactlyOnce_NoDoubleCount()
        {
            var gs = CreateGlobalState();
            var ctx = new GameContext
            {
                State = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall, CoinsCollected = 10 },
            };
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(ctx);

            ctx.State.MaxHerdSize = 25; // completes herd_25_any mid-run
            orchestrator.Tick(ctx);

            int expectedCoins = 10 + RunGoals.CompletionCoinBonus;
            Assert.AreEqual(expectedCoins, ctx.State.CoinsCollected,
                "test setup assumption: the bonus lands directly in RoundState.CoinsCollected.");

            gs.ApplyRoundResults(ctx.State);

            Assert.AreEqual(expectedCoins, gs.State.Coins,
                "ApplyRoundResults must bank RoundState.CoinsCollected (bonus included) exactly once -- no separate ledger double-adds it.");
            Assert.AreEqual(expectedCoins, SaveService.Load().Coins);
        }

        [Test]
        public void ApplyRoundResults_CallingTwice_StillOnlyAddsTheBonusOnce_NotAgainOnTheSecondCall()
        {
            // GlobalState.ApplyRoundResults is documented NOT idempotent -- the guard is the caller
            // (RoundFlowOrchestrator checks state.IsGameOver before ever reaching it). This pins that
            // RunGoalsOrchestrator itself never re-adds the bonus into CoinsCollected on a second
            // pass, so a caller that (incorrectly) applied results twice would double the ORIGINAL
            // coins, never the goal bonus a second time over.
            var gs = CreateGlobalState();
            var ctx = new GameContext
            {
                State = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall, CoinsCollected = 0 },
            };
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(ctx);
            ctx.State.MaxHerdSize = 25;
            orchestrator.Tick(ctx);

            orchestrator.Tick(ctx); // second frame, stat still above threshold -- latch must hold
            Assert.AreEqual(RunGoals.CompletionCoinBonus, ctx.State.CoinsCollected,
                "the latch (not ApplyRoundResults) is what prevents the bonus itself from ever being counted twice.");

            gs.ApplyRoundResults(ctx.State);
            Assert.AreEqual(RunGoals.CompletionCoinBonus, gs.State.Coins);
        }

        [Test]
        public void GoalCompletion_AndItsSourceMissionCompletion_DoNotDoubleAwardAnything()
        {
            // "One system, not two" (plan Decision Log): a goal and the mission it was derived from
            // completing in the same run must not produce two coin awards. Missions carry no reward
            // field, so RunGoalsOrchestrator's bonus is the ONLY coin path -- this pins that the
            // results-screen's independent mission scan still reports the mission complete (for its
            // title-line display) with zero additional coin effect.
            var gs = CreateGlobalState();
            var ctx = new GameContext
            {
                State = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall, CoinsCollected = 0 },
            };
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(ctx);
            ctx.State.MaxHerdSize = 25;
            orchestrator.Tick(ctx);

            var completedMissions = Missions.GetCompletedMissions(ctx.State);
            Assert.IsTrue(completedMissions.Any(m => m.Id == "herd_25_any"),
                "the results screen's OWN mission scan must independently see the same mission complete.");

            gs.ApplyRoundResults(ctx.State);

            Assert.AreEqual(RunGoals.CompletionCoinBonus, gs.State.Coins,
                "only ONE bonus banked, even though both the live goal and its source mission completed.");
        }
    }
}
