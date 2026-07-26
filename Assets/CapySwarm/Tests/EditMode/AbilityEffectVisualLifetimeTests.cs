namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Rendering;
    using CapySwarm.Services;
    using CapySwarm.Types;

    /// <summary>
    /// A Snack Toss projectile's visual is rented from <see cref="AbilityEffectPool"/> for exactly as
    /// long as the simulation says the throw lasts, and that duration is DERIVED from the authored
    /// reach (<see cref="AbilityCatalog.SnackTossReachPx"/> divided by the tier's projectile speed)
    /// rather than being a fixed number of seconds. The release boundary is measured against the value
    /// recomputed from the catalog, so retuning the reach retunes the expectation with it.
    ///
    /// The same round trip is what proves pooling actually pools: once the throw ends and its visual
    /// goes back, the next throw must rent that same instance instead of instantiating a second one.
    /// </summary>
    [TestFixture]
    public sealed class AbilityEffectVisualLifetimeTests
    {
        private static readonly Vector2 PlayerPosition = new Vector2(2000f, 2000f);

        // Far enough that a tier-1 throw always expires in flight instead of ending early on a hit.
        private static readonly Vector2 DistantBotPosition = new Vector2(7000f, 2000f);

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private GameObject[] _preExistingRoots;
        private string _tempDir;

        private GameObject _container;
        private AbilityEffectPool _pool;
        private readonly List<GameObject> _rentals = new List<GameObject>();
        private readonly List<float> _requestedLifetimes = new List<float>();

        [SetUp]
        public void SetUp()
        {
            // AbilityEffectMotion.Configure reads AnimationSettings.ShouldAnimate, which reaches
            // GlobalState.Instance.State -- redirect saves the same way AnimationSettingsFoundationTests
            // does so no ability visual can touch the real save file.
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_ability_effect_lifetime_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);

            _preExistingRoots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();

            _container = new GameObject("AbilityEffects");
            _spawned.Add(_container);
            _pool = new AbilityEffectPool();
            _pool.SetContainer(_container.transform);
            _rentals.Clear();
            _requestedLifetimes.Clear();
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

            // AbilitySystem parks its visual templates in statics that lazily rebuild once destroyed,
            // so the templates it built during this test are cleaned up here rather than left behind
            // as stray scene roots.
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (Array.IndexOf(_preExistingRoots, root) < 0)
                    UnityEngine.Object.DestroyImmediate(root);
            }

            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }

        [Test]
        public void SnackTossProjectileVisual_ReturnsToThePoolWhenTheDerivedReachIsSpent()
        {
            AbilityTierDefinition tierDefinition = SnackTossTier(1);
            float flightSeconds = tierDefinition.ProjectileRangePx / tierDefinition.ProjectileSpeed;
            AbilitySystem system = BuildSystem(tier: 1);

            system.Tick(tierDefinition.CooldownSeconds); // first throw leaves the cooldown at zero.
            Assert.AreEqual(1, _rentals.Count, "the throw must rent exactly one projectile visual.");
            GameObject visual = _rentals[0];
            Assert.AreEqual(1, ActiveEffectCount(system), "the throw must be tracked while it is in flight.");

            system.Tick(flightSeconds - 0.02f);
            Assert.AreEqual(1, _pool.Active.Count, "the projectile visual must still be rented just short of the derived reach.");
            Assert.IsTrue(visual.activeSelf, "the projectile visual must still be shown just short of the derived reach.");
            Assert.AreEqual(1, ActiveEffectCount(system), "the throw must still be tracked just short of the derived reach.");

            system.Tick(0.04f);
            Assert.AreEqual(0, _pool.Active.Count, "the projectile visual must return to the pool once the derived reach is spent.");
            Assert.IsFalse(visual.activeSelf, "a released projectile visual must be deactivated.");
            Assert.AreEqual(0, ActiveEffectCount(system), "the spent throw must stop being tracked.");

            Assert.GreaterOrEqual(_requestedLifetimes[0], flightSeconds,
                "the visual's own timeout is only a leak guard, so it must never expire before the derived flight time.");
        }

        [Test]
        public void SnackTossProjectileVisual_ReleasedThenThrownAgain_RentsTheSameInstance()
        {
            AbilityTierDefinition tierDefinition = SnackTossTier(1);
            float flightSeconds = tierDefinition.ProjectileRangePx / tierDefinition.ProjectileSpeed;
            AbilitySystem system = BuildSystem(tier: 1);

            system.Tick(tierDefinition.CooldownSeconds); // first throw.
            system.Tick(flightSeconds - 0.02f);
            system.Tick(0.04f); // first throw is spent and its visual is back in the pool.
            Assert.AreEqual(0, _pool.Active.Count, "the first throw's visual must be released before the second throw.");

            system.Tick(tierDefinition.CooldownSeconds); // second throw.

            Assert.AreEqual(2, _rentals.Count, "the second throw must rent a projectile visual of its own.");
            Assert.AreSame(_rentals[0], _rentals[1], "a released visual must be RENTED again rather than re-instantiated.");
            Assert.AreEqual(1, _container.transform.childCount,
                "only one projectile visual may ever be instantiated across a release/re-acquire cycle.");
            Assert.AreEqual(1, _pool.Active.Count, "the re-rented visual must be active again.");
            Assert.IsTrue(_rentals[1].activeSelf, "the re-rented visual must be shown again.");
        }

        private AbilitySystem BuildSystem(int tier)
        {
            var context = new AbilityEffectContext(
                rng: new System.Random(20260723),
                getPlayerLeaderPosition: () => PlayerPosition,
                getPlayerDirection: () => Vector2.right,
                getPlayerHerdSize: () => 5,
                getBotSnapshots: () => new[]
                {
                    new AbilityBotSnapshot(new AbilityBotHandle(0), DistantBotPosition, 5),
                },
                copyBotSegmentPositions: (_, results) =>
                {
                    results?.Clear();
                    results?.Add(DistantBotPosition);
                },
                getCurrentBattleScore: () => 0,
                addEffectNode: null,
                spawnPopup: null,
                applyPlayerFoodTick: null,
                damageBotHerd: null,
                nudgeBotHerd: null,
                grantTimedShield: null,
                refreshShieldVisual: null,
                createVisualEffectNodes: true,
                acquireEffectVisual: (template, positionPx, lifetimeSeconds) =>
                {
                    // Mirrors AbilitiesOrchestrator's own acquire wiring: rent from the pool, place it
                    // in view units, and hand the rental its pool reference so an explicit release
                    // returns it. Exact view placement is not what this suite measures, so the
                    // gameplay-px -> view-units conversion here skips the arena-bounds translation and
                    // uses the ViewScale seam directly.
                    if (template == null)
                        return null;

                    var positionUnits = new Vector3(
                        ViewScale.PxToUnits(positionPx.x),
                        -ViewScale.PxToUnits(positionPx.y),
                        0f);
                    GameObject instance = _pool.Acquire(template, positionUnits, Quaternion.identity);
                    var lifetime = instance.GetComponent<AbilityEffectLifetime>();
                    if (lifetime != null)
                        lifetime.Begin(_pool, lifetimeSeconds);

                    _rentals.Add(instance);
                    _requestedLifetimes.Add(lifetimeSeconds);
                    return instance;
                });

            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < tier; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var system = new AbilitySystem(context);
            system.ResetFromState(state);
            return system;
        }

        private static int ActiveEffectCount(AbilitySystem system)
        {
            foreach (AbilityDebugSnapshot snapshot in system.GetDebugSnapshot())
            {
                if (snapshot.Id == AbilityId.SnackToss)
                    return snapshot.ActiveEffectCount;
            }

            return -1;
        }

        private static AbilityTierDefinition SnackTossTier(int tier)
        {
            Assert.IsTrue(AbilityCatalog.Definitions.TryGetValue(AbilityId.SnackToss, out AbilityDefinition definition),
                "Snack Toss must be present in the ability catalog.");
            return definition.Tiers[tier - 1];
        }
    }
}
