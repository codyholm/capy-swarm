namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using CapySwarm.UI;

    /// <summary>
    /// Pure decision-logic tests for <see cref="ResultsFlow"/>, the engine-free seam behind
    /// <see cref="ResultsOverlay"/>. Mirrors every other pure-brain UI decision seam's test precedent
    /// in this codebase: no Canvas/Button/GameController is needed to verify the Play Again → restart + hide and the
    /// round-ended → show + score decisions. The actual
    /// button→<c>GameController.RestartRound()</c> glue is exercised by the PlayMode smoke; the
    /// decision it delegates to is locked here.
    /// </summary>
    [TestFixture]
    public sealed class ResultsFlowTests
    {
        // ==================== OnPlayAgain (the restart-action decision) ====================

        [Test]
        public void OnPlayAgain_HidesPanel()
        {
            var action = ResultsFlow.OnPlayAgain();
            Assert.IsTrue(action.HidePanel, "Play Again must hide the results panel so the fresh round shows.");
        }

        [Test]
        public void OnPlayAgain_RequestsRestart()
        {
            var action = ResultsFlow.OnPlayAgain();
            Assert.IsTrue(action.RequestRestart,
                "Play Again must request GameController.RestartRound().");
        }

        // ==================== OnRoundEnded (the show-with-score decision) ====================

        [Test]
        public void OnRoundEnded_ShowsPanel()
        {
            var action = ResultsFlow.OnRoundEnded(finalScore: 1234);
            Assert.IsTrue(action.ShowPanel, "A round-ended signal must show the results panel.");
        }

        [Test]
        public void OnRoundEnded_ScoreIsPassedThrough()
        {
            var action = ResultsFlow.OnRoundEnded(finalScore: 1234);
            Assert.AreEqual(1234, action.Score);
        }

        [Test]
        public void OnRoundEnded_ZeroScore_IsPreserved()
        {
            var action = ResultsFlow.OnRoundEnded(finalScore: 0);
            Assert.AreEqual(0, action.Score);
        }

        [Test]
        public void OnRoundEnded_NegativeScore_IsPreserved()
        {
            var action = ResultsFlow.OnRoundEnded(finalScore: -50);
            Assert.AreEqual(-50, action.Score);
        }

        // ==================== GetBadgeCallout (precedence) ====================

        [Test]
        public void GetBadgeCallout_NullSummary_ReturnsNull()
        {
            Assert.IsNull(ResultsFlow.GetBadgeCallout(null));
        }

        [Test]
        public void GetBadgeCallout_NoFlagsSet_ReturnsNull()
        {
            var summary = new RoundResultSummary();
            Assert.IsNull(ResultsFlow.GetBadgeCallout(summary));
        }

        [Test]
        public void GetBadgeCallout_IsNewArenaBest_TakesPrecedenceOverEverything()
        {
            var summary = new RoundResultSummary { IsNewArenaBest = true, IsTop3 = true, IsNewGlobalBest = true };
            Assert.AreEqual("NEW PERSONAL BEST!", ResultsFlow.GetBadgeCallout(summary));
        }

        [Test]
        public void GetBadgeCallout_IsTop3WithoutArenaBest_TakesPrecedenceOverGlobalBest()
        {
            var summary = new RoundResultSummary { IsNewArenaBest = false, IsTop3 = true, IsNewGlobalBest = true };
            Assert.AreEqual("TOP 3!", ResultsFlow.GetBadgeCallout(summary));
        }

        [Test]
        public void GetBadgeCallout_OnlyGlobalBest_ShowsGlobalBestCallout()
        {
            var summary = new RoundResultSummary { IsNewArenaBest = false, IsTop3 = false, IsNewGlobalBest = true };
            Assert.AreEqual("NEW BEST!", ResultsFlow.GetBadgeCallout(summary));
        }

        // ==================== GetTopScoresPresentation ====================

        [Test]
        public void GetTopScoresPresentation_NullSummary_ReturnsNull()
        {
            Assert.IsNull(ResultsFlow.GetTopScoresPresentation(null));
        }

        [Test]
        public void GetTopScoresPresentation_NullList_ReturnsNull()
        {
            var summary = new RoundResultSummary { UpdatedTopScores = null };

            Assert.IsNull(ResultsFlow.GetTopScoresPresentation(summary));
        }

        [Test]
        public void GetTopScoresPresentation_EmptyList_ReturnsNull()
        {
            var summary = new RoundResultSummary
            {
                UpdatedTopScores = new System.Collections.Generic.List<int>()
            };

            Assert.IsNull(ResultsFlow.GetTopScoresPresentation(summary));
        }

        [TestCase(GameMode.Arcade, "ARCADE TOP SCORES")]
        [TestCase(GameMode.Endless, "BATTLE TOP SCORES")]
        public void GetTopScoresPresentation_UsesModeAsPrimarySectionHeading(GameMode mode, string expectedHeading)
        {
            var summary = new RoundResultSummary
            {
                Mode = mode,
                UpdatedTopScores = new System.Collections.Generic.List<int> { 300 }
            };

            var presentation = ResultsFlow.GetTopScoresPresentation(summary);

            Assert.AreEqual(expectedHeading, presentation.Value.Heading);
        }

        [Test]
        public void GetTopScoresPresentation_OneScore_ProjectsFirstRow()
        {
            var summary = new RoundResultSummary
            {
                UpdatedTopScores = new System.Collections.Generic.List<int> { 1240 }
            };

            var rows = ResultsFlow.GetTopScoresPresentation(summary).Value.Rows;

            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual(1, rows[0].Position);
            Assert.AreEqual(1240, rows[0].Score);
        }

        [Test]
        public void GetTopScoresPresentation_TwoScores_RetainsOrderAndPositions()
        {
            var summary = new RoundResultSummary
            {
                UpdatedTopScores = new System.Collections.Generic.List<int> { 980, 1240 }
            };

            var rows = ResultsFlow.GetTopScoresPresentation(summary).Value.Rows;

            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual(1, rows[0].Position);
            Assert.AreEqual(980, rows[0].Score);
            Assert.AreEqual(2, rows[1].Position);
            Assert.AreEqual(1240, rows[1].Score);
        }

        [Test]
        public void GetTopScoresPresentation_ThreeScores_RetainsOrderAndPositions()
        {
            var summary = new RoundResultSummary
            {
                UpdatedTopScores = new System.Collections.Generic.List<int> { 610, 1240, 980 }
            };

            var rows = ResultsFlow.GetTopScoresPresentation(summary).Value.Rows;

            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual(1, rows[0].Position);
            Assert.AreEqual(610, rows[0].Score);
            Assert.AreEqual(2, rows[1].Position);
            Assert.AreEqual(1240, rows[1].Score);
            Assert.AreEqual(3, rows[2].Position);
            Assert.AreEqual(980, rows[2].Score);
        }

        [Test]
        public void GetTopScoresPresentation_PlacedFirstScore_MarksFinishedRun()
        {
            var summary = new RoundResultSummary
            {
                FinalScore = 1240,
                IsTop3 = true,
                UpdatedTopScores = new System.Collections.Generic.List<int> { 1240, 980, 610 }
            };

            var rows = ResultsFlow.GetTopScoresPresentation(summary).Value.Rows;

            Assert.IsTrue(rows[0].IsFinishedRun);
            Assert.IsFalse(rows[1].IsFinishedRun);
            Assert.IsFalse(rows[2].IsFinishedRun);
        }

        [Test]
        public void GetTopScoresPresentation_PlacedMiddleScore_MarksFinishedRun()
        {
            var summary = new RoundResultSummary
            {
                FinalScore = 980,
                IsTop3 = true,
                UpdatedTopScores = new System.Collections.Generic.List<int> { 1240, 980, 610 }
            };

            var rows = ResultsFlow.GetTopScoresPresentation(summary).Value.Rows;

            Assert.IsFalse(rows[0].IsFinishedRun);
            Assert.IsTrue(rows[1].IsFinishedRun);
            Assert.IsFalse(rows[2].IsFinishedRun);
        }

        [Test]
        public void GetTopScoresPresentation_NonPlacedMatchingScore_MarksNothing()
        {
            var summary = new RoundResultSummary
            {
                FinalScore = 980,
                IsTop3 = false,
                UpdatedTopScores = new System.Collections.Generic.List<int> { 1240, 980, 610 }
            };

            var rows = ResultsFlow.GetTopScoresPresentation(summary).Value.Rows;

            Assert.IsFalse(rows[0].IsFinishedRun);
            Assert.IsFalse(rows[1].IsFinishedRun);
            Assert.IsFalse(rows[2].IsFinishedRun);
        }

        [Test]
        public void GetTopScoresPresentation_PlacedWithoutMatchingScore_MarksNothing()
        {
            var summary = new RoundResultSummary
            {
                FinalScore = 500,
                IsTop3 = true,
                UpdatedTopScores = new System.Collections.Generic.List<int> { 1240, 980, 610 }
            };

            var rows = ResultsFlow.GetTopScoresPresentation(summary).Value.Rows;

            Assert.IsFalse(rows[0].IsFinishedRun);
            Assert.IsFalse(rows[1].IsFinishedRun);
            Assert.IsFalse(rows[2].IsFinishedRun);
        }

        [Test]
        public void GetTopScoresPresentation_DuplicatePlacedScores_MarksFirstMatchOnly()
        {
            var summary = new RoundResultSummary
            {
                FinalScore = 980,
                IsTop3 = true,
                UpdatedTopScores = new System.Collections.Generic.List<int> { 1240, 980, 980 }
            };

            var rows = ResultsFlow.GetTopScoresPresentation(summary).Value.Rows;

            Assert.IsFalse(rows[0].IsFinishedRun);
            Assert.IsTrue(rows[1].IsFinishedRun);
            Assert.IsFalse(rows[2].IsFinishedRun);
        }

        [Test]
        public void GetTopScoresPresentation_MoreThanThreeScores_CapsWithoutMutatingSource()
        {
            var sourceScores = new System.Collections.Generic.List<int> { 500, 400, 300, 200 };
            var summary = new RoundResultSummary { UpdatedTopScores = sourceScores };

            var rows = ResultsFlow.GetTopScoresPresentation(summary).Value.Rows;

            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual(500, rows[0].Score);
            Assert.AreEqual(400, rows[1].Score);
            Assert.AreEqual(300, rows[2].Score);
            CollectionAssert.AreEqual(new[] { 500, 400, 300, 200 }, sourceScores);
        }

        // ==================== FormatUnlocks ====================

        [Test]
        public void FormatUnlocks_NullSummary_ReturnsNull()
        {
            Assert.IsNull(ResultsFlow.FormatUnlocks(null));
        }

        [Test]
        public void FormatUnlocks_EmptyList_ReturnsNull()
        {
            var summary = new RoundResultSummary { NewlyUnlockedEndlessArenas = new System.Collections.Generic.List<ArenaId>() };
            Assert.IsNull(ResultsFlow.FormatUnlocks(summary));
        }

        [Test]
        public void FormatUnlocks_OneArena_FormatsBattleLabelWithDisplayName()
        {
            var summary = new RoundResultSummary
            {
                NewlyUnlockedEndlessArenas = new System.Collections.Generic.List<ArenaId> { ArenaId.Ohio }
            };
            Assert.AreEqual("Unlocked (Battle): Ohio Streets", ResultsFlow.FormatUnlocks(summary));
        }

        [Test]
        public void FormatUnlocks_MultipleArenas_JoinsWithComma()
        {
            var summary = new RoundResultSummary
            {
                NewlyUnlockedEndlessArenas = new System.Collections.Generic.List<ArenaId> { ArenaId.Ohio, ArenaId.PoolParty }
            };
            Assert.AreEqual("Unlocked (Battle): Ohio Streets, Pool Party Panic", ResultsFlow.FormatUnlocks(summary));
        }

        // ==================== FormatMissionLines / FormatAchievementLines ====================

        [Test]
        public void FormatMissionLines_NoCompletedMissions_ShowsPlaceholder()
        {
            var state = new RoundState { Mode = GameMode.Endless, MaxHerdSize = 0, BotsDefeated = 0 };
            var lines = ResultsFlow.FormatMissionLines(state);
            CollectionAssert.AreEqual(new[] { "No missions completed" }, lines);
        }

        [Test]
        public void FormatAchievementLines_NoAchievements_ShowsPlaceholder()
        {
            var state = new RoundState { Mode = GameMode.Endless, LivesRemaining = 0, MaxHerdSize = 0 };
            var lines = ResultsFlow.FormatAchievementLines(state);
            CollectionAssert.AreEqual(new[] { "No achievements earned" }, lines);
        }

        [Test]
        public void FormatAchievementLines_FullRecoveryAchievement_FormatsLabel()
        {
            // Mirrors AchievementsHelperTests' "Full Recovery" fixture: Endless, full lives, herd>=10.
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                LivesRemaining = 3,
                MaxHerdSize = 10,
                BotsDefeated = 0,
            };
            var lines = ResultsFlow.FormatAchievementLines(state);
            Assert.IsTrue(lines.Count > 0, "expected at least the Full Recovery achievement to be earned");
            CollectionAssert.Contains(lines, "Full Recovery");
        }

        // ==================== GetDisplayedScore (count-up) ====================

        [Test]
        public void GetDisplayedScore_ReducedMotion_ReturnsFinalScoreImmediately()
        {
            Assert.AreEqual(1000, ResultsFlow.GetDisplayedScore(1000, elapsedSeconds: 0f, durationSeconds: 1f, reducedMotion: true));
        }

        [Test]
        public void GetDisplayedScore_ZeroDuration_ReturnsFinalScoreImmediately()
        {
            Assert.AreEqual(1000, ResultsFlow.GetDisplayedScore(1000, elapsedSeconds: 0f, durationSeconds: 0f, reducedMotion: false));
        }

        [Test]
        public void GetDisplayedScore_AtStart_ReturnsZero()
        {
            Assert.AreEqual(0, ResultsFlow.GetDisplayedScore(1000, elapsedSeconds: 0f, durationSeconds: 1f, reducedMotion: false));
        }

        [Test]
        public void GetDisplayedScore_AtHalfDuration_ReturnsHalfScore()
        {
            Assert.AreEqual(500, ResultsFlow.GetDisplayedScore(1000, elapsedSeconds: 0.5f, durationSeconds: 1f, reducedMotion: false));
        }

        [Test]
        public void GetDisplayedScore_AtOrPastDuration_ReturnsFinalScore()
        {
            Assert.AreEqual(1000, ResultsFlow.GetDisplayedScore(1000, elapsedSeconds: 1f, durationSeconds: 1f, reducedMotion: false));
            Assert.AreEqual(1000, ResultsFlow.GetDisplayedScore(1000, elapsedSeconds: 5f, durationSeconds: 1f, reducedMotion: false));
        }
    }
}
