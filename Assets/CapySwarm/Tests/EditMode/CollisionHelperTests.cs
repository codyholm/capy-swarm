namespace CapySwarm.Tests
{
    using UnityEngine;
    using CapySwarm.Game;
    using System.Collections.Generic;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class CollisionHelperTests
    {
        [TestCase]
        public void IsWithinRadius_InsideRadius_ReturnsTrue()
        {
            var a = new Vector2(0, 0);
            var b = new Vector2(3, 4); // distance = 5
            float radius = 10;

            AssertBool(CollisionHelper.IsWithinRadius(a, b, radius)).IsTrue();
        }

        [TestCase]
        public void IsWithinRadius_OutsideRadius_ReturnsFalse()
        {
            var a = new Vector2(0, 0);
            var b = new Vector2(10, 0); // distance = 10
            float radius = 5;

            AssertBool(CollisionHelper.IsWithinRadius(a, b, radius)).IsFalse();
        }

        [TestCase]
        public void IsWithinRadius_ExactBoundary_ReturnsFalse()
        {
            var a = new Vector2(0, 0);
            var b = new Vector2(3, 4); // distance = 5
            float radius = 5; // Exact boundary

            // Uses strict comparison (<), so exact boundary should return false
            AssertBool(CollisionHelper.IsWithinRadius(a, b, radius)).IsFalse();
        }

        [TestCase]
        public void IsWithinRadius_ZeroRadius_AlwaysReturnsFalse()
        {
            var a = new Vector2(0, 0);
            var b = new Vector2(0, 0); // Same position, distance = 0
            float radius = 0;

            // distance 0 < radius 0 = false (strict comparison); renamed from
            // ..._OnlyEqualPositionsTrue (the old name claimed the opposite of what the body asserts).
            AssertBool(CollisionHelper.IsWithinRadius(a, b, radius)).IsFalse();
        }

        [TestCase]
        public void IsWithinRadius_ZeroRadius_DifferentPositionsFalse()
        {
            var a = new Vector2(0, 0);
            var b = new Vector2(1, 0); // distance = 1
            float radius = 0;

            AssertBool(CollisionHelper.IsWithinRadius(a, b, radius)).IsFalse();
        }

        [TestCase]
        public void IsWithinRadius_NegativeRadius_AlwaysFalse()
        {
            var a = new Vector2(0, 0);
            var b = new Vector2(0, 0); // Same position
            float radius = -5;

            // distance 0 < -5 = false
            AssertBool(CollisionHelper.IsWithinRadius(a, b, radius)).IsFalse();
        }

        [TestCase]
        public void IsWithinRadius_SamePosition_PositiveRadiusTrue()
        {
            var a = new Vector2(100, 200);
            var b = new Vector2(100, 200); // Same position, distance = 0
            float radius = 1;

            AssertBool(CollisionHelper.IsWithinRadius(a, b, radius)).IsTrue();
        }

        [TestCase]
        public void AnyPointsWithinRadius_AnyPairWithin_ReturnsTrue()
        {
            var a = new List<Vector2>
            {
                new Vector2(0, 0),
                new Vector2(100, 100)
            };
            var b = new List<Vector2>
            {
                new Vector2(3, 4) // distance from (0,0) = 5
            };

            AssertBool(CollisionHelper.AnyPointsWithinRadius(a, b, radius: 6f)).IsTrue();
        }

        [TestCase]
        public void AnyPointsWithinRadius_AllPairsOutside_ReturnsFalse()
        {
            var a = new List<Vector2>
            {
                new Vector2(0, 0),
                new Vector2(100, 100)
            };
            var b = new List<Vector2>
            {
                new Vector2(10, 0),
                new Vector2(200, 200)
            };

            AssertBool(CollisionHelper.AnyPointsWithinRadius(a, b, radius: 5f)).IsFalse();
        }

        [TestCase]
        public void AnyPointsWithinRadius_ExactBoundary_ReturnsFalse()
        {
            var a = new List<Vector2> { new Vector2(0, 0) };
            var b = new List<Vector2> { new Vector2(3, 4) }; // distance = 5

            // Uses strict comparison (<), so exact boundary should return false
            AssertBool(CollisionHelper.AnyPointsWithinRadius(a, b, radius: 5f)).IsFalse();
        }

        [TestCase]
        public void FindPickupsInRadiusVector2_EmptyList_ReturnsEmpty()
        {
            var position = new Vector2(0, 0);
            var pickups = new List<Vector2>();
            float radius = 10;

            var result = CollisionHelper.FindPickupsInRadius(position, pickups, radius);

            AssertInt(result.Count).IsEqual(0);
        }

        [TestCase]
        public void FindPickupsInRadiusVector2_NullList_ReturnsEmpty()
        {
            var position = new Vector2(0, 0);
            List<Vector2> pickups = null;
            float radius = 10;

            var result = CollisionHelper.FindPickupsInRadius(position, pickups, radius);

            AssertInt(result.Count).IsEqual(0);
        }

        [TestCase]
        public void FindPickupsInRadiusVector2_AllWithinRadius_ReturnsAll()
        {
            var position = new Vector2(0, 0);
            var pickups = new List<Vector2>
            {
                new Vector2(1, 0),   // distance = 1
                new Vector2(3, 4),   // distance = 5
                new Vector2(-6, -8)  // distance = 10
            };
            float radius = 11; // Must be > max distance for strict < comparison

            var result = CollisionHelper.FindPickupsInRadius(position, pickups, radius);

            AssertInt(result.Count).IsEqual(3);
        }

        [TestCase]
        public void FindPickupsInRadiusVector2_SomeWithinRadius_FiltersCorrectly()
        {
            var position = new Vector2(0, 0);
            var pickups = new List<Vector2>
            {
                new Vector2(1, 0),   // distance = 1 (within)
                new Vector2(10, 0),  // distance = 10 (outside)
                new Vector2(-3, 4),  // distance = 5 (boundary, excluded with < comparison)
                new Vector2(20, 0)   // distance = 20 (outside)
            };
            float radius = 5;

            var result = CollisionHelper.FindPickupsInRadius(position, pickups, radius);

            // Uses < comparison: distance 5 < 5 is false, so only (1,0) is within
            AssertInt(result.Count).IsEqual(1);
            AssertBool(result.Contains(new Vector2(1, 0))).IsTrue();
        }

        [TestCase]
        public void FindPickupsInRadiusVector2_ExactBoundary_Excluded()
        {
            var position = new Vector2(0, 0);
            var pickups = new List<Vector2>
            {
                new Vector2(3, 4),    // distance = 5 (exact boundary)
                new Vector2(6, 8)     // distance = 10 (outside)
            };
            float radius = 5;

            var result = CollisionHelper.FindPickupsInRadius(position, pickups, radius);

            // Uses < comparison, so exact boundary is excluded
            AssertInt(result.Count).IsEqual(0);
        }

        [TestCase]
        public void FindPickupsInRadiusVector2_ZeroRadius_ReturnsEmpty()
        {
            var position = new Vector2(0, 0);
            var pickups = new List<Vector2>
            {
                new Vector2(0, 0),   // distance = 0
                new Vector2(0, 1),   // distance = 1
                new Vector2(1, 0)    // distance = 1
            };
            float radius = 0;

            var result = CollisionHelper.FindPickupsInRadius(position, pickups, radius);

            // Uses < comparison: distance 0 < 0 is false, so nothing matches
            AssertInt(result.Count).IsEqual(0);
        }

        [TestCase]
        public void FindPickupsInRadiusVector2_NegativeRadius_ReturnsEmpty()
        {
            var position = new Vector2(0, 0);
            var pickups = new List<Vector2>
            {
                new Vector2(0, 0),   // distance = 0
                new Vector2(1, 0)    // distance = 1
            };
            float radius = -5;

            var result = CollisionHelper.FindPickupsInRadius(position, pickups, radius);

            // Uses < comparison: distance < -5 is never true for non-negative distances
            AssertInt(result.Count).IsEqual(0);
        }
    }
}
