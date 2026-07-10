namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Rendering;
    using CapySwarm.Types;

    /// <summary>
    /// Shared helpers for arena authoring suites that pin direct centered Unity positions and verify
    /// their unchanged mapping into ArenaLoader's corner-origin gameplay-pixel configuration.
    /// </summary>
    internal static class ArenaWorldPositionTestSupport
    {
        private const float PPU = ViewScale.PixelsPerUnit;
        private static readonly float WorldSizePx = ArenaDefinition.DefaultWorldBoundsUnits.width * PPU;
        private static readonly float ConfigCenter = WorldSizePx / 2f;
        private const float LocalTol = 1e-3f;
        private const float ConfigTol = 0.5f;

        // ArenaLoader config space: center 4860 + the local offset, Y flipped back to +Y-down.
        public static Vector2 ExpectedConfig(float positionXUnits, float positionYUnits)
            => new Vector2(
                ConfigCenter + positionXUnits * PPU,
                ConfigCenter - positionYUnits * PPU);

        // ---- assertions ----

        public static void AssertLocal(Transform props, string name, float positionXUnits, float positionYUnits)
        {
            var prop = props.Find(name);
            Assert.IsNotNull(prop, $"Prop '{name}' not found under Props.");
            Assert.AreEqual(positionXUnits, prop.localPosition.x, LocalTol, $"{name} local X mismatch.");
            Assert.AreEqual(positionYUnits, prop.localPosition.y, LocalTol, $"{name} local Y mismatch.");
            Assert.AreEqual(0f, prop.localPosition.z, LocalTol, $"{name} local Z must remain zero.");
        }

        public static void AssertConfig(Dictionary<string, ObstacleConfig> byId, string id,
            float positionXUnits, float positionYUnits, float radius)
        {
            Assert.IsTrue(byId.TryGetValue(id, out var o), $"Obstacle '{id}' not found in scan.");
            Vector2 exp = ExpectedConfig(positionXUnits, positionYUnits);
            Assert.AreEqual(exp.x, o.X, ConfigTol, $"{id} config X mismatch.");
            Assert.AreEqual(exp.y, o.Y, ConfigTol, $"{id} config Y mismatch.");
            Assert.AreEqual(radius, o.Radius, ConfigTol, $"{id} config radius mismatch.");
        }

        // Prop cloud spans at least HALF the arena on each axis. A 60% target is geometrically
        // impossible for Mall and Volcano Valley, so the guard remains 50% and catches collapsed data.
        public static void AssertPropCloudSpansHalfArena(Transform props)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (Transform child in props)
            {
                Vector3 p = child.localPosition;
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }

            float halfArena = WorldSizePx / PPU * 0.5f; // 50.625 units
            Assert.GreaterOrEqual(maxX - minX, halfArena,
                "Prop cloud must span at least half the arena on X -- direct positions may have collapsed.");
            Assert.GreaterOrEqual(maxY - minY, halfArena,
                "Prop cloud must span at least half the arena on Y -- direct positions may have collapsed.");
        }

        // Every obstacle sits at least (minClearancePx + its own collision radius) from the arena center.
        public static void AssertObstaclesClearCenterRadius(IEnumerable<ObstacleConfig> obstacles, float minClearancePx)
        {
            foreach (var o in obstacles)
            {
                float dx = o.X - ConfigCenter, dy = o.Y - ConfigCenter;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float safeDist = minClearancePx + o.Radius;
                Assert.GreaterOrEqual(dist, safeDist - ConfigTol,
                    $"Obstacle '{o.Id}' violates center clearance (dist {dist:F1} < required {safeDist:F1}).");
            }
        }
    }
}
