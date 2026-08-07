using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors the Pool Party arena prefab, nested prop prefabs, 24 placed instances, and its registry
    /// entry. The authored layout contains 17 obstacles and 7 decor props; sprite scales, collider
    /// dimensions, rotations, shadows, and the flat background color are defined below.
    /// </summary>
    public static class PoolPartyArenaPrefabBuilder
    {
        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/PoolParty/Textures";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/PoolParty/Props";
        private const string PoolPartyPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/PoolParty.prefab";

        // The authored flat background color (0.208, 0.714, 1.0, 1) matches
        // Arenas.BaseArenas[PoolParty].BackgroundColorHex ("35b6ff").
        private static readonly Color BackgroundColor = new Color(0.208f, 0.714f, 1.0f, 1f);

        // ======================================================================================
        //  Prop type table — one entry per distinct authored Pool Party prop type.
        // ======================================================================================
        private static readonly ArenaPropSpec[] PropTypes =
        {
            // TikiBar (crop 02, circular radius=90).
            new ArenaPropSpec { Key = "TikiBar", TexturePath = TexDir + "/pool_party_02.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 90f, Type = ObstacleType.TikiBar, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },

            // Loungers (crops 03/04, BoxCollider2D 100x60; config radius 50).
            new ArenaPropSpec { Key = "Lounger",    TexturePath = TexDir + "/pool_party_03.png", SpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 60), ColliderRadiusPx = 50f, Type = ObstacleType.Lounger, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(10, 28), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "LoungerAlt", TexturePath = TexDir + "/pool_party_04.png", SpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 60), ColliderRadiusPx = 50f, Type = ObstacleType.Lounger, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(10, 28), ShadowAlpha = 0.22f },

            // Umbrella uses a 15x172px crop and a 70px-radius circle collider.
            new ArenaPropSpec { Key = "Umbrella", TexturePath = TexDir + "/pool_party_14.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 70f, Type = ObstacleType.Umbrella, ShadowScale = new Vector2(1.3f, 0.5f), ShadowOffsetPx = new Vector2(10, 32), ShadowAlpha = 0.22f },

            // Floats (crops 10/11, circular radius=40 each).
            new ArenaPropSpec { Key = "FlamingoFloat", TexturePath = TexDir + "/pool_party_10.png", SpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 40f, Type = ObstacleType.Float, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "DuckFloat",     TexturePath = TexDir + "/pool_party_11.png", SpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 40f, Type = ObstacleType.Float, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },

            // Beach balls (crops 07/08/09, circular radius=25 each).
            new ArenaPropSpec { Key = "BeachBallYellow", TexturePath = TexDir + "/pool_party_07.png", SpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 25f, Type = ObstacleType.BeachBall, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 18), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "BeachBallRed",    TexturePath = TexDir + "/pool_party_08.png", SpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 25f, Type = ObstacleType.BeachBall, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 18), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "BeachBallBlue",   TexturePath = TexDir + "/pool_party_09.png", SpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 25f, Type = ObstacleType.BeachBall, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 18), ShadowAlpha = 0.2f },

            // PoolLadder (crop 12, BoxCollider2D 40x80; config radius 40).
            new ArenaPropSpec { Key = "PoolLadder", TexturePath = TexDir + "/pool_party_12.png", SpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(40, 80), ColliderRadiusPx = 40f, Type = ObstacleType.Ladder, ShadowScale = new Vector2(0.8f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.22f },

            // DivingBoard uses a 120x50 BoxCollider2D and a 60px config radius.
            new ArenaPropSpec { Key = "DivingBoard", TexturePath = TexDir + "/pool_party_13.png", SpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 50), ColliderRadiusPx = 60f, Type = ObstacleType.DivingBoard, ShadowScale = new Vector2(1.5f, 0.45f), ShadowOffsetPx = new Vector2(12, 30), ShadowAlpha = 0.22f },

            // Cooler (crop 16, BoxCollider2D 60x50; config radius 30).
            new ArenaPropSpec { Key = "Cooler", TexturePath = TexDir + "/pool_party_16.png", SpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 50), ColliderRadiusPx = 30f, Type = ObstacleType.Cooler, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },

            // --- Decor (no collider/obstacle) --------------------------------------------------
            new ArenaPropSpec { Key = "PalmTreePotted", TexturePath = TexDir + "/pool_party_00.png", SpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "PalmTreeTall",   TexturePath = TexDir + "/pool_party_01.png", SpriteScale = 0.6f,  Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 30), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "SideTable",      TexturePath = TexDir + "/pool_party_06.png", SpriteScale = 0.5f,  Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.2f },
        };

        // ======================================================================================
        //  Prop instances -- centered arena-local Unity positions (+X right, +Y up) and
        //  optional signed Unity Z rotations in degrees.
        // ======================================================================================
        private static readonly ArenaPropInstance[] Instances =
        {
            // === PoolArea (4 obstacle instances) ===
            new ArenaPropInstance("FlamingoFloat", "FlamingoFloat", -3.1640625f, 5.2083335f, -8.594367f),
            new ArenaPropInstance("DuckFloat", "DuckFloat", 4.7460938f, 3.125f, 5.729578f),
            new ArenaPropInstance("DivingBoard", "DivingBoard", -45.6811523f, 2.0833333f),
            new ArenaPropInstance("PoolLadder", "PoolLadder", 44.296875f, 0f),

            // === Lounging (12 instances: 10 obstacle [TikiBar x2, Lounger x2, LoungerAlt x2,
            // Umbrella x3, Cooler x1] + 2 decor [SideTable x2]) ===
            new ArenaPropInstance("TikiBar", "TikiBar1", -32.8271484f, 0f),
            new ArenaPropInstance("TikiBar", "TikiBar2", 33.4204102f, -2.0833333f, -17.1887341f),
            new ArenaPropInstance("Lounger", "Lounger1", -30.8496094f, 22.916666f),
            new ArenaPropInstance("Lounger", "Lounger2", 28.4765625f, 20.833334f, 11.459156f),
            new ArenaPropInstance("LoungerAlt", "LoungerAlt1", -28.8720703f, -26.041666f, -8.594367f),
            new ArenaPropInstance("LoungerAlt", "LoungerAlt2", 26.4990234f, -22.916666f),
            new ArenaPropInstance("Umbrella", "Umbrella1", -30.8496094f, 25f),
            new ArenaPropInstance("Umbrella", "Umbrella2", 28.4765625f, 22.916666f),
            new ArenaPropInstance("Umbrella", "Umbrella3", -1.1865234f, -31.25f),
            new ArenaPropInstance("SideTable", "SideTable1", -27.8833008f, 22.916666f),
            new ArenaPropInstance("SideTable", "SideTable2", 23.5327148f, 20.833334f),
            new ArenaPropInstance("Cooler", "Cooler", -32.8271484f, 17.708334f),

            // === Decorations grouping (8 instances: BeachBall x3, PalmTreeTall x2, PalmTreePotted x3) ===
            new ArenaPropInstance("PalmTreeTall", "PalmTall1", -40.7373047f, 31.25f),
            new ArenaPropInstance("PalmTreeTall", "PalmTall2", 40.3417969f, -31.25f),
            new ArenaPropInstance("PalmTreePotted", "PalmPotted1", -20.9619141f, 26.041666f),
            new ArenaPropInstance("PalmTreePotted", "PalmPotted2", 18.5888672f, 27.083334f),
            new ArenaPropInstance("PalmTreePotted", "PalmPotted3", -0.1977539f, -25f),
            new ArenaPropInstance("BeachBallBlue", "BeachBallBlue", -16.0180664f, 10.416667f),
            new ArenaPropInstance("BeachBallRed", "BeachBallRed", 13.6450195f, 8.333333f, -22.9183121f),
            new ArenaPropInstance("BeachBallYellow", "BeachBallYellow", -1.1865234f, -12.5f, 17.1887341f),
        };

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.PoolParty,
            Name = "PoolParty",
            Marker = "poolparty_arena_prefab_builder",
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
