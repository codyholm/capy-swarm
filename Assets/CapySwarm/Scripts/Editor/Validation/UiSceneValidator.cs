using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CapySwarm.Validation
{
    public static class UiSceneValidator
    {
        private const string ScenesDir = "Assets/CapySwarm/Content/Scenes";
        private const string OutArgPrefix = "--ui_scenes_out=";

        public readonly struct SceneResult
        {
            public readonly string ScenePath;
            public readonly string Error; // null when clean

            public SceneResult(string scenePath, string error)
            {
                ScenePath = scenePath;
                Error = error;
            }
        }

        public sealed class SweepResult
        {
            public readonly List<SceneResult> Scenes = new List<SceneResult>();
            public int ErrorCount => Scenes.Count(s => s.Error != null);
        }

        /// <summary>Entry point for -executeMethod. Exits the editor process.</summary>
        public static void Run()
        {
            int exitCode = 1;
            try
            {
                SweepResult result = Validate();
                string summary = result.ErrorCount == 0
                    ? $"PASS: {result.Scenes.Count} scenes loaded, 0 errors"
                    : $"FAIL: {result.Scenes.Count} scenes loaded, {result.ErrorCount} errors";

                Console.WriteLine(summary);
                Debug.Log(summary);
                foreach (var scene in result.Scenes)
                {
                    if (scene.Error != null)
                    {
                        Console.WriteLine($"  {scene.ScenePath}: {scene.Error}");
                        Debug.LogError($"validate_ui_scenes: {scene.ScenePath}: {scene.Error}");
                    }
                }

                string outPath = FindOutArg();
                if (!string.IsNullOrEmpty(outPath))
                    WriteJson(outPath, result);

                exitCode = result.ErrorCount == 0 ? 0 : 1;
            }
            catch (Exception e)
            {
                Console.WriteLine($"validate_ui_scenes: ERROR {e.GetType().Name}: {e.Message}");
                Debug.LogError($"validate_ui_scenes: ERROR {e}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        /// <summary>
        /// Runs the sweep and returns per-scene results. Separated from Run() so it stays
        /// unit-testable without terminating the editor (mirrors AssetAudit.Audit()).
        /// </summary>
        public static SweepResult Validate()
        {
            var result = new SweepResult();

            if (!Directory.Exists(ScenesDir))
                return result;

            foreach (string scenePath in Directory.GetFiles(ScenesDir, "*.unity", SearchOption.AllDirectories)
                         .Select(p => p.Replace('\\', '/'))
                         .OrderBy(p => p, StringComparer.Ordinal))
            {
                result.Scenes.Add(ValidateScene(scenePath));
            }

            return result;
        }

        private static SceneResult ValidateScene(string scenePath)
        {
            Scene scene = default;
            try
            {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                if (!scene.IsValid())
                    return new SceneResult(scenePath, "OpenScene returned an invalid scene handle");

                string missingScriptError = FindMissingScript(scene);
                return new SceneResult(scenePath, missingScriptError);
            }
            catch (Exception e)
            {
                return new SceneResult(scenePath, $"load exception: {e.GetType().Name}: {e.Message}");
            }
            finally
            {
                if (scene.IsValid())
                    EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        /// <summary>Returns a description of the first GameObject carrying a missing script
        /// reference, or null if the scene is clean. Same detection as
        /// GameSceneTests.AssertNoMissingScripts (a missing script component reads back as null
        /// from GetComponents&lt;Component&gt;()), generalized across every GameObject in the
        /// scene rather than one scene's test fixture.</summary>
        private static string FindMissingScript(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                {
                    var components = transform.gameObject.GetComponents<Component>();
                    for (int i = 0; i < components.Length; i++)
                    {
                        if (components[i] == null)
                            return $"missing script on GameObject '{GetPath(transform)}'";
                    }
                }
            }
            return null;
        }

        // Identical to AssetAudit.GetHierarchyPath; not unified since neither is public and
        // there's no shared call site today. Unify if either evolves.
        private static string GetPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private static string FindOutArg()
        {
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (arg.StartsWith(OutArgPrefix, StringComparison.Ordinal))
                    return arg.Substring(OutArgPrefix.Length);
            }
            return null;
        }

        private static void WriteJson(string outPath, SweepResult result)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("{\n");
            sb.Append($"  \"scenes_checked\": {result.Scenes.Count},\n");
            sb.Append($"  \"error_count\": {result.ErrorCount},\n");
            sb.Append("  \"scenes\": [\n");
            for (int i = 0; i < result.Scenes.Count; i++)
            {
                var s = result.Scenes[i];
                string errorJson = s.Error == null ? "null" : $"\"{EscapeJson(s.Error)}\"";
                sb.Append($"    {{ \"path\": \"{EscapeJson(s.ScenePath)}\", \"error\": {errorJson} }}");
                sb.Append(i < result.Scenes.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n");
            sb.Append("}\n");

            string directory = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            File.WriteAllText(outPath, sb.ToString());
        }

        private static string EscapeJson(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");
    }
}
