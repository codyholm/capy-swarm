namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class SpawnHelperTests
    {
        private ArenaConfig CreateSimpleArena(float width, float height)
        {
            return new ArenaConfig
            {
                Id = ArenaId.Mall,
                DisplayName = "Test Arena",
                Width = width,
                Height = height,
                ObstacleConfigs = new List<ObstacleConfig>(),
                FoodSpawnRatePerSecond = 4f,
                MaxFoodCount = 40
            };
        }

        private ArenaConfig CreateArenaWithObstacles(float width, float height, List<ObstacleConfig> obstacles)
        {
            return new ArenaConfig
            {
                Id = ArenaId.Mall,
                DisplayName = "Test Arena",
                Width = width,
                Height = height,
                ObstacleConfigs = obstacles,
                FoodSpawnRatePerSecond = 4f,
                MaxFoodCount = 40
            };
        }

        [TestCase]
        public void TryGetValidPoint_EmptyArena_ReturnsValidPoint()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);
            var obstacles = new List<Rect>();
            var avoidPoints = new List<Vector2>();

            // Act
            var result = SpawnHelper.TryGetValidPoint(arena, obstacles, avoidPoints);

            // Assert
            AssertThat(result).IsNotNull();
            AssertThat(result.Value.x > 50f).IsTrue(); // Margin check
            AssertThat(result.Value.x < 950f).IsTrue();
            AssertThat(result.Value.y > 50f).IsTrue(); // Margin check
            AssertThat(result.Value.y < 950f).IsTrue();
        }

        [TestCase]
        public void TryGetValidPoint_WithAvoidPoints_RespectsDistance()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);
            var obstacles = new List<Rect>();
            var avoidPoints = new List<Vector2> { new Vector2(500f, 500f) };
            float avoidRadius = 100f;
            float margin = 50f;

            // Act
            var result = SpawnHelper.TryGetValidPoint(
                arena,
                obstacles,
                avoidPoints,
                avoidRadius,
                margin,
                maxAttempts: 100
            );

            // Assert
            AssertThat(result).IsNotNull();
            float distance = Vector2.Distance(result.Value, new Vector2(500f, 500f));
            AssertThat(distance >= avoidRadius).IsTrue();
        }

        [TestCase]
        public void TryGetValidPoint_WithObstacleInCenter_AvoidsObstacle()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);
            var obstacles = new List<Rect>
            {
                new Rect(450f, 450f, 100f, 100f) // Center obstacle
            };
            var avoidPoints = new List<Vector2>();

            // Act
            var result = SpawnHelper.TryGetValidPoint(
                arena,
                obstacles,
                avoidPoints,
                avoidRadius: 50f,
                margin: 50f,
                maxAttempts: 100
            );

            // Assert
            AssertThat(result).IsNotNull();
            // Result should NOT be inside the obstacle
            foreach (var obstacle in obstacles)
            {
                AssertThat(obstacle.Contains(result.Value)).IsFalse();
            }
        }

        [TestCase]
        public void TryGetValidPoint_SmallArenaWithLargeObstacle_ReturnsNull()
        {
            // Arrange
            var arena = CreateSimpleArena(200f, 200f);
            // Obstacle covers the entire playable area (excluding margins)
            var obstacles = new List<Rect>
            {
                // With margin=50, the spawnable rect is x=[50..150], y=[50..150].
                new Rect(50f, 50f, 100f, 100f)
            };
            var avoidPoints = new List<Vector2>();

            // Act
            var result = SpawnHelper.TryGetValidPoint(
                arena,
                obstacles,
                avoidPoints,
                avoidRadius: 50f,
                margin: 50f,
                maxAttempts: 30
            );

            // Assert - Should return null because no valid point exists
            AssertThat(result).IsNull();
        }

        [TestCase]
        public void TryGetValidPoint_MultipleAvoidPoints_AvoidsAll()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);
            var obstacles = new List<Rect>();
            var avoidPoints = new List<Vector2>
            {
                new Vector2(300f, 500f),
                new Vector2(500f, 500f),
                new Vector2(700f, 500f)
            };
            float avoidRadius = 80f;

            // Act
            var result = SpawnHelper.TryGetValidPoint(
                arena,
                obstacles,
                avoidPoints,
                avoidRadius,
                margin: 50f,
                maxAttempts: 100
            );

            // Assert
            AssertThat(result).IsNotNull();
            foreach (var avoidPoint in avoidPoints)
            {
                float distance = Vector2.Distance(result.Value, avoidPoint);
                AssertThat(distance >= avoidRadius).IsTrue();
            }
        }

        [TestCase]
        public void TryGetValidPoint_WithCustomMargin_RespectsMargin()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);
            var obstacles = new List<Rect>();
            var avoidPoints = new List<Vector2>();
            float customMargin = 100f;

            // Act
            var result = SpawnHelper.TryGetValidPoint(
                arena,
                obstacles,
                avoidPoints,
                avoidRadius: 50f,
                margin: customMargin,
                maxAttempts: 100
            );

            // Assert
            AssertThat(result).IsNotNull();
            AssertThat(result.Value.x > customMargin).IsTrue();
            AssertThat(result.Value.x < 1000f - customMargin).IsTrue();
            AssertThat(result.Value.y > customMargin).IsTrue();
            AssertThat(result.Value.y < 1000f - customMargin).IsTrue();
        }

        [TestCase]
        public void TryGetValidPoint_MultipleObstacles_AvoidsAll()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);
            var obstacles = new List<Rect>
            {
                new Rect(200f, 200f, 100f, 100f),
                new Rect(700f, 200f, 100f, 100f),
                new Rect(450f, 450f, 100f, 100f),
                new Rect(200f, 700f, 100f, 100f),
                new Rect(700f, 700f, 100f, 100f)
            };
            var avoidPoints = new List<Vector2>();

            // Act
            var result = SpawnHelper.TryGetValidPoint(
                arena,
                obstacles,
                avoidPoints,
                avoidRadius: 50f,
                margin: 50f,
                maxAttempts: 100
            );

            // Assert
            AssertThat(result).IsNotNull();
            foreach (var obstacle in obstacles)
            {
                AssertThat(obstacle.Contains(result.Value)).IsFalse();
            }
        }

        [TestCase]
        public void TryGetValidPoint_ObstacleAndAvoidPoint_AvoidsBoth()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);
            var obstacles = new List<Rect>
            {
                new Rect(200f, 200f, 100f, 100f)
            };
            var avoidPoints = new List<Vector2>
            {
                new Vector2(800f, 800f)
            };
            float avoidRadius = 100f;

            // Act
            var result = SpawnHelper.TryGetValidPoint(
                arena,
                obstacles,
                avoidPoints,
                avoidRadius,
                margin: 50f,
                maxAttempts: 100
            );

            // Assert
            AssertThat(result).IsNotNull();
            // Not in obstacle
            foreach (var obstacle in obstacles)
            {
                AssertThat(obstacle.Contains(result.Value)).IsFalse();
            }
            // Not too close to avoid point
            foreach (var avoidPoint in avoidPoints)
            {
                float distance = Vector2.Distance(result.Value, avoidPoint);
                AssertThat(distance >= avoidRadius).IsTrue();
            }
        }

        [TestCase]
        public void GetRandomPoint_EmptyArena_ReturnsValidPoint()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);
            float margin = 50f;

            // Act
            var result = SpawnHelper.GetRandomPoint(arena, margin);

            // Assert
            AssertThat(result.x > margin).IsTrue();
            AssertThat(result.x < arena.Width - margin).IsTrue();
            AssertThat(result.y > margin).IsTrue();
            AssertThat(result.y < arena.Height - margin).IsTrue();
        }

        [TestCase]
        public void GetRandomPoint_WithCustomMargin_RespectsMargin()
        {
            // Arrange
            var arena = CreateSimpleArena(800f, 600f);
            float customMargin = 150f;

            // Act
            var result = SpawnHelper.GetRandomPoint(arena, customMargin);

            // Assert
            AssertThat(result.x > customMargin).IsTrue();
            AssertThat(result.x < arena.Width - customMargin).IsTrue();
            AssertThat(result.y > customMargin).IsTrue();
            AssertThat(result.y < arena.Height - customMargin).IsTrue();
        }

        [TestCase]
        public void ClampPointToBounds_RespectsMargin()
        {
            var bounds = new Rect(0, 0, 1000f, 800f);

            var result = SpawnHelper.ClampPointToBounds(bounds, new Vector2(-10f, 900f), margin: 80f);

            AssertFloat(result.x).IsEqual(80f);
            AssertFloat(result.y).IsEqual(720f);
        }

        [TestCase]
        public void ClampPointToBounds_SmallBounds_UsesCenterForCollapsedAxes()
        {
            var bounds = new Rect(0, 0, 100f, 70f);

            var result = SpawnHelper.ClampPointToBounds(bounds, new Vector2(500f, 500f), margin: 80f);

            AssertFloat(result.x).IsEqual(50f);
            AssertFloat(result.y).IsEqual(35f);
        }

        [TestCase]
        public void GetObstacleRects_NoObstacles_ReturnsEmptyList()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);
            float padding = 10f;

            // Act
            var result = SpawnHelper.GetObstacleRects(arena, padding);

            // Assert
            AssertThat(result.Count).IsEqual(0);
        }

        [TestCase]
        public void GetObstacleRects_SingleObstacle_ReturnsCorrectRect()
        {
            // Arrange
            var obstacles = new List<ObstacleConfig>
            {
                new ObstacleConfig
                {
                    Id = "test1",
                    Type = ObstacleType.Plant,
                    X = 100f,
                    Y = 200f,
                    Radius = 50f
                }
            };
            var arena = CreateArenaWithObstacles(1000f, 1000f, obstacles);
            float padding = 10f;

            // Act
            var result = SpawnHelper.GetObstacleRects(arena, padding);

            // Assert
            AssertThat(result.Count).IsEqual(1);
            var rect = result[0];
            // Rect should be: X - Radius - padding, Y - Radius - padding, (Radius + padding) * 2
            AssertThat(rect.position.x).IsEqual(100f - 50f - 10f); // X - Radius - padding
            AssertThat(rect.position.y).IsEqual(200f - 50f - 10f); // Y - Radius - padding
            AssertThat(rect.size.x).IsEqual((50f + 10f) * 2f); // (Radius + padding) * 2
            AssertThat(rect.size.y).IsEqual((50f + 10f) * 2f);
        }

        [TestCase]
        public void GetObstacleRects_MultipleObstacles_ReturnsAllRects()
        {
            // Arrange
            var obstacles = new List<ObstacleConfig>
            {
                new ObstacleConfig { Id = "obs1", Type = ObstacleType.Plant, X = 100f, Y = 100f, Radius = 50f },
                new ObstacleConfig { Id = "obs2", Type = ObstacleType.Bench, X = 300f, Y = 300f, Radius = 70f },
                new ObstacleConfig { Id = "obs3", Type = ObstacleType.Fountain, X = 500f, Y = 500f, Radius = 90f }
            };
            var arena = CreateArenaWithObstacles(1000f, 1000f, obstacles);
            float padding = 10f;

            // Act
            var result = SpawnHelper.GetObstacleRects(arena, padding);

            // Assert
            AssertThat(result.Count).IsEqual(3);
            // Verify first obstacle rect
            AssertThat(result[0].position.x).IsEqual(100f - 50f - 10f);
            AssertThat(result[0].position.y).IsEqual(100f - 50f - 10f);
            AssertThat(result[0].size.x).IsEqual((50f + 10f) * 2f);
            AssertThat(result[0].size.y).IsEqual((50f + 10f) * 2f);
            // Verify second obstacle rect
            AssertThat(result[1].position.x).IsEqual(300f - 70f - 10f);
            AssertThat(result[1].position.y).IsEqual(300f - 70f - 10f);
            AssertThat(result[1].size.x).IsEqual((70f + 10f) * 2f);
            AssertThat(result[1].size.y).IsEqual((70f + 10f) * 2f);
            // Verify third obstacle rect
            AssertThat(result[2].position.x).IsEqual(500f - 90f - 10f);
            AssertThat(result[2].position.y).IsEqual(500f - 90f - 10f);
            AssertThat(result[2].size.x).IsEqual((90f + 10f) * 2f);
            AssertThat(result[2].size.y).IsEqual((90f + 10f) * 2f);
        }

        [TestCase]
        public void GetObstacleRects_WithCustomPadding_AdjustsRectSize()
        {
            // Arrange
            var obstacles = new List<ObstacleConfig>
            {
                new ObstacleConfig
                {
                    Id = "test1",
                    Type = ObstacleType.Plant,
                    X = 100f,
                    Y = 100f,
                    Radius = 50f
                }
            };
            var arena = CreateArenaWithObstacles(1000f, 1000f, obstacles);
            float customPadding = 25f;

            // Act
            var result = SpawnHelper.GetObstacleRects(arena, customPadding);

            // Assert
            AssertThat(result.Count).IsEqual(1);
            var rect = result[0];
            AssertThat(rect.position.x).IsEqual(100f - 50f - 25f);
            AssertThat(rect.position.y).IsEqual(100f - 50f - 25f);
            AssertThat(rect.size.x).IsEqual((50f + 25f) * 2f);
            AssertThat(rect.size.y).IsEqual((50f + 25f) * 2f);
        }

        [TestCase]
        public void TryGetValidPoint_NullObstaclesParam_DoesNotThrow()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);
            List<Rect> obstacles = null;
            var avoidPoints = new List<Vector2>();

            // Act - Should not throw and should handle null
            var result = SpawnHelper.TryGetValidPoint(arena, obstacles, avoidPoints);

            // Assert
            AssertThat(result).IsNotNull();
        }

        [TestCase]
        public void TryGetValidPoint_NullAvoidPointsParam_DoesNotThrow()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);
            var obstacles = new List<Rect>();
            List<Vector2> avoidPoints = null;

            // Act - Should not throw and should handle null
            var result = SpawnHelper.TryGetValidPoint(arena, obstacles, avoidPoints);

            // Assert
            AssertThat(result).IsNotNull();
        }

        [TestCase]
        public void GetObstacleRects_NullArenaConfig_ReturnsEmptyList()
        {
            // Arrange
            ArenaConfig arena = null;
            float padding = 10f;

            // Act
            var result = SpawnHelper.GetObstacleRects(arena, padding);

            // Assert
            AssertThat(result.Count).IsEqual(0);
        }

        [TestCase]
        public void GetObstacleRects_NullObstacleConfigs_ReturnsEmptyList()
        {
            // Arrange
            var arena = new ArenaConfig
            {
                Id = ArenaId.Mall,
                DisplayName = "Test Arena",
                Width = 1000f,
                Height = 1000f,
                ObstacleConfigs = null, // Explicitly null
                FoodSpawnRatePerSecond = 4f,
                MaxFoodCount = 40
            };
            float padding = 10f;

            // Act
            var result = SpawnHelper.GetObstacleRects(arena, padding);

            // Assert
            AssertThat(result.Count).IsEqual(0);
        }

        [TestCase]
        public void FindSafeSpawnNearCenter_EmptyArena_ReturnsCenter()
        {
            // Arrange
            var arena = CreateSimpleArena(1000f, 1000f);

            // Act
            var result = SpawnHelper.FindSafeSpawnNearCenter(arena);

            // Assert
            AssertThat(result).IsEqual(new Vector2(500f, 500f));
        }

        [TestCase]
        public void FindSafeSpawnNearCenter_CenterBlocked_UsesDeterministicOffset()
        {
            // Arrange
            var obstacles = new List<ObstacleConfig>
            {
                new ObstacleConfig { Id = "center", Type = ObstacleType.Plant, X = 500f, Y = 500f, Radius = 100f }
            };
            var arena = CreateArenaWithObstacles(1000f, 1000f, obstacles);

            // Act
            var result = SpawnHelper.FindSafeSpawnNearCenter(
                arena,
                clearanceRadius: 40f,
                margin: 30f);

            // Assert
            // baseRadius = 0.08 * 1000 = 80 → at r=120, cardinals are still blocked (120 < 140),
            // but the first diagonal (1,1) is clear (sqrt(120^2 + 120^2) ≈ 169 > 140).
            AssertThat(result).IsEqual(new Vector2(620f, 620f));
        }

        [TestCase]
        public void FindSafeSpawnNearCenter_AllCandidatesBlocked_FallsBackToCenter()
        {
            // Arrange
            var obstacles = new List<ObstacleConfig>
            {
                // Big enough to block even the furthest attempted radius (r=240) with clearanceRadius=40.
                new ObstacleConfig { Id = "center", Type = ObstacleType.Plant, X = 500f, Y = 500f, Radius = 300f }
            };
            var arena = CreateArenaWithObstacles(1000f, 1000f, obstacles);

            // Act
            var result = SpawnHelper.FindSafeSpawnNearCenter(
                arena,
                clearanceRadius: 40f,
                margin: 30f);

            // Assert
            AssertThat(result).IsEqual(new Vector2(500f, 500f));
        }

        [TestCase]
        public void FindSafeSpawnNearCenter_NullArenaConfig_ReturnsZero()
        {
            // Arrange/Act
            var result = SpawnHelper.FindSafeSpawnNearCenter(null);

            // Assert
            AssertThat(result).IsEqual(Vector2.zero);
        }
    }
}
