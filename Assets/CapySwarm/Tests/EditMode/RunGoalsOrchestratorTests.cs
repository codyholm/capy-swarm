namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using NUnit.Framework;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;
    using CapySwarm.UI;

    /// <summary>
    /// Frame-step wiring for <see cref="RunGoalsOrchestrator"/> -- round-start
    /// selection, per-frame completion detection, the completion coin bonus, CAPYTEST telemetry, and
    /// the Endless-only mode guard (mirroring <c>AbilitiesOrchestrator</c>'s own top-of-method guard).
    /// The pure selection/latch rules themselves are covered in RunGoalsTests; the
    /// GlobalState.ApplyRoundResults reconciliation (no double-count) is covered separately in
    /// RunGoalsReconciliationTests, which needs the heavier GlobalState/SavePathProvider setup.
    /// </summary>
    [TestFixture]
    public class RunGoalsOrchestratorTests
    {
        private const int SelectionSeed = 42;

        [SetUp]
        public void SetUp()
        {
            // Same isolation convention as AbilityEvolutionTests/CapyTestLogTests: no-op the Unity
            // print sink and start disabled so a failing test can't leak an enabled logger forward.
            CapyTestLog.PrintAction = _ => { };
            CapyTestLog.Disable();

            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            DemoRng.Reset();
            DemoRng.Initialize(SelectionSeed);
        }

        [TearDown]
        public void TearDown()
        {
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = _ => { };
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            DemoReport.Enable(null);
        }

        private static GameContext BuildContext(GameMode mode = GameMode.Endless, ArenaId arenaId = ArenaId.Mall)
        {
            return new GameContext { State = new RoundState { Mode = mode, ArenaId = arenaId } };
        }

        private static RunGoal PrepareExactlyOneGoalForCompletion(
            GameContext ctx,
            IReadOnlyList<RunGoal> activeGoals)
        {
            ctx.State.MaxHerdSize = 0;
            ctx.State.BotsDefeated = 0;
            ctx.State.CoinPickupsCollected = 0;
            ctx.State.CoinsCollected = 0;
            ctx.State.ElapsedTime = 0f;

            RunGoal selected = activeGoals.FirstOrDefault(g => g.Type == MissionType.HerdSize)
                ?? activeGoals.FirstOrDefault(g => g.Type == MissionType.BotsDefeated)
                ?? activeGoals.FirstOrDefault(g => g.Type == MissionType.TimeSurvived);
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
            foreach (var other in activeGoals.Where(g => !ReferenceEquals(g, selected)))
            {
                Assert.Less(other.CurrentValue(ctx.State), other.Target,
                    $"test setup must hold selected {other.Type} goal '{other.Id}' below threshold.");
            }

            return selected;
        }

        private static void PrepareAllGoalsForCompletion(
            GameContext ctx,
            IReadOnlyList<RunGoal> activeGoals)
        {
            ctx.State.MaxHerdSize = 0;
            ctx.State.BotsDefeated = 0;
            ctx.State.CoinPickupsCollected = 0;
            ctx.State.CoinsCollected = 0;
            ctx.State.ElapsedTime = 0f;

            foreach (var goal in activeGoals)
            {
                switch (goal.Type)
                {
                    case MissionType.Score:
                        int remainingScore = goal.Target
                            - GameConstants.CalculateScore(ctx.State.MaxHerdSize, ctx.State.BotsDefeated);
                        if (remainingScore > 0)
                            ctx.State.MaxHerdSize += (remainingScore + 9) / 10;
                        break;
                    case MissionType.HerdSize:
                        ctx.State.MaxHerdSize = Math.Max(ctx.State.MaxHerdSize, goal.Target);
                        break;
                    case MissionType.BotsDefeated:
                        ctx.State.BotsDefeated = Math.Max(ctx.State.BotsDefeated, goal.Target);
                        break;
                    case MissionType.Coins:
                        ctx.State.CoinPickupsCollected = Math.Max(ctx.State.CoinPickupsCollected, goal.Target);
                        ctx.State.CoinsCollected = Math.Max(ctx.State.CoinsCollected, goal.Target);
                        break;
                    case MissionType.TimeSurvived:
                        ctx.State.ElapsedTime = Math.Max(ctx.State.ElapsedTime, goal.Target);
                        break;
                }
            }

            Assert.IsTrue(activeGoals.All(g => g.IsMet(ctx.State)),
                "test setup must cross every selected goal before the multi-completion tick.");
        }

        // ==================== round-start selection ====================

        [Test]
        public void SelectFor_EndlessMode_SelectsUpToThreeGoals()
        {
            var ctx = BuildContext(GameMode.Endless);
            var orchestrator = new RunGoalsOrchestrator();

            orchestrator.SelectFor(ctx);

            Assert.AreEqual(3, orchestrator.ActiveGoals.Count);
        }

        [Test]
        public void SelectFor_EndlessMode_UsesAndAdvancesTheSharedSeededStream()
        {
            var ctx = BuildContext(GameMode.Endless);
            var expectedRng = new Random(SelectionSeed);
            var expectedGoals = RunGoals.SelectGoals(ctx.State, expectedRng);
            int expectedNextValue = expectedRng.Next();
            var orchestrator = new RunGoalsOrchestrator();

            orchestrator.SelectFor(ctx);

            CollectionAssert.AreEqual(
                expectedGoals.Select(g => g.Id).ToList(),
                orchestrator.ActiveGoals.Select(g => g.Id).ToList());
            Assert.AreEqual(expectedNextValue, DemoRng.Shared.Next(),
                "Runtime must consume the three Core selection draws from GameRng.Shared.");
        }

        [Test]
        public void SelectFor_ArcadeMode_SelectsAndEmitsNoGoalsWithoutAdvancingSharedRng()
        {
            var lines = new List<string>();
            CapyTestLog.PrintAction = lines.Add;
            CapyTestLog.Enable();
            var ctx = BuildContext(GameMode.Arcade);
            int expectedFirstValue = new Random(SelectionSeed).Next();
            var orchestrator = new RunGoalsOrchestrator();

            orchestrator.SelectFor(ctx);

            Assert.AreEqual(0, orchestrator.ActiveGoals.Count,
                "run goals are Endless-only, mirroring AbilitiesOrchestrator's mode guard.");
            Assert.AreEqual(0, lines.Count);
            Assert.AreEqual(expectedFirstValue, DemoRng.Shared.Next());
        }

        [Test]
        public void SelectFor_NullState_DoesNotThrow_LeavesActiveGoalsEmpty()
        {
            var orchestrator = new RunGoalsOrchestrator();

            Assert.DoesNotThrow(() => orchestrator.SelectFor(new GameContext()));
            Assert.AreEqual(0, orchestrator.ActiveGoals.Count);
        }

        [Test]
        public void SelectFor_ReplacesPreviousRoundsGoals()
        {
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(BuildContext(GameMode.Endless));
            Assert.AreEqual(3, orchestrator.ActiveGoals.Count, "test setup assumption.");

            // A restart into Arcade must clear the previous round's Endless goals, not accumulate.
            orchestrator.SelectFor(BuildContext(GameMode.Arcade));

            Assert.AreEqual(0, orchestrator.ActiveGoals.Count);
        }

        [Test]
        public void SelectFor_EmitsGoalSelectedPerSelectedGoal()
        {
            var lines = new List<string>();
            CapyTestLog.PrintAction = lines.Add;
            CapyTestLog.Enable();

            var ctx = BuildContext(GameMode.Endless);
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(ctx);

            Assert.AreEqual(3, lines.Count);
            Assert.IsTrue(lines.All(l => l.Contains("event=goal_selected")));
            for (int i = 0; i < orchestrator.ActiveGoals.Count; i++)
            {
                RunGoal goal = orchestrator.ActiveGoals[i];
                StringAssert.Contains($"goal_id={goal.Id}", lines[i]);
                StringAssert.Contains($"axis={goal.Type}", lines[i]);
                StringAssert.Contains($"threshold={goal.Target}", lines[i]);
            }
        }

        // ==================== per-frame completion, coin bonus, telemetry ====================

        [Test]
        public void Tick_ThresholdCrossed_AppliesCoinBonusExactlyOnce_AndEmitsGoalCompleted()
        {
            var lines = new List<string>();
            CapyTestLog.PrintAction = lines.Add;
            CapyTestLog.Enable();

            var ctx = BuildContext(GameMode.Endless);
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(ctx);
            DemoReport.Enable("memory://goal-balance.json");
            DemoReport.Begin("mall", "endless", seed: SelectionSeed, runSeconds: 12);
            lines.Clear(); // isolate from the 3 goal_selected lines above

            RunGoal completingGoal = PrepareExactlyOneGoalForCompletion(ctx, orchestrator.ActiveGoals);
            int coinsBeforeCompletion = ctx.State.CoinsCollected;
            ctx.DemoFrameCount = 42;
            ctx.State.ElapsedTime = 12.5f;
            if (completingGoal.Type == MissionType.TimeSurvived)
                ctx.State.ElapsedTime = completingGoal.Target;

            orchestrator.Tick(ctx);

            Assert.AreEqual(coinsBeforeCompletion + RunGoals.CompletionCoinBonus, ctx.State.CoinsCollected);
            Assert.AreEqual(1, lines.Count);
            StringAssert.Contains("event=goal_completed", lines[0]);
            StringAssert.Contains($"goal_id={completingGoal.Id}", lines[0]);
            StringAssert.Contains("frame=42", lines[0]);
            StringAssert.Contains($"bonus={RunGoals.CompletionCoinBonus}", lines[0]);
            Assert.AreEqual(1, orchestrator.ActiveGoals.Count(g => g.Completed));
            var balanceEvents = GetBalanceEvents();
            Assert.AreEqual(1, balanceEvents.Count);
            Assert.AreEqual("goal_completed", balanceEvents[0]["event"]);
            Assert.AreEqual(completingGoal.Id, balanceEvents[0]["goal_id"]);
            Assert.AreEqual(RunGoals.CompletionCoinBonus, balanceEvents[0]["bonus"]);

            lines.Clear();
            foreach (var other in orchestrator.ActiveGoals.Where(g => !ReferenceEquals(g, completingGoal)))
            {
                Assert.Less(other.CurrentValue(ctx.State), other.Target,
                    $"the completion bonus must not push selected {other.Type} goal '{other.Id}' over threshold.");
            }
            orchestrator.Tick(ctx);

            Assert.AreEqual(0, lines.Count);
            Assert.AreEqual(coinsBeforeCompletion + RunGoals.CompletionCoinBonus, ctx.State.CoinsCollected,
                "the coin bonus must not double-apply on subsequent ticks after the goal already completed.");
        }

        [Test]
        public void Tick_MultipleGoalsCompleteSameFrame_AppliesBonusPerGoal()
        {
            var ctx = BuildContext(GameMode.Endless);
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(ctx);
            PrepareAllGoalsForCompletion(ctx, orchestrator.ActiveGoals);
            int coinsBefore = ctx.State.CoinsCollected;
            int completionCount = orchestrator.ActiveGoals.Count;

            orchestrator.Tick(ctx);

            Assert.AreEqual(
                coinsBefore + (RunGoals.CompletionCoinBonus * completionCount),
                ctx.State.CoinsCollected);
            Assert.IsTrue(orchestrator.ActiveGoals.All(g => g.Completed));
        }

        [Test]
        public void Tick_NonCoinBonus_DoesNotAdvanceCoinsGoalUntilPickupCountReachesTarget()
        {
            var ctx = BuildContext(GameMode.Endless);
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(ctx);

            RunGoal coinsGoal = orchestrator.ActiveGoals.Single(g => g.Type == MissionType.Coins);
            RunGoal nonCoinGoal = orchestrator.ActiveGoals.FirstOrDefault(g => g.Type == MissionType.HerdSize)
                ?? orchestrator.ActiveGoals.FirstOrDefault(g => g.Type == MissionType.BotsDefeated)
                ?? orchestrator.ActiveGoals.FirstOrDefault(g => g.Type == MissionType.TimeSurvived);
            Assert.IsNotNull(nonCoinGoal, "test seed must select an independently completable non-coin goal.");

            ctx.State.MaxHerdSize = 0;
            ctx.State.BotsDefeated = 0;
            ctx.State.ElapsedTime = 0f;
            ctx.State.CoinPickupsCollected = coinsGoal.Target - 1;
            ctx.State.CoinsCollected = coinsGoal.Target - 1;
            switch (nonCoinGoal.Type)
            {
                case MissionType.HerdSize:
                    ctx.State.MaxHerdSize = nonCoinGoal.Target;
                    break;
                case MissionType.BotsDefeated:
                    ctx.State.BotsDefeated = nonCoinGoal.Target;
                    break;
                case MissionType.TimeSurvived:
                    ctx.State.ElapsedTime = nonCoinGoal.Target;
                    break;
            }

            Assert.IsTrue(nonCoinGoal.IsMet(ctx.State));
            Assert.IsFalse(coinsGoal.IsMet(ctx.State));
            foreach (RunGoal other in orchestrator.ActiveGoals.Where(g => !ReferenceEquals(g, nonCoinGoal)))
            {
                Assert.Less(other.CurrentValue(ctx.State), other.Target,
                    $"test setup must hold selected {other.Type} goal '{other.Id}' below threshold.");
            }

            int coinsBeforeReward = ctx.State.CoinsCollected;
            orchestrator.Tick(ctx);

            Assert.IsTrue(nonCoinGoal.Completed);
            Assert.AreEqual(1, orchestrator.ActiveGoals.Count(g => g.Completed));
            Assert.AreEqual(coinsBeforeReward + RunGoals.CompletionCoinBonus, ctx.State.CoinsCollected);
            Assert.AreEqual(coinsGoal.Target - 1, ctx.State.CoinPickupsCollected);
            Assert.AreEqual(coinsGoal.Target - 1, coinsGoal.CurrentValue(ctx.State));
            Assert.AreEqual($"{coinsGoal.Target - 1}/{coinsGoal.Target}",
                GoalChipFlow.Project(coinsGoal, ctx.State).ProgressText);
            Assert.IsFalse(coinsGoal.Completed);

            orchestrator.Tick(ctx);

            Assert.AreEqual(coinsBeforeReward + RunGoals.CompletionCoinBonus, ctx.State.CoinsCollected);
            Assert.AreEqual(coinsGoal.Target - 1, ctx.State.CoinPickupsCollected);
            Assert.IsFalse(coinsGoal.Completed);
            Assert.AreEqual(1, orchestrator.ActiveGoals.Count(g => g.Completed));

            ctx.State.CoinPickupsCollected = coinsGoal.Target;
            ctx.State.CoinsCollected++;
            int coinsBeforeCoinsGoalReward = ctx.State.CoinsCollected;
            orchestrator.Tick(ctx);

            Assert.IsTrue(coinsGoal.Completed);
            Assert.AreEqual(coinsBeforeCoinsGoalReward + RunGoals.CompletionCoinBonus, ctx.State.CoinsCollected);
            Assert.AreEqual(2, orchestrator.ActiveGoals.Count(g => g.Completed));

            orchestrator.Tick(ctx);

            Assert.AreEqual(coinsBeforeCoinsGoalReward + RunGoals.CompletionCoinBonus, ctx.State.CoinsCollected,
                "the Coins goal must award its completion bonus exactly once.");
            Assert.AreEqual(2, orchestrator.ActiveGoals.Count(g => g.Completed));
        }

        [Test]
        public void Tick_ArcadeMode_NeverEvaluatesOrAwardsCoins_EvenIfGoalsWereSomehowActive()
        {
            // Simulates a hypothetical mid-round mode flip to prove Tick carries its OWN guard
            // (AbilitiesOrchestrator's precedent: every mutation method re-checks Mode, not just the
            // once-per-round bootstrap call) rather than relying solely on SelectFor never populating
            // ActiveGoals for Arcade.
            var ctx = BuildContext(GameMode.Endless);
            var orchestrator = new RunGoalsOrchestrator();
            orchestrator.SelectFor(ctx);
            Assert.AreEqual(3, orchestrator.ActiveGoals.Count, "test setup assumption: Endless selection must populate goals.");

            ctx.State.Mode = GameMode.Arcade;
            ctx.State.MaxHerdSize = 999;
            ctx.State.BotsDefeated = 999;
            ctx.State.CoinPickupsCollected = 999;
            ctx.State.CoinsCollected = 999;
            ctx.State.ElapsedTime = 999f;
            int coinsBefore = ctx.State.CoinsCollected;

            orchestrator.Tick(ctx);

            Assert.AreEqual(coinsBefore, ctx.State.CoinsCollected);
            Assert.IsTrue(orchestrator.ActiveGoals.All(g => !g.Completed),
                "Arcade guard must block evaluation, not just selection.");
        }

        [Test]
        public void Tick_NoActiveGoals_DoesNotThrow()
        {
            var ctx = BuildContext(GameMode.Endless); // SelectFor never called -- ActiveGoals stays empty
            var orchestrator = new RunGoalsOrchestrator();

            Assert.DoesNotThrow(() => orchestrator.Tick(ctx));
        }

        [Test]
        public void Tick_NullState_DoesNotThrow()
        {
            var orchestrator = new RunGoalsOrchestrator();

            Assert.DoesNotThrow(() => orchestrator.Tick(new GameContext()));
        }

        private static List<Dictionary<string, object>> GetBalanceEvents()
        {
            FieldInfo field = typeof(DemoReport).GetField(
                "_balanceEvents", BindingFlags.NonPublic | BindingFlags.Static);
            return (List<Dictionary<string, object>>)field.GetValue(null);
        }
    }
}
