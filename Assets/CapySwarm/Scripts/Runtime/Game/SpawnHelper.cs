using UnityEngine;
using System.Collections.Generic;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    public static class SpawnHelper
    {
        // ==================== SAFE SPAWN NEAR CENTER ====================

        /// <summary>
        /// Fixed offset pattern for safe spawn candidates: center first, then cardinals + diagonals.
        /// These are unit offsets; actual radius scales with arena size.
        /// </summary>
        private static readonly Vector2[] SafeSpawnOffsetPattern = new Vector2[]
        {
            new Vector2(0, 0),      // center
            new Vector2(1, 0),      // right
            new Vector2(-1, 0),     // left
            new Vector2(0, 1),      // down
            new Vector2(0, -1),     // up
            new Vector2(1, 1),      // down-right
            new Vector2(-1, 1),     // down-left
            new Vector2(1, -1),     // up-right
            new Vector2(-1, -1),    // up-left
        };

        /// <summary>
        /// Find a safe spawn point near the center of the arena.
        /// Deterministic: tries center first, then fixed offsets in increasing radius.
        /// </summary>
        /// <param name="arenaConfig">Arena configuration</param>
        /// <param name="clearanceRadius">Minimum clearance radius around spawn point</param>
        /// <param name="margin">Minimum margin from arena edges</param>
        /// <returns>Safe spawn position (guaranteed to return a valid point, falls back to center)</returns>
        public static Vector2 FindSafeSpawnNearCenter(
            ArenaConfig arenaConfig,
            float clearanceRadius = 40f,
            float margin = 30f)
        {
            if (arenaConfig == null)
                return Vector2.zero;

            Vector2 center = new Vector2(arenaConfig.Width / 2f, arenaConfig.Height / 2f);

            // Scale radius based on arena size (smaller of width/height).
            // Try multiple radii to ensure we can escape a center obstacle.
            float arenaMinDim = Mathf.Min(arenaConfig.Width, arenaConfig.Height);
            float baseRadius = Mathf.Max(clearanceRadius, arenaMinDim * 0.08f); // 8% of min dimension, min clearanceRadius

            // Radii grow deterministically; we clamp to keep candidates within bounds.
            // Note: this is intentionally small (fixed attempts) to keep it fast and predictable.
            float[] radii = new float[] { 0f, baseRadius, baseRadius * 1.5f, baseRadius * 2.0f, baseRadius * 3.0f };

            foreach (float r in radii)
            {
                foreach (var offsetUnit in SafeSpawnOffsetPattern)
                {
                    Vector2 candidate = center + offsetUnit * r;

                    // Clamp to arena bounds with margin
                    candidate = new Vector2(
                        Mathf.Clamp(candidate.x, margin, arenaConfig.Width - margin),
                        Mathf.Clamp(candidate.y, margin, arenaConfig.Height - margin)
                    );

                    if (IsPointClearConfig(arenaConfig, candidate, clearanceRadius))
                        return candidate;
                }
            }

            // Fallback: return center (better than nothing)
            return center;
        }

        /// <summary>
        /// Check if a point is clear of config-driven obstacles.
        /// </summary>
        internal static bool IsPointClearConfig(ArenaConfig arenaConfig, Vector2 point, float clearanceRadius)
        {
            if (arenaConfig?.ObstacleConfigs == null)
                return true;

            foreach (var obstacle in arenaConfig.ObstacleConfigs)
            {
                float minSafeDist = obstacle.Radius + clearanceRadius;
                if ((point - obstacle.GetPosition()).sqrMagnitude < minSafeDist * minSafeDist)
                    return false;
            }

            return true;
        }

        internal static bool IsPointClearRects(List<Rect> obstacles, Vector2 point)
        {
            if (obstacles == null)
                return true;

            foreach (var obstacle in obstacles)
            {
                if (obstacle.Contains(point))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Try to find a valid spawn point within the arena.
        /// </summary>
        /// <param name="arenaConfig">Arena configuration with bounds</param>
        /// <param name="obstacles">List of obstacle rectangles to avoid</param>
        /// <param name="avoidPoints">Points to avoid (herds, other pickups)</param>
        /// <param name="avoidRadius">Minimum distance from avoid points</param>
        /// <param name="margin">Margin from arena edges</param>
        /// <param name="maxAttempts">Maximum attempts before returning null</param>
        /// <returns>Valid spawn position or null if none found</returns>
        public static Vector2? TryGetValidPoint(
            ArenaConfig arenaConfig,
            List<Rect> obstacles = null,
            List<Vector2> avoidPoints = null,
            float avoidRadius = 50f,
            float margin = 50f,
            int maxAttempts = 30)
        {
            if (arenaConfig == null) return null;
            var fullBounds = new Rect(0, 0, arenaConfig.Width, arenaConfig.Height);
            return TryGetValidPointInBounds(fullBounds, obstacles, avoidPoints, avoidRadius, margin, maxAttempts);
        }

        /// <summary>
        /// Try to find a valid spawn point within a custom bounds rectangle.
        /// Bounded-attempt rejection sampling (default maxAttempts=30).
        /// </summary>
        public static Vector2? TryGetValidPointInBounds(
            Rect bounds,
            List<Rect> obstacles = null,
            List<Vector2> avoidPoints = null,
            float avoidRadius = 50f,
            float margin = 50f,
            int maxAttempts = 30)
        {
            obstacles ??= new List<Rect>();
            avoidPoints ??= new List<Vector2>();

            float minX = bounds.position.x + margin;
            float maxX = bounds.position.x + bounds.size.x - margin;
            float minY = bounds.position.y + margin;
            float maxY = bounds.position.y + bounds.size.y - margin;

            if (maxX <= minX || maxY <= minY) return null;

            for (int i = 0; i < maxAttempts; i++)
            {
                float x = minX + (GameRng.NextFloat() * (maxX - minX));
                float y = minY + (GameRng.NextFloat() * (maxY - minY));
                var point = new Vector2(x, y);

                if (!IsPointClearRects(obstacles, point))
                    continue;

                // Check avoid points
                bool tooClose = false;
                foreach (var avoidPoint in avoidPoints)
                {
                    if (Vector2.Distance(point, avoidPoint) < avoidRadius)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                return point;
            }

            return null;
        }

        public static Vector2? TryGetValidPointWithObstacleClearance(
            Rect bounds,
            ArenaConfig arenaConfig,
            float clearanceRadius,
            List<Vector2> avoidPoints = null,
            float avoidRadius = 50f,
            float margin = 50f,
            int maxAttempts = 30)
        {
            avoidPoints ??= new List<Vector2>();

            float minX = bounds.position.x + margin;
            float maxX = bounds.position.x + bounds.size.x - margin;
            float minY = bounds.position.y + margin;
            float maxY = bounds.position.y + bounds.size.y - margin;

            if (maxX <= minX || maxY <= minY) return null;

            for (int i = 0; i < maxAttempts; i++)
            {
                float x = minX + (GameRng.NextFloat() * (maxX - minX));
                float y = minY + (GameRng.NextFloat() * (maxY - minY));
                var point = new Vector2(x, y);

                if (!IsPointClearConfig(arenaConfig, point, clearanceRadius))
                    continue;

                bool tooClose = false;
                foreach (var avoidPoint in avoidPoints)
                {
                    if (Vector2.Distance(point, avoidPoint) < avoidRadius)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                return point;
            }

            return null;
        }

        /// <summary>
        /// Get a random point within arena bounds (simpler, no obstacle checks)
        /// </summary>
        public static Vector2 GetRandomPoint(ArenaConfig arenaConfig, float margin = 50f)
        {
            float x = margin + (GameRng.NextFloat() * (arenaConfig.Width - (margin * 2)));
            float y = margin + (GameRng.NextFloat() * (arenaConfig.Height - (margin * 2)));
            return new Vector2(x, y);
        }

        public static Vector2 ClampPointToBounds(Rect bounds, Vector2 point, float margin = 50f)
        {
            float minX = bounds.position.x + margin;
            float maxX = bounds.position.x + bounds.size.x - margin;
            float minY = bounds.position.y + margin;
            float maxY = bounds.position.y + bounds.size.y - margin;

            if (maxX < minX)
            {
                float centerX = bounds.position.x + (bounds.size.x * 0.5f);
                minX = centerX;
                maxX = centerX;
            }

            if (maxY < minY)
            {
                float centerY = bounds.position.y + (bounds.size.y * 0.5f);
                minY = centerY;
                maxY = centerY;
            }

            return new Vector2(
                Mathf.Clamp(point.x, minX, maxX),
                Mathf.Clamp(point.y, minY, maxY));
        }

        /// <summary>
        /// Build obstacle Rect list from ArenaConfig
        /// </summary>
        public static List<Rect> GetObstacleRects(ArenaConfig arenaConfig, float padding = 10f)
        {
            var rects = new List<Rect>();
            if (arenaConfig?.ObstacleConfigs == null) return rects;

            foreach (var obs in arenaConfig.ObstacleConfigs)
            {
                float size = (obs.Radius + padding) * 2;
                var rect = new Rect(
                    obs.X - obs.Radius - padding,
                    obs.Y - obs.Radius - padding,
                    size, size
                );
                rects.Add(rect);
            }
            return rects;
        }
    }
}
