using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class NightMarketArenaPrefabBuilder
    {
        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 10f;

        private const float MinSpawnClearancePx = 280f;

        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/NightMarket/Textures";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/NightMarket/Props";
        private const string NightMarketPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/NightMarket.prefab";

        private static readonly Color BackgroundColor = new Color(0.102f, 0.102f, 0.180f, 1f);

        private static readonly ArenaPropSpec[] PropTypes =
        {
            // --- Obstacles (StaticBody2D, collision_layer=1 collision_mask=0, groups=["obstacle"]) ---

            // TraditionalGate (crop 02, 194x197px @ 0.6 = ~116x118px rendered): RectangleShape2D
            // 140x100 -> BoxCollider2D 140x100; config radius = 70 (half the longer dim, 140).
            new ArenaPropSpec { Key = "Gate", TexturePath = TexDir + "/night_market_02.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(140, 100), ColliderRadiusPx = 70f, Type = ObstacleType.Gate, ShadowScale = new Vector2(2.0f, 0.5f), ShadowOffsetPx = new Vector2(10, 45), ShadowAlpha = 0.22f },

            // Food stalls (all RectangleShape2D 120x80 -> BoxCollider2D 120x80; config radius = 60):
            // 3 distinct crops/textures sharing the same collider footprint.
            new ArenaPropSpec { Key = "FoodStall",     TexturePath = TexDir + "/night_market_03.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 80), ColliderRadiusPx = 60f, Type = ObstacleType.Stall, ShadowScale = new Vector2(1.6f, 0.45f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "FoodStallAlt",  TexturePath = TexDir + "/night_market_04.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 80), ColliderRadiusPx = 60f, Type = ObstacleType.Stall, ShadowScale = new Vector2(1.6f, 0.45f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "FoodStallAlt2", TexturePath = TexDir + "/night_market_05.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 80), ColliderRadiusPx = 60f, Type = ObstacleType.Stall, ShadowScale = new Vector2(1.6f, 0.45f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },

            // Barrel (crop 06, 36x62px @ 0.6 = ~22x37px rendered): CircleShape2D radius=45 --
            // see class doc "NUMBERED SPRITESHEET CROPS", the most extreme scale mismatch found
            // (collider more than 2x the visual footprint). Retained as authored.
            new ArenaPropSpec { Key = "Barrel", TexturePath = TexDir + "/night_market_06.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 45f, Type = ObstacleType.Barrel, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },

            // CrateStack (crop 07, 143x149px @ 0.6 = ~86x89px rendered): RectangleShape2D 80x80 --
            // reasonably matched. Config radius = 40 (half the longer dim, 80).
            new ArenaPropSpec { Key = "CrateStack", TexturePath = TexDir + "/night_market_07.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(80, 80), ColliderRadiusPx = 40f, Type = ObstacleType.Crate, ShadowScale = new Vector2(1.1f, 0.45f), ShadowOffsetPx = new Vector2(8, 30), ShadowAlpha = 0.2f },

            // TakoyakiGrill (crop 09, 119x122px @ 0.6 = ~71x73px rendered): CircleShape2D radius=50 --
            // moderately oversized vs. visual (see class doc "NUMBERED SPRITESHEET CROPS").
            new ArenaPropSpec { Key = "TakoyakiGrill", TexturePath = TexDir + "/night_market_09.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.CookingStation, ShadowScale = new Vector2(1.1f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },

            // DumplingSteamer (crop 10, 202x262px @ 0.6 = ~121x157px rendered): CircleShape2D
            // radius=50 -- collider smaller than visual (typical: footprint narrower than full sprite
            // height), no mismatch flagged.
            new ArenaPropSpec { Key = "DumplingSteamer", TexturePath = TexDir + "/night_market_10.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.CookingStation, ShadowScale = new Vector2(1.1f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },

            // FoodCart (crop 11, 278x231px @ 0.6 = ~167x139px rendered): RectangleShape2D 100x70 --
            // collider smaller than visual (cart's wheels/handle extend visual bounds beyond its
            // footprint), no mismatch flagged. Config radius = 50 (half the longer dim, 100).
            new ArenaPropSpec { Key = "FoodCart", TexturePath = TexDir + "/night_market_11.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 70), ColliderRadiusPx = 50f, Type = ObstacleType.Cart, ShadowScale = new Vector2(1.4f, 0.45f), ShadowOffsetPx = new Vector2(10, 32), ShadowAlpha = 0.22f },

            // --- Decor (no collider/obstacle) --------------------------------------------------

            // StreetLamp (crop 01) + Lantern (crop 00): both warm-orange glow. GlowNodeScale=2.0 /
            // PulseSpeed=1.5 / PulseAmount=0.3 uniformly here -- see class doc "GLOW DECOR".
            new ArenaPropSpec { Key = "StreetLamp", TexturePath = TexDir + "/night_market_01.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(6, 22), ShadowAlpha = 0.18f, HasGlow = true, GlowColor = new Color(1.0f, 0.533f, 0.2f, 0.6f), GlowNodeScale = 2.0f, PulseSpeed = 1.5f, PulseAmount = 0.3f },
            new ArenaPropSpec { Key = "Lantern", TexturePath = TexDir + "/night_market_00.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.6f, 0.3f), ShadowOffsetPx = new Vector2(5, 18), ShadowAlpha = 0.16f, HasGlow = true, GlowColor = new Color(1.0f, 0.533f, 0.2f, 0.6f), GlowNodeScale = 2.0f, PulseSpeed = 1.5f, PulseAmount = 0.3f },
            // LanternAlt (crop 12, shared with Banner below) -- red glow variant.
            new ArenaPropSpec { Key = "LanternAlt", TexturePath = TexDir + "/night_market_12.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.6f, 0.3f), ShadowOffsetPx = new Vector2(5, 18), ShadowAlpha = 0.16f, HasGlow = true, GlowColor = new Color(1.0f, 0.2f, 0.2f, 0.5f), GlowNodeScale = 2.0f, PulseSpeed = 1.5f, PulseAmount = 0.3f },

            // RamenBowl (crop 08): no glow.
            new ArenaPropSpec { Key = "RamenBowl", TexturePath = TexDir + "/night_market_08.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.3f), ShadowOffsetPx = new Vector2(5, 15), ShadowAlpha = 0.15f },
            // Banner (crop 12, shared with LanternAlt above) -- no glow.
            new ArenaPropSpec { Key = "Banner", TexturePath = TexDir + "/night_market_12.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.0f, 0.25f), ShadowOffsetPx = new Vector2(5, 12), ShadowAlpha = 0.12f },
        };

        private static readonly ArenaPropInstance[] Instances =
        {
            // === Stalls (9 obstacle instances) ===
            new ArenaPropInstance("Gate", "Gate1", 512, 80),
            new ArenaPropInstance("FoodStall", "FoodStall1", 120, 280, 0.05f),
            new ArenaPropInstance("FoodStallAlt", "FoodStallAlt1", 120, 440),
            new ArenaPropInstance("FoodStall", "FoodStall2", 900, 300, -0.05f),
            new ArenaPropInstance("FoodStallAlt2", "FoodStallAlt2_1", 900, 480),
            new ArenaPropInstance("FoodStallAlt", "FoodStallAlt1_2", 200, 680, 0.1f),
            new ArenaPropInstance("FoodCart", "FoodCart1", 820, 160, -0.08f),
            new ArenaPropInstance("TakoyakiGrill", "TakoyakiGrill1", 300, 560),
            new ArenaPropInstance("DumplingSteamer", "DumplingSteamer1", 720, 600),

            // === Lighting (7 decor instances) ===
            new ArenaPropInstance("StreetLamp", "StreetLamp1", 500, 200),
            new ArenaPropInstance("StreetLamp", "StreetLamp2", 500, 600),
            new ArenaPropInstance("Lantern", "Lantern1", 280, 140),
            new ArenaPropInstance("Lantern", "Lantern2", 730, 140),
            new ArenaPropInstance("Lantern", "Lantern3", 100, 580),
            new ArenaPropInstance("LanternAlt", "LanternAlt1", 920, 100),
            new ArenaPropInstance("LanternAlt", "LanternAlt2", 80, 140),

            // === Decorations (8 instances: 4 obstacle Barrel/CrateStack, 4 decor RamenBowl/Banner) ===
            new ArenaPropInstance("Barrel", "Barrel1", 820, 680),
            new ArenaPropInstance("Barrel", "Barrel2", 60, 360),
            new ArenaPropInstance("CrateStack", "CrateStack1", 940, 650, 0.15f),
            new ArenaPropInstance("CrateStack", "CrateStack2", 60, 680),
            new ArenaPropInstance("RamenBowl", "RamenBowl1", 400, 350),
            new ArenaPropInstance("RamenBowl", "RamenBowl2", 650, 450),
            new ArenaPropInstance("Banner", "Banner1", 350, 80),
            new ArenaPropInstance("Banner", "Banner2", 680, 80),
        };

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.NightMarket,
            Name = "NightMarket",
            Marker = "nightmarket_arena_prefab_builder",
            authoredCenter = authoredCenter,
            MaxStretch = MaxStretch,
            MinSpawnClearancePx = MinSpawnClearancePx,
            Background = BackgroundSpec.Flat(BackgroundColor),
            PropPrefabDir = PropPrefabDir,
            ArenaPrefabPath = NightMarketPrefabPath,
            PropTypes = PropTypes,
            Instances = Instances,
        };

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild NightMarket Arena Prefab")]
        public static void RebuildMenu() => ArenaScaffold.RunMenu(Spec);

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll() => ArenaScaffold.RunHeadless(Spec);
    }
}
