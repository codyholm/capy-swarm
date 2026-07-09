namespace CapySwarm.Services
{
    public static class SavePathProvider
    {
        public const string SaveFileName = "capy_save.json";
        public const string BackupFileName = SaveFileName + ".bak";
        public const string TempFileName = SaveFileName + ".tmp";

        private static string _overrideDirectory;

        /// <summary>
        /// The directory the save file lives in. <see cref="UnityEngine.Application.persistentDataPath"/>
        /// unless a test has overridden it.
        /// </summary>
        public static string Directory => _overrideDirectory ?? UnityEngine.Application.persistentDataPath;

        public static string SaveFilePath => System.IO.Path.Combine(Directory, SaveFileName);
        public static string BackupFilePath => System.IO.Path.Combine(Directory, BackupFileName);
        public static string TempFilePath => System.IO.Path.Combine(Directory, TempFileName);

        /// <summary>Redirects <see cref="Directory"/> to <paramref name="directory"/> for the duration of a test.</summary>
        internal static void SetOverrideDirectoryForTests(string directory) => _overrideDirectory = directory;

        /// <summary>Restores <see cref="Directory"/> to <see cref="UnityEngine.Application.persistentDataPath"/>.</summary>
        internal static void ResetForTests() => _overrideDirectory = null;
    }
}
