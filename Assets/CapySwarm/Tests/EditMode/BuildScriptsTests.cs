using System;
using CapySwarm.Editor.Build;
using NUnit.Framework;
using UnityEditor;

namespace CapySwarm.Tests
{
    public sealed class BuildScriptsTests
    {
        [TestCase("1", 1)]
        [TestCase("42", 42)]
        public void ParseIosBuildNumberOrThrow_AcceptsPositiveInteger(
            string value,
            int expected)
        {
            int actual = BuildScripts.ParseIosBuildNumberOrThrow(
                new[] { "Unity", $"--ios_build_number={value}" });

            Assert.AreEqual(expected, actual);
        }

        [TestCaseSource(nameof(InvalidIosBuildNumberArguments))]
        public void ParseIosBuildNumberOrThrow_RejectsMissingOrInvalidValue(string[] arguments)
        {
            Assert.Throws<ArgumentException>(
                () => BuildScripts.ParseIosBuildNumberOrThrow(arguments));
        }

        [Test]
        public void ExecuteIosBuild_AppliesAndRestoresRequestedNumber()
        {
            const int requestedBuildNumber = 987654;
            string previousBuildNumber = PlayerSettings.iOS.buildNumber;

            try
            {
                BuildScripts.ExecuteIosBuild(
                    requestedBuildNumber,
                    () => Assert.AreEqual(
                        requestedBuildNumber.ToString(),
                        PlayerSettings.iOS.buildNumber));

                Assert.AreEqual(previousBuildNumber, PlayerSettings.iOS.buildNumber);
            }
            finally
            {
                PlayerSettings.iOS.buildNumber = previousBuildNumber;
            }
        }

        [Test]
        public void ExecuteIosBuild_RestoresPreviousNumberWhenBuildThrows()
        {
            const int requestedBuildNumber = 987654;
            string previousBuildNumber = PlayerSettings.iOS.buildNumber;

            try
            {
                Assert.Throws<InvalidOperationException>(() =>
                    BuildScripts.ExecuteIosBuild(
                        requestedBuildNumber,
                        () => throw new InvalidOperationException("Injected build failure.")));

                Assert.AreEqual(previousBuildNumber, PlayerSettings.iOS.buildNumber);
            }
            finally
            {
                PlayerSettings.iOS.buildNumber = previousBuildNumber;
            }
        }

        private static object[] InvalidIosBuildNumberArguments => new object[]
        {
            new object[] { new[] { "Unity" } },
            new object[] { new[] { "Unity", "--ios_build_number=" } },
            new object[] { new[] { "Unity", "--ios_build_number=0" } },
            new object[] { new[] { "Unity", "--ios_build_number=-1" } },
            new object[] { new[] { "Unity", "--ios_build_number=three" } },
        };
    }
}
