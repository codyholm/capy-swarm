using CapySwarm.Game;
using NUnit.Framework;

namespace CapySwarm.Tests
{
    [TestFixture]
    public sealed class EnemyActivationProtectionTests
    {
        [Test]
        public void NewProtection_StartsInactiveAtZero()
        {
            var protection = new EnemyActivationProtection();

            Assert.AreEqual(0f, protection.RemainingSeconds);
            Assert.IsFalse(protection.IsProtected);
        }

        [Test]
        public void Activate_StartsExactConfiguredDuration()
        {
            var protection = new EnemyActivationProtection();

            protection.Activate();

            Assert.AreEqual(0.5f, GameConstants.EnemyActivationProtectionSeconds);
            Assert.AreEqual(GameConstants.EnemyActivationProtectionSeconds, protection.RemainingSeconds);
            Assert.IsTrue(protection.IsProtected);
        }

        [Test]
        public void Tick_PartialDelta_DecrementsRemainingDuration()
        {
            var protection = new EnemyActivationProtection();
            protection.Activate();

            protection.Tick(0.125f);

            Assert.AreEqual(0.375f, protection.RemainingSeconds);
            Assert.IsTrue(protection.IsProtected);
        }

        [Test]
        public void Tick_ExactDuration_EndsProtectionAtZero()
        {
            var protection = new EnemyActivationProtection();
            protection.Activate();

            protection.Tick(0.5f);

            Assert.AreEqual(0f, protection.RemainingSeconds);
            Assert.IsFalse(protection.IsProtected);
        }

        [Test]
        public void Tick_ProjectFixedStepPartition_ExpiresAtNominalBoundaryWithoutEarlyExpiry()
        {
            float fixedDelta = 2352004f / 141120000f;
            float halfStep = fixedDelta / 2f;
            var nominalBoundary = new EnemyActivationProtection();
            nominalBoundary.Activate();

            nominalBoundary.Tick(GameConstants.EnemyActivationProtectionSeconds - halfStep);
            nominalBoundary.Tick(halfStep);

            Assert.AreEqual(0f, nominalBoundary.RemainingSeconds);
            Assert.IsFalse(nominalBoundary.IsProtected);

            const float meaningfullyEarlyRemainder = 0.000001f;
            var earlyBoundary = new EnemyActivationProtection();
            earlyBoundary.Activate();

            earlyBoundary.Tick(GameConstants.EnemyActivationProtectionSeconds - meaningfullyEarlyRemainder);

            Assert.Greater(earlyBoundary.RemainingSeconds, 0f);
            Assert.IsTrue(earlyBoundary.IsProtected);
        }

        [Test]
        public void Tick_LargerThanDuration_ClampsRemainingDurationToZero()
        {
            var protection = new EnemyActivationProtection();
            protection.Activate();

            protection.Tick(10f);

            Assert.AreEqual(0f, protection.RemainingSeconds);
            Assert.IsFalse(protection.IsProtected);
        }

        [TestCase(0f)]
        [TestCase(-0.125f)]
        public void Tick_NonPositiveFiniteDelta_DoesNotAdvanceDuration(float dt)
        {
            var protection = new EnemyActivationProtection();
            protection.Activate();

            protection.Tick(dt);

            Assert.AreEqual(GameConstants.EnemyActivationProtectionSeconds, protection.RemainingSeconds);
            Assert.IsTrue(protection.IsProtected);
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Tick_NonFiniteDelta_DoesNotAdvanceDuration(float dt)
        {
            var protection = new EnemyActivationProtection();
            protection.Activate();

            protection.Tick(dt);

            Assert.AreEqual(GameConstants.EnemyActivationProtectionSeconds, protection.RemainingSeconds);
            Assert.IsTrue(protection.IsProtected);
        }

        [Test]
        public void Activate_WhileActive_ReplacesRatherThanAddsDuration()
        {
            var protection = new EnemyActivationProtection();
            protection.Activate();
            protection.Tick(0.125f);

            protection.Activate();

            Assert.AreEqual(GameConstants.EnemyActivationProtectionSeconds, protection.RemainingSeconds);
        }

        [Test]
        public void Reset_Repeatedly_ReturnsToInactiveZero()
        {
            var protection = new EnemyActivationProtection();
            protection.Activate();

            protection.Reset();
            protection.Reset();

            Assert.AreEqual(0f, protection.RemainingSeconds);
            Assert.IsFalse(protection.IsProtected);
        }
    }
}
