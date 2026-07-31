namespace CapySwarm.UI
{
    /// <summary>Pure timing decisions for ability-card reveal and deterministic auto-selection.</summary>
    public static class AbilityChoiceFlow
    {
        public const int AutoPickIndex = 0;

        /// <summary>Whether the unscaled auto-pick deadline has elapsed. Unscaled because the overlay is
        /// shown WHILE <c>Time.timeScale = 0</c>, which the pause scaffold sets.</summary>
        public static bool ShouldAutoPick(float elapsedUnscaledSeconds, float autoPickSeconds)
            => elapsedUnscaledSeconds >= autoPickSeconds;

        public const float DemoAutoPickSeconds = 0f;

        public static float GetAutoPickSeconds(bool isDemoMode, bool openedInteractively, float interactiveAutoPickSeconds)
            => (isDemoMode && !openedInteractively) ? DemoAutoPickSeconds : interactiveAutoPickSeconds;

        /// <summary>Whether card <paramref name="cardIndex"/> should be revealed yet, given the
        /// overlay's unscaled-time entrance clock.</summary>
        public static bool IsCardRevealed(int cardIndex, float elapsedUnscaledSeconds, float staggerSeconds)
            => elapsedUnscaledSeconds >= cardIndex * staggerSeconds;
    }
}
