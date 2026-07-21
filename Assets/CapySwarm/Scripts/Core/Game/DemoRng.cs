using System;

namespace CapySwarm.Game
{
    /// <summary>
    /// Centralized RNG for demo mode. Call Initialize() once at demo startup
    /// to seed the shared System.Random instance that GameRng routes through.
    /// </summary>
    public static class DemoRng
    {
        private static Random _shared = new();
        private static bool _initialized = false;
        private static bool _wasReinitialized = false;

        private static readonly Action<ulong> NoOpSeedAction = _ => { };
        private static readonly Action<string> NoOpLogAction = _ => { };

        // Explicit/configured slots stay null until a caller supplies a hook. The no-op getters
        // deliberately do not cache their fallback, so Runtime can still install its defaults
        // after an engine-free caller has read or invoked one of these properties.
        private static Action<ulong> _seedAction = null;
        private static Action<string> _printAction = null;
        private static Action<string> _warnAction = null;

        /// <summary>
        /// Optional seed hook. Defaults to a no-op because gameplay randomness must route through
        /// GameRng/System.Random, not UnityEngine.Random.
        /// </summary>
        public static Action<ulong> SeedAction
        {
            get => _seedAction ?? NoOpSeedAction;
            set => _seedAction = value;
        }

        /// <summary>
        /// Delegate for printing. Runtime installs its engine logger through
        /// <see cref="ConfigureRuntimeDefaults"/>; engine-free callers default to a no-op.
        /// </summary>
        public static Action<string> PrintAction
        {
            get => _printAction ?? NoOpLogAction;
            set => _printAction = value;
        }

        /// <summary>
        /// Delegate for warnings. Runtime installs its engine logger through
        /// <see cref="ConfigureRuntimeDefaults"/>; engine-free callers default to a no-op.
        /// </summary>
        public static Action<string> WarnAction
        {
            get => _warnAction ?? NoOpLogAction;
            set => _warnAction = value;
        }

        internal static void ConfigureRuntimeDefaults(Action<string> print, Action<string> warn)
        {
            if (_printAction == null)
                _printAction = print;
            if (_warnAction == null)
                _warnAction = warn;
        }

        /// <summary>
        /// Initialize RNG with optional seed. If seed is null, uses system time.
        /// Seeds the shared System.Random used by GameRng.
        /// Logs a warning if called twice without Reset().
        /// </summary>
        public static void Initialize(int? seed)
        {
            if (_initialized)
            {
                _wasReinitialized = true;
                WarnAction("[DemoRng] Re-initialized without Reset() - previous RNG state discarded");
            }

            if (seed.HasValue)
            {
                SeedAction((ulong)seed.Value);
                _shared = new Random(seed.Value);
                PrintAction($"[DemoRng] Initialized with seed {seed.Value}");
            }
            else
            {
                var timeSeed = (int)DateTime.UtcNow.Ticks;
                SeedAction((ulong)timeSeed);
                _shared = new Random(timeSeed);
                PrintAction($"[DemoRng] Initialized with time-based seed {timeSeed}");
            }
            _initialized = true;
        }

        /// <summary>
        /// Reset to uninitialized state. Useful for testing.
        /// </summary>
        public static void Reset()
        {
            _shared = new Random();
            _initialized = false;
            _wasReinitialized = false;
        }

        /// <summary>
        /// Reset delegates to null, forcing re-initialization. For testing only.
        /// </summary>
        public static void ResetDelegates()
        {
            _seedAction = null;
            _printAction = null;
            _warnAction = null;
        }

        /// <summary>
        /// Shared Random instance. Use this instead of creating new Random() instances.
        /// </summary>
        public static Random Shared => _shared;

        /// <summary>
        /// Whether Initialize() has been called.
        /// </summary>
        public static bool IsInitialized => _initialized;

        /// <summary>
        /// Whether Initialize() was called twice without Reset() in between.
        /// </summary>
        public static bool WasReinitialized => _wasReinitialized;
    }
}
