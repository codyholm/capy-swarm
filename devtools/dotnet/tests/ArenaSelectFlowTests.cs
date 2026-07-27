namespace CapySwarm.Tests
{
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// <see cref="ArenaSelectFlow"/>: the pure-logic slice behind ArenaSelect
    /// (difficulty text, unlock-gating mode routing, carousel index math). Kept engine-free like
    /// <see cref="ProgressionHelperTests"/>/RankHelper's own convention — no scene, no MonoBehaviour.
    /// </summary>
    [TestSuite]
    public class ArenaSelectFlowTests
    {
        [TestCase]
        public void GetDifficultyText_MapsEachTier_ToAsciiStars()
        {
            AssertString(ArenaSelectFlow.GetDifficultyText(ArenaDifficulty.Easy)).IsEqual("* EASY");
            AssertString(ArenaSelectFlow.GetDifficultyText(ArenaDifficulty.Normal)).IsEqual("** NORMAL");
            AssertString(ArenaSelectFlow.GetDifficultyText(ArenaDifficulty.Hard)).IsEqual("*** HARD");
        }

        [TestCase]
        public void IsArenaUnlocked_NullState_OnlyFirstArenaInOrderIsUnlocked()
        {
            AssertBool(ArenaSelectFlow.IsArenaUnlocked(null, ProgressionHelper.ArenaOrder[0], GameMode.Endless)).IsTrue();
            AssertBool(ArenaSelectFlow.IsArenaUnlocked(null, ProgressionHelper.ArenaOrder[1], GameMode.Endless)).IsFalse();
        }

        [TestCase]
        public void IsArenaUnlocked_EndlessMode_RoutesToIsEndlessArenaUnlocked()
        {
            var state = new GamePersistentState();
            ProgressionHelper.RecordScore(state, ArenaId.Mall, GameMode.Endless, 200);

            AssertBool(ArenaSelectFlow.IsArenaUnlocked(state, ArenaId.Ohio, GameMode.Endless))
                .IsEqual(ProgressionHelper.IsEndlessArenaUnlocked(state, ArenaId.Ohio));
            AssertBool(ArenaSelectFlow.IsArenaUnlocked(state, ArenaId.Ohio, GameMode.Endless)).IsTrue();
        }

        [TestCase]
        public void IsArenaUnlocked_ArcadeMode_RoutesToIsArcadeArenaUnlocked_IndependentlyOfEndlessScores()
        {
            var state = new GamePersistentState();
            // Battle (Endless) score alone must not unlock the Arcade progression track.
            ProgressionHelper.RecordScore(state, ArenaId.Mall, GameMode.Endless, 999);

            AssertBool(ArenaSelectFlow.IsArenaUnlocked(state, ArenaId.Ohio, GameMode.Arcade)).IsFalse();
            AssertBool(ArenaSelectFlow.IsArenaUnlocked(state, ArenaId.Ohio, GameMode.Arcade))
                .IsEqual(ProgressionHelper.IsArcadeArenaUnlocked(state, ArenaId.Ohio));
        }

        /// <summary>The routing tests above only compare
        /// <see cref="ArenaSelectFlow.IsArenaUnlocked"/> against <see cref="ProgressionHelper"/>'s own
        /// delegate methods — that pins ROUTING (did it call the right method?) but would still pass
        /// if the underlying threshold itself silently changed (both sides would drift together).
        /// This test pins the actual boundary against literal numbers straight from
        /// <c>Arenas.BaseArenas[ArenaId.Ohio].UnlockThreshold</c> (200): one point under stays locked,
        /// meeting it unlocks.</summary>
        [TestCase]
        public void IsArenaUnlocked_Endless_PinsTheLiteralOhioThresholdBoundary_199Locked_200Unlocked()
        {
            var justUnder = new GamePersistentState();
            ProgressionHelper.RecordScore(justUnder, ArenaId.Mall, GameMode.Endless, 199);
            AssertBool(ArenaSelectFlow.IsArenaUnlocked(justUnder, ArenaId.Ohio, GameMode.Endless)).IsFalse();

            var atThreshold = new GamePersistentState();
            ProgressionHelper.RecordScore(atThreshold, ArenaId.Mall, GameMode.Endless, 200);
            AssertBool(ArenaSelectFlow.IsArenaUnlocked(atThreshold, ArenaId.Ohio, GameMode.Endless)).IsTrue();
        }

        /// <summary>Same literal-boundary pin as above, for the Arcade progression track (independent
        /// unlock state).</summary>
        [TestCase]
        public void IsArenaUnlocked_Arcade_PinsTheLiteralOhioThresholdBoundary_199Locked_200Unlocked()
        {
            var justUnder = new GamePersistentState();
            ProgressionHelper.RecordScore(justUnder, ArenaId.Mall, GameMode.Arcade, 199);
            AssertBool(ArenaSelectFlow.IsArenaUnlocked(justUnder, ArenaId.Ohio, GameMode.Arcade)).IsFalse();

            var atThreshold = new GamePersistentState();
            ProgressionHelper.RecordScore(atThreshold, ArenaId.Mall, GameMode.Arcade, 200);
            AssertBool(ArenaSelectFlow.IsArenaUnlocked(atThreshold, ArenaId.Ohio, GameMode.Arcade)).IsTrue();
        }

        [TestCase]
        public void IndexOfArena_ReturnsPositionWithinArenaOrder()
        {
            for (int i = 0; i < ProgressionHelper.ArenaOrder.Length; i++)
                AssertInt(ArenaSelectFlow.IndexOfArena(ProgressionHelper.ArenaOrder, ProgressionHelper.ArenaOrder[i])).IsEqual(i);
        }

        [TestCase]
        public void IndexOfArena_UnknownArenaInArenaOrder_DefaultsToZero()
        {
            AssertInt(ArenaSelectFlow.IndexOfArena(ProgressionHelper.ArenaOrder, ArenaId.SpriteShowcase)).IsEqual(0);
        }

        [TestCase]
        public void GetVisibleArenas_FlagOff_IsExactlyTheSixProductionArenasInOrder()
        {
            var visible = ArenaSelectFlow.GetVisibleArenas(includeSpriteShowcase: false);

            AssertInt(visible.Length).IsEqual(6);
            AssertThat(visible[0]).IsEqual(ArenaId.Mall);
            AssertThat(visible[1]).IsEqual(ArenaId.Ohio);
            AssertThat(visible[2]).IsEqual(ArenaId.PoolParty);
            AssertThat(visible[3]).IsEqual(ArenaId.Backrooms);
            AssertThat(visible[4]).IsEqual(ArenaId.NightMarket);
            AssertThat(visible[5]).IsEqual(ArenaId.VolcanoValley);
            AssertBool(System.Array.IndexOf(visible, ArenaId.SpriteShowcase) >= 0).IsFalse();
        }

        [TestCase]
        public void GetVisibleArenas_FlagOn_AppendsSpriteShowcaseLast_LeavingTheProductionPrefixIntact()
        {
            var flagOff = ArenaSelectFlow.GetVisibleArenas(includeSpriteShowcase: false);
            var flagOn = ArenaSelectFlow.GetVisibleArenas(includeSpriteShowcase: true);

            AssertInt(flagOn.Length).IsEqual(7);
            for (int i = 0; i < flagOff.Length; i++)
                AssertThat(flagOn[i]).IsEqual(flagOff[i]);
            AssertThat(flagOn[6]).IsEqual(ArenaId.SpriteShowcase);
        }

        [TestCase]
        public void GetVisibleArenas_ReturnsAFreshArray_SoCallersCannotMutateArenaOrder()
        {
            var first = ArenaSelectFlow.GetVisibleArenas(includeSpriteShowcase: false);
            var second = ArenaSelectFlow.GetVisibleArenas(includeSpriteShowcase: false);

            AssertBool(ReferenceEquals(first, second)).IsFalse();

            first[0] = ArenaId.SpriteShowcase;

            AssertThat(ProgressionHelper.ArenaOrder[0]).IsEqual(ArenaId.Mall);
            AssertInt(ProgressionHelper.ArenaOrder.Length).IsEqual(6);
        }

        [TestCase]
        public void IndexOfArena_ShowcaseInclusiveList_LocatesSpriteShowcaseAtTheLastIndex()
        {
            var visible = ArenaSelectFlow.GetVisibleArenas(includeSpriteShowcase: true);
            AssertInt(ArenaSelectFlow.IndexOfArena(visible, ArenaId.SpriteShowcase)).IsEqual(6);
        }

        /// <summary>The shrink semantic the carousel relies on: once the showcase drops out of the
        /// flag-off visible list, searching for it re-anchors to index 0 rather than leaving a
        /// dangling index, so a caller holding a stale "was on the showcase" index never overflows.</summary>
        [TestCase]
        public void IndexOfArena_ArenaMissingFromTheList_DefaultsToZero()
        {
            var flagOff = ArenaSelectFlow.GetVisibleArenas(includeSpriteShowcase: false);
            AssertInt(ArenaSelectFlow.IndexOfArena(flagOff, ArenaId.SpriteShowcase)).IsEqual(0);
        }

        [TestCase]
        public void IndexOfArena_NullOrEmptyList_DefaultsToZero()
        {
            AssertInt(ArenaSelectFlow.IndexOfArena(null, ArenaId.Mall)).IsEqual(0);
            AssertInt(ArenaSelectFlow.IndexOfArena(new ArenaId[0], ArenaId.Mall)).IsEqual(0);
        }

        [TestCase]
        public void NextIndex_WrapsPastTheLastEntry()
        {
            int count = ProgressionHelper.ArenaOrder.Length;
            AssertInt(ArenaSelectFlow.NextIndex(0, count)).IsEqual(1);
            AssertInt(ArenaSelectFlow.NextIndex(count - 1, count)).IsEqual(0);
        }

        [TestCase]
        public void PreviousIndex_WrapsBeforeTheFirstEntry()
        {
            int count = ProgressionHelper.ArenaOrder.Length;
            AssertInt(ArenaSelectFlow.PreviousIndex(1, count)).IsEqual(0);
            AssertInt(ArenaSelectFlow.PreviousIndex(0, count)).IsEqual(count - 1);
        }

        [TestCase]
        public void GetSwipeDirection_LeftAndRight_MapToNextAndPrevious()
        {
            AssertThat(ArenaSelectFlow.GetSwipeDirection(-100f, 0f)).IsEqual(ArenaSwipeDirection.Next);
            AssertThat(ArenaSelectFlow.GetSwipeDirection(100f, 0f)).IsEqual(ArenaSwipeDirection.Previous);
        }

        [TestCase]
        public void GetSwipeDirection_ExactlyAtHorizontalThreshold_IsAccepted()
        {
            AssertFloat(ArenaSelectFlow.SwipeThresholdPx).IsEqual(60f);
            AssertThat(ArenaSelectFlow.GetSwipeDirection(-60f, 0f)).IsEqual(ArenaSwipeDirection.Next);
        }

        [TestCase]
        public void GetSwipeDirection_JustBelowHorizontalThreshold_IsRejected()
        {
            AssertThat(ArenaSelectFlow.GetSwipeDirection(59.999f, 0f)).IsEqual(ArenaSwipeDirection.None);
        }

        [TestCase]
        public void GetSwipeDirection_VerticalDominantMotion_IsRejected()
        {
            AssertThat(ArenaSelectFlow.GetSwipeDirection(100f, 60f)).IsEqual(ArenaSwipeDirection.None);
        }

        [TestCase]
        public void GetSwipeDirection_ExactlyTwoToOneHorizontalDominance_IsRejected()
        {
            AssertFloat(ArenaSelectFlow.SwipeHorizontalDominance).IsEqual(2f);
            AssertThat(ArenaSelectFlow.GetSwipeDirection(120f, 60f)).IsEqual(ArenaSwipeDirection.None);
        }

        [TestCase]
        public void GetSwipeDirection_ZeroDelta_IsRejected()
        {
            AssertThat(ArenaSelectFlow.GetSwipeDirection(0f, 0f)).IsEqual(ArenaSwipeDirection.None);
        }

        [TestCase]
        public void NextAndPreviousIndex_ZeroCount_DefendsAgainstDivideByZero()
        {
            AssertInt(ArenaSelectFlow.NextIndex(0, 0)).IsEqual(0);
            AssertInt(ArenaSelectFlow.PreviousIndex(0, 0)).IsEqual(0);
        }
    }
}
