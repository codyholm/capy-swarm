namespace CapySwarm.Tests
{
    using System;
    using CapySwarm.Types;
    using NUnitAssert = NUnit.Framework.Assert;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;

    [TestSuite]
    public sealed class ArenaTuningTests
    {
        [TestCase]
        public void ResolveEndlessBotStartingSizeRange_DefaultsToSuppliedRange()
        {
            var range = new ArenaTuning().ResolveEndlessBotStartingSizeRange(3, 7);

            NUnitAssert.AreEqual(3, range.Min);
            NUnitAssert.AreEqual(7, range.Max);
        }

        [TestCase]
        public void ResolveEndlessBotStartingSizeRange_UsesPairedOverrides()
        {
            var tuning = new ArenaTuning
            {
                EndlessBotStartingSizeMinOverride = 4,
                EndlessBotStartingSizeMaxOverride = 8,
            };

            var range = tuning.ResolveEndlessBotStartingSizeRange(3, 7);

            NUnitAssert.AreEqual(4, range.Min);
            NUnitAssert.AreEqual(8, range.Max);
        }

        [TestCase]
        public void ResolveEndlessBotStartingSizeRange_RejectsHalfAuthoredOverrides()
        {
            var minOnly = new ArenaTuning { EndlessBotStartingSizeMinOverride = 2 };
            var maxOnly = new ArenaTuning { EndlessBotStartingSizeMaxOverride = 5 };

            var minException = NUnitAssert.Throws<InvalidOperationException>(
                () => minOnly.ResolveEndlessBotStartingSizeRange(3, 7));
            var maxException = NUnitAssert.Throws<InvalidOperationException>(
                () => maxOnly.ResolveEndlessBotStartingSizeRange(3, 7));

            NUnitAssert.AreEqual("Endless bot starting-size overrides must be authored as a pair.", minException.Message);
            NUnitAssert.AreEqual(minException.Message, maxException.Message);
        }

        [TestCase]
        public void ResolveEndlessBotStartingSizeRange_RejectsInvalidBounds()
        {
            var belowOne = new ArenaTuning
            {
                EndlessBotStartingSizeMinOverride = 0,
                EndlessBotStartingSizeMaxOverride = 2,
            };
            var reversed = new ArenaTuning
            {
                EndlessBotStartingSizeMinOverride = 5,
                EndlessBotStartingSizeMaxOverride = 4,
            };

            var minimumException = NUnitAssert.Throws<InvalidOperationException>(
                () => belowOne.ResolveEndlessBotStartingSizeRange(3, 7));
            var maximumException = NUnitAssert.Throws<InvalidOperationException>(
                () => reversed.ResolveEndlessBotStartingSizeRange(3, 7));

            NUnitAssert.AreEqual("Endless bot starting-size minimum must be at least 1.", minimumException.Message);
            NUnitAssert.AreEqual("Endless bot starting-size maximum must be at least the minimum.", maximumException.Message);
        }

        [TestCase]
        public void EndlessBotSpawnIntervalOverride_InvalidValuesThrow()
        {
            foreach (float invalidValue in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
            {
                var tuning = new ArenaTuning();

                NUnitAssert.Throws<ArgumentOutOfRangeException>(
                    () => tuning.EndlessBotSpawnIntervalOverride = invalidValue);
            }
        }
    }
}
