using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Validation
{
    public static class AssetAudit
    {
        private const string ScriptsRoot = "Assets/Scripts";
        private static readonly string[] ForbiddenSegments = { "assetlib", "_RawSource" };

        // Matches Resources.Load("path") and Resources.Load<Type>("path"),
        // capturing the quoted path literal.
        private static readonly Regex ResourcesLoadRegex = new Regex(
            @"Resources\s*\.\s*Load\s*(?:<[^>]+>)?\s*\(\s*""([^""]*)""",
            RegexOptions.Compiled);

        /// <summary>Entry point for -executeMethod. Exits the editor process.</summary>
        public static void Run()
        {
            int exitCode = 1;
            try
            {
                exitCode = Audit();
            }
            catch (Exception e)
            {
                Console.WriteLine($"asset_audit: ERROR {e.GetType().Name}: {e.Message}");
                Debug.LogError($"asset_audit: ERROR {e}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        /// <summary>
        /// Runs the audit and returns a process exit code (0 = clean, 1 = violations).
        /// Separated from Run() so it stays unit-testable without terminating the editor.
        /// </summary>
        public static int Audit()
        {
            int scanned = 0;
            var missing = new List<string>();
            var forbidden = new List<string>();

            // (1) Resources.Load path resolution.
            string scriptsDir = ScriptsRoot;
            if (Directory.Exists(scriptsDir))
            {
                foreach (string file in Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories))
                {
                    string source = StripComments(File.ReadAllText(file));
                    foreach (Match m in ResourcesLoadRegex.Matches(source))
                    {
                        string path = m.Groups[1].Value;
                        scanned++;
                        if (Resources.Load<UnityEngine.Object>(path) == null)
                        {
                            missing.Add($"{path}  (in {file})");
                        }
                    }
                }
            }

            // (2) Forbidden folder segments across all project assets.
            foreach (string assetPath in AssetDatabase.GetAllAssetPaths())
            {
                if (!assetPath.StartsWith("Assets/", StringComparison.Ordinal))
                {
                    continue; // ignore Packages/ and built-in assets
                }

                foreach (string segment in ForbiddenSegments)
                {
                    if (assetPath.IndexOf(segment, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        forbidden.Add(assetPath);
                        break;
                    }
                }
            }

            foreach (string m in missing)
            {
                Debug.LogError($"asset_audit: missing Resources ref -> {m}");
            }
            foreach (string f in forbidden)
            {
                Debug.LogError($"asset_audit: forbidden asset path -> {f}");
            }

            string summary = $"asset_audit: scanned {scanned} refs, missing={missing.Count}, forbidden={forbidden.Count}";
            Console.WriteLine(summary);
            Debug.Log(summary);

            return (missing.Count == 0 && forbidden.Count == 0) ? 0 : 1;
        }

        /// <summary>
        /// Strips // line comments and /* */ block comments so the Resources.Load
        /// scan matches real call sites, not documentation examples (including this
        /// file's own comments). Deliberately lightweight — a full C# lexer isn't
        /// warranted yet; string-literal false positives can be handled lazily if
        /// they ever arise.
        /// </summary>
        private static string StripComments(string source)
        {
            source = Regex.Replace(source, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
            source = Regex.Replace(source, @"//[^\n]*", string.Empty);
            return source;
        }
    }
}
