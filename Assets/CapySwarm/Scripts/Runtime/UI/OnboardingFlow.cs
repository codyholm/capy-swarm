namespace CapySwarm.UI
{
    public static class OnboardingFlow
    {
        public static bool ShouldShow(bool demoModeEnabled, bool demoHideUi, bool hasSeenOnboarding)
        {
            if (demoModeEnabled || demoHideUi) return false;
            if (hasSeenOnboarding) return false;
            return true;
        }

        /// <summary>
        /// (<c>InGameOnboardingController.cs:20,60-72</c>, unscaled time) so the overlay can't
        /// linger indefinitely — combined with forcing the panel's <c>raycastTarget = false</c>
        /// (the actual gate-blocking fix; this timer is a second line of defense, not a substitute
        /// for it) so a live, unpaused round never gets soft-locked by this overlay.
        /// </summary>
        public static bool ShouldAutoDismiss(float elapsedSeconds, float durationSeconds)
        {
            return elapsedSeconds >= durationSeconds;
        }
    }
}
