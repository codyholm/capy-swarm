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
    /// restart/show commands — mirroring the <c>VirtualJoystickMath</c> precedent (pure brain, thin
    /// MonoBehaviour shell).
    /// </summary>
    public static class ResultsFlow
    {
        public static ResultsPlayAgainAction OnPlayAgain()
            => new ResultsPlayAgainAction(hidePanel: true, requestRestart: true);

        /// <summary>
        /// Decide what the results overlay should do when a round ends: show the panel with the final
        /// </summary>
        public static ResultsRoundEndedAction OnRoundEnded(int finalScore)
            => new ResultsRoundEndedAction(finalScore, showPanel: true);
    }
}
