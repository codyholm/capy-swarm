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
            // === Northwest office island and central-south desks (13 obstacle instances) ===
            new ArenaPropInstance("Desk", "Desk1", -36f, 29f),
            new ArenaPropInstance("Desk", "Desk2", -28f, 23f),
            new ArenaPropInstance("Desk", "Desk3", -5f, -17f, -3f),
            new ArenaPropInstance("SmallDesk", "SmallDesk1", 7f, -17f, -6f),
            new ArenaPropInstance("OfficeChair", "Chair1", -35f, 20f, 9f),
            new ArenaPropInstance("OfficeChair", "Chair2", -24f, 31f, -11f),
            new ArenaPropInstance("OfficeChairAlt", "ChairAlt1", 14f, -22f, 17f),
            new ArenaPropInstance("FilingCabinet", "FilingCabinet1", -43f, 30f),
            new ArenaPropInstance("CRTMonitor", "CRTMonitor1", -32f, 27f),
            new ArenaPropInstance("PaperStack", "PaperStack1", -23f, 21f),
            new ArenaPropInstance("PaperStack", "PaperStack2", 9f, -16f, -23f),
            new ArenaPropInstance("DeskLamp", "DeskLamp1", -39f, 24f),
            new ArenaPropInstance("BoxPile", "BoxPile1", 33f, -29f, -9f),

            // === Northeast break room and southeast archive edge (6 obstacle instances) ===
            new ArenaPropInstance("BuffetTable", "BuffetTable1", 23f, 25f),
            new ArenaPropInstance("VendingMachine", "VendingMachine1", 34f, 30f),
            new ArenaPropInstance("VendingMachineAlt", "VendingMachineAlt1", 41f, 24f),
            new ArenaPropInstance("WaterCooler", "WaterCooler1", 24f, 34f),
            new ArenaPropInstance("WiltedPlant", "WiltedPlant1", 15f, 23f),
            new ArenaPropInstance("WiltedPlantTall", "WiltedPlantTall1", 42f, -25f),

            // === Room boundaries, route cues, and ambient clutter (17 decor instances) ===
            new ArenaPropInstance("FluorescentLight", "FluorLight1", -33f, 39f),
            new ArenaPropInstance("FluorescentLight", "FluorLight2", -5f, 40f),
            new ArenaPropInstance("FluorescentLightAlt", "FluorLight3", 28f, 40f),
            new ArenaPropInstance("FluorescentLightAlt", "FluorLight4", 3f, -8f),
            new ArenaPropInstance("Door", "Door1", 45f, 34f),
            new ArenaPropInstance("Door", "Door2", -45f, 8f),
            new ArenaPropInstance("MotivationalPoster", "Poster1", -21f, 37f),
            new ArenaPropInstance("CorkBoard", "CorkBoard1", 44f, 18f),
            new ArenaPropInstance("ClockWall", "Clock1", 10f, 39f),
            new ArenaPropInstance("LightSwitch", "LightSwitch1", -46f, 5f),
            new ArenaPropInstance("CableTangle", "CableTangle1", -16f, -31f),
            new ArenaPropInstance("CableTangle", "CableTangle2", 26f, -16f, -29f),
            new ArenaPropInstance("StickyNote", "StickyNote1", -5f, 8f),
            new ArenaPropInstance("StickyNote", "StickyNote2", -20f, 12f, 11f),
            new ArenaPropInstance("CheckeredTile", "CheckeredTile1", 4f, -41f),
            new ArenaPropInstance("CheckeredTile", "CheckeredTile2", -43f, 38f),
            new ArenaPropInstance("CeilingPipe", "CeilingPipe1", 12f, 42f),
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
