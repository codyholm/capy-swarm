namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Types;
    using NUnit.Framework;
    using UnityEngine;

    [TestFixture]
    public sealed class GardenPatchSpawnAttemptTests
    {
        private const int Seed = 123;
        private const float GardenRadius = 96f;
        private const float AuthoredFootprintFactor = 0.82f;
        private static readonly Vector2 PatchCenter = new Vector2(118f, 42f);
        private static readonly Vector2 FirstSeededCandidate = new Vector2(192.65109f, 34.733654f);

        [Test]
        public void StageZero_DoesNotAttemptSpawn()
        {
            var attempts = new List<Vector2>();
            var system = CreateSystem(
                tier: 1,
                trySpawnPickup: (position, _) =>
                {
                    attempts.Add(position);
                    return AbilityPickupSpawnAttemptResult.Spawned;
                });

            system.Tick(0.5f);
            system.Tick(20f);

            Assert.That(attempts, Is.Empty);
        }

        [Test]
        public void SixSecondCadence_UsesFirstSeededCandidate()
        {
            var attempts = new List<Vector2>();
            var system = CreateSystem(
                tier: 3,
                trySpawnPickup: (position, type) =>
                {
                    Assert.That(type, Is.EqualTo(PickupType.Food));
                    attempts.Add(position);
                    return AbilityPickupSpawnAttemptResult.Spawned;
                });

            system.Tick(0.5f);
            system.Tick(5f);
            Assert.That(attempts, Is.Empty, "Garden Patch must not sprout before six elapsed seconds.");

            system.Tick(0.5f);

            Assert.That(attempts, Has.Count.EqualTo(1));
            Assert.That(attempts[0].x, Is.EqualTo(FirstSeededCandidate.x).Within(0.0001f));
            Assert.That(attempts[0].y, Is.EqualTo(FirstSeededCandidate.y).Within(0.0001f));

            var replayAttempts = new List<Vector2>();
            var replay = CreateSystem(
                tier: 3,
                trySpawnPickup: (position, _) =>
                {
                    replayAttempts.Add(position);
                    return AbilityPickupSpawnAttemptResult.Spawned;
                });
            replay.Tick(0.5f);
            replay.Tick(5.5f);

            Assert.That(replayAttempts, Has.Count.EqualTo(1));
            Assert.That(replayAttempts[0], Is.EqualTo(attempts[0]),
                "The same seed and cadence must reproduce the same first candidate.");
        }

        [Test]
        public void InvalidPlacement_RetriesUntilSpawned()
        {
            var attempts = new List<Vector2>();
            var system = CreateSystem(
                tier: 3,
                trySpawnPickup: (position, _) =>
                {
                    attempts.Add(position);
                    return attempts.Count < 3
                        ? AbilityPickupSpawnAttemptResult.InvalidPlacement
                        : AbilityPickupSpawnAttemptResult.Spawned;
                });

            system.Tick(0.5f);
            system.Tick(5.5f);

            Assert.That(attempts, Has.Count.EqualTo(3),
                "Only invalid candidates should be retried, and a successful spawn must stop the cadence.");
        }

        [Test]
        public void AtCapacity_StopsAfterFirstCandidate()
        {
            AbilityEffectContext unwiredContext = CreateContext(Seed, trySpawnPickup: null);
            Assert.That(
                unwiredContext.TrySpawnPickup(Vector2.zero, PickupType.Food),
                Is.EqualTo(AbilityPickupSpawnAttemptResult.AtCapacity),
                "An optional, unwired receiver must retain the safe one-candidate no-op behavior.");

            var attempts = new List<Vector2>();
            var system = CreateSystem(
                tier: 3,
                trySpawnPickup: (position, _) =>
                {
                    attempts.Add(position);
                    return AbilityPickupSpawnAttemptResult.AtCapacity;
                });

            system.Tick(0.5f);
            system.Tick(5.5f);

            Assert.That(attempts, Has.Count.EqualTo(1));
            Assert.That(attempts[0].x, Is.EqualTo(FirstSeededCandidate.x).Within(0.0001f));
            Assert.That(attempts[0].y, Is.EqualTo(FirstSeededCandidate.y).Within(0.0001f));
        }

        [Test]
        public void AllInvalid_StopsAtThirtyAndWaitsForNextCadence()
        {
            var attempts = new List<Vector2>();
            var system = CreateSystem(
                tier: 3,
                trySpawnPickup: (position, _) =>
                {
                    attempts.Add(position);
                    return AbilityPickupSpawnAttemptResult.InvalidPlacement;
                });

            system.Tick(0.5f);
            system.Tick(5.5f);
            Assert.That(attempts, Has.Count.EqualTo(30),
                "A fully blocked patch must stop after the bounded candidate budget.");

            system.Tick(5.5f);
            Assert.That(attempts, Has.Count.EqualTo(30),
                "Exhausting the candidate budget must not schedule an early retry.");

            system.Tick(0.5f);
            Assert.That(attempts, Has.Count.EqualTo(60),
                "The next bounded attempt batch starts only on the next six-second cadence.");
        }

        [Test]
        public void Attempts_RemainInsideAuthoredFootprint()
        {
            var attempts = new List<Vector2>();
            var system = CreateSystem(
                tier: 3,
                trySpawnPickup: (position, _) =>
                {
                    attempts.Add(position);
                    return AbilityPickupSpawnAttemptResult.InvalidPlacement;
                });

            system.Tick(0.5f);
            system.Tick(5.5f);

            Assert.That(attempts, Has.Count.EqualTo(30));
            float authoredRadius = GardenRadius * AuthoredFootprintFactor;
            foreach (Vector2 candidate in attempts)
            {
                Assert.That(
                    Vector2.Distance(candidate, PatchCenter),
                    Is.LessThanOrEqualTo(authoredRadius + 0.0001f),
                    $"Candidate {candidate} escaped the authored Garden Patch footprint.");
            }
        }

        private static AbilitySystem CreateSystem(
            int tier,
            Func<Vector2, PickupType, AbilityPickupSpawnAttemptResult> trySpawnPickup)
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < tier; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.PicnicPatch);

            var system = new AbilitySystem(CreateContext(Seed, trySpawnPickup));
            system.ResetFromState(state);
            return system;
        }

        private static AbilityEffectContext CreateContext(
            int seed,
            Func<Vector2, PickupType, AbilityPickupSpawnAttemptResult> trySpawnPickup)
        {
            return new AbilityEffectContext(
                rng: new System.Random(seed),
                getPlayerLeaderPosition: () => Vector2.zero,
                getPlayerDirection: () => Vector2.zero,
                getPlayerHerdSize: () => 0,
                getBotSnapshots: () => Array.Empty<AbilityBotSnapshot>(),
                copyBotSegmentPositions: (_, results) => results?.Clear(),
                getCurrentBattleScore: () => 0,
                addEffectNode: _ => { },
                spawnPopup: (_, _, _) => { },
                applyPlayerFoodTick: (_, _) => { },
                damageBotHerd: (_, _, _, _) => false,
                nudgeBotHerd: (_, _) => { },
                grantTimedShield: _ => { },
                refreshShieldVisual: () => { },
                createVisualEffectNodes: false,
                trySpawnPickup: trySpawnPickup);
        }
    }
}
