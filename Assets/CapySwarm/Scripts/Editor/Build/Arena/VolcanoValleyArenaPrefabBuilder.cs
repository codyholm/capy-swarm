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
            // === Broken caldera ring and lava crossings (7 obstacle instances) ===
            new ArenaPropInstance("Volcano", "Volcano1", 0f, 37f),
            new ArenaPropInstance("VolcanoSmall", "VolcanoSmall1", -30f, -28f),
            new ArenaPropInstance("VolcanoStump", "VolcanoStump1", 31f, 27f),
            new ArenaPropInstance("LavaPoolLarge", "LavaPool1", -27f, 22f),
            new ArenaPropInstance("LavaPoolLarge", "LavaPool2", 28f, 9f),
            new ArenaPropInstance("LavaRiver", "LavaRiver1", 20f, -30f, -15f),
            new ArenaPropInstance("LavaRiver", "LavaRiver2", 35f, -22f, 8f),

            // === Rocky outer ring and circulation gaps (9 obstacle instances) ===
            new ArenaPropInstance("RockLarge", "RockLarge1", -39f, 13f),
            new ArenaPropInstance("RockFormation", "RockFormation1", 40f, 2f),
            new ArenaPropInstance("RockTerrain", "RockTerrain1", -24f, -10f),
            new ArenaPropInstance("RockMedium", "RockMedium1", 15f, 20f),
            new ArenaPropInstance("RockMedium", "RockMedium2", -18f, 31f, -6f),
            new ArenaPropInstance("RockBoulder", "Boulder1", 42f, 30f),
            new ArenaPropInstance("RockBoulder", "Boulder2", 4f, -38f),
            new ArenaPropInstance("DeadTree", "DeadTree1", -43f, -7f),
            new ArenaPropInstance("DeadTree", "DeadTree2", 19f, 35f),

            // === Geological route cues and basin details (18 decor instances) ===
            new ArenaPropInstance("CrackedGround", "CrackedGround1", -12f, 11f),
            new ArenaPropInstance("CrackedGround", "CrackedGround2", -35f, -34f),
            new ArenaPropInstance("SulfurDeposit", "SulfurDeposit1", -10f, 25f),
            new ArenaPropInstance("SulfurDeposit", "SulfurDeposit2", 31f, -13f),
            new ArenaPropInstance("SulfurPatch", "SulfurPatch1", 17f, -4f),
            new ArenaPropInstance("SulfurPatch", "SulfurPatch2", -36f, 27f),
            new ArenaPropInstance("Fissure", "Fissure1", -20f, -23f, -17f),
            new ArenaPropInstance("ObsidianShard", "ObsidianShard1", -8f, -17f),
            new ArenaPropInstance("ObsidianShard", "ObsidianShard2", 38f, 8f),
            new ArenaPropInstance("LavaSpout", "LavaSpout1", 5f, 26f),
            new ArenaPropInstance("LavaSpout", "LavaSpout2", -35f, -1f),
            new ArenaPropInstance("EmberPatch", "EmberPatch1", 14f, -25f),
            new ArenaPropInstance("EmberPatch", "EmberPatch2", -19f, -10f),
            new ArenaPropInstance("Crack", "Crack1", 23f, 14f, 11f),
            new ArenaPropInstance("BoneFrag", "BoneFrag1", 40f, -12f),
            new ArenaPropInstance("SmallCrack", "SmallCrack1", -40f, -24f),
            new ArenaPropInstance("Pebbles", "Pebbles1", -6f, -35f),
            new ArenaPropInstance("BoneScatter", "BoneScatter1", 32f, 36f),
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
