using System;
using System.Reflection;
using NUnit.Framework;
using CapySwarm.Game;

namespace CapySwarm.Tests
{
    [TestFixture]
    public sealed class GameRngTests
    {
        [SetUp]
        public void SetUp()
        {
            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            DemoRng.Reset();
            ResetGameRngFallback();
        }

        [TearDown]
        public void TearDown()
        {
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            ResetGameRngFallback();
        }

        [Test]
        public void SeededSource_RangeRangeFChanceAndNextFloat_FollowDemoRngSharedSequence()
        {
            const int seed = 8675309;

            DemoRng.Initialize(seed);
            int expectedRange = DemoRng.Shared.Next(2, 9);
            float expectedNextFloat = (float)DemoRng.Shared.NextDouble();
            float expectedRangeF = -3.5f + ((float)DemoRng.Shared.NextDouble() * 8.0f);
            bool expectedChance = (float)DemoRng.Shared.NextDouble() < 0.35f;

            DemoRng.Reset();
            DemoRng.Initialize(seed);

            Assert.AreEqual(expectedRange, GameRng.Range(2, 9));
            Assert.AreEqual(expectedNextFloat, GameRng.NextFloat(), 1e-7f);
            Assert.AreEqual(expectedRangeF, GameRng.RangeF(-3.5f, 4.5f), 1e-6f);
            Assert.AreEqual(expectedChance, GameRng.Chance(0.35f));
            Assert.IsNull(GetGameRngFallback(), "seeded GameRng calls should route through DemoRng.Shared, not fallback RNG.");
        }

        [Test]
        public void Range_AtSingleValueBoundary_ReturnsMinAndNeverMaxExclusive()
        {
            DemoRng.Initialize(42);

            Assert.AreEqual(4, GameRng.Range(4, 5));
            Assert.AreEqual(0, GameRng.Range(0, 1));
        }

        [Test]
        public void RangeInclusive_CoversBothBounds()
        {
            DemoRng.Initialize(42);

            var seen = new bool[3];
            for (int i = 0; i < 200; i++)
            {
                int roll = GameRng.RangeInclusive(2, 4);
                Assert.GreaterOrEqual(roll, 2);
                Assert.LessOrEqual(roll, 4);
                seen[roll - 2] = true;
            }

            Assert.IsTrue(seen[0], "inclusive range should be able to return the lower bound.");
            Assert.IsTrue(seen[2], "inclusive range should be able to return the upper bound.");
        }

        [Test]
        public void UnseededSource_UsesFallbackWhenDemoRngIsNotInitialized()
        {
            Assert.IsFalse(DemoRng.IsInitialized);
            Assert.IsNull(GetGameRngFallback());

            int value = GameRng.Range(0, 2);

            Assert.GreaterOrEqual(value, 0);
            Assert.Less(value, 2);
            Assert.IsNotNull(GetGameRngFallback(), "unseeded ordinary gameplay should create the fallback RNG.");
            Assert.IsFalse(DemoRng.IsInitialized, "fallback use should not initialize DemoRng.");
        }

        private static void ResetGameRngFallback()
        {
            FallbackField.SetValue(null, null);
        }

        private static Random GetGameRngFallback()
        {
            return (Random)FallbackField.GetValue(null);
        }

        private static FieldInfo FallbackField
        {
            get
            {
                FieldInfo field = typeof(GameRng).GetField("_fallback", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.IsNotNull(field, "GameRng fallback field should exist for test reset.");
                return field;
            }
        }
    }
}
