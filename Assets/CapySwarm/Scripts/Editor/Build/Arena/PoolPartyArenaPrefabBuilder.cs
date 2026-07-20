using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class PoolPartyArenaPrefabBuilder
    {
        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 10f;

        private const float MinSpawnClearancePx = 260f;

        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/PoolParty/Textures";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/PoolParty/Props";
        private const string PoolPartyPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/PoolParty.prefab";

        private static readonly Color BackgroundColor = new Color(0.208f, 0.714f, 1.0f, 1f);

        private static readonly ArenaPropSpec[] PropTypes =
        {
            // TikiBar (crop 02, CircleShape2D radius=90).
            new ArenaPropSpec { Key = "TikiBar", TexturePath = TexDir + "/pool_party_02.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 90f, Type = ObstacleType.TikiBar, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },

            // Loungers (crops 03/04, RectangleShape2D 100x60 -> BoxCollider2D 100x60; config radius 50).
            new ArenaPropSpec { Key = "Lounger",    TexturePath = TexDir + "/pool_party_03.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 60), ColliderRadiusPx = 50f, Type = ObstacleType.Lounger, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(10, 28), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "LoungerAlt", TexturePath = TexDir + "/pool_party_04.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 60), ColliderRadiusPx = 50f, Type = ObstacleType.Lounger, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(10, 28), ShadowAlpha = 0.22f },

            // Umbrella (crop 14, CircleShape2D radius=70) -- see class doc, the most extreme scale
            // mismatch found (a 15x172px crop against a 140px-diameter collider).
            new ArenaPropSpec { Key = "Umbrella", TexturePath = TexDir + "/pool_party_14.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 70f, Type = ObstacleType.Umbrella, ShadowScale = new Vector2(1.3f, 0.5f), ShadowOffsetPx = new Vector2(10, 32), ShadowAlpha = 0.22f },

            // Floats (crops 10/11, CircleShape2D radius=40 each).
            new ArenaPropSpec { Key = "FlamingoFloat", TexturePath = TexDir + "/pool_party_10.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 40f, Type = ObstacleType.Float, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "DuckFloat",     TexturePath = TexDir + "/pool_party_11.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 40f, Type = ObstacleType.Float, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },

            // Beach balls (crops 07/08/09, CircleShape2D radius=25 each).
            new ArenaPropSpec { Key = "BeachBallYellow", TexturePath = TexDir + "/pool_party_07.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 25f, Type = ObstacleType.BeachBall, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 18), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "BeachBallRed",    TexturePath = TexDir + "/pool_party_08.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 25f, Type = ObstacleType.BeachBall, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 18), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "BeachBallBlue",   TexturePath = TexDir + "/pool_party_09.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 25f, Type = ObstacleType.BeachBall, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 18), ShadowAlpha = 0.2f },

            // PoolLadder (crop 12, RectangleShape2D 40x80 -> BoxCollider2D 40x80; config radius 40).
            new ArenaPropSpec { Key = "PoolLadder", TexturePath = TexDir + "/pool_party_12.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(40, 80), ColliderRadiusPx = 40f, Type = ObstacleType.Ladder, ShadowScale = new Vector2(0.8f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.22f },

            // DivingBoard (crop 13, RectangleShape2D 120x50 -> BoxCollider2D 120x50; config radius 60)
            // -- see class doc, collider aspect ratio is the transpose of the crop's own.
            new ArenaPropSpec { Key = "DivingBoard", TexturePath = TexDir + "/pool_party_13.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 50), ColliderRadiusPx = 60f, Type = ObstacleType.DivingBoard, ShadowScale = new Vector2(1.5f, 0.45f), ShadowOffsetPx = new Vector2(12, 30), ShadowAlpha = 0.22f },

            // Cooler (crop 16, RectangleShape2D 60x50 -> BoxCollider2D 60x50; config radius 30).
            new ArenaPropSpec { Key = "Cooler", TexturePath = TexDir + "/pool_party_16.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 50), ColliderRadiusPx = 30f, Type = ObstacleType.Cooler, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },

            // --- Decor (no collider/obstacle) --------------------------------------------------
            new ArenaPropSpec { Key = "PalmTreePotted", TexturePath = TexDir + "/pool_party_00.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "PalmTreeTall",   TexturePath = TexDir + "/pool_party_01.png", authoredSpriteScale = 0.6f,  Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 30), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "SideTable",      TexturePath = TexDir + "/pool_party_06.png", authoredSpriteScale = 0.5f,  Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.2f },
        };

        private static readonly ArenaPropInstance[] Instances =
        {
            // === PoolArea (4 obstacle instances) ===
            new ArenaPropInstance("FlamingoFloat", "FlamingoFloat", 480, 350, 0.15f),
            new ArenaPropInstance("DuckFloat", "DuckFloat", 560, 370, -0.1f),
            new ArenaPropInstance("DivingBoard", "DivingBoard", 50, 380),
            new ArenaPropInstance("PoolLadder", "PoolLadder", 960, 400),

            // === Lounging (12 instances: 10 obstacle [TikiBar x2, Lounger x2, LoungerAlt x2,
            // Umbrella x3, Cooler x1] + 2 decor [SideTable x2]) ===
            new ArenaPropInstance("TikiBar", "TikiBar1", 180, 400),
            new ArenaPropInstance("TikiBar", "TikiBar2", 850, 420, 0.3f),
            new ArenaPropInstance("Lounger", "Lounger1", 200, 180),
            new ArenaPropInstance("Lounger", "Lounger2", 800, 200, -0.2f),
            new ArenaPropInstance("LoungerAlt", "LoungerAlt1", 220, 650, 0.15f),
            new ArenaPropInstance("LoungerAlt", "LoungerAlt2", 780, 620),
            new ArenaPropInstance("Umbrella", "Umbrella1", 200, 160),
            new ArenaPropInstance("Umbrella", "Umbrella2", 800, 180),
            new ArenaPropInstance("Umbrella", "Umbrella3", 500, 700),
            new ArenaPropInstance("SideTable", "SideTable1", 230, 180),
            new ArenaPropInstance("SideTable", "SideTable2", 750, 200),
            new ArenaPropInstance("Cooler", "Cooler", 180, 230),

            // === Decorations (8 instances: 3 obstacle [BeachBall x3] + 5 decor [PalmTreeTall x2,
            // PalmTreePotted x3]) === (previously miscounted as "7 instances: 2
            // obstacle" -- off by one on both the total and the obstacle subset; corrected here.)
            new ArenaPropInstance("PalmTreeTall", "PalmTall1", 100, 100),
            new ArenaPropInstance("PalmTreeTall", "PalmTall2", 920, 700),
            new ArenaPropInstance("PalmTreePotted", "PalmPotted1", 300, 150),
            new ArenaPropInstance("PalmTreePotted", "PalmPotted2", 700, 140),
            new ArenaPropInstance("PalmTreePotted", "PalmPotted3", 510, 640),
            new ArenaPropInstance("BeachBallBlue", "BeachBallBlue", 350, 300),
            new ArenaPropInstance("BeachBallRed", "BeachBallRed", 650, 320, 0.4f),
            new ArenaPropInstance("BeachBallYellow", "BeachBallYellow", 500, 520, -0.3f),
        };

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.PoolParty,
            Name = "PoolParty",
            Marker = "poolparty_arena_prefab_builder",
            authoredCenter = authoredCenter,
            MaxStretch = MaxStretch,
            MinSpawnClearancePx = MinSpawnClearancePx,
            Background = BackgroundSpec.Flat(BackgroundColor),
            PropPrefabDir = PropPrefabDir,
            ArenaPrefabPath = PoolPartyPrefabPath,
            PropTypes = PropTypes,
            Instances = Instances,
        };

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild PoolParty Arena Prefab")]
        public static void RebuildMenu() => ArenaScaffold.RunMenu(Spec);

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll() => ArenaScaffold.RunHeadless(Spec);
    }
}
