namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UI;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.UI;

    [TestFixture]
    public sealed class AmbientParticlesUITests
    {
        private const string ParticleSpritePath = "Assets/CapySwarm/Content/Art/UI/Particles/circle_05.png";

        private string _tempDir;
        private GameObject _globalStateGo;
        private GameObject _particlesGo;
        private Sprite _sprite;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_ambient_particles_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);

            _sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ParticleSpritePath);
            Assert.IsNotNull(_sprite, $"Particle sprite not found at {ParticleSpritePath}.");
        }

        [TearDown]
        public void TearDown()
        {
            if (_particlesGo != null) UnityEngine.Object.DestroyImmediate(_particlesGo);
            if (_globalStateGo != null) UnityEngine.Object.DestroyImmediate(_globalStateGo);
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        private GlobalState CreateGlobalState()
        {
            _globalStateGo = new GameObject("GlobalStateHost");
            var gs = _globalStateGo.AddComponent<GlobalState>();
            _ = gs.State; // force EnsureInitialized (EditMode Awake is not reliable).
            return gs;
        }

        private AmbientParticlesUI Build()
        {
            _particlesGo = new GameObject("AmbientParticles", typeof(RectTransform));
            var component = _particlesGo.AddComponent<AmbientParticlesUI>();

            var so = new SerializedObject(component);
            so.FindProperty("_particleSprite").objectReferenceValue = _sprite;
            so.ApplyModifiedPropertiesWithoutUndo();

            InvokePrivate(component, "Awake");
            InvokePrivate(component, "OnEnable");
            return component;
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method, $"{target.GetType().Name} has no private method '{methodName}'.");
            method.Invoke(target, args);
        }

        private static Image[] GetParticleImages(AmbientParticlesUI component)
        {
            return component.GetComponentsInChildren<Image>(true);
        }

        /// <summary>
        /// Reads the private per-particle velocity array directly — the hash-derived speed is only
        /// observable through a live <see cref="AmbientParticlesUI.TickForTests"/> otherwise, and a
        /// tick large enough to measure reliably risks crossing a particle's staggered initial phase
        /// past the 8s lifetime mid-measurement (turning its displacement into an unrelated respawn
        /// jump instead of a clean velocity*dt step). Reflection sidesteps that timing coupling
        /// entirely, matching this project's established private-field-inspection convention
        /// (VirtualJoystickSettingsTests.GetMaxDistance) for a value with no other public accessor.
        /// </summary>
        private static Vector2[] GetVelocities(AmbientParticlesUI component)
        {
            var field = typeof(AmbientParticlesUI).GetField("_velocities", BindingFlags.NonPublic | BindingFlags.Instance);
            return (Vector2[])field.GetValue(component);
        }

        /// <summary>
        /// Reads the private per-particle age array directly — reconstructing whether a
        /// staggered-phase particle's SPAWN point (not its current mid-flight position) lies inside
        /// the emission box needs the age each particle was fast-forwarded by at construction.
        /// </summary>
        private static float[] GetAges(AmbientParticlesUI component)
        {
            var field = typeof(AmbientParticlesUI).GetField("_ages", BindingFlags.NonPublic | BindingFlags.Instance);
            return (float[])field.GetValue(component);
        }

        // ==================== pool construction ====================

        [Test]
        public void Awake_BuildsExactlyFifteenPooledParticleImages()
        {
            CreateGlobalState();
            var component = Build();

            Assert.AreEqual(15, GetParticleImages(component).Length);
        }

        [Test]
        public void Awake_EveryParticleImage_HasRaycastTargetDisabled()
        {
            CreateGlobalState();
            var component = Build();

            foreach (var image in GetParticleImages(component))
                Assert.IsFalse(image.raycastTarget, $"{image.name} must not block raycasts.");
        }

        [Test]
        public void Awake_EveryParticle_SpawnPointLiesInsideTheCenteredEmissionBox()
        {
            CreateGlobalState();
            var component = Build();

            var images = GetParticleImages(component);
            var velocities = GetVelocities(component);
            var ages = GetAges(component);

            for (int i = 0; i < images.Length; i++)
            {
                // The initial phase stagger fast-forwards a particle to a point partway through its
                // lifetime (position = spawn + velocity*age), so its CURRENT position can legitimately
                // sit outside the box — reconstruct the actual spawn point before checking the bound.
                Vector2 spawn = images[i].rectTransform.anchoredPosition - velocities[i] * ages[i];
                Assert.LessOrEqual(Mathf.Abs(spawn.x), 600.01f, $"particle {i} spawn point outside the 1200-wide emission box.");
                Assert.LessOrEqual(Mathf.Abs(spawn.y), 400.01f, $"particle {i} spawn point outside the 800-tall emission box.");
            }
        }

        [Test]
        public void Awake_EveryParticle_HasScaleInRange()
        {
            CreateGlobalState();
            var component = Build();

            foreach (var image in GetParticleImages(component))
            {
                float scale = image.transform.localScale.x;
                Assert.GreaterOrEqual(scale, 0.2f, $"{image.name} scale below the 0.2 floor.");
                Assert.LessOrEqual(scale, 0.4f, $"{image.name} scale above the 0.4 ceiling.");
            }
        }

        // ==================== hash-derived velocity ====================

        [Test]
        public void Awake_EveryParticle_HasVelocityMagnitudeInRange()
        {
            CreateGlobalState();
            var component = Build();

            foreach (var velocity in GetVelocities(component))
            {
                float speed = velocity.magnitude;
                Assert.GreaterOrEqual(speed, 5f - 0.01f, "a particle's speed is below the 5 units/s floor.");
                Assert.LessOrEqual(speed, 15f + 0.01f, "a particle's speed is above the 15 units/s ceiling.");
            }
        }

        [Test]
        public void TickForTests_MovesEveryParticle_Upward()
        {
            CreateGlobalState();
            var component = Build();
            var images = GetParticleImages(component);
            var before = images.Select(i => i.rectTransform.anchoredPosition.y).ToArray();

            // A small dt keeps this well clear of any particle's staggered initial phase crossing the
            // 8s lifetime mid-tick (the closest observed margin is ~0.8s) — see GetVelocities' doc.
            component.TickForTests(0.01f);

            for (int i = 0; i < images.Length; i++)
            {
                float deltaY = images[i].rectTransform.anchoredPosition.y - before[i];
                Assert.Greater(deltaY, 0f, $"particle {i} did not drift upward.");
            }
        }

        // ==================== lifetime / respawn ====================

        [Test]
        public void TickForTests_PastLifetime_RespawnsInsideTheEmissionBox()
        {
            CreateGlobalState();
            var component = Build();

            // A single tick well past the 8s lifetime forces every particle to respawn exactly once,
            // regardless of its staggered starting phase.
            component.TickForTests(8.1f);

            foreach (var image in GetParticleImages(component))
            {
                Vector2 pos = image.rectTransform.anchoredPosition;
                Assert.LessOrEqual(Mathf.Abs(pos.x), 600.01f, $"{image.name} respawned outside the emission box (x).");
                Assert.LessOrEqual(Mathf.Abs(pos.y), 400.01f, $"{image.name} respawned outside the emission box (y).");
            }
        }

        // ==================== Reduced Motion gate ====================

        [Test]
        public void Awake_ReducedMotionAlreadyOn_ParticlesStartHidden()
        {
            var gs = CreateGlobalState();
            gs.SetReducedMotionMode(true);

            var component = Build();

            foreach (var image in GetParticleImages(component))
                Assert.IsFalse(image.gameObject.activeSelf, $"{image.name} must start hidden under Reduced Motion.");
        }

        [Test]
        public void SettingsChanged_ReducedMotionOn_HidesAllParticles()
        {
            var gs = CreateGlobalState();
            var component = Build();

            gs.SetReducedMotionMode(true);

            foreach (var image in GetParticleImages(component))
                Assert.IsFalse(image.gameObject.activeSelf);
        }

        [Test]
        public void SettingsChanged_ReducedMotionOffAgain_ResumesAllParticles()
        {
            var gs = CreateGlobalState();
            var component = Build();

            gs.SetReducedMotionMode(true);
            gs.SetReducedMotionMode(false);

            foreach (var image in GetParticleImages(component))
                Assert.IsTrue(image.gameObject.activeSelf);
        }

        /// <summary>The off-to-on resume respawn used to reset every particle's age to
        /// zero together, so the whole field would recycle in lockstep at every 8s boundary afterward
        /// — the exact lockstep problem the initial pool build's phase stagger exists to avoid. The
        /// resume must stagger too.</summary>
        [Test]
        public void SettingsChanged_ReducedMotionOffAgain_StaggersTheResumedAges_NotAllAtZero()
        {
            var gs = CreateGlobalState();
            var component = Build();

            gs.SetReducedMotionMode(true);
            gs.SetReducedMotionMode(false);

            var images = GetParticleImages(component);
            var velocities = GetVelocities(component);
            var ages = GetAges(component);

            Assert.GreaterOrEqual(ages.Distinct().Count(), 5, "resumed ages must be staggered, not a handful of coincidentally-equal values.");
            Assert.Greater(ages.Max() - ages.Min(), 1f, "resumed ages must spread by more than 1 second, not cluster near zero.");

            for (int i = 0; i < images.Length; i++)
            {
                Vector2 spawn = images[i].rectTransform.anchoredPosition - velocities[i] * ages[i];
                Assert.LessOrEqual(Mathf.Abs(spawn.x), 600.01f, $"particle {i} resumed spawn point outside the emission box (x).");
                Assert.LessOrEqual(Mathf.Abs(spawn.y), 400.01f, $"particle {i} resumed spawn point outside the emission box (y).");
            }
        }

        [Test]
        public void OnDestroy_UnsubscribesFromSettingsChanged_NoExceptionOnLaterChange()
        {
            var gs = CreateGlobalState();
            Build();

            UnityEngine.Object.DestroyImmediate(_particlesGo);
            _particlesGo = null;

            Assert.DoesNotThrow(() => gs.SetReducedMotionMode(true));
        }

        // ==================== Hash12 ====================

        [Test]
        public void Hash12_SameInput_AlwaysReturnsSameOutput()
        {
            float first = AmbientParticlesUI.Hash12(3f, 7f);
            float second = AmbientParticlesUI.Hash12(3f, 7f);

            Assert.AreEqual(first, second);
        }

        /// <summary>Golden-value pins for the hash arithmetic itself, not just its statistical
        /// properties (determinism/distinctness/range, all covered by the other Hash12 tests) — a bug
        /// that shifted every output by the same amount, or reordered the fract/dot steps, could still
        /// pass those while producing the wrong field entirely. Values are the real channel inputs
        /// Respawn feeds Hash12, pinned from the engine implementation itself (a float32 simulation approximates
        /// Mathf closely but can drift by an ULP-amplified margin on some inputs).</summary>
        [TestCase(0f, 0f, 0f)]
        [TestCase(17f, 3f, 0.20703125f)]
        [TestCase(97f, 19f, 0.8029785f)]
        public void Hash12_MatchesGoldenReferenceValues(float x, float y, float expected)
        {
            Assert.AreEqual(expected, AmbientParticlesUI.Hash12(x, y), 1e-5f);
        }

        [Test]
        public void Hash12_DistinctInputs_ProduceDistinctOutputs()
        {
            // The same channel-offset pairs Respawn uses to derive independent values from one
            // (index, respawnCount) pair — confirms they don't collide for a real input.
            var outputs = new[]
            {
                AmbientParticlesUI.Hash12(0f, 0f),
                AmbientParticlesUI.Hash12(17f, 3f),
                AmbientParticlesUI.Hash12(41f, 7f),
                AmbientParticlesUI.Hash12(71f, 13f),
                AmbientParticlesUI.Hash12(97f, 19f),
            };

            Assert.AreEqual(outputs.Length, outputs.Distinct().Count(), "Hash12 produced a collision across distinct inputs.");
        }

        [Test]
        public void Hash12_AlwaysReturnsAValueInZeroToOneRange()
        {
            for (int i = 0; i < 15; i++)
            {
                float value = AmbientParticlesUI.Hash12(i, i * 3f + 1f);
                Assert.GreaterOrEqual(value, 0f);
                Assert.Less(value, 1f);
            }
        }
    }
}
