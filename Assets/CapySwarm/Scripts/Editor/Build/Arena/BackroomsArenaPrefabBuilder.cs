using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class BackroomsArenaPrefabBuilder
    {
        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 10f;

        private const float MinSpawnClearancePx = 280f;

        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/Backrooms/Textures";

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/Backrooms/Props";
        private const string BackroomsPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Backrooms.prefab";

        private static readonly Color BackgroundColor = new Color(0.886f, 0.831f, 0.420f, 1f);

        private static readonly ArenaPropSpec[] PropTypes =
        {
            // --- Obstacles: office ----------------------------------------------------------------
            new ArenaPropSpec { Key = "Desk", TexturePath = TexDir + "/backrooms_12.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 70), ColliderRadiusPx = 50f, Type = ObstacleType.Desk, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(9, 22), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "SmallDesk", TexturePath = TexDir + "/backrooms_01.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(80, 50), ColliderRadiusPx = 40f, Type = ObstacleType.Desk, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "OfficeChair", TexturePath = TexDir + "/backrooms_28.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.OfficeChair, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "OfficeChairAlt", TexturePath = TexDir + "/backrooms_37.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.OfficeChair, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "FilingCabinet", TexturePath = TexDir + "/backrooms_49.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.FilingCabinet, ShadowScale = new Vector2(1.0f, 0.45f), ShadowOffsetPx = new Vector2(8, 35), ShadowAlpha = 0.24f },
            new ArenaPropSpec { Key = "CRTMonitor", TexturePath = TexDir + "/backrooms_50.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(90, 80), ColliderRadiusPx = 45f, Type = ObstacleType.Monitor, ShadowScale = new Vector2(1.3f, 0.45f), ShadowOffsetPx = new Vector2(9, 30), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "PaperStack", TexturePath = TexDir + "/backrooms_52.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 40), ColliderRadiusPx = 25f, Type = ObstacleType.PaperStack, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "DeskLamp", TexturePath = TexDir + "/backrooms_25.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 35f, Type = ObstacleType.DeskLamp, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(7, 25), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "BoxPile", TexturePath = TexDir + "/backrooms_15.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Circle, ColliderRadiusPx = 55f, Type = ObstacleType.BoxPile, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },

            // --- Obstacles: buffet/break room -----------------------------------------------------
            new ArenaPropSpec { Key = "BuffetTable", TexturePath = TexDir + "/backrooms_04.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(140, 60), ColliderRadiusPx = 70f, Type = ObstacleType.Table, ShadowScale = new Vector2(1.6f, 0.4f), ShadowOffsetPx = new Vector2(10, 25), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "VendingMachine", TexturePath = TexDir + "/backrooms_07.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(90, 140), ColliderRadiusPx = 70f, Type = ObstacleType.VendingMachine, ShadowScale = new Vector2(1.4f, 0.5f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.24f },
            new ArenaPropSpec { Key = "VendingMachineAlt", TexturePath = TexDir + "/backrooms_08.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(70, 130), ColliderRadiusPx = 65f, Type = ObstacleType.VendingMachine, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(8, 38), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "WaterCooler", TexturePath = TexDir + "/backrooms_10.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 45f, Type = ObstacleType.WaterCooler, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(7, 32), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "WiltedPlant", TexturePath = TexDir + "/backrooms_11.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 60f, Type = ObstacleType.Plant, ShadowScale = new Vector2(1.1f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "WiltedPlantTall", TexturePath = TexDir + "/backrooms_53.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 40f, Type = ObstacleType.Plant, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(7, 35), ShadowAlpha = 0.2f },

            // --- Decor (no collider/obstacle) -----------------------------------------------------
            new ArenaPropSpec { Key = "FluorescentLight", TexturePath = TexDir + "/backrooms_30.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.8f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "FluorescentLightAlt", TexturePath = TexDir + "/backrooms_43.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.6f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "Door", TexturePath = TexDir + "/backrooms_46.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.45f), ShadowOffsetPx = new Vector2(8, 40), ShadowAlpha = 0.22f },
            new ArenaPropSpec { Key = "MotivationalPoster", TexturePath = TexDir + "/backrooms_41.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.4f), ShadowOffsetPx = new Vector2(7, 35), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "CorkBoard", TexturePath = TexDir + "/backrooms_35.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "ClockWall", TexturePath = TexDir + "/backrooms_54.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.2f },
            new ArenaPropSpec { Key = "LightSwitch", TexturePath = TexDir + "/backrooms_31.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.2f), ShadowOffsetPx = new Vector2(4, 15), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "CableTangle", TexturePath = TexDir + "/backrooms_34.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "StickyNote", TexturePath = TexDir + "/backrooms_39.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.2f), ShadowOffsetPx = new Vector2(4, 12), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "CheckeredTile", TexturePath = TexDir + "/backrooms_36.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.18f },
            new ArenaPropSpec { Key = "CeilingPipe", TexturePath = TexDir + "/backrooms_19.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 22), ShadowAlpha = 0.18f },
        };

        private static readonly ArenaPropInstance[] Instances =
        {
            // === Office (13 instances, all obstacle) ===
            new ArenaPropInstance("Desk", "Desk1", 140, 420),
            new ArenaPropInstance("Desk", "Desk2", 140, 540),
            new ArenaPropInstance("Desk", "Desk3", 840, 340, 0.05f),
            new ArenaPropInstance("SmallDesk", "SmallDesk1", 280, 470, 0.1f),
            new ArenaPropInstance("OfficeChair", "Chair1", 200, 390, -0.15f),
            new ArenaPropInstance("OfficeChair", "Chair2", 200, 570, 0.2f),
            new ArenaPropInstance("OfficeChairAlt", "ChairAlt1", 620, 650, -0.3f),
            new ArenaPropInstance("FilingCabinet", "FilingCabinet1", 80, 480),
            new ArenaPropInstance("CRTMonitor", "CRTMonitor1", 150, 420),
            new ArenaPropInstance("PaperStack", "PaperStack1", 270, 540),
            new ArenaPropInstance("PaperStack", "PaperStack2", 860, 340, 0.4f),
            new ArenaPropInstance("DeskLamp", "DeskLamp1", 300, 420),
            new ArenaPropInstance("BoxPile", "BoxPile1", 820, 680, 0.15f),

            // === Buffet (6 instances, all obstacle) ===
            new ArenaPropInstance("BuffetTable", "BuffetTable1", 500, 200),
            new ArenaPropInstance("VendingMachine", "VendingMachine1", 680, 160),
            new ArenaPropInstance("VendingMachineAlt", "VendingMachineAlt1", 760, 170),
            new ArenaPropInstance("WaterCooler", "WaterCooler1", 580, 220),
            new ArenaPropInstance("WiltedPlant", "WiltedPlant1", 420, 180),
            new ArenaPropInstance("WiltedPlantTall", "WiltedPlantTall1", 920, 600),

            // === Decorations (17 instances, all decor) ===
            new ArenaPropInstance("FluorescentLight", "FluorLight1", 200, 70),
            new ArenaPropInstance("FluorescentLight", "FluorLight2", 500, 60),
            new ArenaPropInstance("FluorescentLightAlt", "FluorLight3", 780, 75),
            new ArenaPropInstance("FluorescentLightAlt", "FluorLight4", 400, 400),
            new ArenaPropInstance("Door", "Door1", 900, 100),
            new ArenaPropInstance("Door", "Door2", 60, 280),
            new ArenaPropInstance("MotivationalPoster", "Poster1", 350, 110),
            new ArenaPropInstance("CorkBoard", "CorkBoard1", 950, 350),
            new ArenaPropInstance("ClockWall", "Clock1", 600, 100),
            new ArenaPropInstance("LightSwitch", "LightSwitch1", 65, 310),
            new ArenaPropInstance("CableTangle", "CableTangle1", 350, 620),
            new ArenaPropInstance("CableTangle", "CableTangle2", 700, 450, 0.5f),
            new ArenaPropInstance("StickyNote", "StickyNote1", 470, 500),
            new ArenaPropInstance("StickyNote", "StickyNote2", 250, 350, -0.2f),
            new ArenaPropInstance("CheckeredTile", "CheckeredTile1", 512, 750),
            new ArenaPropInstance("CheckeredTile", "CheckeredTile2", 100, 150),
            new ArenaPropInstance("CeilingPipe", "CeilingPipe1", 600, 50),
        };

        private static ArenaSpec Spec => new ArenaSpec
        {
            Id = ArenaId.Backrooms,
            Name = "Backrooms",
            Marker = "backrooms_arena_prefab_builder",
            authoredCenter = authoredCenter,
            MaxStretch = MaxStretch,
            MinSpawnClearancePx = MinSpawnClearancePx,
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
