namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;

    [TestFixture]
    public sealed class DemoAutopilotTests
    {
        [Test]
        public void GetDirection_FoodInsideNineHundredPixels_SeeksNearestFood()
        {
            Vector2 direction = DemoAutopilot.GetDirection(
                new Vector2(1000f, 1000f),
                new[] { new Vector2(1300f, 1000f), new Vector2(1600f, 1000f) },
                demoElapsed: 2f,
                arenaWidth: 2000f,
                arenaHeight: 2000f);

            AssertVector(direction, new Vector2(1f, 0f));
        }

        [Test]
        public void GetDirection_FoodOutsideNineHundredPixels_UsesFigureEightWander()
        {
            const float elapsed = 2f;
            Vector2 direction = DemoAutopilot.GetDirection(
                new Vector2(1000f, 1000f),
                new[] { new Vector2(1901f, 1000f) },
                demoElapsed: elapsed,
                arenaWidth: 2000f,
                arenaHeight: 2000f);

            var expected = new Vector2(
                Mathf.Sin(elapsed * 0.9f) + (Mathf.Sin(elapsed * 0.23f) * 0.25f),
                Mathf.Cos(elapsed * 0.7f)).normalized;
            AssertVector(direction, expected);
        }

        [Test]
        public void GetDirection_NearArenaEdge_BlendsAwayFromEdge()
        {
            Vector2 direction = DemoAutopilot.GetDirection(
                new Vector2(50f, 500f),
                new Vector2[0],
                demoElapsed: 0f,
                arenaWidth: 1000f,
                arenaHeight: 1000f);

            float margin = Mathf.Min(320f, 1000f * 0.12f);
            float factor = Mathf.Clamp((margin - 50f) / Mathf.Max(1f, margin), 0f, 1f);
            var expected = (new Vector2(0f, 1f) + (new Vector2(1f, 0f) * factor * 0.9f)).normalized;
            AssertVector(direction, expected);
        }

        private static void AssertVector(Vector2 actual, Vector2 expected)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-6f);
            Assert.AreEqual(expected.y, actual.y, 1e-6f);
        }
    }
}
