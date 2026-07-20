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
