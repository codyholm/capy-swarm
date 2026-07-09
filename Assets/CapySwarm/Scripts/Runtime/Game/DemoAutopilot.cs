using System.Collections.Generic;
using UnityEngine;

namespace CapySwarm.Game
{
    public static class DemoAutopilot
    {
        public static Vector2 GetDirection(
            Vector2 playerPosition,
            IReadOnlyList<Vector2> foodPositions,
            float demoElapsed,
            float arenaWidth,
            float arenaHeight)
        {
            if (arenaWidth <= 0f || arenaHeight <= 0f)
                return Vector2.zero;

            Vector2? nearestFood = FindNearestPosition(foodPositions, playerPosition);
            Vector2 desired;
            if (nearestFood.HasValue && Vector2.Distance(playerPosition, nearestFood.Value) < 900f)
            {
                desired = nearestFood.Value - playerPosition;
            }
            else
            {
                desired = new Vector2(
                    Mathf.Sin(demoElapsed * 0.9f) + (Mathf.Sin(demoElapsed * 0.23f) * 0.25f),
                    Mathf.Cos(demoElapsed * 0.7f));
            }

            desired += GetEdgeAvoidanceVector(playerPosition, arenaWidth, arenaHeight);

            if (desired.sqrMagnitude < 0.0001f)
                desired = Vector2.right;

            return desired.normalized;
        }

        private static Vector2 GetEdgeAvoidanceVector(Vector2 position, float arenaWidth, float arenaHeight)
        {
            float minToEdge = Mathf.Min(
                Mathf.Min(position.x, arenaWidth - position.x),
                Mathf.Min(position.y, arenaHeight - position.y));

            float margin = Mathf.Min(320f, Mathf.Min(arenaWidth, arenaHeight) * 0.12f);
            float factor = Mathf.Clamp((margin - minToEdge) / Mathf.Max(1f, margin), 0f, 1f);
            if (factor <= 0f)
                return Vector2.zero;

            var center = new Vector2(arenaWidth / 2f, arenaHeight / 2f);
            return (center - position).normalized * factor * 0.9f;
        }

        private static Vector2? FindNearestPosition(IReadOnlyList<Vector2> positions, Vector2 from)
        {
            if (positions == null)
                return null;

            Vector2? nearest = null;
            float nearestDistance = float.MaxValue;

            for (int i = 0; i < positions.Count; i++)
            {
                float distance = Vector2.Distance(from, positions[i]);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = positions[i];
                }
            }

            return nearest;
        }
    }
}
