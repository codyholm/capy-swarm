namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Types;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Rendering;
    using static ProductionArenaAuthoringTestSupport;

    internal static class MallArenaAuthoringData
    {
        internal static readonly ProductionArenaAuthoringCase Case = new ProductionArenaAuthoringCase
        {
            Name = "Mall",
            ArenaId = ArenaId.Mall,
            PrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Mall.prefab",
            ObstacleCount = 51,
            MinObstacleX = 0f,
            MaxObstacleX = 9720f,
            MinObstacleY = 0f,
            MaxObstacleY = 9720f,
            ExtentUsesLoadedBounds = true,
            AnchorName = "PlanterN",
            AnchorLocalPosition = new Vector2(-20f, 34f),
            DisplayName = "Mall Mayhem",
            AssertMergedRoster = false,
            RequiresCircleColliders = true,
            ConfigPixels = new[] {
                ConfigPixels("FountainCenter", 4860f, 3420f, 110f),
                ConfigPixels("BurgerStall1", 1404f, 2556f, 104f),
                ConfigPixels("Trash10", 8316f, 4380f, 42f),
            },
            ShadowTransforms = new[] {
                ShadowTransform("FountainCenter", 1.95f, 0.64f, 12f, 38f),
                ShadowTransform("BurgerStall1", 1.95f, 0.64f, 12f, 40f),
                ShadowTransform("TacoStand1", 1.82f, 0.60f, 12f, 38f),
                ShadowTransform("IceCream1", 1.42f, 0.52f, 10f, 33f),
                ShadowTransform("Kiosk1", 2.15f, 0.70f, 14f, 42f),
                ShadowTransform("BenchN1", 1.15f, 0.46f, 9f, 26f),
                ShadowTransform("PlanterNW", 1.58f, 0.54f, 12f, 34f),
                ShadowTransform("PalmNW", 1.40f, 0.44f, 9f, 29f),
                ShadowTransform("Trash1", 0.82f, 0.36f, 4f, 19f),
                ShadowTransform("MallSign", 0.5f, 0.2f, 4f, 20f),
            },
        };
    }

    [TestFixture]
    public sealed class MallArenaAuthoringTests
    {
        private GameObject _instance;

        [TearDown]
        public void TearDown()
        {
            if (_instance != null)
            {
                Object.DestroyImmediate(_instance);
                _instance = null;
            }
        }

        private GameObject Instantiate()
        {
            _instance = ProductionArenaAuthoringTestSupport.Instantiate(MallArenaAuthoringData.Case);
            return _instance;
        }

        [Test]
        public void Load_AllObstacleRadii_ArePositive()
        {
            var instance = Instantiate();
            var loaded = ArenaLoader.ReadInstance(instance);
            foreach (var obstacle in loaded.Obstacles)
                Assert.Greater(obstacle.Radius, 0f, $"Obstacle '{obstacle.Id}' must have a positive radius.");
        }
        [Test]
        public void Merge_CombinesBaseTuningWithScannedGeometry()
        {
            var loaded = new LoadedArena
            {
                Id = ArenaId.Mall,
                WidthPx = 9720f,
                HeightPx = 9720f,
                Obstacles = new List<ObstacleConfig>
                {
                    new ObstacleConfig { Id = "b1", Type = ObstacleType.Bench, X = 100f, Y = 200f, Radius = 50f },
                },
            };
            var baseConfig = Arenas.BaseArenas[ArenaId.Mall];
            var config = ArenaConfigAssembler.Merge(loaded, baseConfig);
            Assert.AreEqual(9720f, config.Width);
            Assert.AreEqual(9720f, config.Height);
            Assert.AreEqual(1, config.ObstacleConfigs.Count);
            Assert.AreEqual("Mall Mayhem", config.DisplayName);
            Assert.AreEqual(ArenaDifficulty.Easy, config.Difficulty);
            Assert.AreEqual(3f, config.FoodSpawnRatePerSecond);
            Assert.AreEqual(60, config.MaxFoodCount);
            CollectionAssert.AreEqual(new[] { EnemyType.Hedgehog, EnemyType.Koala }, config.EnemyTypes);
            Assert.AreSame(baseConfig.Tuning, config.Tuning);
            Assert.AreSame(baseConfig.PovTemplates, config.PovTemplates);
        }
        [Test]
        public void BaseArenas_PlayerFoodCapsAre60_AndSpriteShowcaseRemains20()
        {
            var playerArenaIds = new[]
            {
                ArenaId.Mall, ArenaId.Ohio, ArenaId.PoolParty, ArenaId.Backrooms,
                ArenaId.NightMarket, ArenaId.VolcanoValley,
            };
            foreach (var arenaId in playerArenaIds)
                Assert.AreEqual(60, Arenas.BaseArenas[arenaId].MaxFoodCount);
            Assert.AreEqual(20, Arenas.BaseArenas[ArenaId.SpriteShowcase].MaxFoodCount);
        }
        [Test]
        public void Merge_IdMismatch_Throws()
        {
            var loaded = new LoadedArena { Id = ArenaId.Ohio, WidthPx = 1f, HeightPx = 1f };
            Assert.Throws<System.InvalidOperationException>(() =>
                ArenaConfigAssembler.Merge(loaded, Arenas.BaseArenas[ArenaId.Mall]));
        }
        [Test]
        public void PhysicsLayers_ObstacleAndHerd_AreDefined()
        {
            Assert.GreaterOrEqual(LayerMask.NameToLayer("Obstacle"), 0);
            Assert.GreaterOrEqual(LayerMask.NameToLayer("Herd"), 0);
        }
        [Test]
        public void PhysicsMatrix_HerdCollidesOnlyWithObstacle()
        {
            int herd = LayerMask.NameToLayer("Herd");
            int obstacle = LayerMask.NameToLayer("Obstacle");
            int defaultLayer = LayerMask.NameToLayer("Default");
            Assert.IsFalse(Physics2D.GetIgnoreLayerCollision(herd, obstacle));
            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(herd, defaultLayer));
            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(herd, herd));
            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(obstacle, defaultLayer));
        }
        [Test]
        public void ViewScale_PxUnitRoundTrip()
        {
            Assert.AreEqual(96f, ViewScale.PixelsPerUnit);
            Assert.AreEqual(1f, ViewScale.PxToUnits(96f), 1e-6f);
            Assert.AreEqual(9720f, ViewScale.UnitsToPx(101.25f), 1e-3f);
        }
    }
}
