namespace CapySwarm.UI
{
    /// <summary>
    /// Actions produced by the engine-free pause-input policy. The runtime shell applies the
    /// corresponding panel and time-scale side effects.
    /// </summary>
    public enum PauseToggleAction
    {
        /// <summary>Do nothing this frame because no input occurred or another flow owns the screen.</summary>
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
    /// Pure pause-flow decisions for <see cref="PauseMenu"/>. The policy remains independent of
    /// Unity so every ownership and priority combination can be tested without a scene.
    /// </summary>
    public static class PauseFlow
    {
        /// <summary>
        /// Whether the pause menu may transition to open. Results, ability choice, and round-start
        /// guidance each own the screen exclusively, while an already-open pause menu is idempotent.
        /// </summary>
        public static bool CanOpen(
            bool isOpen,
            bool isGameOver,
            bool isChoosingAbility = false,
            bool isRoundStartGateActive = false)
            => !isOpen && !isGameOver && !isChoosingAbility && !isRoundStartGateActive;

        public static bool CanClose(bool isOpen)
            => isOpen;

        /// <summary>
        /// Decide what Escape should do this frame. A real press dismisses a nested modal first.
        /// Round-start guidance then suppresses both opening and closing pause so it cannot lose its
        /// simulation freeze to a stale pause state. Otherwise an open pause menu closes before the
        /// screen-ownership checks that prevent a new pause menu from opening.
        /// </summary>
        public static PauseToggleAction DecideEscapeToggle(
            bool isOpen,
            bool isGameOver,
            bool escapePressed,
            bool isChoosingAbility = false,
            bool isRoundStartGateActive = false,
            bool isNestedModalOpen = false)
        {
            if (!escapePressed)
                return PauseToggleAction.None;
            if (isNestedModalOpen)
                return PauseToggleAction.CloseNestedModal;
            if (isRoundStartGateActive)
                return PauseToggleAction.None;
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
