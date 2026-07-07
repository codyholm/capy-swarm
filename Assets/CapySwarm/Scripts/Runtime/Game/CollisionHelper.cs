using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace CapySwarm.Game
{
    /// <summary>
    /// Pure geometry helpers for radius / proximity queries over point lists.
    ///
    /// <c>FindPickupsInRadius&lt;T&gt;</c> works with plain <c>IReadOnlyList&lt;Vector2&gt;</c>
    /// world positions supplied by the caller. The Vector2-list API below is the only path.
    /// </summary>
    public static class CollisionHelper
    {
        /// <summary>
        /// Returns the squared distance between two points (no sqrt, faster for comparisons).
        /// </summary>
        public static float DistanceSquaredTo(Vector2 a, Vector2 b)
        {
            float dx = a.x - b.x;
            float dy = a.y - b.y;
            return dx * dx + dy * dy;
        }

        public static bool IsWithinRadius(Vector2 a, Vector2 b, float radius)
        {
            // Preserve historical semantics: non-positive radius never matches.
            if (radius <= 0f) return false;
            return DistanceSquaredTo(a, b) < radius * radius;
        }

        public static bool AnyPointsWithinRadius(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b, float radius)
        {
            if (radius <= 0f) return false;
            if (a == null || b == null || a.Count == 0 || b.Count == 0)
                return false;

            float r2 = radius * radius;

            for (int i = 0; i < a.Count; i++)
            {
                var ai = a[i];
                for (int j = 0; j < b.Count; j++)
                {
                    if (DistanceSquaredTo(ai, b[j]) < r2)
                        return true;
                }
            }

            return false;
        }

        public static List<Vector2> FindPickupsInRadius(Vector2 position, IReadOnlyList<Vector2> pickupPositions, float radius)
        {
            if (radius <= 0f || pickupPositions == null || pickupPositions.Count == 0)
                return new List<Vector2>();

            float r2 = radius * radius;
            return pickupPositions.Where(p => DistanceSquaredTo(position, p) < r2).ToList();
        }
    }
}
