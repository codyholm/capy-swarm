namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using NUnit.Framework;

    [TestFixture]
    public sealed class PickupStreamPolicyTests
    {
        private static readonly PickupStreamDefinition AmbientCoin = new PickupStreamDefinition(
            PickupStreamId.AmbientCoin,
            PickupType.Coin,
            PickupSource.Ambient,
            true,
            GameConstants.AmbientCoinMaxCount,
            GameConstants.AmbientCoinSpawnIntervalSeconds,
            GameConstants.AmbientCoinRequestCount,
            GameConstants.AmbientReplacementMinimumAgeSeconds,
            GameConstants.AmbientReplacementProtectedRangePx);

        [Test]
        public void Definition_RejectsInvalidEnumsAndNumericConfiguration()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(id: (PickupStreamId)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(type: (PickupType)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(source: (PickupSource)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(cap: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(cadence: float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(cadence: float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(requestCount: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(minimumAge: -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(minimumAge: float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(protectedRange: -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(protectedRange: float.PositiveInfinity));
        }

        [TestCase(false, 4f)]
        [TestCase(true, 0f)]
        [TestCase(true, -1f)]
        public void TryBeginOpportunity_DisabledOrNonPositiveCadenceDoesNothing(bool enabled, float cadence)
        {
            var scheduler = new PickupStreamScheduler();
            PickupStreamDefinition definition = Create(enabled: enabled, cadence: cadence);

            Assert.That(scheduler.TryBeginOpportunity(definition, 100f, out int quantity), Is.False);
            Assert.That(quantity, Is.Zero);
            Assert.That(scheduler.GetPending(definition.Id), Is.Zero);
        }

        [Test]
        public void AmbientCoin_RequestsExactlyOneAtEachFourSecondBoundaryWithoutCatchUp()
        {
            var scheduler = new PickupStreamScheduler();

            Assert.That(scheduler.TryBeginOpportunity(AmbientCoin, 3.999f, out _), Is.False);
            Assert.That(scheduler.TryBeginOpportunity(AmbientCoin, 0.001f, out int first), Is.True);
            Assert.That(first, Is.EqualTo(1));
            scheduler.ResolveUnits(PickupStreamId.AmbientCoin, 1);

            Assert.That(scheduler.TryBeginOpportunity(AmbientCoin, 12.5f, out int second), Is.True);
            Assert.That(second, Is.EqualTo(1));
            scheduler.ResolveUnits(PickupStreamId.AmbientCoin, 1);
            Assert.That(scheduler.TryBeginOpportunity(AmbientCoin, 0f, out _), Is.False);
        }

        [Test]
        public void Pending_CoalescesByMaximumAndPartialResolutionCommits()
        {
            var scheduler = new PickupStreamScheduler();
            PickupStreamDefinition twoUnitStream = Create(requestCount: 2);

            Assert.That(scheduler.TryBeginOpportunity(twoUnitStream, 4f, out int first), Is.True);
            Assert.That(first, Is.EqualTo(2));
            scheduler.ResolveUnits(PickupStreamId.AmbientCoin, 1);
            Assert.That(scheduler.GetPending(PickupStreamId.AmbientCoin), Is.EqualTo(1));

            Assert.That(scheduler.TryBeginOpportunity(twoUnitStream, 4f, out int retry), Is.True);
            Assert.That(retry, Is.EqualTo(2));
            Assert.That(scheduler.GetPending(PickupStreamId.AmbientCoin), Is.EqualTo(2));
            Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.ResolveUnits(PickupStreamId.AmbientCoin, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.ResolveUnits(PickupStreamId.AmbientCoin, -1));
        }

        [Test]
        public void Scheduler_FourStatesAreIndependentAndResettable()
        {
            var scheduler = new PickupStreamScheduler();
            PickupStreamDefinition[] definitions =
            {
                Create(id: PickupStreamId.Food, type: PickupType.Food, cadence: 1f, requestCount: 1),
                AmbientCoin,
                Create(id: PickupStreamId.Shield, type: PickupType.Shield, cadence: 20f, requestCount: 1),
                Create(id: PickupStreamId.Energy, type: PickupType.Energy, cadence: 8f, requestCount: 1),
            };

            foreach (PickupStreamDefinition definition in definitions)
                Assert.That(scheduler.TryBeginOpportunity(definition, definition.CadenceSeconds, out _), Is.True);

            Assert.That(scheduler.GetPending(PickupStreamId.Food), Is.EqualTo(1));
            Assert.That(scheduler.GetPending(PickupStreamId.AmbientCoin), Is.EqualTo(1));
            Assert.That(scheduler.GetPending(PickupStreamId.Shield), Is.EqualTo(1));
            Assert.That(scheduler.GetPending(PickupStreamId.Energy), Is.EqualTo(1));

            scheduler.Reset();
            foreach (PickupStreamDefinition definition in definitions)
                Assert.That(scheduler.GetPending(definition.Id), Is.Zero);
        }

        [Test]
        public void Selection_FiltersIdentityAndExactThresholdsBeforeChoosingFarthest()
        {
            var candidates = new List<PickupReplacementCandidate>
            {
                Candidate(0, PickupType.Coin, PickupSource.BattleReward, 20f, 2000f),
                Candidate(1, PickupType.Food, PickupSource.Ambient, 20f, 2100f),
                Candidate(2, PickupType.Coin, PickupSource.Ambient, 14.999f, 2200f),
                Candidate(3, PickupType.Coin, PickupSource.Ambient, 15f, 1400f),
                Candidate(4, PickupType.Coin, PickupSource.Ambient, 15f, 1400.01f),
                Candidate(5, PickupType.Coin, PickupSource.Ambient, 15f, 1800f),
            };
            var results = new int[2];

            int count = PickupReplacementPolicy.SelectFarthestEligible(
                candidates, AmbientCoin, 0f, 0f, 2, results);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(results[0], Is.EqualTo(5));
            Assert.That(results[1], Is.EqualTo(4));
        }

        [Test]
        public void Selection_PreservesStableOrderForEqualDistancesAndReturnsTopTwo()
        {
            var candidates = new List<PickupReplacementCandidate>
            {
                Candidate(10, PickupType.Coin, PickupSource.Ambient, 20f, 1700f),
                Candidate(11, PickupType.Coin, PickupSource.Ambient, 20f, -2000f),
                Candidate(12, PickupType.Coin, PickupSource.Ambient, 20f, 2000f),
                Candidate(13, PickupType.Coin, PickupSource.Ambient, 20f, 1800f),
            };
            var results = new int[2];

            int count = PickupReplacementPolicy.SelectFarthestEligible(
                candidates, AmbientCoin, 0f, 0f, 2, results);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(results[0], Is.EqualTo(1));
            Assert.That(results[1], Is.EqualTo(2));
        }

        [Test]
        public void Selection_SameInputsProduceSameResultsWithoutSeedInfluence()
        {
            var candidates = new List<PickupReplacementCandidate>
            {
                Candidate(0, PickupType.Coin, PickupSource.Ambient, 20f, 1800f),
                Candidate(1, PickupType.Coin, PickupSource.Ambient, 20f, 2200f),
                Candidate(2, PickupType.Coin, PickupSource.Ambient, 20f, 2000f),
            };
            var first = new int[2];
            var second = new int[2];
            const int unrelatedPlacementSeedA = 42;
            const int unrelatedPlacementSeedB = 99;

            int firstCount = SelectWithUnrelatedSeed(unrelatedPlacementSeedA, candidates, first);
            int secondCount = SelectWithUnrelatedSeed(unrelatedPlacementSeedB, candidates, second);

            Assert.That(secondCount, Is.EqualTo(firstCount));
            CollectionAssert.AreEqual(first, second);
        }

        [Test]
        public void Selection_ReusesCallerScratchWithoutAllocating()
        {
            IReadOnlyList<PickupReplacementCandidate> candidates = new[]
            {
                Candidate(0, PickupType.Coin, PickupSource.Ambient, 20f, 1800f),
                Candidate(1, PickupType.Coin, PickupSource.Ambient, 20f, 2200f),
                Candidate(2, PickupType.Coin, PickupSource.Ambient, 20f, 2000f),
            };
            var results = new int[2];

            for (int i = 0; i < 10; i++)
                PickupReplacementPolicy.SelectFarthestEligible(candidates, AmbientCoin, 0f, 0f, 2, results);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
                PickupReplacementPolicy.SelectFarthestEligible(candidates, AmbientCoin, 0f, 0f, 2, results);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.That(allocated, Is.Zero);
        }

        private static int SelectWithUnrelatedSeed(
            int unrelatedPlacementSeed,
            IReadOnlyList<PickupReplacementCandidate> candidates,
            int[] results)
        {
            Assert.That(unrelatedPlacementSeed, Is.GreaterThan(0));
            return PickupReplacementPolicy.SelectFarthestEligible(
                candidates, AmbientCoin, 0f, 0f, results.Length, results);
        }

        private static PickupStreamDefinition Create(
            PickupStreamId id = PickupStreamId.AmbientCoin,
            PickupType type = PickupType.Coin,
            PickupSource source = PickupSource.Ambient,
            bool enabled = true,
            int cap = 100,
            float cadence = 4f,
            int requestCount = 2,
            float minimumAge = 15f,
            float protectedRange = 1400f)
        {
            return new PickupStreamDefinition(
                id, type, source, enabled, cap, cadence, requestCount, minimumAge, protectedRange);
        }

        private static PickupReplacementCandidate Candidate(
            int activeIndex,
            PickupType type,
            PickupSource source,
            float age,
            float x)
        {
            return new PickupReplacementCandidate(activeIndex, type, source, age, x, 0f);
        }
    }
}
