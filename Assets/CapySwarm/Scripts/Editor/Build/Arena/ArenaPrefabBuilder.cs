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
            // Fountains (5)
            new ArenaPropInstance("Fountain", "FountainCenter", 0f, 0f),
            new ArenaPropInstance("Fountain", "FountainNW", -26f, 8.333333f),
            new ArenaPropInstance("Fountain", "FountainNE", 26f, 8.333333f),
            new ArenaPropInstance("Fountain", "FountainSW", -26f, -8.333333f),
            new ArenaPropInstance("Fountain", "FountainSE", 26f, -8.333333f),
            // Burger stalls (2)
            new ArenaPropInstance("BurgerStall", "BurgerStall1", -27.666666f, 21.666666f),
            new ArenaPropInstance("BurgerStall", "BurgerStall2", -27.666666f, -21.666666f),
            // Taco stands (2)
            new ArenaPropInstance("TacoStand", "TacoStand1", 0f, 25f),
            new ArenaPropInstance("TacoStand", "TacoStand2", 0f, -25f),
            // Ice cream carts (2)
            new ArenaPropInstance("IceCream", "IceCream1", 27.666666f, 21.666666f),
            new ArenaPropInstance("IceCream", "IceCream2", 27.666666f, -21.666666f),
            // Kiosks (4)
            new ArenaPropInstance("Kiosk", "Kiosk1", -17.666666f, 10f),
            new ArenaPropInstance("Kiosk", "Kiosk2", 17.666666f, 10f),
            new ArenaPropInstance("Kiosk", "Kiosk3", -17.666666f, -10f),
            new ArenaPropInstance("Kiosk", "Kiosk4", 17.666666f, -10f),
            // Benches (10)
            new ArenaPropInstance("Bench", "BenchN1", -9.333333f, 8.333333f),
            new ArenaPropInstance("Bench", "BenchN2", 9.333333f, 8.333333f),
            new ArenaPropInstance("Bench", "BenchS1", -9.333333f, -8.333333f),
            new ArenaPropInstance("Bench", "BenchS2", 9.333333f, -8.333333f),
            new ArenaPropInstance("Bench", "BenchW1", -36f, 12.5f),
            new ArenaPropInstance("Bench", "BenchW2", -36f, 0f),
            new ArenaPropInstance("Bench", "BenchW3", -36f, -12.5f),
            new ArenaPropInstance("Bench", "BenchE1", 36f, 12.5f),
            new ArenaPropInstance("Bench", "BenchE2", 36f, 0f),
            new ArenaPropInstance("Bench", "BenchE3", 36f, -12.5f),
            // Planters (8)
            new ArenaPropInstance("Planter", "PlanterNW", -36f, 26.666666f),
            new ArenaPropInstance("Planter", "PlanterNE", 36f, 26.666666f),
            new ArenaPropInstance("Planter", "PlanterSW", -36f, -26.666666f),
            new ArenaPropInstance("Planter", "PlanterSE", 36f, -26.666666f),
            new ArenaPropInstance("Planter", "PlanterN", -13.5f, 26.666666f),
            new ArenaPropInstance("Planter", "PlanterN2", 13.5f, 26.666666f),
            new ArenaPropInstance("Planter", "PlanterS", -13.5f, -26.666666f),
            new ArenaPropInstance("Planter", "PlanterS2", 13.5f, -26.666666f),
            // Palm trees (8)
            new ArenaPropInstance("PalmTree", "PalmNW", -29.333334f, 18.333334f),
            new ArenaPropInstance("PalmTree", "PalmNE", 29.333334f, 18.333334f),
            new ArenaPropInstance("PalmTree", "PalmSW", -29.333334f, -18.333334f),
            new ArenaPropInstance("PalmTree", "PalmSE", 29.333334f, -18.333334f),
            new ArenaPropInstance("PalmTree", "PalmW1", -37.6666679f, 5.8333335f),
            new ArenaPropInstance("PalmTree", "PalmW2", -37.6666679f, -5.8333335f),
            new ArenaPropInstance("PalmTree", "PalmE1", 37.6666679f, 5.8333335f),
            new ArenaPropInstance("PalmTree", "PalmE2", 37.6666679f, -5.8333335f),
            // Trash cans (10)
            new ArenaPropInstance("TrashCan", "Trash1", -19.333334f, 18.333334f),
            new ArenaPropInstance("TrashCan", "Trash2", 19.333334f, 18.333334f),
            new ArenaPropInstance("TrashCan", "Trash3", -19.333334f, -18.333334f),
            new ArenaPropInstance("TrashCan", "Trash4", 19.333334f, -18.333334f),
            new ArenaPropInstance("TrashCan", "Trash5", -5.1666665f, 4.1666665f),
            new ArenaPropInstance("TrashCan", "Trash6", 5.1666665f, 4.1666665f),
            new ArenaPropInstance("TrashCan", "Trash7", -5.1666665f, -4.1666665f),
            new ArenaPropInstance("TrashCan", "Trash8", 5.1666665f, -4.1666665f),
            new ArenaPropInstance("TrashCan", "Trash9", -31f, 0f),
            new ArenaPropInstance("TrashCan", "Trash10", 31f, 0f),
            // Sign (1, decor)
            new ArenaPropInstance("MallSign", "MallSign", 0f, 29.166666f),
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
