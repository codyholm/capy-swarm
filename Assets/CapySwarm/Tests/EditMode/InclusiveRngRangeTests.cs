namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;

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
            int min = GameConstants.BotStartingSizeMin;            // 3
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
                "top value 8 must be reachable — the old Range(min, max+1) dropped it (task 5b fix). " +
                "If this fails, RangeInclusive is not being used at the bot-size call site.");
        }

        [Test]
        public void CoinBurstAmount_TopValue4_IsReachableAndBounded()
        {
            int min = GameConstants.CoinSpawnAmountMin;          // 1
            int top = GameConstants.CoinSpawnAmountMax + 1;       // 4 (one past the named max 3)
            SeedRng(42);

            var seen = new HashSet<int>();
            for (int i = 0; i < DrawCount; i++)
            {
                int roll = SpawnController.GetRandomCoinSpawnAmount(
                    GameConstants.CoinSpawnAmountMin, GameConstants.CoinSpawnAmountMax);
                Assert.GreaterOrEqual(roll, min, $"coin burst {roll} below min {min}");
                Assert.LessOrEqual(roll, top, $"coin burst {roll} above top {top}");
                seen.Add(roll);
            }

            Assert.IsTrue(seen.Contains(min), "min (1) must be reachable");
            Assert.IsTrue(seen.Contains(top),
                "top value 4 must be reachable — the old GetRandomCoinSpawnAmount dropped it (task 5b fix).");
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
                "the last POV template must be reachable — the old Range(0, len-1) dropped it (task 5b sweep fix).");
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
