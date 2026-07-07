namespace CapySwarm.Tests
{
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class ProgressionHelperTests
    {
        [TestCase]
        public void RecordScore_KeepsTop3SortedDescending()
        {
            var state = new GamePersistentState();

            AssertBool(ProgressionHelper.RecordScore(state, ArenaId.Mall, GameMode.Arcade, 10)).IsTrue();
            AssertBool(ProgressionHelper.RecordScore(state, ArenaId.Mall, GameMode.Arcade, 30)).IsTrue();
            AssertBool(ProgressionHelper.RecordScore(state, ArenaId.Mall, GameMode.Arcade, 20)).IsTrue();
            AssertBool(ProgressionHelper.RecordScore(state, ArenaId.Mall, GameMode.Arcade, 40)).IsTrue();

            var list = state.ArcadeBestScores[ArenaId.Mall];
            AssertInt(list.Count).IsEqual(3);
            AssertInt(list[0]).IsEqual(40);
            AssertInt(list[1]).IsEqual(30);
            AssertInt(list[2]).IsEqual(20);

            // Adding a score that does not make the table should not report a change.
            AssertBool(ProgressionHelper.RecordScore(state, ArenaId.Mall, GameMode.Arcade, 5)).IsFalse();
            AssertInt(list.Count).IsEqual(3);
            AssertInt(list[0]).IsEqual(40);
            AssertInt(list[1]).IsEqual(30);
            AssertInt(list[2]).IsEqual(20);
        }

        [TestCase]
        public void Unlocks_FreshSave_MallBattle_IsPlayable()
        {
            var state = new GamePersistentState();

            // Arcade is dev-only, but should remain consistent.
            AssertBool(ProgressionHelper.IsArcadeArenaUnlocked(state, ArenaId.Mall)).IsTrue();
            AssertBool(ProgressionHelper.IsArcadeArenaUnlocked(state, ArenaId.Ohio)).IsFalse();

            // Battle (internally Endless): Mall is always playable.
            AssertBool(ProgressionHelper.IsEndlessArenaUnlocked(state, ArenaId.Mall)).IsTrue();
            AssertBool(ProgressionHelper.IsEndlessArenaUnlocked(state, ArenaId.Ohio)).IsFalse();
        }

        [TestCase]
        public void Unlocks_Scoring200OnMallBattle_UnlocksOhioBattle()
        {
            var state = new GamePersistentState();

            AssertBool(ProgressionHelper.RecordScore(state, ArenaId.Mall, GameMode.Endless, 200)).IsTrue();

            AssertBool(ProgressionHelper.IsEndlessArenaUnlocked(state, ArenaId.Ohio)).IsTrue();
        }
    }
}
