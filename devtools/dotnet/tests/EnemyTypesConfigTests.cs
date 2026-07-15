namespace CapySwarm.Tests
{
    using System;
    using CapySwarm.Config;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class EnemyTypesConfigTests
    {
        [TestCase]
        public void SideFacesRight_IsCallableForAllEnemyTypes()
        {
            foreach (EnemyType enemyType in Enum.GetValues(typeof(EnemyType)))
            {
                var first = EnemyTypes.GetConfig(enemyType).SideFacesRight;
                var second = EnemyTypes.GetConfig(enemyType).SideFacesRight;
                AssertThat(first).IsEqual(second);
            }
        }

        [TestCase]
        public void SideFacesRight_KnownValues_AreFalse()
        {
            // Current campaign config sets all enemy types to face left.
            AssertThat(EnemyTypes.GetConfig(EnemyType.Hedgehog).SideFacesRight).IsEqual(false);
            AssertThat(EnemyTypes.GetConfig(EnemyType.Zebra).SideFacesRight).IsEqual(false);
        }
    }
}
