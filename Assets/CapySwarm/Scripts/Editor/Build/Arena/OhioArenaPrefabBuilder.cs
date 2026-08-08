using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors the Ohio arena prefab, nested prop prefabs, 56 placed instances, and its registry entry.
    /// The authored layout contains 36 obstacles and 20 decor props; sprite scales, collider dimensions,
    /// rotations, shadows, street-light visuals, and the flat background color are defined below.
    /// </summary>
    public static class OhioArenaPrefabBuilder
    {
        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/Ohio/Textures";
        private const string PropsTexDir = "Assets/CapySwarm/Content/Art/Arenas/Ohio/Ohio_Props/Textures";
        private const string BackgroundPath = "Assets/CapySwarm/Content/Art/Arenas/Shared/roadTexture_14.png";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/Ohio/Props";
        private const string OhioPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Ohio.prefab";

        // The authored background modulate = Color(0.7, 0.75, 0.8, 1) (a slight cool-gray tint).
        private static readonly Color BackgroundTint = new Color(0.7f, 0.75f, 0.8f, 1f);

        // StreetLight_Decor's two solid rectangles (authored local pixels, +Y down, relative to prop origin).
        // Post: 8x40, center (0,-10), color (0.3,0.3,0.35,1).
        // Light: 16x7, center (0,-31.5), color (1,0.95,0.7,1).
        private static readonly Color StreetLightPostColor = new Color(0.3f, 0.3f, 0.35f, 1f);
        private static readonly Vector2 StreetLightPostSizePx = new Vector2(8f, 40f);
        private static readonly Vector2 StreetLightPostCenterPx = new Vector2(0f, -10f);
        private static readonly Color StreetLightBulbColor = new Color(1f, 0.95f, 0.7f, 1f);
        private static readonly Vector2 StreetLightBulbSizePx = new Vector2(16f, 7f);
        private static readonly Vector2 StreetLightBulbCenterPx = new Vector2(0f, -31.5f);

        // ======================================================================================
        //  Prop type table — one entry per distinct authored Ohio prop type.
        // ======================================================================================
        private static readonly ArenaPropSpec[] PropTypes =
        {
            // Cars, large (BoxCollider2D 60x100; config radius 50px):
            // 5 colors. ShadowAlpha 0.3 -- these use the shared authored shadow alpha of 0.3.
            new ArenaPropSpec { Key = "CarRed",    TexturePath = TexDir + "/car_red_1.png",    SpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarBlue",   TexturePath = TexDir + "/car_blue_1.png",   SpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarYellow", TexturePath = TexDir + "/car_yellow_1.png", SpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarGreen",  TexturePath = TexDir + "/car_green_1.png",  SpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarBlack",  TexturePath = TexDir + "/car_black_1.png",  SpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },

            // Cars, small (BoxCollider2D 50x85; config radius 42.5px): 5 colors.
            new ArenaPropSpec { Key = "CarSmallRed",    TexturePath = TexDir + "/car_red_small_1.png",    SpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarSmallBlue",   TexturePath = TexDir + "/car_blue_small_1.png",   SpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarSmallYellow", TexturePath = TexDir + "/car_yellow_small_1.png", SpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarSmallGreen",  TexturePath = TexDir + "/car_green_small_1.png",  SpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new ArenaPropSpec { Key = "CarSmallBlack",  TexturePath = TexDir + "/car_black_small_1.png",  SpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },

            // Barrier (BoxCollider2D 80x20; config radius 40px). ShadowAlpha
            // Barrier uses the shared authored shadow alpha of 0.3.
            new ArenaPropSpec { Key = "Barrier", TexturePath = TexDir + "/barrier_red.png", SpriteScale = 0.7f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(80, 20), ColliderRadiusPx = 40f, Type = ObstacleType.Barrier, ShadowScale = new Vector2(0.8f, 0.3f), ShadowOffsetPx = new Vector2(4, 8), ShadowAlpha = 0.3f },

            // Cone (authored capsule radius=12, total height=30 -> CircleCollider2D radius=15px, kept
            // as the blocking shape). ShadowAlpha uses the shared authored value of 0.3.
            new ArenaPropSpec { Key = "Cone", TexturePath = TexDir + "/cone_straight.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 15f, Type = ObstacleType.Cone, ShadowScale = new Vector2(0.5f, 0.25f), ShadowOffsetPx = new Vector2(3, 10), ShadowAlpha = 0.3f },

            // Dumpster (BoxCollider2D 40x40; config radius 20px). Texture
            // lives in Ohio_Props/Textures. ShadowAlpha is authored as 0.3.
            new ArenaPropSpec { Key = "Dumpster", TexturePath = PropsTexDir + "/dumpster.png", SpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(40, 40), ColliderRadiusPx = 20f, Type = ObstacleType.Dumpster, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(5, 12), ShadowAlpha = 0.3f },

            // Decor (no collider/obstacle) --------------------------------------------------------
            new ArenaPropSpec { Key = "Tree", TexturePath = TexDir + "/tree_large.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(6, 30), ShadowAlpha = 0.25f },
            new ArenaPropSpec { Key = "Bush", TexturePath = PropsTexDir + "/bush.png", SpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.3f), ShadowOffsetPx = new Vector2(4, 15), ShadowAlpha = 0.2f },
            // StreetLight has no texture -- built via BuildStreetLightVisual from two solid
            // rectangles rather than a sprite. Shadow fields still apply.
            new ArenaPropSpec { Key = "StreetLight", TexturePath = null, SpriteScale = 1f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.3f, 0.15f), ShadowOffsetPx = new Vector2(3, 25), ShadowAlpha = 0.25f, CustomVisual = BuildStreetLightVisual },
        };

        // ======================================================================================
        //  Prop instances -- centered arena-local Unity positions (+X right, +Y up) and
        //  optional signed Unity Z rotations in degrees.
        // ======================================================================================
        private static readonly ArenaPropInstance[] Instances =
        {
            // === Cars (18) ===
            // Northwest crash scene
            new ArenaPropInstance("CarRed", "Car_Top1", -34f, 31f, 12f),
            new ArenaPropInstance("CarBlue", "Car_Top2", -27f, 27f, -18f),
            new ArenaPropInstance("CarSmallRed", "Car_Top3", -22f, 33f, 72f),
            new ArenaPropInstance("CarGreen", "Car_Mid1", -31f, 20f, -78f),
            // Northeast parked traffic
            new ArenaPropInstance("CarYellow", "Car_Top4", 29f, 32f, 90f),
            new ArenaPropInstance("CarBlack", "Car_Mid2", 38f, 30f, 90f),
            new ArenaPropInstance("CarRed", "Car_Mid3", 23f, 23f),
            new ArenaPropInstance("CarSmallBlue", "Car_Mid4", 37f, 20f, 90f),
            // Southwest service parking
            new ArenaPropInstance("CarSmallYellow", "Car_Center1", -37f, -17f, 90f),
            new ArenaPropInstance("CarSmallBlack", "Car_Low1", -28f, -21f),
            new ArenaPropInstance("CarBlue", "Car_Low2", -37f, -30f, 90f),
            new ArenaPropInstance("CarSmallRed", "Car_Bot1", -22f, -33f),
            new ArenaPropInstance("CarYellow", "Car_Bot2", -29f, -32f),
            // Southeast construction traffic
            new ArenaPropInstance("CarSmallGreen", "Car_Center2", 31f, -18f, 90f),
            new ArenaPropInstance("CarGreen", "Car_Low3", 23f, -25f, 20f),
            new ArenaPropInstance("CarBlack", "Car_Low4", 40f, -28f),
            new ArenaPropInstance("CarSmallYellow", "Car_Bot3", 18f, -35f, 90f),
            new ArenaPropInstance("CarSmallBlack", "Car_Bot4", 37f, -37f, -12f),

            // === Barriers (6) ===
            new ArenaPropInstance("Barrier", "Barrier1", -40f, 24f),
            new ArenaPropInstance("Barrier", "Barrier2", -18f, 24f, 20f),
            new ArenaPropInstance("Barrier", "Barrier3", 17f, -21f, 90f),
            new ArenaPropInstance("Barrier", "Barrier4", 28f, -11f),
            new ArenaPropInstance("Barrier", "Barrier5", 38f, -18f, 90f),
            new ArenaPropInstance("Barrier", "Barrier6", 29f, -39f),

            // === Traffic cones (8) ===
            new ArenaPropInstance("Cone", "Cone1", -38f, 29f),
            new ArenaPropInstance("Cone", "Cone2", -25f, 21f),
            new ArenaPropInstance("Cone", "Cone3", -20f, 30f),
            new ArenaPropInstance("Cone", "Cone4", -32f, 18f),
            new ArenaPropInstance("Cone", "Cone5", 18f, -18f),
            new ArenaPropInstance("Cone", "Cone6", 27f, -15f),
            new ArenaPropInstance("Cone", "Cone7", 36f, -22f),
            new ArenaPropInstance("Cone", "Cone8", 25f, -35f),

            // === Dumpsters (4) ===
            new ArenaPropInstance("Dumpster", "Dumpster1", -44f, -15f),
            new ArenaPropInstance("Dumpster", "Dumpster2", -42f, -25f),
            new ArenaPropInstance("Dumpster", "Dumpster3", -43f, -36f),
            new ArenaPropInstance("Dumpster", "Dumpster4", -32f, -38f),

            // === Trees (8, decor) ===
            new ArenaPropInstance("Tree", "Tree1", -46f, 36f),
            new ArenaPropInstance("Tree", "Tree2", -15f, 43f),
            new ArenaPropInstance("Tree", "Tree3", 17f, 42f),
            new ArenaPropInstance("Tree", "Tree4", 45f, 36f),
            new ArenaPropInstance("Tree", "Tree5", -47f, -6f),
            new ArenaPropInstance("Tree", "Tree6", -14f, -44f),
            new ArenaPropInstance("Tree", "Tree7", 18f, -43f),
            new ArenaPropInstance("Tree", "Tree8", 46f, -8f),

            // === Bushes (8, decor) ===
            new ArenaPropInstance("Bush", "Bush1", -44f, 12f),
            new ArenaPropInstance("Bush", "Bush2", -8f, 39f),
            new ArenaPropInstance("Bush", "Bush3", 10f, 37f),
            new ArenaPropInstance("Bush", "Bush4", 43f, 11f),
            new ArenaPropInstance("Bush", "Bush5", -46f, -42f),
            new ArenaPropInstance("Bush", "Bush6", -25f, -41f),
            new ArenaPropInstance("Bush", "Bush7", 33f, -43f),
            new ArenaPropInstance("Bush", "Bush8", 45f, -32f),

            // === Street lights (4, decor) ===
            new ArenaPropInstance("StreetLight", "Light1", -12f, 26f),
            new ArenaPropInstance("StreetLight", "Light2", 13f, 27f),
            new ArenaPropInstance("StreetLight", "Light3", -13f, -25f),
            new ArenaPropInstance("StreetLight", "Light4", 13f, -28f),
        };

        // StreetLight uses two flat-color rectangles (Post + Light
        // bulb) instead. Reproduced as two tinted SpriteRenderers sharing the baked 1x1 white sprite,
        // scaled to the authored rectangle dimensions. Runs in place of the
        // standard sprite child via ArenaPropSpec.CustomVisual.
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
