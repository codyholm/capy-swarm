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
        /// menu's own open state or <c>Time.timeScale</c> — Escape must dismiss a modal stacked on top
        /// of pause before it is ever allowed to resume gameplay, matching standard modal-stacking
        /// convention (dismiss the topmost overlay first).</summary>
        CloseNestedModal
    }

    /// <summary>
    /// Pure pause-flow decisions for <see cref="PauseMenu"/>. No Unity dependencies — only bool
    /// inputs/outputs — mirroring the <c>HerdState</c>/<c>HerdView</c> split and the joystick module's
    /// own pure-brain/thin-shell split.
    /// </summary>
    public static class PauseFlow
    {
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
