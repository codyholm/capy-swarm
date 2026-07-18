using System;
using System.Collections.Generic;
using System.IO;
using CapySwarm.Game;
using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class OhioArenaPrefabBuilder
    {
        private const float PPU = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 10f;

        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/Ohio/Textures";
        private const string PropsTexDir = "Assets/CapySwarm/Content/Art/Arenas/Ohio/Ohio_Props/Textures";
        private const string BackgroundPath = "Assets/CapySwarm/Content/Art/Arenas/Shared/roadTexture_14.png";
        // Shadow/solid-white paths + bake logic hoisted to ArenaSharedAssets (arena test-teeth
        // retrofit, before PoolParty) -- was duplicated across all three arena builders.
        private const string ShadowPath = ArenaSharedAssets.ShadowPath;
        private const string SolidWhitePath = ArenaSharedAssets.SolidWhitePath;

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/Ohio/Props";
        private const string OhioPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Ohio.prefab";
        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";

        private const float FloorTargetTileUnits = 2.6666667f;

        private static readonly Color BackgroundTint = new Color(0.7f, 0.75f, 0.8f, 1f);

        private enum ColliderShape { None, Circle, Box }

        private sealed class PropType
        {
            public string Key;
            public string TextureDir;    // TexDir or PropsTexDir (bush/dumpster live in a sibling folder)
            public string TextureName;
            public float authoredSpriteScale;
            public ColliderShape Shape;     // None => decor, no collider/obstacle
            public Vector2 BoxSizePx;
            public float ColliderRadiusPx;  // Circle: THE collider radius. Box: ArenaObstacle's
                                             // config/spawn-clearance-only radius (half the longer
                                             // rect dimension) -- NOT the blocking shape (see class
                                             // doc "COLLISION SHAPE").
            // Nullable: only meaningful (and only ever read) for obstacle props -- decor PropTypes
            // Type=Plant on every decor entry looked intentional but was dead, never serialized,
            // since IsObstacle gates the only read site). See arena test-teeth retrofit.
            //
            // review correction): the two prefabs are identical modulo YAML DOCUMENT ORDER + fileID
            // ANCHORS (Unity reorders/renumbers `--- !u!N &id` YAML documents on every
            // SaveAsPrefabAsset), NOT byte-identical after normalization as an earlier commit message
            // claimed -- verify with a per-field/property semantic diff (e.g. normalize fileIDs then
            // SORT before diffing), never a raw line-count comparison.
            public ObstacleType? Type;
            public Vector2 ShadowScale;
            public Vector2 ShadowOffsetPx;
            public float ShadowAlpha;
            public bool IsObstacle => Shape != ColliderShape.None;
        }

        private static readonly PropType[] PropTypes =
        {
            new PropType { Key = "CarRed",    TextureDir = TexDir, TextureName = "car_red_1.png",    authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new PropType { Key = "CarBlue",   TextureDir = TexDir, TextureName = "car_blue_1.png",   authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new PropType { Key = "CarYellow", TextureDir = TexDir, TextureName = "car_yellow_1.png", authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new PropType { Key = "CarGreen",  TextureDir = TexDir, TextureName = "car_green_1.png",  authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },
            new PropType { Key = "CarBlack",  TextureDir = TexDir, TextureName = "car_black_1.png",  authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 100), ColliderRadiusPx = 50f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.2f, 0.4f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.3f },

            // Cars, small (RectangleShape2D 50x85 -> BoxCollider2D 50x85; config radius 42.5px): 5 colors.
            new PropType { Key = "CarSmallRed",    TextureDir = TexDir, TextureName = "car_red_small_1.png",    authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new PropType { Key = "CarSmallBlue",   TextureDir = TexDir, TextureName = "car_blue_small_1.png",   authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new PropType { Key = "CarSmallYellow", TextureDir = TexDir, TextureName = "car_yellow_small_1.png", authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new PropType { Key = "CarSmallGreen",  TextureDir = TexDir, TextureName = "car_green_small_1.png",  authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },
            new PropType { Key = "CarSmallBlack",  TextureDir = TexDir, TextureName = "car_black_small_1.png",  authoredSpriteScale = 0.8f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(50, 85), ColliderRadiusPx = 42.5f, Type = ObstacleType.Car, ShadowScale = new Vector2(1.0f, 0.35f), ShadowOffsetPx = new Vector2(6, 16), ShadowAlpha = 0.3f },

            new PropType { Key = "Barrier", TextureDir = TexDir, TextureName = "barrier_red.png", authoredSpriteScale = 0.7f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(80, 20), ColliderRadiusPx = 40f, Type = ObstacleType.Barrier, ShadowScale = new Vector2(0.8f, 0.3f), ShadowOffsetPx = new Vector2(4, 8), ShadowAlpha = 0.3f },

            // Cone (CapsuleShape2D radius=12 height=30-incl-caps -> CircleCollider2D radius=15px, kept
            // as the blocking shape per class doc "COLLISION SHAPE"). ShadowAlpha 0.3 (omitted -> default).
            new PropType { Key = "Cone", TextureDir = TexDir, TextureName = "cone_straight.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 15f, Type = ObstacleType.Cone, ShadowScale = new Vector2(0.5f, 0.25f), ShadowOffsetPx = new Vector2(3, 10), ShadowAlpha = 0.3f },

            new PropType { Key = "Dumpster", TextureDir = PropsTexDir, TextureName = "dumpster.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(40, 40), ColliderRadiusPx = 20f, Type = ObstacleType.Dumpster, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(5, 12), ShadowAlpha = 0.3f },

            // Decor (no collider/obstacle) --------------------------------------------------------
            new PropType { Key = "Tree", TextureDir = TexDir, TextureName = "tree_large.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(6, 30), ShadowAlpha = 0.25f },
            new PropType { Key = "Bush", TextureDir = PropsTexDir, TextureName = "bush.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.3f), ShadowOffsetPx = new Vector2(4, 15), ShadowAlpha = 0.2f },
            // StreetLight has no TextureName -- built specially in BuildStreetLightPrefab (two flat
            // flat-color UI elements, not a single sprite). Shadow fields still apply.
            new PropType { Key = "StreetLight", TextureDir = null, TextureName = null, authoredSpriteScale = 1f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.3f, 0.15f), ShadowOffsetPx = new Vector2(3, 25), ShadowAlpha = 0.25f },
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
            // === Cars (18) — authored parked-car set ===
            new PropInstance("CarRed",         "Car_Top1",    200, 150),
            new PropInstance("CarBlue",        "Car_Top2",    400, 120, 0.1f),
            new PropInstance("CarSmallRed",    "Car_Top3",    620, 180, 1.57f),
            new PropInstance("CarYellow",      "Car_Top4",    850, 140, -0.2f),
            new PropInstance("CarGreen",       "Car_Mid1",    120, 320, 1.57f),
            new PropInstance("CarBlack",       "Car_Mid2",    350, 290),
            new PropInstance("CarRed",         "Car_Mid3",    680, 340, 3.14f),
            new PropInstance("CarSmallBlue",   "Car_Mid4",    900, 310, 1.57f),
            new PropInstance("CarSmallYellow", "Car_Center1", 150, 480, -1.57f),
            new PropInstance("CarSmallGreen",  "Car_Center2", 870, 450, 1.57f),
            new PropInstance("CarSmallBlack",  "Car_Low1",    200, 580, 0.3f),
            new PropInstance("CarBlue",        "Car_Low2",    450, 600, 1.57f),
            new PropInstance("CarGreen",       "Car_Low3",    700, 560, -0.5f),
            new PropInstance("CarBlack",       "Car_Low4",    920, 590),
            new PropInstance("CarSmallRed",    "Car_Bot1",    180, 720, 1.57f),
            new PropInstance("CarYellow",      "Car_Bot2",    380, 690),
            new PropInstance("CarSmallYellow", "Car_Bot3",    600, 740, -1.57f),
            new PropInstance("CarSmallBlack",  "Car_Bot4",    820, 710, 0.2f),

            // === Barriers (6) ===
            new PropInstance("Barrier", "Barrier1", 300, 100),
            new PropInstance("Barrier", "Barrier2", 700, 100),
            new PropInstance("Barrier", "Barrier3", 300, 700),
            new PropInstance("Barrier", "Barrier4", 700, 700),
            new PropInstance("Barrier", "Barrier5", 100, 400),
            new PropInstance("Barrier", "Barrier6", 920, 400),

            // === Traffic cones (8) ===
            new PropInstance("Cone", "Cone1", 250, 250),
            new PropInstance("Cone", "Cone2", 550, 180),
            new PropInstance("Cone", "Cone3", 780, 280),
            new PropInstance("Cone", "Cone4", 420, 380),
            new PropInstance("Cone", "Cone5", 600, 420),
            new PropInstance("Cone", "Cone6", 200, 550),
            new PropInstance("Cone", "Cone7", 750, 580),
            new PropInstance("Cone", "Cone8", 480, 680),

            // === Dumpsters (4) ===
            new PropInstance("Dumpster", "Dumpster1", 80, 200),
            new PropInstance("Dumpster", "Dumpster2", 940, 220),
            new PropInstance("Dumpster", "Dumpster3", 80, 620),
            new PropInstance("Dumpster", "Dumpster4", 940, 600),

            // === Trees (8, decor) ===
            new PropInstance("Tree", "Tree1", 50, 150),
            new PropInstance("Tree", "Tree2", 970, 150),
            new PropInstance("Tree", "Tree3", 50, 400),
            new PropInstance("Tree", "Tree4", 970, 400),
            new PropInstance("Tree", "Tree5", 50, 650),
            new PropInstance("Tree", "Tree6", 970, 650),
            new PropInstance("Tree", "Tree7", 512, 50),
            new PropInstance("Tree", "Tree8", 512, 750),

            // === Bushes (8, decor) ===
            new PropInstance("Bush", "Bush1", 150, 100),
            new PropInstance("Bush", "Bush2", 870, 100),
            new PropInstance("Bush", "Bush3", 150, 700),
            new PropInstance("Bush", "Bush4", 870, 700),
            new PropInstance("Bush", "Bush5", 350, 50),
            new PropInstance("Bush", "Bush6", 670, 50),
            new PropInstance("Bush", "Bush7", 350, 750),
            new PropInstance("Bush", "Bush8", 670, 750),

            // === Street lights (4, decor) ===
            new PropInstance("StreetLight", "Light1", 256, 200),
            new PropInstance("StreetLight", "Light2", 768, 200),
            new PropInstance("StreetLight", "Light3", 256, 600),
            new PropInstance("StreetLight", "Light4", 768, 600),
        };

        private static readonly Vector2 FoodSpawnauthored = new Vector2(512, 400);
        private static readonly Vector2 BotSpawnauthored = new Vector2(768, 300);

        private static readonly Color StreetLightPostColor = new Color(0.3f, 0.3f, 0.35f, 1f);
        private static readonly Vector2 StreetLightPostSizePx = new Vector2(8f, 40f);
        private static readonly Vector2 StreetLightPostCenterPx = new Vector2(0f, -10f);
        private static readonly Color StreetLightBulbColor = new Color(1f, 0.95f, 0.7f, 1f);
        private static readonly Vector2 StreetLightBulbSizePx = new Vector2(16f, 7f);
        private static readonly Vector2 StreetLightBulbCenterPx = new Vector2(0f, -31.5f);

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild Ohio Arena Prefab")]
        public static void RebuildMenu()
        {
            BuildInternal();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("OhioArenaPrefabBuilder: rebuilt Ohio prefab + props + registry entry.");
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
                Debug.Log("OhioArenaPrefabBuilder: BuildAll complete (Ohio).");
                Console.WriteLine("ohio_arena_prefab_builder: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"OhioArenaPrefabBuilder: FAILED {e}");
                Console.WriteLine($"ohio_arena_prefab_builder: ERROR {e.GetType().Name}: {e.Message}");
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
            {
                propPrefabs[type.Key] = type.Key == "StreetLight"
                    ? BuildStreetLightPrefab(type)
                    : BuildPropPrefab(type);
            }

            var ohioPrefab = BuildOhioPrefab(propPrefabs);
            UpsertRegistry(ohioPrefab);
        }

        private static GameObject BuildPropPrefab(PropType type)
        {
            var root = new GameObject(type.Key);
            try
            {
                if (type.IsObstacle)
                    root.layer = RequireLayer("Obstacle");

                if (!string.IsNullOrEmpty(type.TextureName))
                {
                    var spriteGo = new GameObject("Sprite");
                    spriteGo.transform.SetParent(root.transform, false);
                    spriteGo.transform.localScale = new Vector3(type.authoredSpriteScale, type.authoredSpriteScale, 1f);
                    var sr = spriteGo.AddComponent<SpriteRenderer>();
                    sr.sprite = LoadSprite($"{type.TextureDir}/{type.TextureName}");
                    sr.sortingOrder = 0;
                }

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

                    // ArenaObstacle.Radius is config/spawn-clearance-ONLY metadata on this path (the
                    // collider above is the actual blocking geometry) -- always the half-longer-
                    // rect-dimension value, even for Box shapes.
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

        private static GameObject BuildStreetLightPrefab(PropType type)
        {
            var root = new GameObject(type.Key);
            try
            {
                var whiteSprite = LoadSprite(SolidWhitePath);

                AddSolidRect(root.transform, "Post", whiteSprite, StreetLightPostColor,
                    StreetLightPostSizePx, StreetLightPostCenterPx, sortingOrder: 0);
                AddSolidRect(root.transform, "Light", whiteSprite, StreetLightBulbColor,
                    StreetLightBulbSizePx, StreetLightBulbCenterPx, sortingOrder: 1);

                AddShadowChild(root.transform, type);

                // Decor: no collider/ArenaObstacle (matches every other decor PropType).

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

        private static void AddSolidRect(Transform parent, string name, Sprite whiteSprite, Color color,
            Vector2 sizePx, Vector2 centerOffsetPx, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            // The shared sprite is a single native pixel imported at the arena PPU (96), so scaling by
            // the RAW pixel size converts it to exactly sizePx/PPU world units -- same "scale by the
            // authored px extent" trick everywhere else in this builder.
            go.transform.localScale = new Vector3(sizePx.x, sizePx.y, 1f);
            go.transform.localPosition = PixelOffsetToWorld(centerOffsetPx);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = whiteSprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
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
            shadowSr.sortingOrder = -2; // PickupAssetBuilder convention; see class doc "ARENA TEST-TEETH RETROFIT".
        }

        private static GameObject BuildOhioPrefab(Dictionary<string, GameObject> propPrefabs)
        {
            var arena = new GameObject("Ohio");
            try
            {
                var def = arena.AddComponent<ArenaDefinition>();
                var defSo = new SerializedObject(def);
                defSo.FindProperty("_id").enumValueIndex = (int)ArenaId.Ohio;
                defSo.FindProperty("_worldBounds").rectValue = ArenaDefinition.DefaultWorldBoundsUnits;
                defSo.ApplyModifiedPropertiesWithoutUndo();

                BuildBackground(arena.transform, def.WorldBounds);

                // Props spread outward to fill the arena; FoodSpawn stays unstretched at the arena
                // center while BotSpawn stretches like the props (see the spawn-marker calls below).
                Vector2 stretch = AuthoredCoordinateConverter.ComputeStretch(authoredCenter, def.WorldBounds.width * PPU, MaxStretch);

                var props = new GameObject("Props");
                props.transform.SetParent(arena.transform, false);
                foreach (var inst in Instances)
                {
                    if (!propPrefabs.TryGetValue(inst.TypeKey, out var propPrefab))
                        throw new InvalidOperationException($"Unknown prop type '{inst.TypeKey}'.");

                    var go = (GameObject)PrefabUtility.InstantiatePrefab(propPrefab, props.transform);
                    go.name = inst.Name;
                    go.transform.localPosition = AuthoredCoordinateConverter.PosToUnityStretched(inst.authoredPos, authoredCenter, stretch, PPU);
                    if (inst.RotationRadians != 0f)
                        go.transform.localRotation = Quaternion.Euler(0f, 0f, authoredRotationToUnityDegrees(inst.RotationRadians));
                }

                var spawnPoints = new GameObject(ArenaDefinition.SpawnPointsChildName);
                spawnPoints.transform.SetParent(arena.transform, false);
                AddSpawnMarker(spawnPoints.transform, "FoodSpawn", FoodSpawnauthored);
                AddStretchedSpawnMarker(spawnPoints.transform, "BotSpawn", BotSpawnauthored, stretch);

                var prefab = PrefabUtility.SaveAsPrefabAsset(arena, OhioPrefabPath);
                if (prefab == null)
                    throw new InvalidOperationException($"Failed to save Ohio prefab '{OhioPrefabPath}'.");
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

            float floorTexPx = 64f; // roadTexture_14.png is 64x64, same native size as Mall's tile.
            float scale = FloorTargetTileUnits * PPU / floorTexPx;
            bg.transform.localScale = new Vector3(scale, scale, 1f);
            bg.transform.localPosition = boundsUnits.center;

            var sr = bg.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite(BackgroundPath);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = new Vector2(boundsUnits.width / scale, boundsUnits.height / scale);
            sr.color = BackgroundTint;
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

        // Upserts the Ohio entry WITHOUT touching any other arena's registration -- Mall's (and every
        // to be an independent, re-runnable unit (plan "Idempotence and Recovery").
        private static void UpsertRegistry(GameObject ohioPrefab)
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
                if (entry.FindPropertyRelative("Id").enumValueIndex == (int)ArenaId.Ohio)
                {
                    existingIndex = i;
                    break;
                }
            }

            int index = existingIndex >= 0 ? existingIndex : arenas.arraySize;
            if (existingIndex < 0)
                arenas.arraySize++;

            var target = arenas.GetArrayElementAtIndex(index);
            target.FindPropertyRelative("Id").enumValueIndex = (int)ArenaId.Ohio;
            target.FindPropertyRelative("Prefab").objectReferenceValue = ohioPrefab;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(registry);
        }

        // ======================================================================================
        //  Conversion + asset helpers
        // ======================================================================================

        // third arena builder never re-duplicates this a third time).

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

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            string leaf = Path.GetFileName(folder);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
