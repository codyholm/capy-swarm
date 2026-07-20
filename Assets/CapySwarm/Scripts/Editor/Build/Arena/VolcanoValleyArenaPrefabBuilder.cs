using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class VolcanoValleyArenaPrefabBuilder
    {
        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 10f;

        private const float MinSpawnClearancePx = 300f;

        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/VolcanoValley/Textures";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/VolcanoValley/Props";
        private const string VolcanoValleyPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/VolcanoValley.prefab";

        private static readonly Color BackgroundColor = new Color(0.239f, 0.157f, 0.090f, 1f);

        private static readonly ArenaPropSpec[] PropTypes =
        {
            new ArenaPropSpec { Key = "Volcano", TexturePath = TexDir + "/volcano_06.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Circle, ColliderRadiusPx = 120f, Type = ObstacleType.Volcano, ShadowScale = new Vector2(2.4f, 0.8f), ShadowOffsetPx = new Vector2(12, 60), ShadowAlpha = 0.3f },
            // VolcanoSmall (crop 20, CircleShape2D radius=70) -- see class doc, most extreme oversize mismatch (~2.05x).
            new ArenaPropSpec { Key = "VolcanoSmall", TexturePath = TexDir + "/volcano_20.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 70f, Type = ObstacleType.Volcano, ShadowScale = new Vector2(1.4f, 0.5f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.26f },
            // VolcanoStump (crop 05, CircleShape2D radius=80) -- ~1.89x oversize, see class doc.
            new ArenaPropSpec { Key = "VolcanoStump", TexturePath = TexDir + "/volcano_05.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 80f, Type = ObstacleType.Volcano, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.26f },

            // --- Obstacles: lava --------------------------------------------------------------------
            // LavaPoolLarge (crop 03, CircleShape2D radius=70) -- glowing obstacle, a first (see class doc).
            new ArenaPropSpec { Key = "LavaPoolLarge", TexturePath = TexDir + "/volcano_03.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 70f, Type = ObstacleType.LavaPool, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(10, 30), ShadowAlpha = 0.22f, HasGlow = true, GlowColor = new Color(1.0f, 0.4f, 0.0f, 0.6f), GlowNodeScale = 2.5f, PulseSpeed = 1.2f, PulseAmount = 0.3f },
            // LavaRiver (crop 14, RectangleShape2D 110x50 -> BoxCollider2D 110x50; config radius 55) -- glowing obstacle;
            // collider notably SMALLER than the rendered crop on both axes, see class doc.
            new ArenaPropSpec { Key = "LavaRiver", TexturePath = TexDir + "/volcano_14.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(110, 50), ColliderRadiusPx = 55f, Type = ObstacleType.LavaRiver, ShadowScale = new Vector2(1.8f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.2f, HasGlow = true, GlowColor = new Color(1.0f, 0.4f, 0.0f, 0.6f), GlowNodeScale = 2.2f, PulseSpeed = 1.0f, PulseAmount = 0.25f },

            // --- Obstacles: rocks ---------------------------------------------------------------
            new ArenaPropSpec { Key = "RockLarge", TexturePath = TexDir + "/volcano_10.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 80f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.4f, 0.5f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.24f },
            new ArenaPropSpec { Key = "RockFormation", TexturePath = TexDir + "/volcano_11.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 85f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.6f, 0.6f), ShadowOffsetPx = new Vector2(10, 45), ShadowAlpha = 0.26f },
            new ArenaPropSpec { Key = "RockTerrain", TexturePath = TexDir + "/volcano_21.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 90f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.8f, 0.6f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.24f },
            new ArenaPropSpec { Key = "RockMedium", TexturePath = TexDir + "/volcano_09.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 60f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.1f, 0.45f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "RockBoulder", TexturePath = TexDir + "/volcano_15.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 65f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(8, 30), ShadowAlpha = 0.24f },

            // --- Obstacles: dead tree -------------------------------------------------------------
            new ArenaPropSpec { Key = "DeadTree", TexturePath = TexDir + "/volcano_12.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 30f, Type = ObstacleType.DeadTree, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 35), ShadowAlpha = 0.18f },

            // --- Decor (no collider/obstacle) -----------------------------------------------------
            // CrackedGround (crop 16) -- glowing decor (unlike NightMarket, glow node scale differs per prop).
            new ArenaPropSpec { Key = "CrackedGround", TexturePath = TexDir + "/volcano_16.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.14f, HasGlow = true, GlowColor = new Color(1.0f, 0.3f, 0.0f, 0.4f), GlowNodeScale = 2.8f, PulseSpeed = 0.8f, PulseAmount = 0.2f },
            new ArenaPropSpec { Key = "SulfurDeposit", TexturePath = TexDir + "/volcano_00.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(5, 15), ShadowAlpha = 0.14f },
            new ArenaPropSpec { Key = "SulfurPatch", TexturePath = TexDir + "/volcano_01.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.3f), ShadowOffsetPx = new Vector2(4, 10), ShadowAlpha = 0.12f },
            new ArenaPropSpec { Key = "Fissure", TexturePath = TexDir + "/volcano_02.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.4f), ShadowOffsetPx = new Vector2(4, 12), ShadowAlpha = 0.14f },
            new ArenaPropSpec { Key = "ObsidianShard", TexturePath = TexDir + "/volcano_04.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.25f), ShadowOffsetPx = new Vector2(3, 8), ShadowAlpha = 0.12f },
            // LavaSpout -- glowing decor.
            new ArenaPropSpec { Key = "LavaSpout", TexturePath = TexDir + "/volcano_17.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.3f), ShadowOffsetPx = new Vector2(4, 12), ShadowAlpha = 0.14f, HasGlow = true, GlowColor = new Color(1.0f, 0.4f, 0.0f, 0.5f), GlowNodeScale = 1.5f, PulseSpeed = 2.0f, PulseAmount = 0.4f },
            // EmberPatch -- glowing decor.
            new ArenaPropSpec { Key = "EmberPatch", TexturePath = TexDir + "/volcano_18.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.25f), ShadowOffsetPx = new Vector2(3, 8), ShadowAlpha = 0.1f, HasGlow = true, GlowColor = new Color(1.0f, 0.5f, 0.0f, 0.5f), GlowNodeScale = 1.2f, PulseSpeed = 1.8f, PulseAmount = 0.35f },
            new ArenaPropSpec { Key = "Crack", TexturePath = TexDir + "/volcano_19.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.3f), ShadowOffsetPx = new Vector2(3, 10), ShadowAlpha = 0.12f },
            new ArenaPropSpec { Key = "BoneFrag", TexturePath = TexDir + "/volcano_07.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.2f), ShadowOffsetPx = new Vector2(3, 6), ShadowAlpha = 0.1f },
            new ArenaPropSpec { Key = "SmallCrack", TexturePath = TexDir + "/volcano_08.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.3f, 0.2f), ShadowOffsetPx = new Vector2(2, 5), ShadowAlpha = 0.1f },
            new ArenaPropSpec { Key = "Pebbles", TexturePath = TexDir + "/volcano_13.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.3f, 0.15f), ShadowOffsetPx = new Vector2(2, 4), ShadowAlpha = 0.1f },
            new ArenaPropSpec { Key = "BoneScatter", TexturePath = TexDir + "/volcano_23.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.2f), ShadowOffsetPx = new Vector2(3, 5), ShadowAlpha = 0.1f },
        };

        private static readonly ArenaPropInstance[] Instances =
        {
            // === Volcanic (7 instances, all obstacle) ===
            new ArenaPropInstance("Volcano", "Volcano1", 512, 160),
            new ArenaPropInstance("VolcanoSmall", "VolcanoSmall1", 160, 620),
            new ArenaPropInstance("VolcanoStump", "VolcanoStump1", 820, 280),
            new ArenaPropInstance("LavaPoolLarge", "LavaPool1", 380, 380),
            new ArenaPropInstance("LavaPoolLarge", "LavaPool2", 720, 500),
            new ArenaPropInstance("LavaRiver", "LavaRiver1", 500, 600, 0.15f),
            new ArenaPropInstance("LavaRiver", "LavaRiver2", 850, 650, -0.1f),

            // === Terrain (9 instances, all obstacle) ===
            new ArenaPropInstance("RockLarge", "RockLarge1", 120, 300),
            new ArenaPropInstance("RockFormation", "RockFormation1", 900, 420),
            new ArenaPropInstance("RockTerrain", "RockTerrain1", 280, 520),
            new ArenaPropInstance("RockMedium", "RockMedium1", 650, 280),
            new ArenaPropInstance("RockMedium", "RockMedium2", 350, 200, 0.1f),
            new ArenaPropInstance("RockBoulder", "Boulder1", 940, 180),
            new ArenaPropInstance("RockBoulder", "Boulder2", 580, 700),
            new ArenaPropInstance("DeadTree", "DeadTree1", 80, 500),
            new ArenaPropInstance("DeadTree", "DeadTree2", 700, 150),

            // === Decorations (18 instances, all decor) ===
            new ArenaPropInstance("CrackedGround", "CrackedGround1", 512, 450),
            new ArenaPropInstance("CrackedGround", "CrackedGround2", 200, 700),
            new ArenaPropInstance("SulfurDeposit", "SulfurDeposit1", 420, 250),
            new ArenaPropInstance("SulfurDeposit", "SulfurDeposit2", 780, 580),
            new ArenaPropInstance("SulfurPatch", "SulfurPatch1", 600, 420),
            new ArenaPropInstance("SulfurPatch", "SulfurPatch2", 160, 180),
            new ArenaPropInstance("Fissure", "Fissure1", 300, 650, 0.3f),
            new ArenaPropInstance("ObsidianShard", "ObsidianShard1", 460, 550),
            new ArenaPropInstance("ObsidianShard", "ObsidianShard2", 870, 350),
            new ArenaPropInstance("LavaSpout", "LavaSpout1", 550, 200),
            new ArenaPropInstance("LavaSpout", "LavaSpout2", 150, 440),
            new ArenaPropInstance("EmberPatch", "EmberPatch1", 680, 620),
            new ArenaPropInstance("EmberPatch", "EmberPatch2", 340, 480),
            new ArenaPropInstance("Crack", "Crack1", 750, 380, -0.2f),
            new ArenaPropInstance("BoneFrag", "BoneFrag1", 900, 550),
            new ArenaPropInstance("SmallCrack", "SmallCrack1", 100, 650),
            new ArenaPropInstance("Pebbles", "Pebbles1", 450, 700),
            new ArenaPropInstance("BoneScatter", "BoneScatter1", 830, 120),
        };

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.VolcanoValley,
            Name = "VolcanoValley",
            Marker = "volcanovalley_arena_prefab_builder",
            authoredCenter = authoredCenter,
            MaxStretch = MaxStretch,
            MinSpawnClearancePx = MinSpawnClearancePx,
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
