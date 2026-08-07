using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors the Backrooms arena prefab, 26 nested prop prefab types, 36 placed instances, and its
    /// registry entry. The authored layout contains 19 obstacles and 17 decor props; sprite scales,
    /// collider dimensions, rotations, shadows, and the flat background color are defined below.
    /// </summary>
    public static class BackroomsArenaPrefabBuilder
    {
        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/Backrooms/Textures";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/Backrooms/Props";
        private const string BackroomsPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Backrooms.prefab";

        // The authored flat background color (0.886, 0.831, 0.420, 1) matches
        // Arenas.BaseArenas[Backrooms].BackgroundColorHex ("e2d46b") exactly. This static builder
        // authors that flat base color; ArenaFillBackground applies the tiled carpet and grid at runtime.
        private static readonly Color BackgroundColor = new Color(0.886f, 0.831f, 0.420f, 1f);

        // ======================================================================================
        //  Prop type table -- one entry per distinct authored Backrooms prop type.
        // ======================================================================================
        private static readonly ArenaPropSpec[] PropTypes =
        {
            // --- Obstacles: office ----------------------------------------------------------------
            new ArenaPropSpec { Key = "Desk", TexturePath = TexDir + "/backrooms_12.png", SpriteScale = 0.65f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 70), ColliderRadiusPx = 50f, Type = ObstacleType.Desk, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(9, 22), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "SmallDesk", TexturePath = TexDir + "/backrooms_01.png", SpriteScale = 0.65f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(80, 50), ColliderRadiusPx = 40f, Type = ObstacleType.Desk, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "OfficeChair", TexturePath = TexDir + "/backrooms_28.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.OfficeChair, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "OfficeChairAlt", TexturePath = TexDir + "/backrooms_37.png", SpriteScale = 0.65f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.OfficeChair, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "FilingCabinet", TexturePath = TexDir + "/backrooms_49.png", SpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.FilingCabinet, ShadowScale = new Vector2(1.0f, 0.45f), ShadowOffsetPx = new Vector2(8, 35), ShadowAlpha = 0.24f },
            new ArenaPropSpec { Key = "CRTMonitor", TexturePath = TexDir + "/backrooms_50.png", SpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(90, 80), ColliderRadiusPx = 45f, Type = ObstacleType.Monitor, ShadowScale = new Vector2(1.3f, 0.45f), ShadowOffsetPx = new Vector2(9, 30), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "PaperStack", TexturePath = TexDir + "/backrooms_52.png", SpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 40), ColliderRadiusPx = 25f, Type = ObstacleType.PaperStack, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "DeskLamp", TexturePath = TexDir + "/backrooms_25.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 35f, Type = ObstacleType.DeskLamp, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(7, 25), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "BoxPile", TexturePath = TexDir + "/backrooms_15.png", SpriteScale = 0.65f, Shape = ColliderShape.Circle, ColliderRadiusPx = 55f, Type = ObstacleType.BoxPile, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },

            // --- Obstacles: buffet/break room -----------------------------------------------------
            new ArenaPropSpec { Key = "BuffetTable", TexturePath = TexDir + "/backrooms_04.png", SpriteScale = 0.65f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(140, 60), ColliderRadiusPx = 70f, Type = ObstacleType.Table, ShadowScale = new Vector2(1.6f, 0.4f), ShadowOffsetPx = new Vector2(10, 25), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "VendingMachine", TexturePath = TexDir + "/backrooms_07.png", SpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(90, 140), ColliderRadiusPx = 70f, Type = ObstacleType.VendingMachine, ShadowScale = new Vector2(1.4f, 0.5f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.24f },
            new ArenaPropSpec { Key = "VendingMachineAlt", TexturePath = TexDir + "/backrooms_08.png", SpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(70, 130), ColliderRadiusPx = 65f, Type = ObstacleType.VendingMachine, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(8, 38), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "WaterCooler", TexturePath = TexDir + "/backrooms_10.png", SpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 45f, Type = ObstacleType.WaterCooler, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(7, 32), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "WiltedPlant", TexturePath = TexDir + "/backrooms_11.png", SpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 60f, Type = ObstacleType.Plant, ShadowScale = new Vector2(1.1f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "WiltedPlantTall", TexturePath = TexDir + "/backrooms_53.png", SpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 40f, Type = ObstacleType.Plant, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(7, 35), ShadowAlpha = 0.2f },

            // --- Decor (no collider/obstacle) -----------------------------------------------------
            new ArenaPropSpec { Key = "FluorescentLight", TexturePath = TexDir + "/backrooms_30.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.8f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "FluorescentLightAlt", TexturePath = TexDir + "/backrooms_43.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.6f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "Door", TexturePath = TexDir + "/backrooms_46.png", SpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.45f), ShadowOffsetPx = new Vector2(8, 40), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "MotivationalPoster", TexturePath = TexDir + "/backrooms_41.png", SpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.4f), ShadowOffsetPx = new Vector2(7, 35), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "CorkBoard", TexturePath = TexDir + "/backrooms_35.png", SpriteScale = 0.65f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "ClockWall", TexturePath = TexDir + "/backrooms_54.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "LightSwitch", TexturePath = TexDir + "/backrooms_31.png", SpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.2f), ShadowOffsetPx = new Vector2(4, 15), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "CableTangle", TexturePath = TexDir + "/backrooms_34.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "StickyNote", TexturePath = TexDir + "/backrooms_39.png", SpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.2f), ShadowOffsetPx = new Vector2(4, 12), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "CheckeredTile", TexturePath = TexDir + "/backrooms_36.png", SpriteScale = 0.65f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "CeilingPipe", TexturePath = TexDir + "/backrooms_19.png", SpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 22), ShadowAlpha = 0.18f },
        };

        // ======================================================================================
        //  Prop instances -- centered arena-local Unity positions (+X right, +Y up) and
        //  optional signed Unity Z rotations in degrees.
        // ======================================================================================
        private static readonly ArenaPropInstance[] Instances =
        {
            // === Office (13 instances, all obstacle) ===
            new ArenaPropInstance("Desk", "Desk1", -36.7822266f, -2.0833333f),
            new ArenaPropInstance("Desk", "Desk2", -36.7822266f, -14.583333f),
            new ArenaPropInstance("Desk", "Desk3", 32.4316406f, 6.25f, -2.864789f),
            new ArenaPropInstance("SmallDesk", "SmallDesk1", -22.9394531f, -7.2916665f, -5.729578f),
            new ArenaPropInstance("OfficeChair", "Chair1", -30.8496094f, 1.0416666f, 8.594367f),
            new ArenaPropInstance("OfficeChair", "Chair2", -30.8496094f, -17.708334f, -11.459156f),
            new ArenaPropInstance("OfficeChairAlt", "ChairAlt1", 10.6787109f, -26.041666f, 17.1887341f),
            new ArenaPropInstance("FilingCabinet", "FilingCabinet1", -42.7148438f, -8.333333f),
            new ArenaPropInstance("CRTMonitor", "CRTMonitor1", -35.793457f, -2.0833333f),
            new ArenaPropInstance("PaperStack", "PaperStack1", -23.9282227f, -14.583333f),
            new ArenaPropInstance("PaperStack", "PaperStack2", 34.4091797f, 6.25f, -22.9183121f),
            new ArenaPropInstance("DeskLamp", "DeskLamp1", -20.9619141f, -2.0833333f),
            new ArenaPropInstance("BoxPile", "BoxPile1", 30.4541016f, -29.166666f, -8.594367f),

            // === Buffet (6 instances, all obstacle) ===
            new ArenaPropInstance("BuffetTable", "BuffetTable1", -1.1865234f, 20.833334f),
            new ArenaPropInstance("VendingMachine", "VendingMachine1", 16.6113281f, 25f),
            new ArenaPropInstance("VendingMachineAlt", "VendingMachineAlt1", 24.5214844f, 23.958334f),
            new ArenaPropInstance("WaterCooler", "WaterCooler1", 6.7236328f, 18.75f),
            new ArenaPropInstance("WiltedPlant", "WiltedPlant1", -9.0966797f, 22.916666f),
            new ArenaPropInstance("WiltedPlantTall", "WiltedPlantTall1", 40.3417969f, -20.833334f),

            // === Decorations (17 instances, all decor) ===
            new ArenaPropInstance("FluorescentLight", "FluorLight1", -30.8496094f, 34.375f),
            new ArenaPropInstance("FluorescentLight", "FluorLight2", -1.1865234f, 35.4166679f),
            new ArenaPropInstance("FluorescentLightAlt", "FluorLight3", 26.4990234f, 33.8541679f),
            new ArenaPropInstance("FluorescentLightAlt", "FluorLight4", -11.0742188f, 0f),
            new ArenaPropInstance("Door", "Door1", 38.3642578f, 31.25f),
            new ArenaPropInstance("Door", "Door2", -44.6923828f, 12.5f),
            new ArenaPropInstance("MotivationalPoster", "Poster1", -16.0180664f, 30.208334f),
            new ArenaPropInstance("CorkBoard", "CorkBoard1", 43.3081055f, 5.2083335f),
            new ArenaPropInstance("ClockWall", "Clock1", 8.7011719f, 31.25f),
            new ArenaPropInstance("LightSwitch", "LightSwitch1", -44.197998f, 9.375f),
            new ArenaPropInstance("CableTangle", "CableTangle1", -16.0180664f, -22.916666f),
            new ArenaPropInstance("CableTangle", "CableTangle2", 18.5888672f, -5.2083335f, -28.6478901f),
            new ArenaPropInstance("StickyNote", "StickyNote1", -4.152832f, -10.416667f),
            new ArenaPropInstance("StickyNote", "StickyNote2", -25.9057617f, 5.2083335f, 11.459156f),
            new ArenaPropInstance("CheckeredTile", "CheckeredTile1", 0f, -36.4583321f),
            new ArenaPropInstance("CheckeredTile", "CheckeredTile2", -40.7373047f, 26.041666f),
            new ArenaPropInstance("CeilingPipe", "CeilingPipe1", 8.7011719f, 36.4583321f),
        };

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.Backrooms,
            Name = "Backrooms",
            Marker = "backrooms_arena_prefab_builder",
            Background = BackgroundSpec.Flat(BackgroundColor),
            PropPrefabDir = PropPrefabDir,
            ArenaPrefabPath = BackroomsPrefabPath,
            PropTypes = PropTypes,
            Instances = Instances,
        };

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild Backrooms Arena Prefab")]
        public static void RebuildMenu() => ArenaScaffold.RunMenu(Spec);

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll() => ArenaScaffold.RunHeadless(Spec);
    }
}
