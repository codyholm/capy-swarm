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

    internal readonly struct ResultsTopScoreRow
    {
        public readonly int Position;
        public readonly int Score;
        public readonly bool IsFinishedRun;

        public ResultsTopScoreRow(int position, int score, bool isFinishedRun)
        {
            Position = position;
            Score = score;
            IsFinishedRun = isFinishedRun;
        }
    }

    internal readonly struct ResultsTopScoresPresentation
    {
        public readonly string Heading;
        public readonly IReadOnlyList<ResultsTopScoreRow> Rows;

        public ResultsTopScoresPresentation(string heading, IReadOnlyList<ResultsTopScoreRow> rows)
        {
            Heading = heading;
            Rows = rows;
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
        /// score — deliberately minimal (score + show only); the shell separately applies the shared
        /// rank badge and the presentation methods below for missions, achievements, ranked scores,
        /// and unlocks.
        /// </summary>
        public static ResultsRoundEndedAction OnRoundEnded(int finalScore)
            => new ResultsRoundEndedAction(finalScore, showPanel: true);

        // ==================== full presentation decisions ====================

        public static string GetBadgeCallout(RoundResultSummary summary)
        {
            if (summary == null) return null;
            if (summary.IsNewArenaBest) return "NEW PERSONAL BEST!";
            if (summary.IsTop3) return "TOP 3!";
            if (summary.IsNewGlobalBest) return "NEW BEST!";
            return null;
        }

        /// <summary>
        /// Projects the supplied score order into at most three ranked rows. A placed finished run
        /// marks only the first matching score because score entries carry no per-run identity.
        /// </summary>
        internal static ResultsTopScoresPresentation? GetTopScoresPresentation(RoundResultSummary summary)
        {
            if (summary?.UpdatedTopScores == null || summary.UpdatedTopScores.Count == 0)
                return null;

            int rowCount = summary.UpdatedTopScores.Count < 3 ? summary.UpdatedTopScores.Count : 3;
            var rows = new List<ResultsTopScoreRow>(rowCount);
            bool finishedRunMarked = false;

            for (int index = 0; index < rowCount; index++)
            {
                int score = summary.UpdatedTopScores[index];
                bool isFinishedRun =
                    summary.IsTop3 &&
                    !finishedRunMarked &&
                    score == summary.FinalScore;

                rows.Add(new ResultsTopScoreRow(index + 1, score, isFinishedRun));
                finishedRunMarked |= isFinishedRun;
            }

            string heading = summary.Mode == GameMode.Arcade
                ? "ARCADE TOP SCORES"
                : "BATTLE TOP SCORES";
            return new ResultsTopScoresPresentation(
                heading,
                rows.AsReadOnly());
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
