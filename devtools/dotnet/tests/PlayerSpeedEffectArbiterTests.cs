using CapySwarm.Game;
using CapySwarm.Types;
using NUnit.Framework;

namespace CapySwarm.Tests
{
    [TestFixture]
    public sealed class PlayerSpeedEffectArbiterTests
    {
        [Test]
        public void CurrentMultiplier_NewArbiter_UsesBaseline()
        {
            var arbiter = new PlayerSpeedEffectArbiter();

            Assert.AreEqual(1f, arbiter.CurrentMultiplier);
        }

        [Test]
        public void Grant_OneSource_RemainsActiveUntilItsExactExpiryBoundary()
        {
            var arbiter = new PlayerSpeedEffectArbiter();
            arbiter.Grant(AbilityId.HerdRoar, 1.4f, 2f);

            arbiter.Tick(1.5f);
            Assert.AreEqual(1.4f, arbiter.CurrentMultiplier);

            arbiter.Tick(0.5f);
            Assert.AreEqual(1f, arbiter.CurrentMultiplier);
        }

        [Test]
        public void Grant_SameSource_ReplacesMultiplierAndRemainingDuration()
        {
            var arbiter = new PlayerSpeedEffectArbiter();
            arbiter.Grant(AbilityId.PicnicPatch, 1.4f, 10f);
            arbiter.Tick(1f);

            arbiter.Grant(AbilityId.PicnicPatch, 1.15f, 0.5f);

            Assert.AreEqual(1.15f, arbiter.CurrentMultiplier);
            arbiter.Tick(0.5f);
            Assert.AreEqual(1f, arbiter.CurrentMultiplier);
        }

        [TestCase(AbilityId.PicnicPatch, AbilityId.HerdRoar)]
        [TestCase(AbilityId.HerdRoar, AbilityId.PicnicPatch)]
        public void Grant_TwoSources_StrongestWinsInEitherOrderThenWeakerResumes(
            AbilityId firstSource,
            AbilityId secondSource)
        {
            var arbiter = new PlayerSpeedEffectArbiter();
            GrantConfiguredEffect(arbiter, firstSource);
            GrantConfiguredEffect(arbiter, secondSource);

            Assert.AreEqual(1.4f, arbiter.CurrentMultiplier);

            arbiter.Tick(2f);
            Assert.AreEqual(1.15f, arbiter.CurrentMultiplier);

            arbiter.Tick(2f);
            Assert.AreEqual(1f, arbiter.CurrentMultiplier);
        }

        [Test]
        public void Grant_RefreshingOneSource_DoesNotExtendTheOtherSource()
        {
            var arbiter = new PlayerSpeedEffectArbiter();
            arbiter.Grant(AbilityId.PicnicPatch, 1.15f, 4f);
            arbiter.Grant(AbilityId.HerdRoar, 1.4f, 2f);
            arbiter.Tick(1f);

            arbiter.Grant(AbilityId.PicnicPatch, 1.2f, 4f);
            arbiter.Tick(1f);

            Assert.AreEqual(1.2f, arbiter.CurrentMultiplier);
            arbiter.Tick(2.5f);
            Assert.AreEqual(1.2f, arbiter.CurrentMultiplier);
            arbiter.Tick(0.5f);
            Assert.AreEqual(1f, arbiter.CurrentMultiplier);
        }

        [Test]
        public void CurrentMultiplier_ActiveMultiplierBelowBaseline_DoesNotSlowPlayer()
        {
            var arbiter = new PlayerSpeedEffectArbiter();

            arbiter.Grant(AbilityId.PicnicPatch, 0.75f, 2f);

            Assert.AreEqual(1f, arbiter.CurrentMultiplier);
        }

        [TestCase(0f)]
        [TestCase(-0.5f)]
        public void Grant_NonPositiveFiniteDuration_RemovesOnlyAddressedSource(float durationSeconds)
        {
            var arbiter = new PlayerSpeedEffectArbiter();
            arbiter.Grant(AbilityId.PicnicPatch, 1.15f, 5f);
            arbiter.Grant(AbilityId.HerdRoar, 1.4f, 5f);

            arbiter.Grant(AbilityId.HerdRoar, 2f, durationSeconds);

            Assert.AreEqual(1.15f, arbiter.CurrentMultiplier);
            arbiter.Tick(5f);
            Assert.AreEqual(1f, arbiter.CurrentMultiplier);
        }

        [TestCase(float.NaN, 0f)]
        [TestCase(float.PositiveInfinity, 0f)]
        [TestCase(float.NegativeInfinity, 0f)]
        [TestCase(2f, float.NaN)]
        [TestCase(2f, float.PositiveInfinity)]
        [TestCase(2f, float.NegativeInfinity)]
        public void Grant_NonFiniteInput_IsRejectedBeforeRemovalAndPreservesExistingSource(
            float multiplier,
            float durationSeconds)
        {
            var arbiter = new PlayerSpeedEffectArbiter();
            arbiter.Grant(AbilityId.PicnicPatch, 1.4f, 1f);

            arbiter.Grant(AbilityId.PicnicPatch, multiplier, durationSeconds);

            Assert.AreEqual(1.4f, arbiter.CurrentMultiplier);
            arbiter.Tick(1f);
            Assert.AreEqual(1f, arbiter.CurrentMultiplier);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Tick_NonPositiveOrNonFiniteDelta_DoesNotAdvanceDuration(float dt)
        {
            var arbiter = new PlayerSpeedEffectArbiter();
            arbiter.Grant(AbilityId.HerdRoar, 1.4f, 1f);

            arbiter.Tick(dt);

            Assert.AreEqual(1.4f, arbiter.CurrentMultiplier);
            arbiter.Tick(1f);
            Assert.AreEqual(1f, arbiter.CurrentMultiplier);
        }

        [Test]
        public void Reset_ClearsAllSourcesAndAllowsFreshGrants()
        {
            var arbiter = new PlayerSpeedEffectArbiter();
            arbiter.Grant(AbilityId.PicnicPatch, 1.15f, 10f);
            arbiter.Grant(AbilityId.HerdRoar, 1.4f, 10f);

            arbiter.Reset();

            Assert.AreEqual(1f, arbiter.CurrentMultiplier);
            arbiter.Tick(10f);
            Assert.AreEqual(1f, arbiter.CurrentMultiplier);

            arbiter.Grant(AbilityId.PicnicPatch, 1.2f, 1f);
            Assert.AreEqual(1.2f, arbiter.CurrentMultiplier);
        }

        private static void GrantConfiguredEffect(PlayerSpeedEffectArbiter arbiter, AbilityId source)
        {
            if (source == AbilityId.PicnicPatch)
            {
                arbiter.Grant(source, 1.15f, 4f);
                return;
            }

            arbiter.Grant(source, 1.4f, 2f);
        }
    }
}
