using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class OhioArenaPrefabBuilder
    {
        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 10f;

        private const float MinSpawnClearancePx = 0f;

        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/Ohio/Textures";
        private const string PropsTexDir = "Assets/CapySwarm/Content/Art/Arenas/Ohio/Ohio_Props/Textures";
        private const string BackgroundPath = "Assets/CapySwarm/Content/Art/Arenas/Shared/roadTexture_14.png";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/Ohio/Props";
        private const string OhioPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Ohio.prefab";

        private static readonly Color BackgroundTint = new Color(0.7f, 0.75f, 0.8f, 1f);

        private static readonly Color StreetLightPostColor = new Color(0.3f, 0.3f, 0.35f, 1f);
        private static readonly Vector2 StreetLightPostSizePx = new Vector2(8f, 40f);
        private static readonly Vector2 StreetLightPostCenterPx = new Vector2(0f, -10f);
        private static readonly Color StreetLightBulbColor = new Color(1f, 0.95f, 0.7f, 1f);
        private static readonly Vector2 StreetLightBulbSizePx = new Vector2(16f, 7f);
        private static readonly Vector2 StreetLightBulbCenterPx = new Vector2(0f, -31.5f);

        private static readonly ArenaPropSpec[] PropTypes =
        {
            new ArenaPropSpec { Key = "CarRed",    TexturePath = TexDir + "/car_red_1.png",    authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarBlue",   TexturePath = TexDir + "/car_blue_1.png",   authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarYellow", TexturePath = TexDir + "/car_yellow_1.png", authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarGreen",  TexturePath = TexDir + "/car_green_1.png",  authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarBlack",  TexturePath = TexDir + "/car_black_1.png",  authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },

            // Cars, small (RectangleShape2D 50x85 -> BoxCollider2D 50x85; config radius 42.5px): 5 colors.
            new ArenaPropSpec { Key = "CarSmallRed",    TexturePath = TexDir + "/car_red_small_1.png",    authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarSmallBlue",   TexturePath = TexDir + "/car_blue_small_1.png",   authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarSmallYellow", TexturePath = TexDir + "/car_yellow_small_1.png", authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarSmallGreen",  TexturePath = TexDir + "/car_green_small_1.png",  authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarSmallBlack",  TexturePath = TexDir + "/car_black_small_1.png",  authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },

            new ArenaPropSpec { Key = "Barrier", TexturePath = TexDir + "/barrier_red.png", authoredSpriteScale = 0.7f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(80, 20), ColliderRadiusPx = 40f, Type = ObstacleType.Barrier, ShadowScale = new Vector2(0.8f, 0.3f), ShadowOffsetPx = new Vector2(4, 8), ShadowAlpha = 0.3f },

            // Cone (CapsuleShape2D radius=12 height=30-incl-caps -> CircleCollider2D radius=15px, kept
            // as the blocking shape per class doc "COLLISION SHAPE"). ShadowAlpha 0.3 (omitted -> default).
            new ArenaPropSpec { Key = "Cone", TexturePath = TexDir + "/cone_straight.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 15f, Type = ObstacleType.Cone, ShadowScale = new Vector2(0.5f, 0.25f), ShadowOffsetPx = new Vector2(3, 10), ShadowAlpha = 0.3f },

            new ArenaPropSpec { Key = "Dumpster", TexturePath = PropsTexDir + "/dumpster.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(40, 40), ColliderRadiusPx = 20f, Type = ObstacleType.Dumpster, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(5, 12), ShadowAlpha = 0.3f },

            // Decor (no collider/obstacle) --------------------------------------------------------
            new ArenaPropSpec { Key = "Tree", TexturePath = TexDir + "/tree_large.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(6, 30), ShadowAlpha = 0.25f },
            new ArenaPropSpec { Key = "Bush", TexturePath = PropsTexDir + "/bush.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.3f), ShadowOffsetPx = new Vector2(4, 15), ShadowAlpha = 0.2f },
            // StreetLight has no texture -- built via BuildStreetLightVisual (two flat             // flat-color UI elements, not a single sprite). Shadow fields still apply.
            new ArenaPropSpec { Key = "StreetLight", TexturePath = null, authoredSpriteScale = 1f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.3f, 0.15f), ShadowOffsetPx = new Vector2(3, 25), ShadowAlpha = 0.25f, CustomVisual = BuildStreetLightVisual },
        };

        private static readonly ArenaPropInstance[] Instances =
        {
            // === Cars (18) — authored parked-car set ===
            new ArenaPropInstance("CarRed",         "Car_Top1",    200, 150),
            new ArenaPropInstance("CarBlue",        "Car_Top2",    400, 120, 0.1f),
            new ArenaPropInstance("CarSmallRed",    "Car_Top3",    620, 180, 1.57f),
            new ArenaPropInstance("CarYellow",      "Car_Top4",    850, 140, -0.2f),
            new ArenaPropInstance("CarGreen",       "Car_Mid1",    120, 320, 1.57f),
            new ArenaPropInstance("CarBlack",       "Car_Mid2",    350, 290),
            new ArenaPropInstance("CarRed",         "Car_Mid3",    680, 340, 3.14f),
            new ArenaPropInstance("CarSmallBlue",   "Car_Mid4",    900, 310, 1.57f),
            new ArenaPropInstance("CarSmallYellow", "Car_Center1", 150, 480, -1.57f),
            new ArenaPropInstance("CarSmallGreen",  "Car_Center2", 870, 450, 1.57f),
            new ArenaPropInstance("CarSmallBlack",  "Car_Low1",    200, 580, 0.3f),
            new ArenaPropInstance("CarBlue",        "Car_Low2",    450, 600, 1.57f),
            new ArenaPropInstance("CarGreen",       "Car_Low3",    700, 560, -0.5f),
            new ArenaPropInstance("CarBlack",       "Car_Low4",    920, 590),
            new ArenaPropInstance("CarSmallRed",    "Car_Bot1",    180, 720, 1.57f),
            new ArenaPropInstance("CarYellow",      "Car_Bot2",    380, 690),
            new ArenaPropInstance("CarSmallYellow", "Car_Bot3",    600, 740, -1.57f),
            new ArenaPropInstance("CarSmallBlack",  "Car_Bot4",    820, 710, 0.2f),

            // === Barriers (6) ===
            new ArenaPropInstance("Barrier", "Barrier1", 300, 100),
            new ArenaPropInstance("Barrier", "Barrier2", 700, 100),
            new ArenaPropInstance("Barrier", "Barrier3", 300, 700),
            new ArenaPropInstance("Barrier", "Barrier4", 700, 700),
            new ArenaPropInstance("Barrier", "Barrier5", 100, 400),
            new ArenaPropInstance("Barrier", "Barrier6", 920, 400),

            // === Traffic cones (8) ===
            new ArenaPropInstance("Cone", "Cone1", 250, 250),
            new ArenaPropInstance("Cone", "Cone2", 550, 180),
            new ArenaPropInstance("Cone", "Cone3", 780, 280),
            new ArenaPropInstance("Cone", "Cone4", 420, 380),
            new ArenaPropInstance("Cone", "Cone5", 600, 420),
            new ArenaPropInstance("Cone", "Cone6", 200, 550),
            new ArenaPropInstance("Cone", "Cone7", 750, 580),
            new ArenaPropInstance("Cone", "Cone8", 480, 680),

            // === Dumpsters (4) ===
            new ArenaPropInstance("Dumpster", "Dumpster1", 80, 200),
            new ArenaPropInstance("Dumpster", "Dumpster2", 940, 220),
            new ArenaPropInstance("Dumpster", "Dumpster3", 80, 620),
            new ArenaPropInstance("Dumpster", "Dumpster4", 940, 600),

            // === Trees (8, decor) ===
            new ArenaPropInstance("Tree", "Tree1", 50, 150),
            new ArenaPropInstance("Tree", "Tree2", 970, 150),
            new ArenaPropInstance("Tree", "Tree3", 50, 400),
            new ArenaPropInstance("Tree", "Tree4", 970, 400),
            new ArenaPropInstance("Tree", "Tree5", 50, 650),
            new ArenaPropInstance("Tree", "Tree6", 970, 650),
            new ArenaPropInstance("Tree", "Tree7", 512, 50),
            new ArenaPropInstance("Tree", "Tree8", 512, 750),

            // === Bushes (8, decor) ===
            new ArenaPropInstance("Bush", "Bush1", 150, 100),
            new ArenaPropInstance("Bush", "Bush2", 870, 100),
            new ArenaPropInstance("Bush", "Bush3", 150, 700),
            new ArenaPropInstance("Bush", "Bush4", 870, 700),
            new ArenaPropInstance("Bush", "Bush5", 350, 50),
            new ArenaPropInstance("Bush", "Bush6", 670, 50),
            new ArenaPropInstance("Bush", "Bush7", 350, 750),
            new ArenaPropInstance("Bush", "Bush8", 670, 750),

            // === Street lights (4, decor) ===
            new ArenaPropInstance("StreetLight", "Light1", 256, 200),
            new ArenaPropInstance("StreetLight", "Light2", 768, 200),
            new ArenaPropInstance("StreetLight", "Light3", 256, 600),
            new ArenaPropInstance("StreetLight", "Light4", 768, 600),
        };

        private static void BuildStreetLightVisual(GameObject root, ArenaPropSpec type)
        {
            var whiteSprite = ArenaScaffold.LoadSprite(ArenaSharedAssets.SolidWhitePath);
            ArenaScaffold.AddSolidRect(root.transform, "Post", whiteSprite, StreetLightPostColor,
                StreetLightPostSizePx, StreetLightPostCenterPx, sortingOrder: 0);
            ArenaScaffold.AddSolidRect(root.transform, "Light", whiteSprite, StreetLightBulbColor,
                StreetLightBulbSizePx, StreetLightBulbCenterPx, sortingOrder: 1);
        }

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.Ohio,
            Name = "Ohio",
            Marker = "ohio_arena_prefab_builder",
            authoredCenter = authoredCenter,
            MaxStretch = MaxStretch,
            MinSpawnClearancePx = MinSpawnClearancePx,
            Background = BackgroundSpec.Tiled(BackgroundPath, BackgroundTint),
            PropPrefabDir = PropPrefabDir,
            ArenaPrefabPath = OhioPrefabPath,
            PropTypes = PropTypes,
            Instances = Instances,
        };

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild Ohio Arena Prefab")]
        public static void RebuildMenu() => ArenaScaffold.RunMenu(Spec);

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll() => ArenaScaffold.RunHeadless(Spec);
    }
}
