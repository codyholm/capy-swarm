namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;

    /// <summary>
    /// Verifies that inclusive integer ranges can produce both endpoints. The bot-size and POV
    /// caption domains both require their configured final value to remain reachable.
    /// </summary>
    [TestFixture]
    public sealed class InclusiveRngRangeTests
    {
        private const int DrawCount = 20000;

        [TearDown]
        public void TearDown()
        {
            DemoRng.Reset();
            DemoRng.ResetDelegates();
        }

        [Test]
        public void BotStartingSize_TopValue8_IsReachableAndBounded()
        {
            int min = GameConstants.BotStartingSizeMin;
            int top = GameConstants.BotStartingSizeMax + 1;
            SeedRng(42);

            var seen = new HashSet<int>();
            for (int i = 0; i < DrawCount; i++)
            {
                int roll = GameRng.RangeInclusive(min, top);       // the converted call-site expression
                Assert.GreaterOrEqual(roll, min, $"bot size roll {roll} below min {min}");
                Assert.LessOrEqual(roll, top, $"bot size roll {roll} above top {top} (RangeInclusive must be [min,max])");
                seen.Add(roll);
            }

            Assert.IsTrue(seen.Contains(min), "min (3) must be reachable");
            Assert.IsTrue(seen.Contains(top),
                "top value 8 must be reachable through the inclusive bot-size range.");
        }

        [Test]
        public void PovCaption_LastTemplate_IsReachable()
        {
            SeedRng(42);
            var templates = Arenas.BaseArenas[ArenaId.SpriteShowcase].PovTemplates;
            Assert.IsNotNull(templates);
            Assert.GreaterOrEqual(templates.Length, 2, "test needs an arena with >=2 POV templates");

            var seen = new HashSet<string>();
            for (int i = 0; i < DrawCount; i++)
                seen.Add(Arenas.GetRandomPovCaption(ArenaId.SpriteShowcase));

            // Every observed caption must be one of the authored templates (bounds).
            foreach (var caption in seen)
                Assert.IsTrue(System.Array.IndexOf(templates, caption) >= 0,
                    $"unexpected POV caption '{caption}' not in authored templates");

            // The LAST template (the one the old exclusive range dropped) must now be reachable.
            Assert.IsTrue(seen.Contains(templates[templates.Length - 1]),
                "the last POV template must be reachable through the inclusive caption range.");
        }

        // ==================== helpers ====================

        private static void SeedRng(int seed)
        {
            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            DemoRng.Reset();
            DemoRng.Initialize(seed);
        }
    }
}
