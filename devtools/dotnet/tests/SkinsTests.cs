namespace CapySwarm.Tests
{
    using CapySwarm.Config;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// Unit tests for Skins configuration lookup
    /// </summary>
    [TestSuite]
    public class SkinsTests
    {
        [TestCase]
        public void DefaultSkins_HasAtLeastOneSkin()
        {
            AssertBool(Skins.DefaultSkins.Count > 0).IsTrue();
        }

        [TestCase]
        public void GetSkin_Default_ReturnsClassicCapy()
        {
            var skin = Skins.GetSkin("default");
            AssertString(skin.Name).IsEqual("Classic Capy");
        }

        [TestCase]
        public void GetSkin_InvalidId_ReturnsDefaultSkin()
        {
            var skin = Skins.GetSkin("nonexistent_skin_id");
            AssertString(skin.Id).IsEqual("default");
        }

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
