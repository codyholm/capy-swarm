using System.Collections;
using UnityEngine;
using CapySwarm.Game;

namespace CapySwarm.UI
{
    public static class HapticsHelper
    {
        public const int LightMs = 10;
        public const int MediumMs = 20;
        public const int HeavyMs = 40;
        public const int ErrorMs = 50;

        private const int TripleBurstPulseMs = 30;
        private const int TripleBurstGapMs = 50;
        private const int TripleBurstCount = 3;

        public static void Light() => SafeVibrate(LightMs);
        public static void Medium() => SafeVibrate(MediumMs);
        public static void Heavy() => SafeVibrate(HeavyMs);
        public static void Error() => SafeVibrate(ErrorMs);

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

        /// <summary>Three short pulses with real inter-pulse timing (30ms pulse / 50ms gap x3) —
        /// needs a MonoBehaviour host to run the coroutine on (mirrors AnimationUtils' host-based
        /// tween helpers; haptics timing piggybacks the same "caller owns the coroutine lifetime"
        /// pattern rather than this static class spinning up its own hidden GameObject).</summary>
        public static Coroutine TripleBurst(MonoBehaviour host)
        {
            if (host == null || !host.isActiveAndEnabled)
                return null;
            return host.StartCoroutine(TripleBurstRoutine());
        }

        private static IEnumerator TripleBurstRoutine()
        {
            for (int i = 0; i < TripleBurstCount; i++)
            {
                SafeVibrate(TripleBurstPulseMs);
                yield return new WaitForSecondsRealtime(TripleBurstGapMs / 1000f);
            }
        }

        private static bool IsHapticsEnabled()
        {
            var instance = GlobalState.Instance;
            return instance == null || instance.State == null || instance.State.HapticsEnabled;
        }
    }
}
