namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Types;
    using static ProductionArenaAuthoringTestSupport;

    internal static class BackroomsArenaAuthoringData
    {
        internal static readonly LocalExpectation[] AllLocalPositions = new[]
        {
            Local("Desk1", -36f, 29f),
            Local("Desk2", -28f, 23f),
            Local("Desk3", -5f, -17f),
            Local("SmallDesk1", 7f, -17f),
            Local("Chair1", -35f, 20f),
            Local("Chair2", -24f, 31f),
            Local("ChairAlt1", 14f, -22f),
            Local("FilingCabinet1", -43f, 30f),
            Local("CRTMonitor1", -32f, 27f),
            Local("PaperStack1", -23f, 21f),
            Local("PaperStack2", 9f, -16f),
            Local("DeskLamp1", -39f, 24f),
            Local("BoxPile1", 33f, -29f),
            Local("BuffetTable1", 23f, 25f),
            Local("VendingMachine1", 34f, 30f),
            Local("VendingMachineAlt1", 41f, 24f),
            Local("WaterCooler1", 24f, 34f),
            Local("WiltedPlant1", 15f, 23f),
            Local("WiltedPlantTall1", 42f, -25f),
            Local("FluorLight1", -33f, 39f),
            Local("FluorLight2", -5f, 40f),
            Local("FluorLight3", 28f, 40f),
            Local("FluorLight4", 3f, -8f),
            Local("Door1", 45f, 34f),
            Local("Door2", -45f, 8f),
            Local("Poster1", -21f, 37f),
            Local("CorkBoard1", 44f, 18f),
            Local("Clock1", 10f, 39f),
            Local("LightSwitch1", -46f, 5f),
            Local("CableTangle1", -16f, -31f),
            Local("CableTangle2", 26f, -16f),
            Local("StickyNote1", -5f, 8f),
            Local("StickyNote2", -20f, 12f),
            Local("CheckeredTile1", 4f, -41f),
            Local("CheckeredTile2", -43f, 38f),
            Local("CeilingPipe1", 12f, 42f),
        };

        internal static readonly ProductionArenaAuthoringCase Case = new ProductionArenaAuthoringCase
        {
            Name = "Backrooms",
            ArenaId = ArenaId.Backrooms,
            PrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Backrooms.prefab",
            ObstacleCount = 19,
            TotalPropCount = 36,
            DecorCount = 17,
            MinObstacleX = 600f,
            MaxObstacleX = 8900f,
            MinObstacleY = 1500f,
            MaxObstacleY = 7800f,
            AnchorName = "CheckeredTile2",
            AnchorLocalPosition = new Vector2(-43f, 38f),
            UnrotatedName = "Desk1",
            DisplayName = "Backrooms Buffet",
            EnemyTypes = new[] { EnemyType.Hedgehog, EnemyType.Koala, EnemyType.Beaver, EnemyType.Otter, EnemyType.Bear },
            YAboveName = "CeilingPipe1",
            YBelowName = "CheckeredTile1",
            BackgroundColor = new Color(0.886f, 0.831f, 0.42f, 1f),
            Radii = new[] {
                Radius("Desk1", 50f),
                Radius("SmallDesk1", 40f),
                Radius("Chair1", 50f),
                Radius("ChairAlt1", 50f),
                Radius("FilingCabinet1", 50f),
                Radius("CRTMonitor1", 45f),
                Radius("PaperStack1", 25f),
                Radius("DeskLamp1", 35f),
                Radius("BoxPile1", 55f),
                Radius("BuffetTable1", 70f),
                Radius("VendingMachine1", 70f),
                Radius("VendingMachineAlt1", 65f),
                Radius("WaterCooler1", 45f),
                Radius("WiltedPlant1", 60f),
                Radius("WiltedPlantTall1", 40f),
            },
            ConfigPixels = new[] {
                ConfigPixels("Desk1", 1404f, 2076f, 50f),
                ConfigPixels("FilingCabinet1", 732f, 1980f, 50f),
                ConfigPixels("BoxPile1", 8028f, 7644f, 55f),
            },
            ConfigLocal = new[] {
                ConfigLocal("Desk2", -28f, 23f, 50f),
                ConfigLocal("Desk3", -5f, -17f, 50f),
                ConfigLocal("Chair2", -24f, 31f, 50f),
                ConfigLocal("PaperStack2", 9f, -16f, 25f),
            },
            Local = new[] {
                Local("FluorLight2", -5f, 40f),
                Local("FluorLight4", 3f, -8f),
                Local("Door2", -45f, 8f),
                Local("CableTangle2", 26f, -16f),
                Local("StickyNote2", -20f, 12f),
                Local("CheckeredTile2", -43f, 38f),
            },
            Rotations = new[] {
                Rotation("Desk3", -3f),
                Rotation("SmallDesk1", -6f),
                Rotation("Chair1", 9f),
                Rotation("Chair2", -11f),
                Rotation("ChairAlt1", 17f),
                Rotation("PaperStack2", -23f),
                Rotation("BoxPile1", -9f),
                Rotation("CableTangle2", -29f),
                Rotation("StickyNote2", 11f),
            },
            Boxes = new[] {
                Box("Desk1", 100f, 70f),
                Box("SmallDesk1", 80f, 50f),
                Box("FilingCabinet1", 60f, 100f),
                Box("CRTMonitor1", 90f, 80f),
                Box("PaperStack1", 50f, 40f),
                Box("BuffetTable1", 140f, 60f),
                Box("VendingMachine1", 90f, 140f),
                Box("VendingMachineAlt1", 70f, 130f),
            },
            Circles = new[] {
                Circle("Chair1", 50f),
                Circle("ChairAlt1", 50f),
                Circle("DeskLamp1", 35f),
                Circle("BoxPile1", 55f),
                Circle("WaterCooler1", 45f),
                Circle("WiltedPlant1", 60f),
                Circle("WiltedPlantTall1", 40f),
            },
            ShadowAlpha = new[] {
                ShadowAlpha("Desk1", 0.22f),
                ShadowAlpha("SmallDesk1", 0.2f),
                ShadowAlpha("Chair1", 0.2f),
                ShadowAlpha("ChairAlt1", 0.2f),
                ShadowAlpha("FilingCabinet1", 0.24f),
                ShadowAlpha("CRTMonitor1", 0.22f),
                ShadowAlpha("PaperStack1", 0.18f),
                ShadowAlpha("DeskLamp1", 0.2f),
                ShadowAlpha("BoxPile1", 0.22f),
                ShadowAlpha("BuffetTable1", 0.22f),
                ShadowAlpha("VendingMachine1", 0.24f),
                ShadowAlpha("VendingMachineAlt1", 0.22f),
                ShadowAlpha("WaterCooler1", 0.22f),
                ShadowAlpha("WiltedPlant1", 0.2f),
                ShadowAlpha("WiltedPlantTall1", 0.2f),
                ShadowAlpha("FluorLight1", 0.18f),
                ShadowAlpha("FluorLight3", 0.18f),
                ShadowAlpha("Door1", 0.22f),
                ShadowAlpha("Poster1", 0.2f),
                ShadowAlpha("CorkBoard1", 0.18f),
                ShadowAlpha("Clock1", 0.2f),
                ShadowAlpha("LightSwitch1", 0.18f),
                ShadowAlpha("CableTangle1", 0.18f),
                ShadowAlpha("StickyNote1", 0.18f),
                ShadowAlpha("CheckeredTile1", 0.18f),
                ShadowAlpha("CeilingPipe1", 0.18f),
            },
            ShadowTransforms = new[] {
                ShadowTransform("Desk1", 1.2f, 0.4f, 9f, 22f),
                ShadowTransform("SmallDesk1", 1.0f, 0.35f, 7f, 20f),
                ShadowTransform("Chair1", 1.0f, 0.4f, 8f, 28f),
                ShadowTransform("ChairAlt1", 1.0f, 0.4f, 8f, 28f),
                ShadowTransform("FilingCabinet1", 1.0f, 0.45f, 8f, 35f),
                ShadowTransform("CRTMonitor1", 1.3f, 0.45f, 9f, 30f),
                ShadowTransform("PaperStack1", 0.8f, 0.35f, 7f, 20f),
                ShadowTransform("DeskLamp1", 0.7f, 0.35f, 7f, 25f),
                ShadowTransform("BoxPile1", 1.0f, 0.4f, 8f, 22f),
                ShadowTransform("BuffetTable1", 1.6f, 0.4f, 10f, 25f),
                ShadowTransform("VendingMachine1", 1.4f, 0.5f, 10f, 40f),
                ShadowTransform("VendingMachineAlt1", 1.2f, 0.45f, 8f, 38f),
                ShadowTransform("WaterCooler1", 0.9f, 0.4f, 7f, 32f),
                ShadowTransform("WiltedPlant1", 1.1f, 0.4f, 8f, 25f),
                ShadowTransform("WiltedPlantTall1", 0.8f, 0.35f, 7f, 35f),
                ShadowTransform("FluorLight1", 1.8f, 0.35f, 7f, 20f),
                ShadowTransform("FluorLight3", 1.6f, 0.35f, 7f, 20f),
                ShadowTransform("Door1", 0.9f, 0.45f, 8f, 40f),
                ShadowTransform("Poster1", 0.8f, 0.4f, 7f, 35f),
                ShadowTransform("CorkBoard1", 0.9f, 0.35f, 6f, 20f),
                ShadowTransform("Clock1", 0.7f, 0.35f, 6f, 20f),
                ShadowTransform("LightSwitch1", 0.5f, 0.2f, 4f, 15f),
                ShadowTransform("CableTangle1", 0.7f, 0.35f, 6f, 20f),
                ShadowTransform("StickyNote1", 0.5f, 0.2f, 4f, 12f),
                ShadowTransform("CheckeredTile1", 0.9f, 0.35f, 6f, 20f),
                ShadowTransform("CeilingPipe1", 0.7f, 0.35f, 6f, 22f),
            },
            Sprites = new[] {
                Sprite("Desk1", "backrooms_12", 0.65f),
                Sprite("SmallDesk1", "backrooms_01", 0.65f),
                Sprite("Chair1", "backrooms_28", 0.6f),
                Sprite("ChairAlt1", "backrooms_37", 0.65f),
                Sprite("FilingCabinet1", "backrooms_49", 0.55f),
                Sprite("CRTMonitor1", "backrooms_50", 0.55f),
                Sprite("PaperStack1", "backrooms_52", 0.6f),
                Sprite("DeskLamp1", "backrooms_25", 0.6f),
                Sprite("BoxPile1", "backrooms_15", 0.65f),
                Sprite("BuffetTable1", "backrooms_04", 0.65f),
                Sprite("VendingMachine1", "backrooms_07", 0.6f),
                Sprite("VendingMachineAlt1", "backrooms_08", 0.6f),
                Sprite("WaterCooler1", "backrooms_10", 0.55f),
                Sprite("WiltedPlant1", "backrooms_11", 0.6f),
                Sprite("WiltedPlantTall1", "backrooms_53", 0.55f),
                Sprite("FluorLight1", "backrooms_30", 0.6f),
                Sprite("FluorLight3", "backrooms_43", 0.6f),
                Sprite("Door1", "backrooms_46", 0.55f),
                Sprite("Poster1", "backrooms_41", 0.55f),
                Sprite("CorkBoard1", "backrooms_35", 0.65f),
                Sprite("Clock1", "backrooms_54", 0.6f),
                Sprite("LightSwitch1", "backrooms_31", 0.55f),
                Sprite("CableTangle1", "backrooms_34", 0.6f),
                Sprite("StickyNote1", "backrooms_39", 0.5f),
                Sprite("CheckeredTile1", "backrooms_36", 0.65f),
                Sprite("CeilingPipe1", "backrooms_19", 0.6f),
            },
            DecorWithoutCollider = new[] {
                "FluorLight1",
                "FluorLight3",
                "Door1",
                "Poster1",
                "CorkBoard1",
                "Clock1",
                "LightSwitch1",
                "CableTangle1",
                "StickyNote1",
                "CheckeredTile1",
                "CeilingPipe1",
            },
            Sorting = new[] {
                new SortingExpectation { PropName = "Desk1", ChildName = "Shadow", SortingOrder = -2 },
            },
        };
    }

    [TestFixture]
    public sealed class BackroomsArenaAuthoringTests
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
            _instance = ProductionArenaAuthoringTestSupport.Instantiate(BackroomsArenaAuthoringData.Case);
            return _instance;
        }

        [Test]
        public void AllPropInstances_HaveExpectedLocalPositions()
        {
            var instance = Instantiate();
            var props = instance.transform.Find("Props");
            Assert.IsNotNull(props);
            foreach (var expected in BackroomsArenaAuthoringData.AllLocalPositions) ArenaWorldPositionTestSupport.AssertLocal(props, expected.Name, expected.X, expected.Y);
        }
    }
}
