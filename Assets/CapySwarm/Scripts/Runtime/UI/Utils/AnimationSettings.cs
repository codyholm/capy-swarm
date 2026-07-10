using CapySwarm.Game;

namespace CapySwarm.UI
{
    public static class AnimationSettings
    {
        /// <summary>True unless the player has enabled Reduced Motion in Settings.</summary>
        public static bool ShouldAnimate => !IsReducedMotion();

        public static bool ParticlesEnabled => ShouldAnimate;

        /// <summary>Idle/ambient animations (rank badge bob, card wobble-on-idle, etc.) — same flag,
        /// separate name for the same self-documenting-call-site reason as above.</summary>
        public static bool IdleAnimationsEnabled => ShouldAnimate;

        /// <summary>Returns <paramref name="baseDuration"/> unchanged when animation is allowed, or 0
        /// when reduced motion is on — callers that just want "the duration to use" (rather than an
        /// explicit skip branch) can call this directly and drive a 0-length tween/instant-snap.</summary>
        public static float GetDuration(float baseDuration)
        {
            return ShouldAnimate ? baseDuration : 0f;
        }

        private static bool IsReducedMotion()
        {
            var instance = GlobalState.Instance;
            return instance != null && instance.State != null && instance.State.ReducedMotionMode;
        }
    }
}
