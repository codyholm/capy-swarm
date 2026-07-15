namespace CapySwarm.Tests
{
    using CapySwarm.Config;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class SkinSpriteFramesPathTests
    {
        [TestCase]
        public void AllSkins_HaveNonEmptySpriteFramesPath()
        {
            foreach (var skin in Skins.DefaultSkins)
            {
                AssertThat(string.IsNullOrWhiteSpace(skin.SpriteFramesPath)).IsFalse()
                    .OverrideFailureMessage($"Skin '{skin.Id}' is missing SpriteFramesPath");
            }
        }
    }
}
