using System;

namespace CapySwarm.Game
{
    /// <summary>
    /// Centralized RNG for demo mode. Call Initialize() once at demo startup
    /// to seed both Unity's RNG and the shared System.Random instance.
    /// </summary>
    public static class DemoRng
    {
        private static Random _shared = new();
        private static bool _initialized = false;
        private static bool _wasReinitialized = false;

        // Lazy-initialized Unity delegates - allows tests to override before Unity is touched
        private static Action<ulong> _seedAction = null;
        private static Action<string> _printAction = null;
        private static Action<string> _warnAction = null;

        /// <summary>
        /// Delegate for seeding Unity's RNG. Defaults to UnityEngine.Random.InitState.
        /// Tests can set this to a no-op before calling Initialize.
        /// </summary>
        public static Action<ulong> SeedAction
        {
            get => _seedAction ??= CreateUnitySeedAction();
            set => _seedAction = value;
        }

        /// <summary>
        /// Delegate for printing. Defaults to UnityEngine.Debug.Log.
        /// Tests can set this to Console.WriteLine or a no-op.
        /// </summary>
        public static Action<string> PrintAction
        {
            get => _printAction ??= CreateUnityPrintAction();
            set => _printAction = value;
        }

        /// <summary>
        /// Delegate for warnings. Defaults to UnityEngine.Debug.LogWarning.
        /// Tests can set this to a no-op.
        /// </summary>
        public static Action<string> WarnAction
        {
            get => _warnAction ??= CreateUnityWarnAction();
            set => _warnAction = value;
        }

        // Separate methods to isolate Unity references - only JIT compiled when called
        private static Action<ulong> CreateUnitySeedAction() => s => UnityEngine.Random.InitState((int)s);
        private static Action<string> CreateUnityPrintAction() => s => UnityEngine.Debug.Log(s);
        private static Action<string> CreateUnityWarnAction() => s => UnityEngine.Debug.LogWarning(s);

        /// <summary>
        /// Initialize RNG with optional seed. If seed is null, uses system time.
        /// Seeds both Unity's RNG (UnityEngine.Random.InitState) and the shared System.Random.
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
