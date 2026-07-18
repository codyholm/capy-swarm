using System;
using System.Collections.Generic;
using CapySwarm.Game;
using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class BackroomsArenaPrefabBuilder
    {
        private const float PPU = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 10f;

        private const float MinSpawnClearancePx = 280f;

        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/Backrooms/Textures";
        private const string ShadowPath = ArenaSharedAssets.ShadowPath;
        private const string SolidWhitePath = ArenaSharedAssets.SolidWhitePath;

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/Backrooms/Props";
        private const string BackroomsPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Backrooms.prefab";
        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";

        private static readonly Color BackgroundColor = new Color(0.886f, 0.831f, 0.420f, 1f);

        private enum ColliderShape { None, Circle, Box }

        private sealed class PropType
        {
            public string Key;
            public string TextureName; // always under TexDir for this arena.
            public float authoredSpriteScale;
            public ColliderShape Shape;
            public Vector2 BoxSizePx;
            public float ColliderRadiusPx;  // Circle: THE collider radius. Box: config/spawn-clearance
                                             // radius (half the longer rect dimension).
            public ObstacleType? Type;      // nullable -- see OhioArenaPrefabBuilder's doc comment.
            public Vector2 ShadowScale;
            public Vector2 ShadowOffsetPx;
            public float ShadowAlpha;
            public bool IsObstacle => Shape != ColliderShape.None;
        }

        private static readonly PropType[] PropTypes =
        {
            // --- Obstacles: office ----------------------------------------------------------------
            new PropType { Key = "Desk", TextureName = "backrooms_12.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 70), ColliderRadiusPx = 50f, Type = ObstacleType.Desk, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(9, 22), ShadowAlpha = 0.22f },
            new PropType { Key = "SmallDesk", TextureName = "backrooms_01.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(80, 50), ColliderRadiusPx = 40f, Type = ObstacleType.Desk, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.2f },
            new PropType { Key = "OfficeChair", TextureName = "backrooms_28.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.OfficeChair, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },
            new PropType { Key = "OfficeChairAlt", TextureName = "backrooms_37.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.OfficeChair, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },
            new PropType { Key = "FilingCabinet", TextureName = "backrooms_49.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.FilingCabinet, ShadowScale = new Vector2(1.0f, 0.45f), ShadowOffsetPx = new Vector2(8, 35), ShadowAlpha = 0.24f },
            new PropType { Key = "CRTMonitor", TextureName = "backrooms_50.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(90, 80), ColliderRadiusPx = 45f, Type = ObstacleType.Monitor, ShadowScale = new Vector2(1.3f, 0.45f), ShadowOffsetPx = new Vector2(9, 30), ShadowAlpha = 0.22f },
            new PropType { Key = "PaperStack", TextureName = "backrooms_52.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 40), ColliderRadiusPx = 25f, Type = ObstacleType.PaperStack, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.18f },
            new PropType { Key = "DeskLamp", TextureName = "backrooms_25.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 35f, Type = ObstacleType.DeskLamp, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(7, 25), ShadowAlpha = 0.2f },
            new PropType { Key = "BoxPile", TextureName = "backrooms_15.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Circle, ColliderRadiusPx = 55f, Type = ObstacleType.BoxPile, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },

            // --- Obstacles: buffet/break room -----------------------------------------------------
            new PropType { Key = "BuffetTable", TextureName = "backrooms_04.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(140, 60), ColliderRadiusPx = 70f, Type = ObstacleType.Table, ShadowScale = new Vector2(1.6f, 0.4f), ShadowOffsetPx = new Vector2(10, 25), ShadowAlpha = 0.22f },
            new PropType { Key = "VendingMachine", TextureName = "backrooms_07.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(90, 140), ColliderRadiusPx = 70f, Type = ObstacleType.VendingMachine, ShadowScale = new Vector2(1.4f, 0.5f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.24f },
            new PropType { Key = "VendingMachineAlt", TextureName = "backrooms_08.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(70, 130), ColliderRadiusPx = 65f, Type = ObstacleType.VendingMachine, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(8, 38), ShadowAlpha = 0.22f },
            new PropType { Key = "WaterCooler", TextureName = "backrooms_10.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 45f, Type = ObstacleType.WaterCooler, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(7, 32), ShadowAlpha = 0.22f },
            new PropType { Key = "WiltedPlant", TextureName = "backrooms_11.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 60f, Type = ObstacleType.Plant, ShadowScale = new Vector2(1.1f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.2f },
            new PropType { Key = "WiltedPlantTall", TextureName = "backrooms_53.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 40f, Type = ObstacleType.Plant, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(7, 35), ShadowAlpha = 0.2f },

            // --- Decor (no collider/obstacle) -----------------------------------------------------
            new PropType { Key = "FluorescentLight", TextureName = "backrooms_30.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.8f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.18f },
            new PropType { Key = "FluorescentLightAlt", TextureName = "backrooms_43.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.6f, 0.35f), ShadowOffsetPx = new Vector2(7, 20), ShadowAlpha = 0.18f },
            new PropType { Key = "Door", TextureName = "backrooms_46.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.45f), ShadowOffsetPx = new Vector2(8, 40), ShadowAlpha = 0.22f },
            new PropType { Key = "MotivationalPoster", TextureName = "backrooms_41.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.4f), ShadowOffsetPx = new Vector2(7, 35), ShadowAlpha = 0.2f },
            new PropType { Key = "CorkBoard", TextureName = "backrooms_35.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.18f },
            new PropType { Key = "ClockWall", TextureName = "backrooms_54.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.2f },
            new PropType { Key = "LightSwitch", TextureName = "backrooms_31.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.2f), ShadowOffsetPx = new Vector2(4, 15), ShadowAlpha = 0.18f },
            new PropType { Key = "CableTangle", TextureName = "backrooms_34.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.18f },
            new PropType { Key = "StickyNote", TextureName = "backrooms_39.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.2f), ShadowOffsetPx = new Vector2(4, 12), ShadowAlpha = 0.18f },
            new PropType { Key = "CheckeredTile", TextureName = "backrooms_36.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.18f },
            new PropType { Key = "CeilingPipe", TextureName = "backrooms_19.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 22), ShadowAlpha = 0.18f },
        };

        private sealed class PropInstance
        {
            public string TypeKey;
            public string Name;
            public Vector2 authoredPos;
            public float RotationRadians;
            public PropInstance(string typeKey, string name, float x, float y, float rotationRadians = 0f)
            { TypeKey = typeKey; Name = name; authoredPos = new Vector2(x, y); RotationRadians = rotationRadians; }
        }

        private static readonly PropInstance[] Instances =
        {
            // === Office (13 instances, all obstacle) ===
            new PropInstance("Desk", "Desk1", 140, 420),
            new PropInstance("Desk", "Desk2", 140, 540),
            new PropInstance("Desk", "Desk3", 840, 340, 0.05f),
            new PropInstance("SmallDesk", "SmallDesk1", 280, 470, 0.1f),
            new PropInstance("OfficeChair", "Chair1", 200, 390, -0.15f),
            new PropInstance("OfficeChair", "Chair2", 200, 570, 0.2f),
            new PropInstance("OfficeChairAlt", "ChairAlt1", 620, 650, -0.3f),
            new PropInstance("FilingCabinet", "FilingCabinet1", 80, 480),
            new PropInstance("CRTMonitor", "CRTMonitor1", 150, 420),
            new PropInstance("PaperStack", "PaperStack1", 270, 540),
            new PropInstance("PaperStack", "PaperStack2", 860, 340, 0.4f),
            new PropInstance("DeskLamp", "DeskLamp1", 300, 420),
            new PropInstance("BoxPile", "BoxPile1", 820, 680, 0.15f),

            // === Buffet (6 instances, all obstacle) ===
            new PropInstance("BuffetTable", "BuffetTable1", 500, 200),
            new PropInstance("VendingMachine", "VendingMachine1", 680, 160),
            new PropInstance("VendingMachineAlt", "VendingMachineAlt1", 760, 170),
            new PropInstance("WaterCooler", "WaterCooler1", 580, 220),
            new PropInstance("WiltedPlant", "WiltedPlant1", 420, 180),
            new PropInstance("WiltedPlantTall", "WiltedPlantTall1", 920, 600),

            // === Decorations (17 instances, all decor) ===
            new PropInstance("FluorescentLight", "FluorLight1", 200, 70),
            new PropInstance("FluorescentLight", "FluorLight2", 500, 60),
            new PropInstance("FluorescentLightAlt", "FluorLight3", 780, 75),
            new PropInstance("FluorescentLightAlt", "FluorLight4", 400, 400),
            new PropInstance("Door", "Door1", 900, 100),
            new PropInstance("Door", "Door2", 60, 280),
            new PropInstance("MotivationalPoster", "Poster1", 350, 110),
            new PropInstance("CorkBoard", "CorkBoard1", 950, 350),
            new PropInstance("ClockWall", "Clock1", 600, 100),
            new PropInstance("LightSwitch", "LightSwitch1", 65, 310),
            new PropInstance("CableTangle", "CableTangle1", 350, 620),
            new PropInstance("CableTangle", "CableTangle2", 700, 450, 0.5f),
            new PropInstance("StickyNote", "StickyNote1", 470, 500),
            new PropInstance("StickyNote", "StickyNote2", 250, 350, -0.2f),
            new PropInstance("CheckeredTile", "CheckeredTile1", 512, 750),
            new PropInstance("CheckeredTile", "CheckeredTile2", 100, 150),
            new PropInstance("CeilingPipe", "CeilingPipe1", 600, 50),
        };

        private static readonly Vector2 FoodSpawnauthored = new Vector2(512, 400);
        private static readonly Vector2 BotSpawnauthored = new Vector2(300, 500);

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild Backrooms Arena Prefab")]
        public static void RebuildMenu()
        {
            BuildInternal();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("BackroomsArenaPrefabBuilder: rebuilt Backrooms prefab + props + registry entry.");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll()
        {
            int exit = 1;
            try
            {
                BuildInternal();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("BackroomsArenaPrefabBuilder: BuildAll complete (Backrooms).");
                Console.WriteLine("backrooms_arena_prefab_builder: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"BackroomsArenaPrefabBuilder: FAILED {e}");
                Console.WriteLine($"backrooms_arena_prefab_builder: ERROR {e.GetType().Name}: {e.Message}");
                exit = 1;
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        // ======================================================================================
        //  Build pipeline
        // ======================================================================================
        private static void BuildInternal()
        {
            EnsureFolder(PropPrefabDir);
            EnsureFolder("Assets/CapySwarm/Content/Prefabs/Arenas");

            ForceReimportArenaArt();
            ArenaSharedAssets.EnsureShadowSprite();
            ArenaSharedAssets.EnsureSolidWhiteSprite();
            AssetDatabase.Refresh();

            var propPrefabs = new Dictionary<string, GameObject>();
            foreach (var type in PropTypes)
                propPrefabs[type.Key] = BuildPropPrefab(type);

            var backroomsPrefab = BuildBackroomsPrefab(propPrefabs);
            UpsertRegistry(backroomsPrefab);
        }

        private static GameObject BuildPropPrefab(PropType type)
        {
            var root = new GameObject(type.Key);
            try
            {
                if (type.IsObstacle)
                    root.layer = RequireLayer("Obstacle");

                var spriteGo = new GameObject("Sprite");
                spriteGo.transform.SetParent(root.transform, false);
                spriteGo.transform.localScale = new Vector3(type.authoredSpriteScale, type.authoredSpriteScale, 1f);
                var sr = spriteGo.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{TexDir}/{type.TextureName}");
                sr.sortingOrder = 0;

                AddShadowChild(root.transform, type);

                if (type.IsObstacle)
                {
                    switch (type.Shape)
                    {
                        case ColliderShape.Box:
                            var box = root.AddComponent<BoxCollider2D>();
                            box.size = new Vector2(type.BoxSizePx.x / PPU, type.BoxSizePx.y / PPU);
                            break;
                        case ColliderShape.Circle:
                            var circle = root.AddComponent<CircleCollider2D>();
                            circle.radius = type.ColliderRadiusPx / PPU;
                            break;
                    }

                    // ArenaObstacle.Radius is config/spawn-clearance-ONLY metadata on this path.
                    float configRadiusUnits = type.ColliderRadiusPx / PPU;
                    var obstacle = root.AddComponent<ArenaObstacle>();
                    var so = new SerializedObject(obstacle);
                    so.FindProperty("_type").enumValueIndex = (int)type.Type.Value;
                    so.FindProperty("_radius").floatValue = configRadiusUnits;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                string path = $"{PropPrefabDir}/{type.Key}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                if (prefab == null)
                    throw new InvalidOperationException($"Failed to save prop prefab '{path}'.");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AddShadowChild(Transform parent, PropType type)
        {
            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(parent, false);
            shadowGo.transform.localScale = new Vector3(type.ShadowScale.x, type.ShadowScale.y, 1f);
            shadowGo.transform.localPosition = PixelOffsetToWorld(type.ShadowOffsetPx);
            var shadowSr = shadowGo.AddComponent<SpriteRenderer>();
            shadowSr.sprite = LoadSprite(ShadowPath);
            shadowSr.color = new Color(0f, 0f, 0f, type.ShadowAlpha);
            shadowSr.sortingOrder = -2; // PickupAssetBuilder convention (arena test-teeth retrofit).
        }

        private static GameObject BuildBackroomsPrefab(Dictionary<string, GameObject> propPrefabs)
        {
            var arena = new GameObject("Backrooms");
            try
            {
                var def = arena.AddComponent<ArenaDefinition>();
                var defSo = new SerializedObject(def);
                defSo.FindProperty("_id").enumValueIndex = (int)ArenaId.Backrooms;
                defSo.FindProperty("_worldBounds").rectValue = ArenaDefinition.DefaultWorldBoundsUnits;
                defSo.ApplyModifiedPropertiesWithoutUndo();

                BuildBackground(arena.transform, def.WorldBounds);

                // Props spread outward to fill the arena; FoodSpawn stays unstretched at the arena
                // center while BotSpawn stretches like the props (see the spawn-marker calls below).
                // Each obstacle then gets the baked spawn-safety pass so none sits too close to spawn.
                Vector2 stretch = AuthoredCoordinateConverter.ComputeStretch(authoredCenter, def.WorldBounds.width * PPU, MaxStretch);

                var props = new GameObject("Props");
                props.transform.SetParent(arena.transform, false);
                foreach (var inst in Instances)
                {
                    if (!propPrefabs.TryGetValue(inst.TypeKey, out var propPrefab))
                        throw new InvalidOperationException($"Unknown prop type '{inst.TypeKey}'.");

                    var go = (GameObject)PrefabUtility.InstantiatePrefab(propPrefab, props.transform);
                    go.name = inst.Name;

                    Vector3 local = AuthoredCoordinateConverter.PosToUnityStretched(inst.authoredPos, authoredCenter, stretch, PPU);
                    var obstacle = go.GetComponent<ArenaObstacle>();
                    if (obstacle != null)
                        local = AuthoredCoordinateConverter.ApplySpawnSafety(local, obstacle.Radius * PPU, MinSpawnClearancePx, PPU);
                    go.transform.localPosition = local;

                    if (inst.RotationRadians != 0f)
                        go.transform.localRotation = Quaternion.Euler(0f, 0f, authoredRotationToUnityDegrees(inst.RotationRadians));
                }

                var spawnPoints = new GameObject(ArenaDefinition.SpawnPointsChildName);
                spawnPoints.transform.SetParent(arena.transform, false);
                AddSpawnMarker(spawnPoints.transform, "FoodSpawn", FoodSpawnauthored);
                AddStretchedSpawnMarker(spawnPoints.transform, "BotSpawn", BotSpawnauthored, stretch);

                var prefab = PrefabUtility.SaveAsPrefabAsset(arena, BackroomsPrefabPath);
                if (prefab == null)
                    throw new InvalidOperationException($"Failed to save Backrooms prefab '{BackroomsPrefabPath}'.");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(arena);
            }
        }

        private static void BuildBackground(Transform parent, Rect boundsUnits)
        {
            var bg = new GameObject("Background");
            bg.transform.SetParent(parent, false);

            bg.transform.localScale = new Vector3(boundsUnits.width * PPU, boundsUnits.height * PPU, 1f);
            bg.transform.localPosition = boundsUnits.center;

            var sr = bg.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite(SolidWhitePath);
            sr.color = BackgroundColor;
            sr.sortingOrder = -1000;
        }

        private static void AddSpawnMarker(Transform parent, string name, Vector2 authoredPosition)
        {
            var marker = new GameObject(name);
            marker.transform.SetParent(parent, false);
            marker.transform.localPosition = AuthoredPositionToUnity(authoredPosition);
        }

        private static void AddStretchedSpawnMarker(Transform parent, string name, Vector2 authoredPosition, Vector2 stretch)
        {
            var marker = new GameObject(name);
            marker.transform.SetParent(parent, false);
            marker.transform.localPosition = AuthoredCoordinateConverter.PosToUnityStretched(authoredPosition, authoredCenter, stretch, PPU);
        }

        // Upserts the Backrooms entry WITHOUT touching any other arena's registration -- every earlier
        // arena's entry must survive re-running this builder.
        private static void UpsertRegistry(GameObject backroomsPrefab)
        {
            var registry = AssetDatabase.LoadAssetAtPath<ArenaRegistry>(RegistryPath);
            if (registry == null)
            {
                registry = ScriptableObject.CreateInstance<ArenaRegistry>();
                AssetDatabase.CreateAsset(registry, RegistryPath);
            }

            var so = new SerializedObject(registry);
            var arenas = so.FindProperty("_arenas");

            int existingIndex = -1;
            for (int i = 0; i < arenas.arraySize; i++)
            {
                var entry = arenas.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("Id").enumValueIndex == (int)ArenaId.Backrooms)
                {
                    existingIndex = i;
                    break;
                }
            }

            int index = existingIndex >= 0 ? existingIndex : arenas.arraySize;
            if (existingIndex < 0)
                arenas.arraySize++;

            var target = arenas.GetArrayElementAtIndex(index);
            target.FindPropertyRelative("Id").enumValueIndex = (int)ArenaId.Backrooms;
            target.FindPropertyRelative("Prefab").objectReferenceValue = backroomsPrefab;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(registry);
        }

        // ======================================================================================
        //  Conversion + asset helpers
        // ======================================================================================

        private static Vector3 AuthoredPositionToUnity(Vector2 authoredPosition)
            => AuthoredCoordinateConverter.PosToUnity(authoredPosition, authoredCenter, PPU);

        private static Vector3 PixelOffsetToWorld(Vector2 offsetPx)
            => AuthoredCoordinateConverter.OffsetToUnity(offsetPx, PPU);

        private static float authoredRotationToUnityDegrees(float radians)
            => AuthoredCoordinateConverter.RotationToUnityDegrees(radians);

        private static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                throw new InvalidOperationException(
                    $"Expected a Sprite at '{path}' (is the texture imported as Sprite type?).");
            return sprite;
        }

        private static int RequireLayer(string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0)
                throw new InvalidOperationException(
                    $"Physics layer '{layerName}' is not defined in TagManager.asset.");
            return layer;
        }

        private static void ForceReimportArenaArt()
        {
            const string root = "Assets/CapySwarm/Content/Art/Arenas";
            if (!AssetDatabase.IsValidFolder(root))
                throw new InvalidOperationException($"Arena art folder not found: '{root}'.");

            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;

            string parent = System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
