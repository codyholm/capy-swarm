namespace CapySwarm.Services
{
    /// <summary>
    /// Path seam for <see cref="SaveService"/>'s on-disk location. Runtime installs the
    /// platform-specific persistent-data provider before the first load; tests can take precedence
    /// with a per-test directory so they never touch the real save file.
    /// </summary>
    public static class SavePathProvider
    {
        public const string SaveFileName = "capy_save.json";
        public const string BackupFileName = SaveFileName + ".bak";
        public const string TempFileName = SaveFileName + ".tmp";

        private static string _overrideDirectory;
        private static System.Func<string> _runtimeDirectoryProvider;

        /// <summary>
        /// The directory the save file lives in. A non-empty test override wins over a non-empty
        /// Runtime-provided path. Before Runtime configuration it is unavailable rather than
        /// silently falling back to the process working directory.
        /// </summary>
        public static string Directory
        {
            get
            {
                if (!string.IsNullOrEmpty(_overrideDirectory))
                    return _overrideDirectory;

                string runtimeDirectory = _runtimeDirectoryProvider?.Invoke();
                return string.IsNullOrEmpty(runtimeDirectory) ? null : runtimeDirectory;
            }
        }

        public static string SaveFilePath => CombineIfAvailable(SaveFileName);
        public static string BackupFilePath => CombineIfAvailable(BackupFileName);
        public static string TempFilePath => CombineIfAvailable(TempFileName);

        internal static bool HasRuntimeDefault => _runtimeDirectoryProvider != null;

        internal static void ConfigureRuntimeDefault(System.Func<string> directoryProvider)
        {
            if (_runtimeDirectoryProvider == null)
                _runtimeDirectoryProvider = directoryProvider;
        }

        /// <summary>Redirects <see cref="Directory"/> to <paramref name="directory"/> for the duration of a test.</summary>
        internal static void SetOverrideDirectoryForTests(string directory) => _overrideDirectory = directory;

        /// <summary>Clears both test and Runtime configuration.</summary>
        internal static void ResetForTests()
        {
            _overrideDirectory = null;
            _runtimeDirectoryProvider = null;
        }

        private static string CombineIfAvailable(string fileName)
        {
            string directory = Directory;
            return directory == null ? null : System.IO.Path.Combine(directory, fileName);
        }
    }
}
