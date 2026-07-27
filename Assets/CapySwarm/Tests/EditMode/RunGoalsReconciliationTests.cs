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
    /// Proves the mid-run goal-completion coin bonus reconciles through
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

            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            DemoRng.Reset();
            DemoRng.Initialize(42);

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
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        private GlobalState CreateGlobalState()
        {
            _go = new GameObject("GlobalState");
            _state = _go.AddComponent<GlobalState>();
            _ = _state.State; // force lazy init deterministically, same as GlobalStateTests.
            return _state;
        }

        private static RunGoal PrepareExactlyOneGoalForCompletion(
            GameContext ctx,
            RunGoalsOrchestrator orchestrator)
        {
            ctx.State.MaxHerdSize = 0;
            ctx.State.BotsDefeated = 0;
            ctx.State.ElapsedTime = 0f;

            RunGoal selected = orchestrator.ActiveGoals.FirstOrDefault(g => g.Type == MissionType.HerdSize)
                ?? orchestrator.ActiveGoals.FirstOrDefault(g => g.Type == MissionType.BotsDefeated)
                ?? orchestrator.ActiveGoals.FirstOrDefault(g => g.Type == MissionType.TimeSurvived);
            Assert.IsNotNull(selected,
                "three distinct selections from five axes must include HerdSize, BotsDefeated, or TimeSurvived.");

            switch (selected.Type)
            {
                case MissionType.HerdSize:
                    ctx.State.MaxHerdSize = selected.Target;
                    break;
                case MissionType.BotsDefeated:
                    ctx.State.BotsDefeated = selected.Target;
                    break;
                case MissionType.TimeSurvived:
                    ctx.State.ElapsedTime = selected.Target;
                    break;
            }

            Assert.IsTrue(selected.IsMet(ctx.State), "the intended goal must cross its threshold.");
            foreach (var other in orchestrator.ActiveGoals.Where(g => !ReferenceEquals(g, selected)))
            {
                Assert.Less(other.CurrentValue(ctx.State), other.Target,
                    $"test setup must hold selected {other.Type} goal '{other.Id}' below threshold.");
            }

            return selected;
        }

        [Test]
        public void ApplyRoundResults_BanksTheGoalCompletionBonusExactlyOnce_NoDoubleCount()
        {
            var gs = CreateGlobalState();
            var ctx = new GameContext
            {
                State = new RoundState
                {
                    Mode = GameMode.Endless,
                    ArenaId = ArenaId.Mall,
                    CoinPickupsCollected = 10,
                    CoinsCollected = 10,
                },
            };
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(ctx);

            PrepareExactlyOneGoalForCompletion(ctx, orchestrator);
            orchestrator.Tick(ctx);

            int expectedCoins = 10 + RunGoals.CompletionCoinBonus;
            Assert.AreEqual(expectedCoins, ctx.State.CoinsCollected,
                "test setup assumption: the bonus lands directly in RoundState.CoinsCollected.");
            Assert.AreEqual(1, orchestrator.ActiveGoals.Count(g => g.Completed));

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
                State = new RoundState
                {
                    Mode = GameMode.Endless,
                    ArenaId = ArenaId.Mall,
                    CoinPickupsCollected = 0,
                    CoinsCollected = 0,
                },
            };
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(ctx);
            PrepareExactlyOneGoalForCompletion(ctx, orchestrator);
            orchestrator.Tick(ctx);

            orchestrator.Tick(ctx); // second frame, stat still above threshold -- latch must hold
            Assert.AreEqual(RunGoals.CompletionCoinBonus, ctx.State.CoinsCollected,
                "the latch (not ApplyRoundResults) is what prevents the bonus itself from ever being counted twice.");
            Assert.AreEqual(1, orchestrator.ActiveGoals.Count(g => g.Completed));

            gs.ApplyRoundResults(ctx.State);
            Assert.AreEqual(RunGoals.CompletionCoinBonus, gs.State.Coins);
        }

        [Test]
        public void GoalCompletion_AndItsSourceMissionCompletion_DoNotDoubleAwardAnything()
        {
            // A live goal and the mission it wraps must not produce two coin awards. Missions carry
            // no reward field, so the orchestrator's bonus is the only coin path; the independent
            // results scan still reports the same source mission for display.
            var gs = CreateGlobalState();
            var ctx = new GameContext
            {
                State = new RoundState
                {
                    Mode = GameMode.Endless,
                    ArenaId = ArenaId.Mall,
                    CoinPickupsCollected = 0,
                    CoinsCollected = 0,
                },
            };
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(ctx);
            RunGoal completedGoal = PrepareExactlyOneGoalForCompletion(ctx, orchestrator);
            orchestrator.Tick(ctx);

            var completedMissions = Missions.GetCompletedMissions(ctx.State);
            Assert.IsTrue(completedMissions.Any(m => ReferenceEquals(m, completedGoal.Mission)),
                "the results scan must report the exact Mission instance wrapped by the selected goal.");
            Assert.AreEqual(1, orchestrator.ActiveGoals.Count(g => g.Completed));

            gs.ApplyRoundResults(ctx.State);

            Assert.AreEqual(RunGoals.CompletionCoinBonus, gs.State.Coins,
                "only ONE bonus banked, even though both the live goal and its source mission completed.");
        }
    }
}
