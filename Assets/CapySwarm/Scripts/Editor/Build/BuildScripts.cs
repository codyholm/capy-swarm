using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// The two real build entry points, invoked headless via
    /// <c>-executeMethod CapySwarm.Editor.Build.BuildScripts.BuildIOS</c> /
    /// <c>...BuildAndroid</c>. Deliberately minimal — output-path resolution, a `--debug` flag
    /// (<c>BuildOptions.Development</c>), Android keystore-from-env, and real exit codes only; the
    /// iOS Debug/Release *Xcode configuration* (a separate axis — Unity always emits one Xcode
    /// project regardless of this flag), explicit iOS build-number selection, log tailing, and
    /// artifact-size verification are the
    /// shell-script wrappers' job (<c>devtools/ios/unity_build.sh</c> +
    /// <c>devtools/ios/ios_build.sh</c> / <c>devtools/android/build_apk.sh</c>), not this file's.
    ///
    /// No <c>[MenuItem]</c> here (unlike the scene builders) — a stray click on a multi-minute
    /// platform build is a worse accident than the scene builders' near-instant rebuilds; these two
    /// methods are meant to be invoked from the command line only.
    ///
    /// Both methods call <see cref="BuildSceneList.ApplyCanonicalOrder"/> first, so the build always
    /// uses the shipped scene order (Bootstrap -&gt; MainMenu -&gt; ArenaSelect -&gt; SkinsShop -&gt;
    /// Game) regardless of whatever order individual scene rebuilds may have left in
    /// <c>EditorBuildSettings</c>.
    /// </summary>
    public static class BuildScripts
    {
        private const string IosOutputArgPrefix = "--ios_output=";
        private const string IosBuildNumberArgPrefix = "--ios_build_number=";
        private const string AndroidOutputArgPrefix = "--android_output=";
        private const string DebugFlag = "--debug";

        private const string DefaultIosOutput = "build/ios/xcode";
        private const string DefaultAndroidOutput = "build/android/CapySwarm-debug.apk";

        // Android keystore: read from env vars, never from committed config. All four must
        // be present to override Unity's default debug-signing (partial config is more likely a typo
        // than intent, so it's rejected rather than half-applied).
        private const string KeystorePathEnv = "ANDROID_KEYSTORE_PATH";
        private const string KeystorePassEnv = "ANDROID_KEYSTORE_PASS";
        private const string KeyAliasEnv = "ANDROID_KEY_ALIAS";
        private const string KeyAliasPassEnv = "ANDROID_KEY_ALIAS_PASS";

        public static void BuildIOS()
        {
            int exitCode = 1;
            try
            {
                string output = ReadArg(IosOutputArgPrefix, DefaultIosOutput);
                int buildNumber = ParseIosBuildNumberOrThrow(Environment.GetCommandLineArgs());
                ExecuteIosBuild(
                    buildNumber,
                    () => exitCode = Run(BuildTarget.iOS, output, nameof(BuildIOS)));
            }
            catch (Exception ex)
            {
                Debug.LogError($"BuildScripts.{nameof(BuildIOS)}: EXCEPTION {ex}");
            }

            EditorApplication.Exit(exitCode);
        }

        public static void BuildAndroid()
        {
            int exitCode = 1;
            try
            {
                ApplyAndroidKeystoreFromEnv();
                string output = ReadArg(AndroidOutputArgPrefix, DefaultAndroidOutput);
                exitCode = Run(BuildTarget.Android, output, nameof(BuildAndroid));
            }
            catch (Exception ex)
            {
                Debug.LogError($"BuildScripts.{nameof(BuildAndroid)}: EXCEPTION {ex}");
            }

            EditorApplication.Exit(exitCode);
        }

        private static void ApplyAndroidKeystoreFromEnv()
        {
            string path = Environment.GetEnvironmentVariable(KeystorePathEnv);
            string storePass = Environment.GetEnvironmentVariable(KeystorePassEnv);
            string alias = Environment.GetEnvironmentVariable(KeyAliasEnv);
            string aliasPass = Environment.GetEnvironmentVariable(KeyAliasPassEnv);

            bool anySet = !string.IsNullOrWhiteSpace(path) || !string.IsNullOrWhiteSpace(storePass)
                || !string.IsNullOrWhiteSpace(alias) || !string.IsNullOrWhiteSpace(aliasPass);
            bool allSet = !string.IsNullOrWhiteSpace(path) && !string.IsNullOrWhiteSpace(storePass)
                && !string.IsNullOrWhiteSpace(alias) && !string.IsNullOrWhiteSpace(aliasPass);

            if (!anySet)
            {
                // Explicit reset (not just "leave it alone") — PlayerSettings persists to the
                // serialized ProjectSettings.asset across separate batchmode invocations, so a PRIOR
                // run that applied a custom keystore would otherwise leak into this one.
                PlayerSettings.Android.useCustomKeystore = false;
                Debug.Log("BuildScripts.BuildAndroid: no keystore env vars set, using Unity's default debug signing.");
                return;
            }

            if (!allSet)
            {
                PlayerSettings.Android.useCustomKeystore = false;
                Debug.LogWarning(
                    $"BuildScripts.BuildAndroid: only SOME of {KeystorePathEnv}/{KeystorePassEnv}/{KeyAliasEnv}/{KeyAliasPassEnv} " +
                    "are set — ignoring all of them and falling back to Unity's default debug signing (partial config looks like a typo, not intent).");
                return;
            }

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = path;
            PlayerSettings.Android.keystorePass = storePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = aliasPass;
            Debug.Log($"BuildScripts.BuildAndroid: custom keystore applied from env vars ({path}).");
        }

        internal static int ParseIosBuildNumberOrThrow(string[] arguments)
        {
            if (arguments == null)
                throw new ArgumentNullException(nameof(arguments));

            foreach (string argument in arguments)
            {
                if (!argument.StartsWith(IosBuildNumberArgPrefix, StringComparison.Ordinal))
                    continue;

                string value = argument.Substring(IosBuildNumberArgPrefix.Length);
                if (int.TryParse(
                        value,
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out int buildNumber)
                    && buildNumber > 0)
                {
                    return buildNumber;
                }

                throw new ArgumentException(
                    $"{IosBuildNumberArgPrefix}<number> requires a positive integer.",
                    nameof(arguments));
            }

            throw new ArgumentException(
                $"The iOS release export requires {IosBuildNumberArgPrefix}<number>.",
                nameof(arguments));
        }

        internal static void ExecuteIosBuild(int buildNumber, Action build)
        {
            if (buildNumber <= 0)
                throw new ArgumentOutOfRangeException(nameof(buildNumber));
            if (build == null)
                throw new ArgumentNullException(nameof(build));

            string previousBuildNumber = PlayerSettings.iOS.buildNumber;
            try
            {
                PlayerSettings.iOS.buildNumber = buildNumber.ToString(CultureInfo.InvariantCulture);
                build.Invoke();
            }
            finally
            {
                PlayerSettings.iOS.buildNumber = previousBuildNumber;
            }
        }

        private static int Run(BuildTarget target, string outputPath, string methodName)
        {
            try
            {
                BuildSceneList.ApplyCanonicalOrder();

                string fullPath = Path.GetFullPath(outputPath);
                string parentDir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(parentDir))
                    Directory.CreateDirectory(parentDir);

                BuildOptions options = HasFlag(DebugFlag) ? BuildOptions.Development : BuildOptions.None;
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = BuildSceneList.CanonicalScenePaths,
                    locationPathName = fullPath,
                    target = target,
                    options = options,
                });

                if (report.summary.result == BuildResult.Succeeded)
                {
                    Debug.Log($"BuildScripts.{methodName}: SUCCESS -> {report.summary.outputPath} ({report.summary.totalSize} bytes).");
                    return 0;
                }

                Debug.LogError($"BuildScripts.{methodName}: FAILED ({report.summary.result}, {report.summary.totalErrors} errors).");
                return 1;
            }
            catch (Exception ex)
            {
                Debug.LogError($"BuildScripts.{methodName}: EXCEPTION {ex}");
                return 1;
            }
        }

        private static string ReadArg(string prefix, string fallback)
        {
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (arg.StartsWith(prefix, StringComparison.Ordinal))
                    return arg.Substring(prefix.Length);
            }
            return fallback;
        }

        private static bool HasFlag(string flag)
        {
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (arg == flag)
                    return true;
            }
            return false;
        }
    }
}
