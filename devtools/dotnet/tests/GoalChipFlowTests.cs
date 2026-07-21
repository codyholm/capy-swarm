namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using CapySwarm.UI;

    /// <summary>
    /// EditMode coverage for <see cref="GoalChipFlow"/>'s pure projection: title/
    /// progress-text/completed rules, with no Canvas or MonoBehaviour involved (mirrors how
    /// <c>RunGoalsTests</c> covers the engine side headless). <see cref="GoalChipsControllerTests"/>
    /// covers the stateful celebration-timing layer built on top of this.
    /// </summary>
    [TestFixture]
    public sealed class GoalChipFlowTests
    {
        private static RunGoal BuildGoal(string title, MissionType type, int target)
        {
            return new RunGoal(new Mission { Id = "test_goal", Title = title, Type = type, Target = target });
        }

        [Test]
        public void Project_NotCompleted_ReturnsCurrentOverTargetProgressText()
        {
            RunGoal goal = BuildGoal("Capy Train", MissionType.HerdSize, 25);
            var state = new RoundState { MaxHerdSize = 12 };

            GoalChipViewModel view = GoalChipFlow.Project(goal, state);

            Assert.AreEqual("Capy Train", view.Title);
            Assert.AreEqual("12/25", view.ProgressText);
            Assert.IsFalse(view.Completed);
        }

        [Test]
        public void Project_NullState_TreatsCurrentValueAsZero()
        {
            RunGoal goal = BuildGoal("Hunter", MissionType.BotsDefeated, 5);

            GoalChipViewModel view = GoalChipFlow.Project(goal, null);

            Assert.AreEqual("0/5", view.ProgressText);
            Assert.IsFalse(view.Completed);
        }

        [Test]
        public void Project_NullGoal_ReturnsEmptyDefaults()
        {
            GoalChipViewModel view = GoalChipFlow.Project(null, new RoundState());

            Assert.AreEqual(string.Empty, view.Title);
            Assert.AreEqual(string.Empty, view.ProgressText);
            Assert.IsFalse(view.Completed);
        }

        [Test]
        public void Project_Completed_ReturnsDoneWithTheCurrentCoinBonusConstant()
        {
            RunGoal goal = BuildGoal("Hunter", MissionType.BotsDefeated, 5);
            var state = new RoundState { BotsDefeated = 5 };
            RunGoals.EvaluateProgress(new[] { goal }, state);
            Assert.IsTrue(goal.Completed, "setup sanity: EvaluateProgress must latch completion.");

            GoalChipViewModel view = GoalChipFlow.Project(goal, state);

            // References the live constant so the completed-copy projection stays synchronized with
            // the per-goal completion bonus.
            Assert.AreEqual($"DONE +{RunGoals.CompletionCoinBonus} coins", view.ProgressText);
            Assert.IsTrue(view.Completed);
        }

        [Test]
        public void Project_CompletedCopy_IsAsciiOnly()
        {
            // ASCII-only copy -- the shipped LiberationSans SDF atlas renders non-ASCII as tofu boxes.
            RunGoal goal = BuildGoal("Hunter", MissionType.BotsDefeated, 5);
            var state = new RoundState { BotsDefeated = 5 };
            RunGoals.EvaluateProgress(new[] { goal }, state);

            GoalChipViewModel view = GoalChipFlow.Project(goal, state);

            foreach (char c in view.ProgressText)
                Assert.Less((int)c, 128, $"non-ASCII character '{c}' in chip copy: \"{view.ProgressText}\"");
        }

        [Test]
        public void FormatLabel_CombinesTitleAndProgressWithNewline()
        {
            var view = new GoalChipViewModel("Supreme Champion", "300/500", false);

            string label = GoalChipFlow.FormatLabel(view);

            Assert.AreEqual("Supreme Champion\n300/500", label);
        }
    }
}
