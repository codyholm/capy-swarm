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
    using CapySwarm.Rendering;
    using CapySwarm.Services;
    using CapySwarm.UI;

    /// <summary>
    /// <see cref="AbilityEffectMotion"/>'s two pooling-and-accessibility contracts:
    ///
    /// 1. A rented instance is released mid-animation, so the pose it was left in must NOT become the
    ///    next rental's baseline. <see cref="AbilityEffectMotion.Configure"/> captures whatever scale
    ///    its target currently holds, so without a restore on release a collapsing or pulsing effect
    ///    compounds its own shrink on every reuse until it vanishes.
    /// 2. Under Reduced Motion every animated aspect snaps to a static informational pose and stays
    ///    there, while the informational content itself (the sprite, its visibility, its opacity)
    ///    survives untouched.
    ///
    /// EditMode does not deliver <c>OnDisable</c>/<c>Update</c> to a non-ExecuteInEditMode component,
    /// so those two lifecycle messages are invoked explicitly here -- the same convention
    /// ArenaSelectControllerTests and ScrollFocusTargetTests already use for edit-mode fixtures.
    /// </summary>
    [TestFixture]
    public sealed class AbilityEffectMotionTests
    {
        private const float BaseScale = 1.75f;
        private const float CollapseToScale = 0.08f;

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            // Configure reads AnimationSettings.ShouldAnimate, which reaches GlobalState.Instance.State
            // -- redirect saves the same way AnimationSettingsFoundationTests does so this fixture can
            // never touch the real save file.
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_ability_effect_motion_tests_" + Guid.NewGuid().ToString("N"));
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
        public void Release_RestoresTheBasePose_SoASecondRentalDoesNotCompoundTheFirst()
        {
            AbilityEffectMotion motion = BuildMotion(out GameObject root, out Transform target);

            // ---- first rental: a collapsing effect, posed at its full base scale ----
            motion.Configure(
                motionTarget: target,
                durationSeconds: 0.4f,
                collapseToScale: CollapseToScale);

            float firstRentalBase = target.localScale.x;
            Assert.AreEqual(BaseScale, firstRentalBase, 1e-5f,
                "a freshly configured rental must be posed at its base scale.");

            // EditMode never ticks Update, so reproduce the pose a mid-collapse frame leaves behind:
            // ApplyFrame writes _baseScale * multiplier plus a spin rotation straight onto the target.
            target.localScale = Vector3.one * (firstRentalBase * CollapseToScale);
            target.localRotation = Quaternion.Euler(0f, 0f, 37f);

            // ---- release: AbilityEffectPool.Release deactivates the rented instance ----
            root.SetActive(false);
            InvokePrivate(motion, "OnDisable");

            Assert.AreEqual(firstRentalBase, target.localScale.x, 1e-5f,
                "release must hand the instance back at its base scale, not at the pose the animation left.");
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, target.localRotation), 1e-3f,
                "release must hand the instance back unrotated.");

            // ---- second rental: must start from the SAME base as the first ----
            root.SetActive(true);
            motion.Configure(
                motionTarget: target,
                durationSeconds: 0.4f,
                collapseToScale: CollapseToScale);

            Assert.AreEqual(firstRentalBase, target.localScale.x, 1e-5f,
                "a reused instance must start its second rental from the SAME base scale as its first; "
                + "capturing the collapsed pose instead compounds the shrink on every reuse.");
        }

        [Test]
        public void ReducedMotion_HoldsAStaticInformationalPose()
        {
            SetReducedMotion(true);

            AbilityEffectMotion motion = BuildMotion(out _, out Transform target);
            SpriteRenderer sprite = target.GetComponent<SpriteRenderer>();
            Color baseColor = sprite.color;

            // Every decorative channel this component drives is requested at once: spin, pulse,
            // collapse and a fade that starts immediately.
            motion.Configure(
                motionTarget: target,
                durationSeconds: 0.5f,
                fadeStartFraction: 0f,
                spinDegreesPerSecond: 120f,
                pulseAmplitude: 0.3f,
                pulseFrequencyHz: 2f,
                collapseToScale: CollapseToScale,
                fadeSprites: new[] { sprite });

            AssertStaticInformationalPose(target, sprite, baseColor, "immediately after Configure");

            // Frames that would otherwise have spun, pulsed, collapsed and faded it.
            InvokePrivate(motion, "Update");
            InvokePrivate(motion, "Update");
            InvokePrivate(motion, "Update");

            AssertStaticInformationalPose(target, sprite, baseColor, "after further frames");
        }

        private static void AssertStaticInformationalPose(
            Transform target,
            SpriteRenderer sprite,
            Color baseColor,
            string stage)
        {
            Assert.AreEqual(BaseScale, target.localScale.x, 1e-5f,
                $"reduced motion must hold the effect at its base scale ({stage}).");
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, target.localRotation), 1e-3f,
                $"reduced motion must hold the effect unrotated ({stage}).");
            Assert.AreEqual(baseColor.a, sprite.color.a, 1e-5f,
                $"reduced motion must hold the effect at full opacity ({stage}).");
            Assert.IsTrue(sprite.sprite != null,
                $"the informational sprite must survive reduced motion ({stage}).");
            Assert.IsTrue(sprite.enabled,
                $"the informational sprite must stay visible under reduced motion ({stage}).");
        }

        private AbilityEffectMotion BuildMotion(out GameObject root, out Transform target)
        {
            root = new GameObject("PooledEffect");
            _spawned.Add(root);

            var targetGo = new GameObject("Visual");
            targetGo.transform.SetParent(root.transform, false);
            targetGo.transform.localScale = Vector3.one * BaseScale;

            var sprite = targetGo.AddComponent<SpriteRenderer>();
            sprite.sprite = AbilityVisualFactory.HazardRingSprite;
            sprite.color = new Color(0.5f, 0.32f, 0.1f, 0.7f);

            target = targetGo.transform;
            return root.AddComponent<AbilityEffectMotion>();
        }

        private void SetReducedMotion(bool enabled)
        {
            var globalStateGo = new GameObject("GlobalStateHost");
            _spawned.Add(globalStateGo);
            var globalState = globalStateGo.AddComponent<GlobalState>();
            globalState.State.ReducedMotionMode = enabled;

            Assert.AreEqual(!enabled, AnimationSettings.ShouldAnimate,
                "the test must exercise AbilityEffectMotion through the GlobalState accessibility setting.");
        }

        private static void InvokePrivate(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(method, Is.Not.Null, $"Missing method {methodName}.");
            method.Invoke(target, null);
        }
    }
}
