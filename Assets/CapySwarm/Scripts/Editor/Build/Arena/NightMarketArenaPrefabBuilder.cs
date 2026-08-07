using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors the Night Market arena prefab, nested prop prefabs, 24 placed instances, and its registry
    /// entry. The authored layout contains 13 obstacles and 11 decor props; sprite scales, collider
    /// dimensions, rotations, shadows, glows, and the flat background color are defined below.
    /// </summary>
    public static class NightMarketArenaPrefabBuilder
    {
        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/NightMarket/Textures";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/NightMarket/Props";
        private const string NightMarketPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/NightMarket.prefab";

        // The authored flat background color (0.102, 0.102, 0.180, 1) matches
        // Arenas.BaseArenas[NightMarket].BackgroundColorHex ("1a1a2e").
        private static readonly Color BackgroundColor = new Color(0.102f, 0.102f, 0.180f, 1f);

        // ======================================================================================
        //  Prop type table — one entry per distinct authored Night Market prop type.
        // ======================================================================================
        private static readonly ArenaPropSpec[] PropTypes =
        {
            // --- Obstacles --------------------------------------------------------------------

            // TraditionalGate (crop 02, 194x197px @ 0.6 = ~116x118px rendered):
            // BoxCollider2D 140x100; config radius = 70 (half the longer dimension).
            new ArenaPropSpec { Key = "Gate", TexturePath = TexDir + "/night_market_02.png", SpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(140, 100), ColliderRadiusPx = 70f, Type = ObstacleType.Gate, ShadowScale = new Vector2(2.0f, 0.5f), ShadowOffsetPx = new Vector2(10, 45), ShadowAlpha = 0.22f },

            // Food stalls (all BoxCollider2D 120x80; config radius = 60):
            // 3 distinct crops/textures sharing the same collider footprint.
            new ArenaPropSpec { Key = "FoodStall",     TexturePath = TexDir + "/night_market_03.png", SpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 80), ColliderRadiusPx = 60f, Type = ObstacleType.Stall, ShadowScale = new Vector2(1.6f, 0.45f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "FoodStallAlt",  TexturePath = TexDir + "/night_market_04.png", SpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 80), ColliderRadiusPx = 60f, Type = ObstacleType.Stall, ShadowScale = new Vector2(1.6f, 0.45f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "FoodStallAlt2", TexturePath = TexDir + "/night_market_05.png", SpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 80), ColliderRadiusPx = 60f, Type = ObstacleType.Stall, ShadowScale = new Vector2(1.6f, 0.45f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },

            // Barrel (crop 06, 36x62px @ 0.6 = ~22x37px rendered): circular radius=45 --
            // The collider is more than twice the rendered visual footprint.
            new ArenaPropSpec { Key = "Barrel", TexturePath = TexDir + "/night_market_06.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 45f, Type = ObstacleType.Barrel, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },

            // CrateStack (crop 07, 143x149px @ 0.6 = ~86x89px rendered): BoxCollider2D 80x80 --
            // reasonably matched. Config radius = 40 (half the longer dim, 80).
            new ArenaPropSpec { Key = "CrateStack", TexturePath = TexDir + "/night_market_07.png", SpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(80, 80), ColliderRadiusPx = 40f, Type = ObstacleType.Crate, ShadowScale = new Vector2(1.1f, 0.45f), ShadowOffsetPx = new Vector2(8, 30), ShadowAlpha = 0.2f },

            // TakoyakiGrill (crop 09, 119x122px @ 0.6 = ~71x73px rendered): circular radius=50 --
            // Collider is moderately larger than the rendered visual footprint.
            new ArenaPropSpec { Key = "TakoyakiGrill", TexturePath = TexDir + "/night_market_09.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.CookingStation, ShadowScale = new Vector2(1.1f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },

            // DumplingSteamer (crop 10, 202x262px @ 0.6 = ~121x157px rendered): circular
            // radius=50 -- collider smaller than visual (typical: footprint narrower than full sprite
            // height), no mismatch flagged.
            new ArenaPropSpec { Key = "DumplingSteamer", TexturePath = TexDir + "/night_market_10.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.CookingStation, ShadowScale = new Vector2(1.1f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },

            // FoodCart (crop 11, 278x231px @ 0.6 = ~167x139px rendered): BoxCollider2D 100x70 --
            // collider smaller than visual (cart's wheels/handle extend visual bounds beyond its
            // footprint), no mismatch flagged. Config radius = 50 (half the longer dim, 100).
            new ArenaPropSpec { Key = "FoodCart", TexturePath = TexDir + "/night_market_11.png", SpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 70), ColliderRadiusPx = 50f, Type = ObstacleType.Cart, ShadowScale = new Vector2(1.4f, 0.45f), ShadowOffsetPx = new Vector2(10, 32), ShadowAlpha = 0.22f },

            // --- Decor (no collider/obstacle) --------------------------------------------------

            // StreetLamp (crop 01) + Lantern (crop 00): both warm-orange glow. GlowNodeScale=2.0 /
            // Glow props uniformly use PulseSpeed 1.5 and PulseAmount 0.3.
            new ArenaPropSpec { Key = "StreetLamp", TexturePath = TexDir + "/night_market_01.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(6, 22), ShadowAlpha = 0.18f, HasGlow = true, GlowColor = new Color(1.0f, 0.533f, 0.2f, 0.6f), GlowNodeScale = 2.0f, PulseSpeed = 1.5f, PulseAmount = 0.3f },
            new ArenaPropSpec { Key = "Lantern", TexturePath = TexDir + "/night_market_00.png", SpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.6f, 0.3f), ShadowOffsetPx = new Vector2(5, 18), ShadowAlpha = 0.16f, HasGlow = true, GlowColor = new Color(1.0f, 0.533f, 0.2f, 0.6f), GlowNodeScale = 2.0f, PulseSpeed = 1.5f, PulseAmount = 0.3f },
            // LanternAlt (crop 12, shared with Banner below) -- red glow variant.
            new ArenaPropSpec { Key = "LanternAlt", TexturePath = TexDir + "/night_market_12.png", SpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.6f, 0.3f), ShadowOffsetPx = new Vector2(5, 18), ShadowAlpha = 0.16f, HasGlow = true, GlowColor = new Color(1.0f, 0.2f, 0.2f, 0.5f), GlowNodeScale = 2.0f, PulseSpeed = 1.5f, PulseAmount = 0.3f },

            // RamenBowl (crop 08): no glow.
            new ArenaPropSpec { Key = "RamenBowl", TexturePath = TexDir + "/night_market_08.png", SpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.3f), ShadowOffsetPx = new Vector2(5, 15), ShadowAlpha = 0.15f },
            // Banner (crop 12, shared with LanternAlt above) -- no glow.
            new ArenaPropSpec { Key = "Banner", TexturePath = TexDir + "/night_market_12.png", SpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.0f, 0.25f), ShadowOffsetPx = new Vector2(5, 12), ShadowAlpha = 0.12f },
        };

        // ======================================================================================
        //  Prop instances -- centered arena-local Unity positions (+X right, +Y up) and
        //  optional signed Unity Z rotations in degrees.
        // ======================================================================================
        private static readonly ArenaPropInstance[] Instances =
        {
            // === Stalls (9 obstacle instances) ===
            new ArenaPropInstance("Gate", "Gate1", 0f, 33.3333321f),
            new ArenaPropInstance("FoodStall", "FoodStall1", -38.7597656f, 12.5f, -2.864789f),
            new ArenaPropInstance("FoodStallAlt", "FoodStallAlt1", -38.7597656f, -4.1666665f),
            new ArenaPropInstance("FoodStall", "FoodStall2", 38.3642578f, 10.416667f, 2.864789f),
            new ArenaPropInstance("FoodStallAlt2", "FoodStallAlt2_1", 38.3642578f, -8.333333f),
            new ArenaPropInstance("FoodStallAlt", "FoodStallAlt1_2", -30.8496094f, -29.166666f, -5.729578f),
            new ArenaPropInstance("FoodCart", "FoodCart1", 30.4541016f, 25f, 4.5836625f),
            new ArenaPropInstance("TakoyakiGrill", "TakoyakiGrill1", -20.9619141f, -16.666666f),
            new ArenaPropInstance("DumplingSteamer", "DumplingSteamer1", 20.5664062f, -20.833334f),

            // === Lighting (7 decor instances) ===
            new ArenaPropInstance("StreetLamp", "StreetLamp1", -1.1865234f, 20.833334f),
            new ArenaPropInstance("StreetLamp", "StreetLamp2", -1.1865234f, -20.833334f),
            new ArenaPropInstance("Lantern", "Lantern1", -22.9394531f, 27.083334f),
            new ArenaPropInstance("Lantern", "Lantern2", 21.5551758f, 27.083334f),
            new ArenaPropInstance("Lantern", "Lantern3", -40.7373047f, -18.75f),
            new ArenaPropInstance("LanternAlt", "LanternAlt1", 40.3417969f, 31.25f),
            new ArenaPropInstance("LanternAlt", "LanternAlt2", -42.7148438f, 27.083334f),

            // === Decorations (8 instances: 4 obstacle Barrel/CrateStack, 4 decor RamenBowl/Banner) ===
            new ArenaPropInstance("Barrel", "Barrel1", 30.4541016f, -29.166666f),
            new ArenaPropInstance("Barrel", "Barrel2", -44.6923828f, 4.1666665f),
            new ArenaPropInstance("CrateStack", "CrateStack1", 42.3193359f, -26.041666f, -8.594367f),
            new ArenaPropInstance("CrateStack", "CrateStack2", -44.6923828f, -29.166666f),
            new ArenaPropInstance("RamenBowl", "RamenBowl1", -11.0742188f, 5.2083335f),
            new ArenaPropInstance("RamenBowl", "RamenBowl2", 13.6450195f, -5.2083335f),
            new ArenaPropInstance("Banner", "Banner1", -16.0180664f, 33.3333321f),
            new ArenaPropInstance("Banner", "Banner2", 16.6113281f, 33.3333321f),
        };

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.NightMarket,
            Name = "NightMarket",
            Marker = "nightmarket_arena_prefab_builder",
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
