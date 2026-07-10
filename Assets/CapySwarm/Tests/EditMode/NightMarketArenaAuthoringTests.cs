namespace CapySwarm.Tests
{
    using UnityEngine;
    using CapySwarm.Types;
    using static ProductionArenaAuthoringTestSupport;

    internal static class NightMarketArenaAuthoringData
    {
        internal static readonly ProductionArenaAuthoringCase Case = new ProductionArenaAuthoringCase
        {
            Name = "Night Market",
            ArenaId = ArenaId.NightMarket,
            PrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/NightMarket.prefab",
            ObstacleCount = 13,
            TotalPropCount = 24,
            DecorCount = 11,
            MinObstacleX = 450f,
            MaxObstacleX = 9100f,
            MinObstacleY = 1000f,
            MaxObstacleY = 8800f,
            AnchorName = "Banner1",
            AnchorLocalPosition = new Vector2(-13f, 39f),
            UnrotatedName = "Gate1",
            DisplayName = "Night Market Dash",
            EnemyTypes = new[] { EnemyType.Hedgehog, EnemyType.Koala, EnemyType.Beaver, EnemyType.Otter, EnemyType.Bear, EnemyType.RedPanda },
            DirectRotations = new[] {
                new RotationExpectation { Name = "FoodCart1", Degrees = 5f },
            },
            YAboveName = "Lantern2",
            YBelowName = "RamenBowl2",
            BackgroundColor = new Color(0.102f, 0.102f, 0.18f, 1f),
            Radii = new[] {
                Radius("Gate1", 70f),
                Radius("FoodStall1", 60f),
                Radius("FoodCart1", 50f),
                Radius("TakoyakiGrill1", 50f),
                Radius("DumplingSteamer1", 50f),
                Radius("Barrel1", 45f),
                Radius("CrateStack1", 40f),
            },
            ConfigPixels = new[] {
                ConfigPixels("Gate1", 4860f, 1020f, 70f),
                ConfigPixels("Barrel1", 8508f, 5724f, 45f),
                ConfigPixels("FoodCart1", 4860f, 8700f, 50f),
            },
            Boxes = new[] {
                Box("Gate1", 140f, 100f),
                Box("FoodStall1", 120f, 80f),
                Box("FoodStallAlt1", 120f, 80f),
                Box("CrateStack1", 80f, 80f),
                Box("FoodCart1", 100f, 70f),
            },
            Circles = new[] {
                Circle("Barrel1", 45f),
                Circle("TakoyakiGrill1", 50f),
                Circle("DumplingSteamer1", 50f),
            },
            ShadowAlpha = new[] {
                ShadowAlpha("Gate1", 0.22f),
                ShadowAlpha("Barrel1", 0.2f),
                ShadowAlpha("StreetLamp1", 0.18f),
                ShadowAlpha("Lantern1", 0.16f),
                ShadowAlpha("RamenBowl1", 0.15f),
                ShadowAlpha("Banner1", 0.12f),
            },
            ShadowTransforms = new[] {
                ShadowTransform("Gate1", 2.0f, 0.5f, 10f, 45f),
                ShadowTransform("FoodStall1", 1.6f, 0.45f, 10f, 35f),
                ShadowTransform("FoodStallAlt1", 1.6f, 0.45f, 10f, 35f),
                ShadowTransform("FoodStallAlt2_1", 1.6f, 0.45f, 10f, 35f),
                ShadowTransform("Barrel1", 1.0f, 0.4f, 8f, 28f),
                ShadowTransform("CrateStack1", 1.1f, 0.45f, 8f, 30f),
                ShadowTransform("TakoyakiGrill1", 1.1f, 0.4f, 8f, 28f),
                ShadowTransform("DumplingSteamer1", 1.1f, 0.4f, 8f, 28f),
                ShadowTransform("FoodCart1", 1.4f, 0.45f, 10f, 32f),
                ShadowTransform("StreetLamp1", 0.8f, 0.35f, 6f, 22f),
                ShadowTransform("Lantern1", 0.6f, 0.3f, 5f, 18f),
                ShadowTransform("LanternAlt1", 0.6f, 0.3f, 5f, 18f),
                ShadowTransform("RamenBowl1", 0.7f, 0.3f, 5f, 15f),
                ShadowTransform("Banner1", 1.0f, 0.25f, 5f, 12f),
            },
            Sprites = new[] {
                Sprite("Gate1", "night_market_02", 0.6f),
                Sprite("FoodStall1", "night_market_03", 0.6f),
                Sprite("FoodStallAlt1", "night_market_04", 0.6f),
                Sprite("Barrel1", "night_market_06", 0.6f),
                Sprite("Lantern1", "night_market_00", 0.55f),
                Sprite("LanternAlt1", "night_market_12", 0.55f),
                Sprite("Banner1", "night_market_12", 0.55f),
                Sprite("RamenBowl1", "night_market_08", 0.5f),
            },
            Glows = new[] {
                Glow("StreetLamp1", new Color(1.0f, 0.533f, 0.2f, 0.6f)),
                Glow("Lantern1", new Color(1.0f, 0.533f, 0.2f, 0.6f)),
                Glow("LanternAlt1", new Color(1.0f, 0.2f, 0.2f, 0.5f)),
            },
            DecorWithoutCollider = new[] {
                "StreetLamp1",
                "Lantern1",
                "LanternAlt1",
                "RamenBowl1",
                "Banner1",
            },
            Sorting = new[] {
                new SortingExpectation { PropName = "StreetLamp1", ChildName = "Shadow", SortingOrder = -2 },
                new SortingExpectation { PropName = "StreetLamp1", ChildName = "Glow", SortingOrder = -1 },
                new SortingExpectation { PropName = "StreetLamp1", ChildName = "Sprite", SortingOrder = 0 },
            },
            NonGlowProps = new[] { "RamenBowl1", "Banner1" },
        };
    }
}
