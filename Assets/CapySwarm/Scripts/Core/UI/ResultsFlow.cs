using System.Collections.Generic;
using System.Linq;
using CapySwarm.Config;
using CapySwarm.Game;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    public readonly struct ResultsPlayAgainAction
    {
        /// <summary>True → the results panel should be hidden (the fresh round owns the screen).</summary>
        public readonly bool HidePanel;

        /// <summary>True → request <c>GameController.RestartRound()</c> (the "Play Again" restart).</summary>
        public readonly bool RequestRestart;

        public ResultsPlayAgainAction(bool hidePanel, bool requestRestart)
        {
            HidePanel = hidePanel;
            RequestRestart = requestRestart;
        }
    }

    /// <summary>Decision result for a round-ended signal — what the results overlay should show.</summary>
    public readonly struct ResultsRoundEndedAction
    {
        public readonly int Score;

        /// <summary>True → the results panel should be shown (the round just ended).</summary>
        public readonly bool ShowPanel;

        public ResultsRoundEndedAction(int score, bool showPanel)
        {
            Score = score;
            ShowPanel = showPanel;
        }
    }

    /// <summary>
    /// Pure results-flow decisions for <see cref="ResultsOverlay"/>. No Unity dependencies — only the
    /// restart/show commands — mirroring the joystick module's pure-brain/thin-shell precedent (pure
    /// brain, thin MonoBehaviour shell).
    /// </summary>
    public static class ResultsFlow
    {
        public static ResultsPlayAgainAction OnPlayAgain()
            => new ResultsPlayAgainAction(hidePanel: true, requestRestart: true);

        /// <summary>
        /// Decide what the results overlay should do when a round ends: show the panel with the final
        /// score — deliberately minimal (score + show only); the shell separately calls the Format*
        /// methods below for rank/missions/achievements/top-scores/unlocks.
        /// </summary>
        public static ResultsRoundEndedAction OnRoundEnded(int finalScore)
            => new ResultsRoundEndedAction(finalScore, showPanel: true);

        // ==================== full presentation decisions ====================

        /// <summary>
        /// The rank badge's display text: name + progress-to-next (via
        /// <see cref="RankHelper.GetPointsToNextRank"/>) — e.g. "Silver Capy (300 to Gold Capy)", or
        /// just the name at the terminal tier (Mythic, no next tier to show progress toward). The
        /// badge's COLOR comes from <see cref="RankInfo.ColorHex"/>, parsed and applied by the shell
        /// via <c>rank.GetColor()</c> (no text-formatting needed for that part). Returns null for a
        /// null <paramref name="rank"/>.
        /// </summary>
        public static string FormatRankBadge(RankInfo rank, int bestScore)
        {
            if (rank == null) return null;

            int? pointsToNext = RankHelper.GetPointsToNextRank(bestScore);
            if (!pointsToNext.HasValue) return rank.Label;

            var nextRank = RankHelper.GetNextRank(rank.Rank);
            string nextLabel = RankHelper.RankTiers[nextRank.Value].Label;
            return $"{rank.Label} ({pointsToNext.Value} to {nextLabel})";
        }

        public static string GetBadgeCallout(RoundResultSummary summary)
        {
            if (summary == null) return null;
            if (summary.IsNewArenaBest) return "NEW PERSONAL BEST!";
            if (summary.IsTop3) return "TOP 3!";
            if (summary.IsNewGlobalBest) return "NEW BEST!";
            return null;
        }

        public static string FormatTopScores(RoundResultSummary summary)
        {
            if (summary?.UpdatedTopScores == null || summary.UpdatedTopScores.Count == 0)
                return null;

            string modeLabel = summary.Mode == GameMode.Arcade ? "Arcade" : "Battle";
            return $"Top Scores ({modeLabel}): {string.Join(" / ", summary.UpdatedTopScores)}";
        }

        public static string FormatUnlocks(RoundResultSummary summary)
        {
            if (summary?.NewlyUnlockedEndlessArenas == null || summary.NewlyUnlockedEndlessArenas.Count == 0)
                return null;

            var names = summary.NewlyUnlockedEndlessArenas.Select(a => Arenas.BaseArenas[a].DisplayName);
            return $"Unlocked (Battle): {string.Join(", ", names)}";
        }

        public static List<string> FormatMissionLines(RoundState state)
        {
            var completed = Missions.GetCompletedMissions(state);
            if (completed.Count == 0)
                return new List<string> { "No missions completed" };

            return completed.Select(m => m.Title).ToList();
        }

        public static List<string> FormatAchievementLines(RoundState state)
        {
            var achievements = AchievementsHelper.ComputeAchievements(state);
            if (achievements.Count == 0)
                return new List<string> { "No achievements earned" };

            return achievements.Select(a => a.Label).ToList();
        }

        /// <summary>
        /// The count-up display value for the score label: linearly interpolates from 0 to
        /// <paramref name="finalScore"/> over <paramref name="durationSeconds"/> of
        /// <paramref name="elapsedSeconds"/> (unscaled time, driven by the shell) — or the final
        /// value immediately when <paramref name="reducedMotion"/> is set (accessibility: respects
        /// <c>GamePersistentState.ReducedMotionMode</c>) or the duration is non-positive (guard
        /// against div-by-zero/misconfiguration). Kept UnityEngine-free (plain float math) so it's
        /// testable without a live Time/Update loop.
        /// </summary>
        public static int GetDisplayedScore(int finalScore, float elapsedSeconds, float durationSeconds, bool reducedMotion)
        {
            if (reducedMotion || durationSeconds <= 0f)
                return finalScore;

            float t = elapsedSeconds / durationSeconds;
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;

            return (int)System.Math.Round(finalScore * t, System.MidpointRounding.AwayFromZero);
        }
    }
}
