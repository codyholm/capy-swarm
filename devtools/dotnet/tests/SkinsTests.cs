namespace CapySwarm.Tests
{
    using System.Linq;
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
        public void DefaultSkins_HasExactApprovedOrderAndPrices()
        {
            NUnit.Framework.CollectionAssert.AreEqual(
                new[]
                {
                    "default", "frog", "banana", "party", "sunglasses",
                    "fighter_hair", "bee", "crown", "frog_suit", "astronaut"
                },
                Skins.DefaultSkins.Select(skin => skin.Id).ToArray());
            NUnit.Framework.CollectionAssert.AreEqual(
                new[] { 0, 100, 200, 400, 500, 600, 700, 800, 1000, 1200 },
                Skins.DefaultSkins.Select(skin => skin.Price).ToArray());
        }

        [TestCase]
        public void DefaultSkins_HasUniqueNonemptyIdsAndCatalogKeys()
        {
            AssertBool(Skins.DefaultSkins.All(skin => !string.IsNullOrWhiteSpace(skin.Id))).IsTrue();
            AssertBool(Skins.DefaultSkins.All(skin => !string.IsNullOrWhiteSpace(skin.SpriteFramesPath))).IsTrue();
            AssertInt(Skins.DefaultSkins.Select(skin => skin.Id).Distinct().Count())
                .IsEqual(Skins.DefaultSkins.Count);
            AssertInt(Skins.DefaultSkins.Select(skin => skin.SpriteFramesPath).Distinct().Count())
                .IsEqual(Skins.DefaultSkins.Count);
        }

        [TestCase]
        public void DefaultSkins_OnlyClassicStartsOwned()
        {
            AssertBool(Skins.DefaultSkins.Single(skin => skin.Id == "default").Unlocked).IsTrue();
            AssertBool(Skins.DefaultSkins.Where(skin => skin.Id != "default").All(skin => !skin.Unlocked))
                .IsTrue();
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
