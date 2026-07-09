namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// boundary scores the plan explicitly calls out (199/200/900/2000) and the all-unlocked/Mythic
    /// terminal case (no dangle shown). Constructs <see cref="GamePersistentState"/> fixtures with
    /// the rank-driving <see cref="GamePersistentState.BestScore"/> set independently from the
    /// arena-unlock-driving per-arena <see cref="GamePersistentState.EndlessBestScores"/> table, to
    /// prove the two candidate goals are computed from the correct (different) sources.
    /// </summary>
    [TestSuite]
    public class NextGoalHelperTests
    {
        [TestCase]
        public void GetNextGoal_RankGoalNearer_PicksRankText()
        {
            // bestScore=199 -> 1 pt from Silver. Mall's own Endless best=150 -> Ohio needs 50 more.
            // Rank (1) is nearer than arena (50) -> pick rank.
            var state = BuildState(bestScore: 199, mallEndlessBest: 150);

            var goal = NextGoalHelper.GetNextGoal(state, GameMode.Endless);

            AssertBool(goal.HasGoal).IsTrue();
            AssertString(goal.Text).IsEqual("1 pt from Silver Capy");
        }

        [TestCase]
        public void GetNextGoal_ArenaGoalNearer_PicksArenaText()
        {
            // bestScore=200 -> Silver already, 300 pts from Gold. Mall Endless best=200 (Ohio
            // unlocked), Ohio Endless best=100 -> PoolParty needs 200 more. Arena (200) nearer than
            // rank (300) -> pick arena.
            var state = BuildState(bestScore: 200, mallEndlessBest: 200, ohioEndlessBest: 100);

            var goal = NextGoalHelper.GetNextGoal(state, GameMode.Endless);

            AssertBool(goal.HasGoal).IsTrue();
            AssertString(goal.Text).IsEqual("200 pts from unlocking Pool Party Panic");
        }

        [TestCase]
        public void GetNextGoal_AtDiamondBoundary_NoLockedArenas_PicksRankText()
        {
            // bestScore=900 -> Diamond, 500 pts from Legendary. All arenas unlocked -> arena goal is
            // terminal (null) -> rank is the only candidate.
            var state = BuildState(bestScore: 900, allArenasUnlocked: true);

            var goal = NextGoalHelper.GetNextGoal(state, GameMode.Endless);

            AssertBool(goal.HasGoal).IsTrue();
            AssertString(goal.Text).IsEqual("500 pts from Legendary Capy");
        }

        [TestCase]
        public void GetNextGoal_AtMythicBoundary_AllArenasUnlocked_NoDangleShown()
        {
            // bestScore=2000 -> Mythic (terminal rank) + every arena unlocked (terminal arena
            // progression) -> no goal to dangle.
            var state = BuildState(bestScore: 2000, allArenasUnlocked: true);

            var goal = NextGoalHelper.GetNextGoal(state, GameMode.Endless);

            AssertBool(goal.HasGoal).IsFalse();
            AssertThat(goal.Text).IsNull();
        }

        [TestCase]
        public void GetNextGoal_MythicRankButArenaStillLocked_PicksArenaText()
        {
            // Rank terminal (Mythic), but the arena progression lags behind (a locked arena remains)
            // -> the arena goal is the only candidate.
            var state = BuildState(bestScore: 2000, mallEndlessBest: 150);

            var goal = NextGoalHelper.GetNextGoal(state, GameMode.Endless);

            AssertBool(goal.HasGoal).IsTrue();
            AssertString(goal.Text).IsEqual("50 pts from unlocking Ohio Streets");
        }

        [TestCase]
        public void GetNextGoal_NullState_ReturnsNone()
        {
            var goal = NextGoalHelper.GetNextGoal(null, GameMode.Endless);

            AssertBool(goal.HasGoal).IsFalse();
        }

        //
        // The rank badge (ResultsFlow.FormatRankBadge) already shows rank progress-to-next, so the
        // dangle line uses THIS method instead of GetNextGoal - it must never surface the rank
        // number (no same-number-twice duplication), only the arena goal or nothing.

        [TestCase]
        public void GetArenaGoalOnly_ArenaLocked_ReturnsArenaTextRegardlessOfRankDistance()
        {
            // Same fixture as GetNextGoal_RankGoalNearer_PicksRankText, where GetNextGoal picks the
            // (nearer) rank goal - GetArenaGoalOnly must return the arena goal instead, even though
            // it's farther, because it never returns a rank-duplicating result.
            var state = BuildState(bestScore: 199, mallEndlessBest: 150);

            var goal = NextGoalHelper.GetArenaGoalOnly(state, GameMode.Endless);

            AssertBool(goal.HasGoal).IsTrue();
            AssertString(goal.Text).IsEqual("50 pts from unlocking Ohio Streets");
        }

        [TestCase]
        public void GetArenaGoalOnly_NoLockedArenas_ReturnsNone_EvenThoughRankGoalExists()
        {
            // All arenas unlocked (no arena candidate) but rank is NOT terminal (500 pts from
            // Legendary would be available via GetNextGoal) - GetArenaGoalOnly must still return
            // None rather than falling back to the rank text.
            var state = BuildState(bestScore: 900, allArenasUnlocked: true);

            var goal = NextGoalHelper.GetArenaGoalOnly(state, GameMode.Endless);

            AssertBool(goal.HasGoal).IsFalse();
            AssertThat(goal.Text).IsNull();
        }

        [TestCase]
        public void GetArenaGoalOnly_MythicRankButArenaStillLocked_ReturnsArenaText()
        {
            var state = BuildState(bestScore: 2000, mallEndlessBest: 150);

            var goal = NextGoalHelper.GetArenaGoalOnly(state, GameMode.Endless);

            AssertBool(goal.HasGoal).IsTrue();
            AssertString(goal.Text).IsEqual("50 pts from unlocking Ohio Streets");
        }

        [TestCase]
        public void GetArenaGoalOnly_NullState_ReturnsNone()
        {
            var goal = NextGoalHelper.GetArenaGoalOnly(null, GameMode.Endless);

            AssertBool(goal.HasGoal).IsFalse();
        }

        [TestCase]
        public void GetArenaGoalOnly_SinglePointRemaining_UsesSingularPt()
        {
            // Mall Endless best=199 -> Ohio (threshold 200) needs exactly 1 more point.
            var state = BuildState(bestScore: 0, mallEndlessBest: 199);

            var goal = NextGoalHelper.GetArenaGoalOnly(state, GameMode.Endless);

            AssertString(goal.Text).IsEqual("1 pt from unlocking Ohio Streets");
        }

        private static GamePersistentState BuildState(
            int bestScore, int mallEndlessBest = 0, int ohioEndlessBest = 0, bool allArenasUnlocked = false)
        {
            var endless = new Dictionary<ArenaId, List<int>>();
            if (allArenasUnlocked)
            {
                // Every arena's prev-arena best comfortably clears its threshold.
                endless[ArenaId.Mall] = new List<int> { 999999 };
                endless[ArenaId.Ohio] = new List<int> { 999999 };
                endless[ArenaId.PoolParty] = new List<int> { 999999 };
                endless[ArenaId.Backrooms] = new List<int> { 999999 };
                endless[ArenaId.NightMarket] = new List<int> { 999999 };
            }
            else
            {
                if (mallEndlessBest > 0) endless[ArenaId.Mall] = new List<int> { mallEndlessBest };
                if (ohioEndlessBest > 0) endless[ArenaId.Ohio] = new List<int> { ohioEndlessBest };
            }

            return new GamePersistentState
            {
                BestScore = bestScore,
                EndlessBestScores = endless,
                ArcadeBestScores = new Dictionary<ArenaId, List<int>>(),
            };
        }
    }
}
