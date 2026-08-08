using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors the Mall arena prefab, nested prop prefabs, and registry entry. Instance positions use
    /// centered arena-local Unity units. Sprite scale is dimensionless; collider dimensions and
    /// visual offsets use authored pixels converted through the shared arena scaffold.
    /// </summary>
    public static class ArenaPrefabBuilder
    {
        // --- asset paths ------------------------------------------------------------------------
        private const string RpgDir = "Assets/CapySwarm/Content/Art/Arenas/Mall/Mall_Props/Textures/rpg";
        private const string FloorPath = "Assets/CapySwarm/Content/Art/Arenas/Mall/Textures/mall_floor_tile.png";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/Mall/Props";
        private const string MallPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Mall.prefab";

        // ======================================================================================
        //  Prop type table — one entry per distinct authored prop type used by the arena.
        //  All obstacle props in Mall use authored circular collision radii.
        //  ObstacleType is cosmetic metadata (never read by gameplay); assigned by the prop's arena role.
        // ======================================================================================
        private static readonly ArenaPropSpec[] PropTypes =
        {
            new ArenaPropSpec { Key = "Fountain",    TexturePath = RpgDir + "/fountain.png",         SpriteScale = 0.52f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 110f, Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.95f, 0.64f), ShadowOffsetPx = new Vector2(12, 38), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "BurgerStall", TexturePath = RpgDir + "/burger_stall.png",     SpriteScale = 0.52f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 104f, Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.95f, 0.64f), ShadowOffsetPx = new Vector2(12, 40), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "TacoStand",   TexturePath = RpgDir + "/taco_stand.png",       SpriteScale = 0.49f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 99f,  Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.82f, 0.60f), ShadowOffsetPx = new Vector2(12, 38), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "IceCream",    TexturePath = RpgDir + "/ice_cream_cart.png",   SpriteScale = 0.418f, Shape = ColliderShape.Circle, ColliderRadiusPx = 80f,  Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.42f, 0.52f), ShadowOffsetPx = new Vector2(10, 33), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "Kiosk",       TexturePath = RpgDir + "/kiosk_striped.png",    SpriteScale = 0.54f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 110f, Type = ObstacleType.Fountain, ShadowScale = new Vector2(2.15f, 0.70f), ShadowOffsetPx = new Vector2(14, 42), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "Bench",       TexturePath = RpgDir + "/bench.png",            SpriteScale = 0.374f, Shape = ColliderShape.Circle, ColliderRadiusPx = 60f,  Type = ObstacleType.Bench,    ShadowScale = new Vector2(1.15f, 0.46f), ShadowOffsetPx = new Vector2(9, 26),  ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "Planter",     TexturePath = RpgDir + "/planter_tropical.png", SpriteScale = 0.50f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 92f,  Type = ObstacleType.Plant,    ShadowScale = new Vector2(1.58f, 0.54f), ShadowOffsetPx = new Vector2(12, 34), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "PalmTree",    TexturePath = RpgDir + "/palm_tree.png",        SpriteScale = 0.47f,  Shape = ColliderShape.Circle, ColliderRadiusPx = 74f,  Type = ObstacleType.Plant,    ShadowScale = new Vector2(1.40f, 0.44f), ShadowOffsetPx = new Vector2(9, 29),  ShadowAlpha = 0.20f },
            new ArenaPropSpec { Key = "TrashCan",    TexturePath = RpgDir + "/trash_can.png",        SpriteScale = 0.315f, Shape = ColliderShape.Circle, ColliderRadiusPx = 42f,  Type = ObstacleType.Cone,     ShadowScale = new Vector2(0.82f, 0.36f), ShadowOffsetPx = new Vector2(4, 19),  ShadowAlpha = 0.20f },
            // Decor only — no texture, no collider/obstacle,
            // no Type because non-obstacle entries do not serialize obstacle metadata.
            new ArenaPropSpec { Key = "MallSign",    TexturePath = null,                             SpriteScale = 1f,     Shape = ColliderShape.None,   ShadowScale = new Vector2(0.5f, 0.2f),   ShadowOffsetPx = new Vector2(4, 20),  ShadowAlpha = 0.20f },
        };

        // ======================================================================================
        //  Prop instances -- centered arena-local Unity positions (+X right, +Y up).
        // ======================================================================================
        private static readonly ArenaPropInstance[] Instances =
        {
            // Open atrium water landmarks (5)
            new ArenaPropInstance("Fountain", "FountainCenter", 0f, 15f),
            new ArenaPropInstance("Fountain", "FountainNW", -24f, 6f),
            new ArenaPropInstance("Fountain", "FountainNE", 25f, 5f),
            new ArenaPropInstance("Fountain", "FountainSW", -17f, -22f),
            new ArenaPropInstance("Fountain", "FountainSE", 21f, -20f),
            // Food and retail wings (10)
            new ArenaPropInstance("BurgerStall", "BurgerStall1", -36f, 24f),
            new ArenaPropInstance("BurgerStall", "BurgerStall2", -38f, -19f),
            new ArenaPropInstance("TacoStand", "TacoStand1", -8f, 34f),
            new ArenaPropInstance("TacoStand", "TacoStand2", 7f, -34f),
            new ArenaPropInstance("IceCream", "IceCream1", 35f, 22f),
            new ArenaPropInstance("IceCream", "IceCream2", 38f, -16f),
            new ArenaPropInstance("Kiosk", "Kiosk1", -18f, 19f),
            new ArenaPropInstance("Kiosk", "Kiosk2", 20f, 18f),
            new ArenaPropInstance("Kiosk", "Kiosk3", -22f, -12f),
            new ArenaPropInstance("Kiosk", "Kiosk4", 18f, -11f),
            // Atrium and wing seating (10)
            new ArenaPropInstance("Bench", "BenchN1", -8f, 10f),
            new ArenaPropInstance("Bench", "BenchN2", 9f, 10f),
            new ArenaPropInstance("Bench", "BenchS1", -8f, 21f),
            new ArenaPropInstance("Bench", "BenchS2", 9f, 21f),
            new ArenaPropInstance("Bench", "BenchW1", -42f, 18f),
            new ArenaPropInstance("Bench", "BenchW2", -43f, 3f),
            new ArenaPropInstance("Bench", "BenchW3", -40f, -11f),
            new ArenaPropInstance("Bench", "BenchE1", 42f, 16f),
            new ArenaPropInstance("Bench", "BenchE2", 43f, 1f),
            new ArenaPropInstance("Bench", "BenchE3", 41f, -10f),
            // Wing boundaries and greenery (16)
            new ArenaPropInstance("Planter", "PlanterNW", -43f, 34f),
            new ArenaPropInstance("Planter", "PlanterNE", 42f, 33f),
            new ArenaPropInstance("Planter", "PlanterSW", -43f, -32f),
            new ArenaPropInstance("Planter", "PlanterSE", 42f, -31f),
            new ArenaPropInstance("Planter", "PlanterN", -20f, 34f),
            new ArenaPropInstance("Planter", "PlanterN2", 18f, 35f),
            new ArenaPropInstance("Planter", "PlanterS", -14f, -35f),
            new ArenaPropInstance("Planter", "PlanterS2", 15f, -34f),
            new ArenaPropInstance("PalmTree", "PalmNW", -31f, 28f),
            new ArenaPropInstance("PalmTree", "PalmNE", 30f, 27f),
            new ArenaPropInstance("PalmTree", "PalmSW", -31f, -27f),
            new ArenaPropInstance("PalmTree", "PalmSE", 31f, -26f),
            new ArenaPropInstance("PalmTree", "PalmW1", -45f, 10f),
            new ArenaPropInstance("PalmTree", "PalmW2", -45f, -4f),
            new ArenaPropInstance("PalmTree", "PalmE1", 45f, 8f),
            new ArenaPropInstance("PalmTree", "PalmE2", 45f, -6f),
            // Service details kept outside the opening pocket (10)
            new ArenaPropInstance("TrashCan", "Trash1", -31f, 30f),
            new ArenaPropInstance("TrashCan", "Trash2", 29f, 31f),
            new ArenaPropInstance("TrashCan", "Trash3", -34f, -25f),
            new ArenaPropInstance("TrashCan", "Trash4", 34f, -24f),
            new ArenaPropInstance("TrashCan", "Trash5", -12f, 12f),
            new ArenaPropInstance("TrashCan", "Trash6", 13f, 13f),
            new ArenaPropInstance("TrashCan", "Trash7", -13f, -18f),
            new ArenaPropInstance("TrashCan", "Trash8", 12f, -16f),
            new ArenaPropInstance("TrashCan", "Trash9", -34f, 7f),
            new ArenaPropInstance("TrashCan", "Trash10", 36f, 5f),
            new ArenaPropInstance("MallSign", "MallSign", 0f, 43f),
        };

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.Mall,
            Name = "Mall",
            Marker = "arena_prefab_builder",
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
