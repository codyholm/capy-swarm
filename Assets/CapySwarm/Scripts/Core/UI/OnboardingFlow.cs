namespace CapySwarm.UI
{
    /// <summary>
    /// Pure, engine-free decisions for onboarding eligibility and its unscaled dismissal deadline.
    /// </summary>
    public static class OnboardingFlow
    {
        /// <summary>
        /// True when an unseen player may receive onboarding without interrupting a demo or
        /// UI-suppressed automation route.
        /// </summary>
        public static bool ShouldShow(bool demoModeEnabled, bool demoHideUi, bool hasSeenOnboarding)
        {
            if (demoModeEnabled || demoHideUi) return false;
            if (hasSeenOnboarding) return false;
            return true;
        }

        /// <summary>
        /// True once the presentation's unscaled clock reaches its dismissal deadline. Unscaled
        /// time lets guidance complete while the round-start gate owns the simulation freeze.
        /// </summary>
        public static bool ShouldAutoDismiss(float elapsedSeconds, float durationSeconds)
        {
            return elapsedSeconds >= durationSeconds;
        }
    }
}
