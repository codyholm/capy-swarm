namespace CapySwarm.Tests
{
    using UnityEngine;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class SizeMultiplierTests
    {
        private const float MinSizeMultiplier = 0.1f;
        private const float MaxSizeMultiplier = 10.0f;

        private static float ClampSizeMultiplier(float multiplier)
            => Mathf.Clamp(multiplier, MinSizeMultiplier, MaxSizeMultiplier);

        private static float EffectiveLeaderDetectionRadius(float sizeMultiplier)
            => GameConstants.LeaderDetectionRadius * ClampSizeMultiplier(sizeMultiplier);

        [TestCase]
        public void LeaderDetectionRadius_IsCorrectValue()
        {
            AssertThat(GameConstants.LeaderDetectionRadius).IsEqual(16f);
        }

        [TestCase]
        public void ShieldSpawnClearance_IsDerivedCorrectly()
        {
            AssertThat(GameConstants.ShieldSpawnClearance)
                .IsEqual(GameConstants.ShieldPickupCollisionRadius + 6f);

            AssertThat(GameConstants.ShieldSpawnClearance).IsEqual(18f);
        }

        [TestCase]
        public void EffectiveLeaderDetectionRadius_At1x_IsBaseRadius()
        {
            AssertThat(EffectiveLeaderDetectionRadius(1.0f))
                .IsEqual(GameConstants.LeaderDetectionRadius * 1.0f);

            AssertThat(EffectiveLeaderDetectionRadius(1.0f)).IsEqual(16f);
        }

        [TestCase]
        public void EffectiveLeaderDetectionRadius_At2x_IsScaledRadius()
        {
            AssertThat(EffectiveLeaderDetectionRadius(2.0f))
                .IsEqual(GameConstants.LeaderDetectionRadius * 2.0f);

            AssertThat(EffectiveLeaderDetectionRadius(2.0f)).IsEqual(32f);
        }

        [TestCase]
        public void SizeMultiplier_Clamp_LowerBound_Is0Point1()
        {
            AssertThat(ClampSizeMultiplier(0.0f)).IsEqual(0.1f);
            AssertThat(ClampSizeMultiplier(-999.0f)).IsEqual(0.1f);
        }

        [TestCase]
        public void SizeMultiplier_Clamp_UpperBound_Is10()
        {
            AssertThat(ClampSizeMultiplier(11.0f)).IsEqual(10.0f);
            AssertThat(ClampSizeMultiplier(999.0f)).IsEqual(10.0f);
        }
    }
}
