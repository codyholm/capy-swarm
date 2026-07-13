namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using NUnit.Framework;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;

    /// <summary>
    /// selection, per-frame completion detection, the placeholder coin bonus, CAPYTEST telemetry, and
    /// the Endless-only mode guard (mirroring <c>AbilitiesOrchestrator</c>'s own top-of-method guard).
    /// The pure selection/latch rules themselves are covered in RunGoalsTests; the
    /// GlobalState.ApplyRoundResults reconciliation (no double-count) is covered separately in
    /// RunGoalsReconciliationTests, which needs the heavier GlobalState/SavePathProvider setup.
    /// </summary>
    [TestFixture]
    public class RunGoalsOrchestratorTests
    {
        [SetUp]
        public void SetUp()
        {
            // Same isolation convention as AbilityEvolutionTests/CapyTestLogTests: no-op the Unity
            // print sink and start disabled so a failing test can't leak an enabled logger forward.
            CapyTestLog.PrintAction = _ => { };
            CapyTestLog.Disable();
        }

        [TearDown]
        public void TearDown()
        {
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = _ => { };
        }

        private static GameContext BuildContext(GameMode mode = GameMode.Endless, ArenaId arenaId = ArenaId.Mall)
        {
            return new GameContext { State = new RoundState { Mode = mode, ArenaId = arenaId } };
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
        public void SelectFor_ArcadeMode_SelectsNoGoals()
        {
            var ctx = BuildContext(GameMode.Arcade);
            var orchestrator = new RunGoalsOrchestrator();

            orchestrator.SelectFor(ctx);

            Assert.AreEqual(0, orchestrator.ActiveGoals.Count,
                "run goals are Endless-only, mirroring AbilitiesOrchestrator's mode guard.");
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
            Assert.IsTrue(lines.Any(l => l.Contains("goal_id=score_500_any") && l.Contains("axis=Score") && l.Contains("threshold=500")));
            Assert.IsTrue(lines.Any(l => l.Contains("goal_id=herd_25_any") && l.Contains("axis=HerdSize") && l.Contains("threshold=25")));
            Assert.IsTrue(lines.Any(l => l.Contains("goal_id=bots_5_any") && l.Contains("axis=BotsDefeated") && l.Contains("threshold=5")));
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
            lines.Clear(); // isolate from the 3 goal_selected lines above

            int coinsBeforeCompletion = ctx.State.CoinsCollected;
            ctx.State.MaxHerdSize = 25; // crosses herd_25_any's threshold
            ctx.DemoFrameCount = 42;
            ctx.State.ElapsedTime = 12.5f;

            orchestrator.Tick(ctx);

            Assert.AreEqual(coinsBeforeCompletion + RunGoals.CompletionCoinBonus, ctx.State.CoinsCollected);
            Assert.AreEqual(1, lines.Count);
            StringAssert.Contains("event=goal_completed", lines[0]);
            StringAssert.Contains("goal_id=herd_25_any", lines[0]);
            StringAssert.Contains("frame=42", lines[0]);
            StringAssert.Contains($"bonus={RunGoals.CompletionCoinBonus}", lines[0]);

            // A later frame where the stat is still (or further) above threshold must NOT re-fire.
            // 40, not 999 -- MaxHerdSize also feeds the Score axis (CalculateScore = herd*10 +
            // bots*20), and 999 would legitimately cross score_500_any's threshold too, adding a
            // SECOND, real completion on top of the one under test (the exact hazard
            // Tick_MultipleGoalsCompleteSameFrame already dodges below). 40 stays well above
            // herd_25_any's threshold while keeping score at 400, under 500.
            lines.Clear();
            ctx.State.MaxHerdSize = 40;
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
            int coinsBefore = ctx.State.CoinsCollected;

            // Cross herd_25_any AND bots_5_any in the same tick (neither pushes Score's shared
            // formula past score_500_any's threshold, so that third goal stays uncompleted).
            ctx.State.MaxHerdSize = 25;
            ctx.State.BotsDefeated = 5;

            orchestrator.Tick(ctx);

            Assert.AreEqual(coinsBefore + (RunGoals.CompletionCoinBonus * 2), ctx.State.CoinsCollected);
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
            ctx.State.MaxHerdSize = 999; // would otherwise complete herd_25_any (ActiveGoals[1])
            int coinsBefore = ctx.State.CoinsCollected;

            orchestrator.Tick(ctx);

            Assert.AreEqual(coinsBefore, ctx.State.CoinsCollected);
            Assert.IsFalse(orchestrator.ActiveGoals[1].Completed, "Arcade guard must block evaluation, not just selection.");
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
    }
}
