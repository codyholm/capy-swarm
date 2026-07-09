using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CapySwarm.Game;

namespace CapySwarm.Tests
{
    [TestFixture]
    public sealed class GameplayHarnessTests
    {
        [UnityTest]
        public IEnumerator RunSeededDemo()
        {
            string rawArgs = Environment.GetEnvironmentVariable(CapyDemoArgsProvider.EnvironmentVariableName);
            if (string.IsNullOrWhiteSpace(rawArgs))
            {
                Assert.Ignore($"{CapyDemoArgsProvider.EnvironmentVariableName} is unset; gameplay suite owns this harness test.");
                yield break;
            }

            string reportPath = GameplayHarnessSupport.GetReportPathOrFail(rawArgs);
            int runSeconds = GameplayHarnessSupport.GetRunSeconds(rawArgs);

            var result = new GameplayHarnessSupport.HarnessRunResult();
            yield return GameplayHarnessSupport.RunSeededDemoOnce(rawArgs, runSeconds, reportPath, result);

            Assert.IsTrue(File.Exists(reportPath), $"demo report should exist at {reportPath}");
            GameplayHarnessSupport.AssertReportJsonParses(result.ReportJson, reportPath);
        }
    }

    [TestFixture]
    public sealed class LogCaptureProbeTests
    {
        [Test]
        [Explicit("Run explicitly with -testFilter LogCaptureProbe so the orchestrator can inspect Unity's -logFile output.")]
        public void CapytestLines_AreEmittedForUnityLogCaptureProbe()
        {
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);

            Debug.Log("CAPYTEST v=1 event=probe_start seed=42");
            Debug.Log("CAPYTEST v=1 event=probe_snapshot frame=1 t_seconds=0.0166667");
            Debug.Log("CAPYTEST v=1 event=probe_summary status=ok");
        }
    }

    [TestFixture]
    public sealed class HarnessStabilityProbeTests
    {
        [UnityTest]
        [Explicit("Run explicitly with -testFilter HarnessStabilityProbe after the harness suite is available.")]
        public IEnumerator RunTwiceWithHarnessReset_ProducesIdenticalReports()
        {
            string rawArgs = Environment.GetEnvironmentVariable(CapyDemoArgsProvider.EnvironmentVariableName);
            if (string.IsNullOrWhiteSpace(rawArgs))
            {
                Assert.Ignore($"{CapyDemoArgsProvider.EnvironmentVariableName} is unset; stability probe needs the same args as the suite.");
                yield break;
            }

            int runSeconds = GameplayHarnessSupport.GetRunSeconds(rawArgs);
            GameplayHarnessSupport.AssertSeeded(rawArgs);

            string firstPath = GameplayHarnessSupport.TempReportPath("first");
            string secondPath = GameplayHarnessSupport.TempReportPath("second");
            string firstArgs = GameplayHarnessSupport.ReplaceOrAppendArgument(rawArgs, "--demo_report_path=", firstPath);
            string secondArgs = GameplayHarnessSupport.ReplaceOrAppendArgument(rawArgs, "--demo_report_path=", secondPath);

            var first = new GameplayHarnessSupport.HarnessRunResult();
            var second = new GameplayHarnessSupport.HarnessRunResult();

            yield return GameplayHarnessSupport.RunSeededDemoOnce(firstArgs, runSeconds, firstPath, first);
            yield return GameplayHarnessSupport.RunSeededDemoOnce(secondArgs, runSeconds, secondPath, second);

            GameplayHarnessSupport.AssertReportJsonParses(first.ReportJson, firstPath);
            GameplayHarnessSupport.AssertReportJsonParses(second.ReportJson, secondPath);
            Assert.AreEqual(first.ReportJson, second.ReportJson,
                "two seeded harness runs in one editor session should produce byte-identical report JSON.");

            GameplayHarnessSupport.DeleteIfExists(firstPath);
            GameplayHarnessSupport.DeleteIfExists(secondPath);
        }
    }

    internal static class GameplayHarnessSupport
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const int FixedFps = 60;

        public sealed class HarnessRunResult
        {
            public string ReportJson { get; set; }
        }

        public static IEnumerator RunSeededDemoOnce(string rawArgs, int runSeconds, string reportPath, HarnessRunResult result)
        {
            ResetHarnessStatics();
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => rawArgs);

            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null;

            int frames = (runSeconds * FixedFps) + FixedFps;
            for (int i = 0; i < frames; i++)
                yield return new WaitForFixedUpdate();

            Assert.IsTrue(File.Exists(reportPath), $"demo report should exist at {reportPath}");
            result.ReportJson = File.ReadAllText(reportPath);

            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            if (gameScene.IsValid())
                yield return SceneManager.UnloadSceneAsync(gameScene);

            ResetHarnessStatics();
        }

        public static int GetRunSeconds(string rawArgs)
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => rawArgs);
            int runSeconds = DemoMode.GetRunSeconds(12);
            DemoMode.ArgsProvider = null;
            return runSeconds;
        }

        public static string GetReportPathOrFail(string rawArgs)
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => rawArgs);
            string reportPath = DemoMode.GetReportPath();
            DemoMode.ArgsProvider = null;

            Assert.IsFalse(string.IsNullOrWhiteSpace(reportPath),
                $"{CapyDemoArgsProvider.EnvironmentVariableName} must include --demo_report_path=<path>.");
            Assert.IsFalse(reportPath.Contains(" "),
                "CAPY_DEMO_ARGS is split on spaces, so --demo_report_path must not contain spaces.");
            return reportPath;
        }

        public static void AssertSeeded(string rawArgs)
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => rawArgs);
            int? seed = DemoMode.GetSeed();
            DemoMode.ArgsProvider = null;
            Assert.IsTrue(seed.HasValue, "same-session stability proof requires --demo_seed=<int>.");
        }

        public static void AssertReportJsonParses(string json, string path)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(json), $"demo report should contain JSON: {path}");

            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                Assert.AreEqual(JsonValueKind.Object, doc.RootElement.ValueKind);
                Assert.IsTrue(doc.RootElement.TryGetProperty("version", out _), "report JSON should carry schema version.");
                Assert.IsTrue(doc.RootElement.TryGetProperty("snapshots", out _), "report JSON should carry snapshots.");
            }
        }

        public static string ReplaceOrAppendArgument(string rawArgs, string prefix, string value)
        {
            Assert.IsFalse(value.Contains(" "), "CAPY_DEMO_ARGS values must not contain spaces.");

            string[] args = rawArgs.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var rewritten = new List<string>(args.Length + 1);
            bool replaced = false;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].StartsWith(prefix, StringComparison.Ordinal))
                {
                    rewritten.Add(prefix + value);
                    replaced = true;
                }
                else
                {
                    rewritten.Add(args[i]);
                }
            }

            if (!replaced)
                rewritten.Add(prefix + value);

            return string.Join(" ", rewritten);
        }

        public static string TempReportPath(string label)
        {
            string path = Path.Combine(Path.GetTempPath(), $"capy-harness-{label}-{Guid.NewGuid():N}.json");
            Assert.IsFalse(path.Contains(" "), "temporary report path must not contain spaces.");
            return path;
        }

        public static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
                File.Delete(path);
        }

        public static void ResetHarnessStatics()
        {
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);

            DemoMode.ArgsProvider = null;
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = null;
            DemoReport.Enable(null);

            SetPrivateStaticField(typeof(HerdState), "_nextHerdId", 0);
            SetPrivateStaticField(typeof(GameRng), "_fallback", null);
            SetPrivateStaticField(typeof(CapyTestLog), "_lastFormattedLine", null);

            ClearDemoReportCollections();
            SetPrivateStaticField(typeof(DemoReport), "_arena", "unknown");
            SetPrivateStaticField(typeof(DemoReport), "_mode", "unknown");
            SetPrivateStaticField(typeof(DemoReport), "_seed", null);
            SetPrivateStaticField(typeof(DemoReport), "_runSeconds", 0);
            SetPrivateStaticField(typeof(DemoReport), "_fixedFps", FixedFps);
        }

        private static void ClearDemoReportCollections()
        {
            ClearCollectionField("_counters");
            ClearCollectionField("_snapshots");
            ClearCollectionField("_abilityPicks");
            ClearCollectionField("_abilityEvents");
            ClearCollectionField("_failures");
        }

        private static void ClearCollectionField(string fieldName)
        {
            var value = GetPrivateStaticField(typeof(DemoReport), fieldName).GetValue(null);
            switch (value)
            {
                case System.Collections.IDictionary dictionary:
                    dictionary.Clear();
                    break;
                case System.Collections.IList list:
                    list.Clear();
                    break;
                default:
                    Assert.Fail($"DemoReport.{fieldName} should be a clearable collection.");
                    break;
            }
        }

        private static FieldInfo GetPrivateStaticField(Type type, string fieldName)
        {
            FieldInfo field = type.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(field, $"{type.Name}.{fieldName} should exist for harness reset.");
            return field;
        }

        private static void SetPrivateStaticField(Type type, string fieldName, object value)
        {
            GetPrivateStaticField(type, fieldName).SetValue(null, value);
        }
    }
}
