namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Types;
    using CapySwarm.Rendering;
    using static ProductionArenaAuthoringTestSupport;

    internal static class OhioArenaAuthoringData
    {
        internal static readonly ProductionArenaAuthoringCase Case = new ProductionArenaAuthoringCase
        {
            Name = "Ohio",
            ArenaId = ArenaId.Ohio,
            PrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Ohio.prefab",
            ObstacleCount = 36,
            TotalPropCount = 56,
            DecorCount = 20,
            MinObstacleX = 600f,
            MaxObstacleX = 9100f,
            MinObstacleY = 1600f,
            MaxObstacleY = 8700f,
            AnchorName = "Tree7",
            AnchorLocalPosition = new Vector2(18f, -43f),
            UnrotatedName = "Barrier1",
            DisplayName = "Ohio Streets",
            EnemyTypes = new[] { EnemyType.Hedgehog, EnemyType.Koala, EnemyType.Beaver },
            DirectRotations = new[] {
                new RotationExpectation { Name = "Car_Top3", Degrees = 72f },
            },
            YAboveName = "Tree2",
            YBelowName = "Tree6",
            Radii = new[] {
                Radius("Car_Top1", 50f),
                Radius("Car_Top3", 42.5f),
                Radius("Barrier1", 40f),
                Radius("Cone1", 15f),
                Radius("Dumpster1", 20f),
            },
            ConfigPixels = new[] {
                ConfigPixels("Car_Top1", 1596f, 1884f, 50f),
                ConfigPixels("Barrier1", 1020f, 2556f, 40f),
                ConfigPixels("Dumpster1", 636f, 6300f, 20f),
            },
            Boxes = new[] {
                Box("Car_Top1", 60f, 100f),
                Box("Car_Top3", 50f, 85f),
                Box("Barrier1", 80f, 20f),
                Box("Dumpster1", 40f, 40f),
            },
            ShadowAlpha = new[] {
                ShadowAlpha("Car_Top1", 0.3f),
                ShadowAlpha("Barrier1", 0.3f),
                ShadowAlpha("Cone1", 0.3f),
                ShadowAlpha("Dumpster1", 0.3f),
                ShadowAlpha("Tree1", 0.25f),
                ShadowAlpha("Bush1", 0.2f),
                ShadowAlpha("Light1", 0.25f),
            },
            ShadowTransforms = new[] {
                ShadowTransform("Car_Top1", 1.2f, 0.4f, 8f, 20f),
                ShadowTransform("Car_Top3", 1.0f, 0.35f, 6f, 16f),
                ShadowTransform("Barrier1", 0.8f, 0.3f, 4f, 8f),
                ShadowTransform("Cone1", 0.5f, 0.25f, 3f, 10f),
                ShadowTransform("Dumpster1", 0.8f, 0.35f, 5f, 12f),
                ShadowTransform("Tree1", 0.9f, 0.4f, 6f, 30f),
                ShadowTransform("Bush1", 0.7f, 0.3f, 4f, 15f),
                ShadowTransform("Light1", 0.3f, 0.15f, 3f, 25f),
            },
            Sprites = new[] {
                Sprite("Car_Top1", "car_red_1", 0.8f),
                Sprite("Car_Top2", "car_blue_1", 0.8f),
                Sprite("Car_Top4", "car_yellow_1", 0.8f),
                Sprite("Car_Mid1", "car_green_1", 0.8f),
                Sprite("Car_Mid2", "car_black_1", 0.8f),
                Sprite("Car_Top3", "car_red_small_1", 0.8f),
                Sprite("Car_Mid4", "car_blue_small_1", 0.8f),
                Sprite("Car_Center1", "car_yellow_small_1", 0.8f),
                Sprite("Car_Center2", "car_green_small_1", 0.8f),
                Sprite("Car_Low1", "car_black_small_1", 0.8f),
                Sprite("Barrier1", "barrier_red", 0.7f),
                Sprite("Cone1", "cone_straight", 0.6f),
                Sprite("Dumpster1", "dumpster", 0.6f),
                Sprite("Tree1", "tree_large", 0.6f),
                Sprite("Bush1", "bush", 0.5f),
            },
            DecorWithoutCollider = new[] {
                "Tree1",
                "Bush1",
                "Light1",
            },
            Sorting = new[] {
                new SortingExpectation { PropName = "Barrier1", ChildName = "Shadow", SortingOrder = -2 },
            },
        };
    }

    [TestFixture]
    public sealed class OhioArenaAuthoringTests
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
            _instance = ProductionArenaAuthoringTestSupport.Instantiate(OhioArenaAuthoringData.Case);
            return _instance;
        }

        [Test]
        public void Cone_UsesCircleCollider_NotBox()
        {
            var instance = Instantiate(); var cone = instance.transform.Find("Props").Find("Cone1");
            var circle = cone.GetComponent<CircleCollider2D>(); Assert.IsNotNull(circle); Assert.IsNull(cone.GetComponent<BoxCollider2D>()); Assert.AreEqual(15f / ViewScale.PixelsPerUnit, circle.radius, 1e-3f);
        }
        [Test]
        public void BarrierCollider_DoesNotBlockOutsideAuthoredShortEdge()
        {
            var instance = Instantiate(); var barrier = instance.transform.Find("Props").Find("Barrier1");
            var box = barrier.GetComponent<BoxCollider2D>(); Vector2 point = (Vector2)barrier.position + new Vector2(0f, 25f / ViewScale.PixelsPerUnit); Assert.IsFalse(box.OverlapPoint(point));
        }
    }
}
