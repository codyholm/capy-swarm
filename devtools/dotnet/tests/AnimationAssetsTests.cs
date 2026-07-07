namespace CapySwarm.Tests
{
    using CapySwarm.Testing;
    using CapySwarm.Config;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class AnimationAssetsTests
    {
        [TestCase]
        public void DefaultSkin_HasSpriteFramesPath()
        {
            var skin = Skins.GetSkin("default");
            AssertThat(skin).IsNotNull();
            AssertBool(!string.IsNullOrEmpty(skin.SpriteFramesPath)).IsTrue();
        }
    }
}
