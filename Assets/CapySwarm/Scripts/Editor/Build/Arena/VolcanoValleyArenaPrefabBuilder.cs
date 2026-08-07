using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors the Volcano Valley arena prefab, 23 nested prop prefab types, 34 placed instances, and its
    /// registry entry. The authored layout contains 16 obstacles and 18 decor props; sprite scales,
    /// collider dimensions, rotations, shadows, glows, and the flat background color are defined below.
    /// </summary>
    public static class VolcanoValleyArenaPrefabBuilder
    {
        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/VolcanoValley/Textures";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/VolcanoValley/Props";
        private const string VolcanoValleyPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/VolcanoValley.prefab";

        // The authored flat background color (0.239, 0.157, 0.090, 1) matches
        // Arenas.BaseArenas[VolcanoValley].BackgroundColorHex ("3d2817").
        private static readonly Color BackgroundColor = new Color(0.239f, 0.157f, 0.090f, 1f);

        // ======================================================================================
        //  Prop type table -- one entry per distinct authored Volcano Valley prop type.
        // ======================================================================================
        private static readonly ArenaPropSpec[] PropTypes =
        {
            // --- Obstacles: volcanic centerpieces ------------------------------------------------
            // Volcano (crop 06, circular radius=120) is the arena's largest obstacle.
            new ArenaPropSpec { Key = "Volcano", TexturePath = TexDir + "/volcano_06.png", SpriteScale = 0.65f, Shape = ColliderShape.Circle, ColliderRadiusPx = 120f, Type = ObstacleType.Volcano, ShadowScale = new Vector2(2.4f, 0.8f), ShadowOffsetPx = new Vector2(12, 60), ShadowAlpha = 0.3f },
            // VolcanoSmall uses a 70px-radius circle collider, about 2.05x its rendered long axis.
            new ArenaPropSpec { Key = "VolcanoSmall", TexturePath = TexDir + "/volcano_20.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 70f, Type = ObstacleType.Volcano, ShadowScale = new Vector2(1.4f, 0.5f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.26f },
            // VolcanoStump uses an 80px-radius circle collider, about 1.89x its rendered long axis.
            new ArenaPropSpec { Key = "VolcanoStump", TexturePath = TexDir + "/volcano_05.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 80f, Type = ObstacleType.Volcano, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.26f },

            // --- Obstacles: lava --------------------------------------------------------------------
            // LavaPoolLarge is a glowing obstacle with a 70px-radius circle collider.
            new ArenaPropSpec { Key = "LavaPoolLarge", TexturePath = TexDir + "/volcano_03.png", SpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 70f, Type = ObstacleType.LavaPool, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(10, 30), ShadowAlpha = 0.22f, HasGlow = true, GlowColor = new Color(1.0f, 0.4f, 0.0f, 0.6f), GlowNodeScale = 2.5f, PulseSpeed = 1.2f, PulseAmount = 0.3f },
            // LavaRiver (crop 14, BoxCollider2D 110x50; config radius 55) -- glowing obstacle;
            // Its collider is smaller than the rendered crop on both axes.
            new ArenaPropSpec { Key = "LavaRiver", TexturePath = TexDir + "/volcano_14.png", SpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(110, 50), ColliderRadiusPx = 55f, Type = ObstacleType.LavaRiver, ShadowScale = new Vector2(1.8f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.2f, HasGlow = true, GlowColor = new Color(1.0f, 0.4f, 0.0f, 0.6f), GlowNodeScale = 2.2f, PulseSpeed = 1.0f, PulseAmount = 0.25f },

            // --- Obstacles: rocks ---------------------------------------------------------------
            new ArenaPropSpec { Key = "RockLarge", TexturePath = TexDir + "/volcano_10.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 80f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.4f, 0.5f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.24f },
            new ArenaPropSpec { Key = "RockFormation", TexturePath = TexDir + "/volcano_11.png", SpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 85f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.6f, 0.6f), ShadowOffsetPx = new Vector2(10, 45), ShadowAlpha = 0.26f },
            new ArenaPropSpec { Key = "RockTerrain", TexturePath = TexDir + "/volcano_21.png", SpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 90f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.8f, 0.6f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.24f },
            new ArenaPropSpec { Key = "RockMedium", TexturePath = TexDir + "/volcano_09.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 60f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.1f, 0.45f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "RockBoulder", TexturePath = TexDir + "/volcano_15.png", SpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 65f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(8, 30), ShadowAlpha = 0.24f },

            // --- Obstacles: dead tree -------------------------------------------------------------
            new ArenaPropSpec { Key = "DeadTree", TexturePath = TexDir + "/volcano_12.png", SpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 30f, Type = ObstacleType.DeadTree, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 35), ShadowAlpha = 0.18f },

            // --- Decor (no collider/obstacle) -----------------------------------------------------
            // CrackedGround (crop 16) -- glowing decor (unlike NightMarket, glow node scale differs per prop).
            new ArenaPropSpec { Key = "CrackedGround", TexturePath = TexDir + "/volcano_16.png", SpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.14f, HasGlow = true, GlowColor = new Color(1.0f, 0.3f, 0.0f, 0.4f), GlowNodeScale = 2.8f, PulseSpeed = 0.8f, PulseAmount = 0.2f },
            new ArenaPropSpec { Key = "SulfurDeposit", TexturePath = TexDir + "/volcano_00.png", SpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(5, 15), ShadowAlpha = 0.14f },
            new ArenaPropSpec { Key = "SulfurPatch", TexturePath = TexDir + "/volcano_01.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.3f), ShadowOffsetPx = new Vector2(4, 10), ShadowAlpha = 0.12f },
            new ArenaPropSpec { Key = "Fissure", TexturePath = TexDir + "/volcano_02.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.4f), ShadowOffsetPx = new Vector2(4, 12), ShadowAlpha = 0.14f },
            new ArenaPropSpec { Key = "ObsidianShard", TexturePath = TexDir + "/volcano_04.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.25f), ShadowOffsetPx = new Vector2(3, 8), ShadowAlpha = 0.12f },
            // LavaSpout -- glowing decor.
            new ArenaPropSpec { Key = "LavaSpout", TexturePath = TexDir + "/volcano_17.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.3f), ShadowOffsetPx = new Vector2(4, 12), ShadowAlpha = 0.14f, HasGlow = true, GlowColor = new Color(1.0f, 0.4f, 0.0f, 0.5f), GlowNodeScale = 1.5f, PulseSpeed = 2.0f, PulseAmount = 0.4f },
            // EmberPatch -- glowing decor.
            new ArenaPropSpec { Key = "EmberPatch", TexturePath = TexDir + "/volcano_18.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.25f), ShadowOffsetPx = new Vector2(3, 8), ShadowAlpha = 0.1f, HasGlow = true, GlowColor = new Color(1.0f, 0.5f, 0.0f, 0.5f), GlowNodeScale = 1.2f, PulseSpeed = 1.8f, PulseAmount = 0.35f },
            new ArenaPropSpec { Key = "Crack", TexturePath = TexDir + "/volcano_19.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.3f), ShadowOffsetPx = new Vector2(3, 10), ShadowAlpha = 0.12f },
            new ArenaPropSpec { Key = "BoneFrag", TexturePath = TexDir + "/volcano_07.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.2f), ShadowOffsetPx = new Vector2(3, 6), ShadowAlpha = 0.1f },
            new ArenaPropSpec { Key = "SmallCrack", TexturePath = TexDir + "/volcano_08.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.3f, 0.2f), ShadowOffsetPx = new Vector2(2, 5), ShadowAlpha = 0.1f },
            new ArenaPropSpec { Key = "Pebbles", TexturePath = TexDir + "/volcano_13.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.3f, 0.15f), ShadowOffsetPx = new Vector2(2, 4), ShadowAlpha = 0.1f },
            new ArenaPropSpec { Key = "BoneScatter", TexturePath = TexDir + "/volcano_23.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.2f), ShadowOffsetPx = new Vector2(3, 5), ShadowAlpha = 0.1f },
        };

        // ======================================================================================
        //  Prop instances -- centered arena-local Unity positions (+X right, +Y up) and
        //  optional signed Unity Z rotations in degrees.
        // ======================================================================================
        private static readonly ArenaPropInstance[] Instances =
        {
            // === Volcanic (7 instances, all obstacle) ===
            new ArenaPropInstance("Volcano", "Volcano1", 0f, 25f),
            new ArenaPropInstance("VolcanoSmall", "VolcanoSmall1", -34.8046875f, -22.916666f),
            new ArenaPropInstance("VolcanoStump", "VolcanoStump1", 30.4541016f, 12.5f),
            new ArenaPropInstance("LavaPoolLarge", "LavaPool1", -13.0517578f, 2.0833333f),
            new ArenaPropInstance("LavaPoolLarge", "LavaPool2", 20.5664062f, -10.416667f),
            new ArenaPropInstance("LavaRiver", "LavaRiver1", -1.1865234f, -20.833334f, -8.594367f),
            new ArenaPropInstance("LavaRiver", "LavaRiver2", 33.4204102f, -26.041666f, 5.729578f),

            // === Terrain (9 instances, all obstacle) ===
            new ArenaPropInstance("RockLarge", "RockLarge1", -38.7597656f, 10.416667f),
            new ArenaPropInstance("RockFormation", "RockFormation1", 38.3642578f, -2.0833333f),
            new ArenaPropInstance("RockTerrain", "RockTerrain1", -22.9394531f, -12.5f),
            new ArenaPropInstance("RockMedium", "RockMedium1", 13.6450195f, 12.5f),
            new ArenaPropInstance("RockMedium", "RockMedium2", -16.0180664f, 20.833334f, -5.729578f),
            new ArenaPropInstance("RockBoulder", "Boulder1", 42.3193359f, 22.916666f),
            new ArenaPropInstance("RockBoulder", "Boulder2", 6.7236328f, -31.25f),
            new ArenaPropInstance("DeadTree", "DeadTree1", -42.7148438f, -10.416667f),
            new ArenaPropInstance("DeadTree", "DeadTree2", 18.5888672f, 26.041666f),

            // === Decorations (18 instances, all decor) ===
            new ArenaPropInstance("CrackedGround", "CrackedGround1", 0f, -5.2083335f),
            new ArenaPropInstance("CrackedGround", "CrackedGround2", -30.8496094f, -31.25f),
            new ArenaPropInstance("SulfurDeposit", "SulfurDeposit1", -9.0966797f, 15.625f),
            new ArenaPropInstance("SulfurDeposit", "SulfurDeposit2", 26.4990234f, -18.75f),
            new ArenaPropInstance("SulfurPatch", "SulfurPatch1", 8.7011719f, -2.0833333f),
            new ArenaPropInstance("SulfurPatch", "SulfurPatch2", -34.8046875f, 22.916666f),
            new ArenaPropInstance("Fissure", "Fissure1", -20.9619141f, -26.041666f, -17.1887341f),
            new ArenaPropInstance("ObsidianShard", "ObsidianShard1", -5.1416016f, -15.625f),
            new ArenaPropInstance("ObsidianShard", "ObsidianShard2", 35.3979492f, 5.2083335f),
            new ArenaPropInstance("LavaSpout", "LavaSpout1", 3.7573242f, 20.833334f),
            new ArenaPropInstance("LavaSpout", "LavaSpout2", -35.793457f, -4.1666665f),
            new ArenaPropInstance("EmberPatch", "EmberPatch1", 16.6113281f, -22.916666f),
            new ArenaPropInstance("EmberPatch", "EmberPatch2", -17.0068359f, -8.333333f),
            new ArenaPropInstance("Crack", "Crack1", 23.5327148f, 2.0833333f, 11.459156f),
            new ArenaPropInstance("BoneFrag", "BoneFrag1", 38.3642578f, -15.625f),
            new ArenaPropInstance("SmallCrack", "SmallCrack1", -40.7373047f, -26.041666f),
            new ArenaPropInstance("Pebbles", "Pebbles1", -6.1303711f, -31.25f),
            new ArenaPropInstance("BoneScatter", "BoneScatter1", 31.4428711f, 29.166666f),
        };

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.VolcanoValley,
            Name = "VolcanoValley",
            Marker = "volcanovalley_arena_prefab_builder",
            Background = BackgroundSpec.Flat(BackgroundColor),
            PropPrefabDir = PropPrefabDir,
            ArenaPrefabPath = VolcanoValleyPrefabPath,
            PropTypes = PropTypes,
            Instances = Instances,
        };

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild VolcanoValley Arena Prefab")]
        public static void RebuildMenu() => ArenaScaffold.RunMenu(Spec);

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll() => ArenaScaffold.RunHeadless(Spec);
    }
}
