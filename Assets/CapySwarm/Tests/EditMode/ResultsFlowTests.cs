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
    /// round-ended → show + score decisions (mapping 04 §3 "Results/Play Again"). The actual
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

        // ==================== FormatRankBadge (name + progress-to-next) ====================
        //
        // Boundary scores: rank tier must be correct at each tier boundary
        // (199→Bronze, 200→Silver, 900→Diamond, 2000→Mythic).

        [Test]
        public void FormatRankBadge_NullRank_ReturnsNull()
        {
            Assert.IsNull(ResultsFlow.FormatRankBadge(null, bestScore: 0));
        }

        [Test]
        public void FormatRankBadge_JustBelowSilverBoundary_ShowsBronzeWithProgress()
        {
            var rank = RankHelper.GetRankFromScore(199);
            Assert.AreEqual(PlayerRank.Bronze, rank.Rank);
            Assert.AreEqual("Bronze Capy (1 to Silver Capy)", ResultsFlow.FormatRankBadge(rank, bestScore: 199));
        }

        [Test]
        public void FormatRankBadge_AtSilverBoundary_ShowsSilverWithProgress()
        {
            var rank = RankHelper.GetRankFromScore(200);
            Assert.AreEqual(PlayerRank.Silver, rank.Rank);
            Assert.AreEqual("Silver Capy (300 to Gold Capy)", ResultsFlow.FormatRankBadge(rank, bestScore: 200));
        }

        [Test]
        public void FormatRankBadge_AtDiamondBoundary_ShowsDiamondWithProgress()
        {
            var rank = RankHelper.GetRankFromScore(900);
            Assert.AreEqual(PlayerRank.Diamond, rank.Rank);
            Assert.AreEqual("Diamond Capy (500 to Legendary Capy)", ResultsFlow.FormatRankBadge(rank, bestScore: 900));
        }

        [Test]
        public void FormatRankBadge_AtMythicBoundary_TerminalTier_ShowsNameOnlyNoProgress()
        {
            var rank = RankHelper.GetRankFromScore(2000);
            Assert.AreEqual(PlayerRank.Mythic, rank.Rank);
            Assert.AreEqual("Mythic Capy", ResultsFlow.FormatRankBadge(rank, bestScore: 2000));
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

        // ==================== FormatTopScores ====================

        [Test]
        public void FormatTopScores_NullSummary_ReturnsNull()
        {
            Assert.IsNull(ResultsFlow.FormatTopScores(null));
        }

        [Test]
        public void FormatTopScores_EmptyList_ReturnsNull()
        {
            var summary = new RoundResultSummary { UpdatedTopScores = new System.Collections.Generic.List<int>() };
            Assert.IsNull(ResultsFlow.FormatTopScores(summary));
        }

        [Test]
        public void FormatTopScores_ArcadeMode_LabelsArcade()
        {
            var summary = new RoundResultSummary
            {
                Mode = GameMode.Arcade,
                UpdatedTopScores = new System.Collections.Generic.List<int> { 300, 200, 100 }
            };
            Assert.AreEqual("Top Scores (Arcade): 300 / 200 / 100", ResultsFlow.FormatTopScores(summary));
        }

        [Test]
        public void FormatTopScores_EndlessMode_LabelsBattle()
        {
            var summary = new RoundResultSummary
            {
                Mode = GameMode.Endless,
                UpdatedTopScores = new System.Collections.Generic.List<int> { 500 }
            };
            Assert.AreEqual("Top Scores (Battle): 500", ResultsFlow.FormatTopScores(summary));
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
