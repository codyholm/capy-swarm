namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Rendering;
    using CapySwarm.Services;
    using CapySwarm.Types;

    /// <summary>
    /// The core guarantee behind every ability visual: presentation observes the simulation, it never
    /// steers it. Each test drives the SAME casts and ticks through two <see cref="AbilitySystem"/>
    /// instances whose <see cref="AbilityEffectContext"/>s differ in exactly one argument --
    /// <c>createVisualEffectNodes</c> -- and requires the recorded gameplay outcomes (casts, hits,
    /// damage and its positions, defeats, speed changes, and the per-tick tracked-effect counts) to
    /// come out identical. The visuals-on run rents REAL pooled instances through the same
    /// acquire/reposition wiring the orchestrator uses, so the comparison covers the sprite, colour,
    /// ring and motion work rather than stopping at a null visual.
    ///
    /// The two runs also prove the headless seam in both directions: the visuals-off run must never
    /// reach the pool at all, and the visuals-on run must actually rent something.
    /// </summary>
    [TestFixture]
    public sealed class AbilityPresentationInvarianceTests
    {
        private static readonly Vector2 PlayerPosition = new Vector2(2000f, 2000f);

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private GameObject[] _preExistingRoots;
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            // AbilityEffectMotion.Configure reads AnimationSettings.ShouldAnimate, which reaches
            // GlobalState.Instance.State -- redirect saves the same way AnimationSettingsFoundationTests
            // does so no ability visual can touch the real save file.
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempDir = Path.Combine(Path.GetTempPath(), "capy_ability_presentation_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);

            _preExistingRoots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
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
        public void SnackToss_ProducesIdenticalOutcomesWithAndWithoutVisuals()
        {
            AssertOutcomesMatch(
                AbilityId.SnackToss,
                tier: 5,
                botPositions: new[] { new Vector2(2400f, 2000f), new Vector2(2700f, 2000f) },
                // Fine enough that a 360px/s projectile advances well under its own 18px hit radius
                // per tick, so the flight sweeps across the target instead of stepping over it.
                dtSeconds: 0.02f,
                tickCount: 500);
        }

        [Test]
        public void MudPuddle_ProducesIdenticalOutcomesWithAndWithoutVisuals()
        {
            AssertOutcomesMatch(
                AbilityId.MudPuddle,
                tier: 5,
                // The first bot sits inside the puddle the cast drops behind the player; the second
                // stays outside it.
                botPositions: new[] { new Vector2(1930f, 2030f), new Vector2(2500f, 2000f) },
                dtSeconds: 0.05f,
                tickCount: 360);
        }

        [Test]
        public void ThunderLash_ProducesIdenticalOutcomesWithAndWithoutVisuals()
        {
            AssertOutcomesMatch(
                AbilityId.ThunderLash,
                tier: 5,
                // The first bot sits inside both the forward lash and Twin Tempest's forked second
                // lash; the second is beyond either.
                botPositions: new[] { new Vector2(2060f, 2000f), new Vector2(2600f, 2000f) },
                dtSeconds: 0.05f,
                tickCount: 240);
        }

        [Test]
        public void PicnicPatch_ProducesIdenticalOutcomesWithAndWithoutVisuals()
        {
            AssertOutcomesMatch(
                AbilityId.PicnicPatch,
                tier: 5,
                botPositions: Array.Empty<Vector2>(),
                dtSeconds: 0.05f,
                tickCount: 200);
        }

        [Test]
        public void HerdRoar_ProducesIdenticalOutcomesWithAndWithoutVisuals()
        {
            AssertOutcomesMatch(
                AbilityId.HerdRoar,
                tier: 5,
                // The first bot sits inside the tier-5 155px roar radius (exercises knockback plus the
                // stage 1/2 stagger and speed-buff paths); the second stays outside it.
                botPositions: new[] { new Vector2(2100f, 2000f), new Vector2(2600f, 2000f) },
                dtSeconds: 0.05f,
                tickCount: 240);
        }

        [Test]
        public void BubbleGuard_ProducesIdenticalOutcomesWithAndWithoutVisuals()
        {
            AssertOutcomesMatch(
                AbilityId.BubbleGuard,
                tier: 5,
                botPositions: Array.Empty<Vector2>(),
                dtSeconds: 0.05f,
                tickCount: 200,
                midScenario: system =>
                {
                    // Drain all 3 tier-5 charges so the one that crosses zero fires the break-pop --
                    // the only BubbleGuard path that reads AbilityStagePresentation.
                    for (int i = 0; i < 3; i++)
                        system.TryConsumeBubbleGuardCharge();
                });
        }

        private void AssertOutcomesMatch(
            AbilityId ability,
            int tier,
            IReadOnlyList<Vector2> botPositions,
            float dtSeconds,
            int tickCount,
            Action<AbilitySystem> midScenario = null)
        {
            List<string> withoutVisuals = RunScenario(
                ability, tier, botPositions, dtSeconds, tickCount, createVisualEffectNodes: false, midScenario, out int headlessRentals);
            List<string> withVisuals = RunScenario(
                ability, tier, botPositions, dtSeconds, tickCount, createVisualEffectNodes: true, midScenario, out int presentedRentals);

            Assert.AreEqual(0, headlessRentals,
                "with visual effect nodes disabled the ability must short-circuit before any pooled visual is rented.");
            Assert.Greater(presentedRentals, 0,
                "the visuals-on run must actually present something, otherwise this comparison proves nothing.");
            CollectionAssert.AreEqual(withoutVisuals, withVisuals,
                $"{ability} presentation changed a simulation outcome.");
        }

        /// <summary>Drives one ability through a fixed cast/tick schedule and returns the ordered
        /// gameplay outcomes it produced. Both runs pass the SAME pooled-visual wiring; only
        /// <paramref name="createVisualEffectNodes"/> differs, which is the seam under test.
        /// <paramref name="midScenario"/> (identical for both runs) lets a case drive extra
        /// AbilitySystem calls -- e.g. BubbleGuard charge consumption -- between reset and the tick
        /// loop.</summary>
        private List<string> RunScenario(
            AbilityId ability,
            int tier,
            IReadOnlyList<Vector2> botPositions,
            float dtSeconds,
            int tickCount,
            bool createVisualEffectNodes,
            Action<AbilitySystem> midScenario,
            out int rentalCount)
        {
            var log = new List<string>();
            var bots = new List<FakeBot>();
            for (int i = 0; i < botPositions.Count; i++)
                bots.Add(new FakeBot(i, botPositions[i]));

            var containerGo = new GameObject("AbilityEffects");
            _spawned.Add(containerGo);
            var pool = new AbilityEffectPool();
            pool.SetContainer(containerGo.transform);
            int rentals = 0;

            var context = new AbilityEffectContext(
                rng: new System.Random(20260723),
                getPlayerLeaderPosition: () => PlayerPosition,
                getPlayerDirection: () => Vector2.right,
                getPlayerHerdSize: () => 5,
                getBotSnapshots: () =>
                {
                    var snapshots = new List<AbilityBotSnapshot>(bots.Count);
                    foreach (FakeBot bot in bots)
                        snapshots.Add(new AbilityBotSnapshot(bot.Handle, bot.Position, bot.HerdSize));
                    return snapshots;
                },
                copyBotSegmentPositions: (handle, results) =>
                {
                    results?.Clear();
                    FakeBot bot = FindBot(bots, handle);
                    if (bot != null && results != null)
                        results.Add(bot.Position);
                },
                getCurrentBattleScore: () => 0,
                addEffectNode: _ => log.Add("node"),
                spawnPopup: (position, text, _) => log.Add($"popup|{Format(position)}|{text}"),
                applyPlayerFoodTick: (position, source) => log.Add($"playerFood|{Format(position)}|{source}"),
                damageBotHerd: (handle, damage, source, position) =>
                {
                    // Every second hit on a given bot reports a defeat, so the defeat-only branches
                    // (Quagmire's sink burst, the defeated flag on recorded hits) run for real while
                    // the defeat sequence still carries enough signal to expose a reordering.
                    FakeBot bot = FindBot(bots, handle);
                    bool defeated = bot != null && (++bot.DamageCount % 2 == 0);
                    log.Add($"damage|{handle.Index}|{damage}|{source}|{Format(position)}|{defeated}");
                    return defeated;
                },
                nudgeBotHerd: (handle, target) => log.Add($"nudge|{handle.Index}|{Format(target)}"),
                grantTimedShield: seconds => log.Add($"shield|{Format(seconds)}"),
                refreshShieldVisual: () => log.Add("shieldVisual"),
                createVisualEffectNodes: createVisualEffectNodes,
                setBotSpeedMultiplier: (handle, multiplier) => log.Add($"botSpeed|{handle.Index}|{Format(multiplier)}"),
                setAllBotSpeedMultipliers: multiplier => log.Add($"allBotSpeed|{Format(multiplier)}"),
                clampArenaPosition: (position, margin) =>
                {
                    log.Add($"clamp|{Format(position)}|{Format(margin)}");
                    return position;
                },
                recordAbilityCast: (id, castTier, count) => log.Add($"cast|{id}|{castTier}|{count}"),
                recordAbilityHit: (id, damage, defeated) => log.Add($"hit|{id}|{damage}|{defeated}"),
                recordAbilityChargeAbsorbed: (id, charges) => log.Add($"charge|{id}|{charges}"),
                acquireEffectVisual: (template, positionPx, lifetimeSeconds) =>
                {
                    // Mirrors AbilitiesOrchestrator's own acquire wiring: rent from the pool, place it
                    // in view units, and hand the rental its pool reference so an explicit release
                    // returns it. Exact view placement is not what this suite measures, so the
                    // gameplay-px -> view-units conversion here skips the arena-bounds translation and
                    // uses the ViewScale seam directly.
                    if (template == null)
                        return null;

                    rentals++;
                    var positionUnits = new Vector3(
                        ViewScale.PxToUnits(positionPx.x),
                        -ViewScale.PxToUnits(positionPx.y),
                        0f);
                    GameObject instance = pool.Acquire(template, positionUnits, Quaternion.identity);
                    var lifetime = instance.GetComponent<AbilityEffectLifetime>();
                    if (lifetime != null)
                        lifetime.Begin(pool, lifetimeSeconds);
                    return instance;
                },
                repositionEffectVisual: (instance, positionPx) =>
                {
                    // Deliberately NOT logged: this callback only ever fires in the visuals-on run, so
                    // recording it would compare presentation against itself.
                    if (instance != null)
                    {
                        instance.transform.position = new Vector3(
                            ViewScale.PxToUnits(positionPx.x),
                            -ViewScale.PxToUnits(positionPx.y),
                            0f);
                    }
                },
                trySpawnPickup: (position, type) =>
                {
                    log.Add($"pickup|{Format(position)}|{type}");
                    return AbilityPickupSpawnAttemptResult.Spawned;
                },
                grantTimedPlayerSpeedBuff: (id, multiplier, seconds) =>
                    log.Add($"playerSpeed|{id}|{Format(multiplier)}|{Format(seconds)}"),
                grantTimedBotStagger: (handle, multiplier, seconds) =>
                    log.Add($"stagger|{handle.Index}|{Format(multiplier)}|{Format(seconds)}"));

            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < tier; i++)
                AbilityChoiceSystem.Apply(state, ability);

            var system = new AbilitySystem(context);
            system.ResetFromState(state);
            midScenario?.Invoke(system);

            for (int i = 0; i < tickCount; i++)
            {
                system.Tick(dtSeconds);
                foreach (AbilityDebugSnapshot snapshot in system.GetDebugSnapshot())
                {
                    log.Add(
                        $"tick{i}|{snapshot.Id}|{snapshot.Tier}|{snapshot.Stage}|" +
                        $"{Format(snapshot.CooldownRemaining)}|{snapshot.ChargeCount}|" +
                        $"{Format(snapshot.RechargeRemaining)}|{snapshot.ActiveEffectCount}");
                }
            }

            rentalCount = rentals;
            return log;
        }

        private static FakeBot FindBot(List<FakeBot> bots, AbilityBotHandle handle)
        {
            foreach (FakeBot bot in bots)
            {
                if (bot.Handle.Index == handle.Index)
                    return bot;
            }

            return null;
        }

        private static string Format(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string Format(Vector2 value) => $"{Format(value.x)},{Format(value.y)}";

        private sealed class FakeBot
        {
            public FakeBot(int index, Vector2 position)
            {
                Handle = new AbilityBotHandle(index);
                Position = position;
            }

            public AbilityBotHandle Handle { get; }
            public Vector2 Position { get; }
            public int HerdSize => 5;
            public int DamageCount { get; set; }
        }
    }
}
