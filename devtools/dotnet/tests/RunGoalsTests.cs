namespace CapySwarm.Tests
{
    using System.Linq;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// <see cref="RunGoals"/>/<see cref="RunGoal"/>. No frame-order/telemetry/coin-bonus wiring here --
    /// see RunGoalsOrchestratorTests for that (Orchestrators.RunGoalsOrchestrator).
    /// </summary>
    [TestSuite]
    public class RunGoalsTests
    {
        // ==================== selection: per-axis first-uncompleted rule ====================

        [TestCase]
        public void SelectGoals_EndlessFreshState_PicksFirstMissionPerAxisInListOrder()
        {
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };

            var goals = RunGoals.SelectGoals(state);

            AssertInt(goals.Count).IsEqual(3);
            AssertString(goals[0].Id).IsEqual("score_500_any"); // first Score mission visible to Endless (score_300_arcade is Arcade-only)
            AssertString(goals[1].Id).IsEqual("herd_25_any");   // first HerdSize mission
            AssertString(goals[2].Id).IsEqual("bots_5_any");    // first BotsDefeated mission
        }

        [TestCase]
        public void SelectGoals_ArcadeFreshState_UsesTheArcadeOnlyScoreMissionFirst()
        {
            var state = new RoundState { Mode = GameMode.Arcade, ArenaId = ArenaId.Mall };

            var goals = RunGoals.SelectGoals(state);

            AssertInt(goals.Count).IsEqual(3);
            AssertString(goals[0].Id).IsEqual("score_300_arcade"); // the Arcade-scoped mission comes first in Missions.All
            AssertString(goals[1].Id).IsEqual("herd_25_any");
            AssertString(goals[2].Id).IsEqual("bots_5_any");
        }

        [TestCase]
        public void SelectGoals_NeverExceedsMaxGoals_EvenThoughFiveAxesExistForEndless()
        {
            // Endless sees 5 distinct axes (Score, HerdSize, BotsDefeated, Coins, TimeSurvived) across
            // the filtered Missions.All -- selection must still cap at 3.
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };

            var goals = RunGoals.SelectGoals(state);

            AssertInt(goals.Count).IsEqual(3);
            AssertBool(goals.Any(g => g.Type == MissionType.Coins)).IsFalse();
            AssertBool(goals.Any(g => g.Type == MissionType.TimeSurvived)).IsFalse();
        }

        [TestCase]
        public void SelectGoals_FewerThanMaxGoals_WhenEnoughAxesAreAlreadyMet()
        {
            // Preset stats so every Score/BotsDefeated/Coins mission is already met at selection time
            // (BotsDefeated feeds the Score formula too, so bumping it alone exhausts both axes).
            // Only HerdSize and TimeSurvived have no uncompleted candidate left -- selection must
            // return fewer than the max instead of padding with already-met missions.
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                ArenaId = ArenaId.Mall,
                MaxHerdSize = 0,
                BotsDefeated = 999,
                CoinsCollected = 999,
                ElapsedTime = 0f,
            };

            var goals = RunGoals.SelectGoals(state);

            AssertInt(goals.Count).IsEqual(2);
            AssertString(goals[0].Id).IsEqual("herd_25_any");
            AssertString(goals[1].Id).IsEqual("endless_60s");
        }

        [TestCase]
        public void SelectGoals_SkipsAnAlreadyMetMissionForNextOneOnTheSameAxis()
        {
            // herd_25_any is already met; herd_50_any (same HerdSize axis, later in list order) is not
            // -- the axis must still produce a goal, just the SECOND candidate, not be dropped outright.
            var state = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall, MaxHerdSize = 30 };

            var goals = RunGoals.SelectGoals(state);

            AssertBool(goals.Any(g => g.Id == "herd_50_any")).IsTrue();
            AssertBool(goals.Any(g => g.Id == "herd_25_any")).IsFalse();
        }

        [TestCase]
        public void SelectGoals_IsDeterministic_SameInputsProduceSameGoals()
        {
            var stateA = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };
            var stateB = new RoundState { Mode = GameMode.Endless, ArenaId = ArenaId.Mall };

            var goalsA = RunGoals.SelectGoals(stateA).Select(g => g.Id).ToList();
            var goalsB = RunGoals.SelectGoals(stateB).Select(g => g.Id).ToList();

            AssertThat(goalsA.SequenceEqual(goalsB)).IsTrue();
        }

        [TestCase]
        public void SelectGoals_NullState_ReturnsEmpty_DoesNotThrow()
        {
            var goals = RunGoals.SelectGoals(null);

            AssertInt(goals.Count).IsEqual(0);
        }

        // ==================== completion latch ====================

        [TestCase]
        public void EvaluateProgress_BelowThreshold_ReturnsEmpty_GoalNotCompleted()
        {
            var state = new RoundState { Mode = GameMode.Endless, MaxHerdSize = 24 };
            var goal = new RunGoal(Missions.All.First(m => m.Id == "herd_25_any"));

            var newlyCompleted = RunGoals.EvaluateProgress(new[] { goal }, state);

            AssertInt(newlyCompleted.Count).IsEqual(0);
            AssertBool(goal.Completed).IsFalse();
        }

        [TestCase]
        public void EvaluateProgress_CrossingThreshold_LatchesOnceAndReturnsTheGoal()
        {
            var state = new RoundState { Mode = GameMode.Endless, MaxHerdSize = 25 };
            var goal = new RunGoal(Missions.All.First(m => m.Id == "herd_25_any"));

            var newlyCompleted = RunGoals.EvaluateProgress(new[] { goal }, state);

            AssertInt(newlyCompleted.Count).IsEqual(1);
            AssertString(newlyCompleted[0].Id).IsEqual("herd_25_any");
            AssertBool(goal.Completed).IsTrue();
        }

        [TestCase]
        public void EvaluateProgress_AlreadyCompleted_NeverReFires_EvenAsStatKeepsGrowing()
        {
            var state = new RoundState { Mode = GameMode.Endless, MaxHerdSize = 25 };
            var goal = new RunGoal(Missions.All.First(m => m.Id == "herd_25_any"));

            RunGoals.EvaluateProgress(new[] { goal }, state); // first crossing -- latches

            state.MaxHerdSize = 999; // stat keeps growing after completion, as it does every round
            var secondCall = RunGoals.EvaluateProgress(new[] { goal }, state);

            AssertInt(secondCall.Count).IsEqual(0);
            AssertBool(goal.Completed).IsTrue();
        }

        [TestCase]
        public void EvaluateProgress_NullGoalsOrState_ReturnsEmpty_DoesNotThrow()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            var goal = new RunGoal(Missions.All.First(m => m.Id == "herd_25_any"));

            AssertInt(RunGoals.EvaluateProgress(null, state).Count).IsEqual(0);
            AssertInt(RunGoals.EvaluateProgress(new[] { goal }, null).Count).IsEqual(0);
        }

        // ==================== RunGoal.CurrentValue / IsMet mirror Missions' switch ====================

        [TestCase]
        public void CurrentValue_ScoreAxis_UsesCalculatedScore_NotFinalScoreField()
        {
            var state = new RoundState { MaxHerdSize = 10, BotsDefeated = 2 };
            var goal = new RunGoal(Missions.All.First(m => m.Id == "score_500_any"));

            AssertInt(goal.CurrentValue(state)).IsEqual(GameConstants.CalculateScore(10, 2));
        }

        [TestCase]
        public void CurrentValue_TimeSurvivedAxis_TruncatesElapsedTime_WithoutChangingTheCrossingInstant()
        {
            var goal = new RunGoal(Missions.All.First(m => m.Id == "endless_60s"));

            AssertInt(goal.CurrentValue(new RoundState { ElapsedTime = 59.9f })).IsEqual(59);
            AssertBool(goal.IsMet(new RoundState { ElapsedTime = 59.9f })).IsFalse();
            AssertBool(goal.IsMet(new RoundState { ElapsedTime = 60.0f })).IsTrue();
        }
    }
}
