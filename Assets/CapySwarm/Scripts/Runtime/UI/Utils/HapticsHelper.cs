using UnityEngine;
using CapySwarm.Game;

namespace CapySwarm.UI
{
    public static class HapticsHelper
    {
        public const int LightMs = 10;

        public static void Light() => SafeVibrate(LightMs);

        public static void SafeVibrate(int milliseconds)
        {
            if (!IsHapticsEnabled())
                return;

            LastAllowedVibrationMs = milliseconds;

#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }

        /// <summary>Test-only observation seam: the last millisecond value that passed the
        /// HapticsEnabled gate, i.e. would have reached <see cref="Handheld.Vibrate"/> on a real
        /// device. EditMode has no hardware to vibrate, so this is how a test proves gating fires
        /// (or is correctly suppressed) without touching the platform-specific branch above.
        /// Production call sites never read or write it.</summary>
        internal static int? LastAllowedVibrationMs { get; private set; }

        /// <summary>Clears <see cref="LastAllowedVibrationMs"/> between tests (mirrors
        /// <c>GlobalState.ResetForTests</c>).</summary>
        internal static void ResetTestObservations()
        {
            LastAllowedVibrationMs = null;
        }

        private static bool IsHapticsEnabled()
        {
            var instance = GlobalState.Instance;
            return instance == null || instance.State == null || instance.State.HapticsEnabled;
        }
    }
}
