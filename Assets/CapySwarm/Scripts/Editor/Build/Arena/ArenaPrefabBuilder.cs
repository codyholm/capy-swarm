using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class ArenaPrefabBuilder
    {
        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 8f;

        private const float MinSpawnClearancePx = 0f;

        // --- asset paths ------------------------------------------------------------------------
        private const string RpgDir = "Assets/CapySwarm/Content/Art/Arenas/Mall/Mall_Props/Textures/rpg";
        private const string FloorPath = "Assets/CapySwarm/Content/Art/Arenas/Mall/Textures/mall_floor_tile.png";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/Mall/Props";
        private const string MallPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Mall.prefab";

        private static readonly ArenaPropSpec[] PropTypes =
        {
            new ArenaPropSpec { Key = "Fountain",    TexturePath = RpgDir + "/fountain.png",         authoredSpriteScale = 0.52f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 110f, Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.95f, 0.64f), ShadowOffsetPx = new Vector2(12, 38), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "BurgerStall", TexturePath = RpgDir + "/burger_stall.png",     authoredSpriteScale = 0.52f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 104f, Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.95f, 0.64f), ShadowOffsetPx = new Vector2(12, 40), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "TacoStand",   TexturePath = RpgDir + "/taco_stand.png",       authoredSpriteScale = 0.49f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 99f,  Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.82f, 0.60f), ShadowOffsetPx = new Vector2(12, 38), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "IceCream",    TexturePath = RpgDir + "/ice_cream_cart.png",   authoredSpriteScale = 0.418f, Shape = ColliderShape.Circle, ColliderRadiusPx = 80f,  Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.42f, 0.52f), ShadowOffsetPx = new Vector2(10, 33), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "Kiosk",       TexturePath = RpgDir + "/kiosk_striped.png",    authoredSpriteScale = 0.54f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 110f, Type = ObstacleType.Fountain, ShadowScale = new Vector2(2.15f, 0.70f), ShadowOffsetPx = new Vector2(14, 42), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "Bench",       TexturePath = RpgDir + "/bench.png",            authoredSpriteScale = 0.374f, Shape = ColliderShape.Circle, ColliderRadiusPx = 60f,  Type = ObstacleType.Bench,    ShadowScale = new Vector2(1.15f, 0.46f), ShadowOffsetPx = new Vector2(9, 26),  ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "Planter",     TexturePath = RpgDir + "/planter_tropical.png", authoredSpriteScale = 0.50f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 92f,  Type = ObstacleType.Plant,    ShadowScale = new Vector2(1.58f, 0.54f), ShadowOffsetPx = new Vector2(12, 34), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "PalmTree",    TexturePath = RpgDir + "/palm_tree.png",        authoredSpriteScale = 0.47f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 74f,  Type = ObstacleType.Plant,    ShadowScale = new Vector2(1.40f, 0.44f), ShadowOffsetPx = new Vector2(9, 29),  ShadowAlpha = 0.20f },
            new ArenaPropSpec { Key = "TrashCan",    TexturePath = RpgDir + "/trash_can.png",        authoredSpriteScale = 0.315f, Shape = ColliderShape.Circle, ColliderRadiusPx = 42f,  Type = ObstacleType.Cone,     ShadowScale = new Vector2(0.82f, 0.36f), ShadowOffsetPx = new Vector2(4, 19),  ShadowAlpha = 0.20f },
            new ArenaPropSpec { Key = "MallSign",    TexturePath = null,                             authoredSpriteScale = 1f,     Shape = ColliderShape.None,   ShadowScale = new Vector2(0.5f, 0.2f),   ShadowOffsetPx = new Vector2(4, 20),  ShadowAlpha = 0.20f },
        };

        private static readonly ArenaPropInstance[] Instances =
        {
            // Fountains (5)
            new ArenaPropInstance("Fountain", "FountainCenter", 512, 400),
            new ArenaPropInstance("Fountain", "FountainNW", 200, 300),
            new ArenaPropInstance("Fountain", "FountainNE", 824, 300),
            new ArenaPropInstance("Fountain", "FountainSW", 200, 500),
            new ArenaPropInstance("Fountain", "FountainSE", 824, 500),
            // Burger stalls (2)
            new ArenaPropInstance("BurgerStall", "BurgerStall1", 180, 140),
            new ArenaPropInstance("BurgerStall", "BurgerStall2", 180, 660),
            // Taco stands (2)
            new ArenaPropInstance("TacoStand", "TacoStand1", 512, 100),
            new ArenaPropInstance("TacoStand", "TacoStand2", 512, 700),
            // Ice cream carts (2)
            new ArenaPropInstance("IceCream", "IceCream1", 844, 140),
            new ArenaPropInstance("IceCream", "IceCream2", 844, 660),
            // Kiosks (4)
            new ArenaPropInstance("Kiosk", "Kiosk1", 300, 280),
            new ArenaPropInstance("Kiosk", "Kiosk2", 724, 280),
            new ArenaPropInstance("Kiosk", "Kiosk3", 300, 520),
            new ArenaPropInstance("Kiosk", "Kiosk4", 724, 520),
            // Benches (10)
            new ArenaPropInstance("Bench", "BenchN1", 400, 300),
            new ArenaPropInstance("Bench", "BenchN2", 624, 300),
            new ArenaPropInstance("Bench", "BenchS1", 400, 500),
            new ArenaPropInstance("Bench", "BenchS2", 624, 500),
            new ArenaPropInstance("Bench", "BenchW1", 80, 250),
            new ArenaPropInstance("Bench", "BenchW2", 80, 400),
            new ArenaPropInstance("Bench", "BenchW3", 80, 550),
            new ArenaPropInstance("Bench", "BenchE1", 944, 250),
            new ArenaPropInstance("Bench", "BenchE2", 944, 400),
            new ArenaPropInstance("Bench", "BenchE3", 944, 550),
            // Planters (8)
            new ArenaPropInstance("Planter", "PlanterNW", 80, 80),
            new ArenaPropInstance("Planter", "PlanterNE", 944, 80),
            new ArenaPropInstance("Planter", "PlanterSW", 80, 720),
            new ArenaPropInstance("Planter", "PlanterSE", 944, 720),
            new ArenaPropInstance("Planter", "PlanterN", 350, 80),
            new ArenaPropInstance("Planter", "PlanterN2", 674, 80),
            new ArenaPropInstance("Planter", "PlanterS", 350, 720),
            new ArenaPropInstance("Planter", "PlanterS2", 674, 720),
            // Palm trees (8)
            new ArenaPropInstance("PalmTree", "PalmNW", 160, 180),
            new ArenaPropInstance("PalmTree", "PalmNE", 864, 180),
            new ArenaPropInstance("PalmTree", "PalmSW", 160, 620),
            new ArenaPropInstance("PalmTree", "PalmSE", 864, 620),
            new ArenaPropInstance("PalmTree", "PalmW1", 60, 330),
            new ArenaPropInstance("PalmTree", "PalmW2", 60, 470),
            new ArenaPropInstance("PalmTree", "PalmE1", 964, 330),
            new ArenaPropInstance("PalmTree", "PalmE2", 964, 470),
            // Trash cans (10)
            new ArenaPropInstance("TrashCan", "Trash1", 280, 180),
            new ArenaPropInstance("TrashCan", "Trash2", 744, 180),
            new ArenaPropInstance("TrashCan", "Trash3", 280, 620),
            new ArenaPropInstance("TrashCan", "Trash4", 744, 620),
            new ArenaPropInstance("TrashCan", "Trash5", 450, 350),
            new ArenaPropInstance("TrashCan", "Trash6", 574, 350),
            new ArenaPropInstance("TrashCan", "Trash7", 450, 450),
            new ArenaPropInstance("TrashCan", "Trash8", 574, 450),
            new ArenaPropInstance("TrashCan", "Trash9", 140, 400),
            new ArenaPropInstance("TrashCan", "Trash10", 884, 400),
            // Sign (1, decor)
            new ArenaPropInstance("MallSign", "MallSign", 512, 50),
        };

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.Mall,
            Name = "Mall",
            Marker = "arena_prefab_builder",
            authoredCenter = authoredCenter,
            MaxStretch = MaxStretch,
            MinSpawnClearancePx = MinSpawnClearancePx,
            Background = BackgroundSpec.Tiled(FloorPath, Color.white),
            PropPrefabDir = PropPrefabDir,
            ArenaPrefabPath = MallPrefabPath,
            PropTypes = PropTypes,
            Instances = Instances,
        };

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild Mall Arena Prefab")]
        public static void RebuildMenu() => ArenaScaffold.RunMenu(Spec);

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll() => ArenaScaffold.RunHeadless(Spec);
    }
}
