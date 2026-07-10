namespace CapySwarm.Tests
{
    using UnityEngine;
    using CapySwarm.Types;
    using static ProductionArenaAuthoringTestSupport;

    internal static class PoolPartyArenaAuthoringData
    {
        internal static readonly ProductionArenaAuthoringCase Case = new ProductionArenaAuthoringCase
        {
            Name = "Pool Party",
            ArenaId = ArenaId.PoolParty,
            PrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/PoolParty.prefab",
            ObstacleCount = 17,
            TotalPropCount = 24,
            DecorCount = 7,
            MinObstacleX = 350f,
            MaxObstacleX = 9300f,
            MinObstacleY = 1700f,
            MaxObstacleY = 8000f,
            AnchorName = "PalmTall1",
            AnchorLocalPosition = new Vector2(-44f, 38f),
            UnrotatedName = "TikiBar1",
            DisplayName = "Pool Party Panic",
            EnemyTypes = new[] { EnemyType.Hedgehog, EnemyType.Koala, EnemyType.Beaver, EnemyType.Otter },
            YAboveName = "PalmTall1",
            YBelowName = "PalmTall2",
            BackgroundColor = new Color(0.208f, 0.714f, 1.0f, 1f),
            Radii = new[] {
                Radius("TikiBar1", 90f),
                Radius("Lounger1", 50f),
                Radius("Umbrella1", 70f),
                Radius("FlamingoFloat", 40f),
                Radius("BeachBallBlue", 25f),
                Radius("PoolLadder", 40f),
                Radius("DivingBoard", 60f),
                Radius("Cooler", 30f),
            },
            ConfigPixels = new[] {
                ConfigPixels("TikiBar1", 1500f, 7260f, 90f),
                ConfigPixels("FlamingoFloat", 3420f, 4380f, 40f),
                ConfigPixels("Cooler", 1116f, 2460f, 30f),
            },
            Rotations = new[] {
                Rotation("FlamingoFloat", -12f),
                Rotation("DuckFloat", 10f),
                Rotation("BeachBallRed", -22f),
            },
            Boxes = new[] {
                Box("Lounger1", 100f, 60f),
                Box("LoungerAlt1", 100f, 60f),
                Box("PoolLadder", 40f, 80f),
                Box("DivingBoard", 120f, 50f),
                Box("Cooler", 60f, 50f),
            },
            Circles = new[] {
                Circle("TikiBar1", 90f),
                Circle("Umbrella1", 70f),
                Circle("FlamingoFloat", 40f),
                Circle("DuckFloat", 40f),
                Circle("BeachBallBlue", 25f),
                Circle("BeachBallRed", 25f),
                Circle("BeachBallYellow", 25f),
            },
            ShadowAlpha = new[] {
                ShadowAlpha("TikiBar1", 0.22f),
                ShadowAlpha("BeachBallBlue", 0.2f),
                ShadowAlpha("PalmTall1", 0.2f),
                ShadowAlpha("SideTable1", 0.2f),
            },
            ShadowTransforms = new[] {
                ShadowTransform("TikiBar1", 1.6f, 0.5f, 10f, 35f),
                ShadowTransform("Lounger1", 1.2f, 0.45f, 10f, 28f),
                ShadowTransform("LoungerAlt1", 1.2f, 0.45f, 10f, 28f),
                ShadowTransform("Umbrella1", 1.3f, 0.5f, 10f, 32f),
                ShadowTransform("FlamingoFloat", 0.9f, 0.4f, 8f, 22f),
                ShadowTransform("DuckFloat", 0.9f, 0.4f, 8f, 22f),
                ShadowTransform("BeachBallYellow", 0.6f, 0.35f, 6f, 18f),
                ShadowTransform("BeachBallRed", 0.6f, 0.35f, 6f, 18f),
                ShadowTransform("BeachBallBlue", 0.6f, 0.35f, 6f, 18f),
                ShadowTransform("PoolLadder", 0.8f, 0.4f, 8f, 25f),
                ShadowTransform("DivingBoard", 1.5f, 0.45f, 12f, 30f),
                ShadowTransform("Cooler", 0.9f, 0.4f, 8f, 22f),
                ShadowTransform("PalmPotted1", 0.8f, 0.4f, 8f, 25f),
                ShadowTransform("PalmTall1", 0.9f, 0.4f, 8f, 30f),
                ShadowTransform("SideTable1", 0.7f, 0.35f, 6f, 20f),
            },
            Sprites = new[] {
                Sprite("TikiBar1", "pool_party_02", 0.6f),
                Sprite("Lounger1", "pool_party_03", 0.55f),
                Sprite("LoungerAlt1", "pool_party_04", 0.55f),
                Sprite("Umbrella1", "pool_party_14", 0.6f),
                Sprite("FlamingoFloat", "pool_party_10", 0.5f),
                Sprite("DuckFloat", "pool_party_11", 0.5f),
                Sprite("BeachBallBlue", "pool_party_09", 0.5f),
                Sprite("BeachBallRed", "pool_party_08", 0.5f),
                Sprite("BeachBallYellow", "pool_party_07", 0.5f),
                Sprite("PoolLadder", "pool_party_12", 0.55f),
                Sprite("DivingBoard", "pool_party_13", 0.6f),
                Sprite("Cooler", "pool_party_16", 0.55f),
                Sprite("PalmTall1", "pool_party_01", 0.6f),
                Sprite("PalmPotted1", "pool_party_00", 0.55f),
                Sprite("SideTable1", "pool_party_06", 0.5f),
            },
            DecorWithoutCollider = new[] {
                "PalmTall1",
                "PalmPotted1",
                "SideTable1",
            },
            Sorting = new[] {
                new SortingExpectation { PropName = "TikiBar1", ChildName = "Shadow", SortingOrder = -2 },
            },
        };
    }
}
