namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Services;
    using CapySwarm.UI;

    /// <summary>
    /// <see cref="AbilityPulseAnimator"/> drives HerdRoar's expanding ring and BubbleGuard's
    /// break-pop, and must honor Reduced Motion: the decorative expand goes away, but the ring's
    /// informational presence -- it reached its final radius -- has to survive. Under Reduced Motion,
    /// <see cref="AbilityPulseAnimator.Begin"/> snaps straight to <c>baseScale * endScale</c> and does
    /// no further per-frame work; under normal motion, <c>Begin</c> still starts at
    /// <c>baseScale * startScale</c> and <c>Update</c> lerps toward the end scale exactly as before
    /// this change.
    /// </summary>
    [TestFixture]
    public sealed class AbilityPulseAnimatorReducedMotionTests
    {
        private const float StartScale = 0.55f;
        private const float EndScale = 1.05f;
        private static readonly Vector3 BaseScale = Vector3.one * 1.75f;

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            // Begin reads AnimationSettings.ShouldAnimate, which reaches GlobalState.Instance.State --
            // redirect saves the same way AnimationSettingsFoundationTests does so this fixture can
            // never touch the real save file.
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_ability_pulse_animator_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    UnityEngine.Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();

            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }

        [Test]
        public void ReducedMotion_SnapsToTheFinalRadius_AndDoesNoFurtherWork()
        {
            SetReducedMotion(true);
            AbilityPulseAnimator animator = BuildAnimator();

            animator.Begin(0.3f, StartScale, EndScale, BaseScale);

            Vector3 expected = BaseScale * EndScale;
            AssertScale(animator, expected, "immediately after Begin");

            InvokePrivate(animator, "Update");
            InvokePrivate(animator, "Update");
            AssertScale(animator, expected, "after further frames");
        }

        [Test]
        public void NormalMotion_StartsAtTheStartScale_AndReachesTheEndScaleOnceTheDurationElapses()
        {
            SetReducedMotion(false);
            AbilityPulseAnimator animator = BuildAnimator();

            animator.Begin(0.3f, StartScale, EndScale, BaseScale);
            AssertScale(animator, BaseScale * StartScale, "immediately after Begin");

            // Force the phase to its end in exactly one Update() call: set the internal elapsed-time
            // field past the duration BEFORE Update() adds EditMode's own, often-zero-or-unreliable
            // deltaTime, so completion never depends on real frame timing (same technique
            // AnimatedButtonTests' AdvanceTween uses).
            SetField(animator, "_elapsed", 999f);
            InvokePrivate(animator, "Update");
            AssertScale(animator, BaseScale * EndScale, "once the duration has elapsed");
        }

        private static void AssertScale(AbilityPulseAnimator animator, Vector3 expected, string stage)
        {
            Vector3 actual = animator.transform.localScale;
            Assert.AreEqual(expected.x, actual.x, 1e-5f, $"localScale.x {stage}.");
            Assert.AreEqual(expected.y, actual.y, 1e-5f, $"localScale.y {stage}.");
            Assert.AreEqual(expected.z, actual.z, 1e-5f, $"localScale.z {stage}.");
        }

        private AbilityPulseAnimator BuildAnimator()
        {
            var go = new GameObject("PulseRing");
            _spawned.Add(go);
            return go.AddComponent<AbilityPulseAnimator>();
        }

        private void SetReducedMotion(bool enabled)
        {
            var globalStateGo = new GameObject("GlobalStateHost");
            _spawned.Add(globalStateGo);
            var globalState = globalStateGo.AddComponent<GlobalState>();
            globalState.State.ReducedMotionMode = enabled;

            Assert.AreEqual(!enabled, AnimationSettings.ShouldAnimate,
                "the test must exercise AbilityPulseAnimator through the GlobalState accessibility setting.");
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{target.GetType().Name} has no private field '{name}'.");
            field.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(method, Is.Not.Null, $"Missing method {methodName}.");
            method.Invoke(target, null);
        }
    }
}
