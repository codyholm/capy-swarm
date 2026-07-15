namespace CapySwarm.Tests
{
    using CapySwarm.Testing;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class AbilityChoiceOverlayOptionsTests
    {
        [TestCase]
        public void Default_HidesRerollButton()
        {
            AssertThat(AbilityChoiceOverlayOptions.Default.ShowRerollButton).IsFalse();
        }

        [TestCase]
        public void DevWithReroll_ShowsRerollButton()
        {
            AssertThat(AbilityChoiceOverlayOptions.DevWithReroll.ShowRerollButton).IsTrue();
        }
    }
}
