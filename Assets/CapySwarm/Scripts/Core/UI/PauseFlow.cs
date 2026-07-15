namespace CapySwarm.UI
{
    public enum PauseToggleAction
    {
        /// <summary>Do nothing this frame (no Escape press, or Escape suppressed over results).</summary>
        None,
        /// <summary>Transition the pause menu to open (freeze gameplay via <c>Time.timeScale = 0</c>).</summary>
        Open,
        /// <summary>Transition the pause menu to closed (resume gameplay via <c>Time.timeScale = 1</c>).</summary>
        Close,
        /// <summary>Dismiss the topmost nested overlay (the Settings modal) WITHOUT touching the pause
        /// must dismiss a modal stacked on top of pause before it is ever allowed to resume gameplay,
        /// matching standard modal-stacking convention (dismiss the topmost overlay first).</summary>
        CloseNestedModal
    }

    /// <summary>
    /// Pure pause-flow decisions for <see cref="PauseMenu"/>. No Unity dependencies — only bool
    /// inputs/outputs — mirroring the <c>HerdState</c>/<c>HerdView</c> and
    /// thin MonoBehaviour shell).
    /// </summary>
    public static class PauseFlow
    {
        /// <summary>
        /// Whether the pause menu may transition to open, given its current open state, whether the
        /// round is over, and whether a battle ability choice overlay is currently open. Pause is
        /// suppressed over the results screen (round over — results owns the screen), suppressed while
        /// <c>OnPauseRequested</c> guards identically, see class doc), and is idempotent (already-open
        /// is not "openable" again).
        /// </summary>
        public static bool CanOpen(bool isOpen, bool isGameOver, bool isChoosingAbility = false)
            => !isOpen && !isGameOver && !isChoosingAbility;

        public static bool CanClose(bool isOpen)
            => isOpen;

        public static PauseToggleAction DecideEscapeToggle(bool isOpen, bool isGameOver, bool escapePressed, bool isChoosingAbility = false, bool isNestedModalOpen = false)
        {
            if (!escapePressed)
                return PauseToggleAction.None;
            if (isNestedModalOpen)
                return PauseToggleAction.CloseNestedModal;
            if (isOpen)
                return PauseToggleAction.Close;
            if (isGameOver)
                return PauseToggleAction.None;
            if (isChoosingAbility)
                return PauseToggleAction.None;
            return PauseToggleAction.Open;
        }
    }
}
