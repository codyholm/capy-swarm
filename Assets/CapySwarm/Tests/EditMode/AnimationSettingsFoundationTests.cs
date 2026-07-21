namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using CapySwarm.Testing;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.UI;
    using UnityEngine;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using SetUp = NUnit.Framework.SetUpAttribute;
    using TearDown = NUnit.Framework.TearDownAttribute;

    [TestSuite]
    public class AnimationSettingsFoundationTests
    {
        private string _tempDir;
        private GameObject _go;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_animsettings_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) UnityEngine.Object.DestroyImmediate(_go);
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        [TestCase]
        public void ShouldAnimate_DefaultsTrue_WhenGlobalStateNotYetInitialized()
        {
            AssertBool(AnimationSettings.ShouldAnimate).IsTrue();
            AssertBool(AnimationSettings.ParticlesEnabled).IsTrue();
            AssertBool(AnimationSettings.IdleAnimationsEnabled).IsTrue();
        }

        [TestCase]
        public void GetDuration_ReturnsFullDuration_WhenAnimationAllowed()
        {
            AssertFloat(AnimationSettings.GetDuration(0.3f)).IsEqual(0.3f);
        }

        [TestCase]
        public void GetDuration_ReturnsZero_NeverHalves_WhenReducedMotionEnabled()
        {
            _go = new GameObject("GlobalStateHost");
            var state = _go.AddComponent<GlobalState>();
            state.State.ReducedMotionMode = true; // touching .State forces lazy EnsureInitialized().

            AssertBool(AnimationSettings.ShouldAnimate).IsFalse();
            AssertFloat(AnimationSettings.GetDuration(0.3f)).IsEqual(0f);
            AssertBool(AnimationSettings.ParticlesEnabled).IsFalse();
        }

        [TestCase]
        public void HapticsHelper_TierMilliseconds_MatchauthoredPort()
        {
            AssertInt(HapticsHelper.LightMs).IsEqual(10);
            AssertInt(HapticsHelper.MediumMs).IsEqual(20);
            AssertInt(HapticsHelper.HeavyMs).IsEqual(40);
            AssertInt(HapticsHelper.ErrorMs).IsEqual(50);
        }
    }
}
