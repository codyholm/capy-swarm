namespace CapySwarm.UI
{
    public enum PauseToggleAction
    {
        /// <summary>Do nothing this frame (no Escape press, or Escape suppressed over results).</summary>
        None,
        /// <summary>Transition the pause menu to open (freeze gameplay via <c>Time.timeScale = 0</c>).</summary>
        Open,
        /// <summary>Transition the pause menu to closed (resume gameplay via <c>Time.timeScale = 1</c>).</summary>
        Close
    }

    /// <summary>
    /// Pure pause-flow decisions for <see cref="PauseMenu"/>. No Unity dependencies — only bool
    /// inputs/outputs — mirroring the <c>HerdState</c>/<c>HerdView</c> and
    /// thin MonoBehaviour shell).
    /// </summary>
    public static class PauseFlow
    {
        /// <summary>
        /// Whether the pause menu may transition to open, given its current open state and whether the
        /// round is over. Pause is suppressed over the results screen (round over — results owns the
        /// screen) and is idempotent (already-open is not "openable" again).
        /// </summary>
        public static bool CanOpen(bool isOpen, bool isGameOver)
            => !isOpen && !isGameOver;

        public static bool CanClose(bool isOpen)
            => isOpen;

        public static PauseToggleAction DecideEscapeToggle(bool isOpen, bool isGameOver, bool escapePressed)
        {
            if (!escapePressed)
                return PauseToggleAction.None;
            if (isOpen)
                return PauseToggleAction.Close;
            if (isGameOver)
                return PauseToggleAction.None;
            return PauseToggleAction.Open;
        }
    }
}
