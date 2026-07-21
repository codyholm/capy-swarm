using NUnit.Framework;
using CapySwarm.UI;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Pure decision coverage for <see cref="DemoLabPanelFlow"/>, the engine-free seam
    /// behind <see cref="DemoLabPanelController"/> (mirrors the AbilityChoiceFlow/PauseFlow precedent).
    /// </summary>
    [TestFixture]
    public sealed class DemoLabPanelFlowTests
    {
        [TestCase(1, 5, 1)]
        [TestCase(5, 5, 5)]
        [TestCase(0, 5, 1)]     // below range clamps up to the minimum (1)
        [TestCase(-3, 5, 1)]
        [TestCase(9, 5, 5)]     // above range clamps down to maxTier
        [TestCase(3, 0, 1)]     // a degenerate maxTier still floors at 1
        public void ClampTier_ClampsIntoOneToMaxTier(int requestedTier, int maxTier, int expected)
        {
            Assert.AreEqual(expected, DemoLabPanelFlow.ClampTier(requestedTier, maxTier));
        }

        [TestCase(1, 50, 1)]
        [TestCase(50, 50, 50)]
        [TestCase(0, 50, 1)]
        [TestCase(999, 50, 50)]
        public void ClampCount_ClampsIntoOneToMaxCount(int requestedCount, int maxCount, int expected)
        {
            Assert.AreEqual(expected, DemoLabPanelFlow.ClampCount(requestedCount, maxCount));
        }

        [TestCase(0, 3, 1)]
        [TestCase(1, 3, 2)]
        [TestCase(2, 3, 0)]     // wraps back to the first entry
        [TestCase(0, 0, 0)]     // an empty catalog never indexes out of range
        [TestCase(0, 1, 0)]     // a single-entry catalog stays put
        public void NextIndex_WrapsAroundTheCatalog(int current, int count, int expected)
        {
            Assert.AreEqual(expected, DemoLabPanelFlow.NextIndex(current, count));
        }

        [TestCase(1, 3, 0)]
        [TestCase(0, 3, 2)]     // wraps forward to the last entry
        [TestCase(2, 3, 1)]
        [TestCase(0, 0, 0)]
        [TestCase(0, 1, 0)]
        public void PrevIndex_WrapsAroundTheCatalog(int current, int count, int expected)
        {
            Assert.AreEqual(expected, DemoLabPanelFlow.PrevIndex(current, count));
        }

        [TestCase("RedPanda", "Red Panda")]
        [TestCase("Hedgehog", "Hedgehog")]
        [TestCase("Koala", "Koala")]
        [TestCase("NPC", "NPC")]                 // consecutive uppercase runs are NOT split
        [TestCase("", "")]
        public void ToDisplayName_InsertsSpacesBeforeCapitalizedWords(string raw, string expected)
        {
            Assert.AreEqual(expected, DemoLabPanelFlow.ToDisplayName(raw));
        }

        [Test]
        public void ToDisplayName_NullInput_ReturnsEmptyString()
        {
            Assert.AreEqual(string.Empty, DemoLabPanelFlow.ToDisplayName(null));
        }
    }
}
