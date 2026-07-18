using System;
using System.Collections.Generic;
using System.IO;
using CapySwarm.Game;
using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class ArenaPrefabBuilder
    {
        private const float PPU = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 8f;

        // --- asset paths ------------------------------------------------------------------------
        private const string RpgDir = "Assets/CapySwarm/Content/Art/Arenas/Mall/Mall_Props/Textures/rpg";
        private const string FloorPath = "Assets/CapySwarm/Content/Art/Arenas/Mall/Textures/mall_floor_tile.png";
        // Shadow path + bake logic hoisted to ArenaSharedAssets (arena test-teeth retrofit, before
        // PoolParty) -- was duplicated in this class, OhioArenaPrefabBuilder, and
        // NightMarketArenaPrefabBuilder.
        private const string ShadowPath = ArenaSharedAssets.ShadowPath;

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/Mall/Props";
        private const string MallPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/Mall.prefab";
        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";

        private const float FloorTargetTileUnits = 2.6666667f;

        private sealed class PropType
        {
            public string Key;
            public string TextureName;   // null => decor with no sprite (MallSign was flat-color)
            public float authoredSpriteScale;
            public float ColliderRadiusPx; // 0 => decor, no collider/obstacle
            public ObstacleType Type;
            public Vector2 ShadowScale;
            public Vector2 ShadowOffsetPx;
            public float ShadowAlpha;
            public bool IsObstacle => ColliderRadiusPx > 0f;
        }

        private static readonly PropType[] PropTypes =
        {
            new PropType { Key = "Fountain",    TextureName = "fountain.png",         authoredSpriteScale = 0.52f,  ColliderRadiusPx = 110f, Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.95f, 0.64f), ShadowOffsetPx = new Vector2(12, 38), ShadowAlpha = 0.22f },
            new PropType { Key = "BurgerStall", TextureName = "burger_stall.png",     authoredSpriteScale = 0.52f,  ColliderRadiusPx = 104f, Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.95f, 0.64f), ShadowOffsetPx = new Vector2(12, 40), ShadowAlpha = 0.22f },
            new PropType { Key = "TacoStand",   TextureName = "taco_stand.png",       authoredSpriteScale = 0.49f,  ColliderRadiusPx = 99f,  Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.82f, 0.60f), ShadowOffsetPx = new Vector2(12, 38), ShadowAlpha = 0.22f },
            new PropType { Key = "IceCream",    TextureName = "ice_cream_cart.png",   authoredSpriteScale = 0.418f, ColliderRadiusPx = 80f,  Type = ObstacleType.Fountain, ShadowScale = new Vector2(1.42f, 0.52f), ShadowOffsetPx = new Vector2(10, 33), ShadowAlpha = 0.22f },
            new PropType { Key = "Kiosk",       TextureName = "kiosk_striped.png",    authoredSpriteScale = 0.54f,  ColliderRadiusPx = 110f, Type = ObstacleType.Fountain, ShadowScale = new Vector2(2.15f, 0.70f), ShadowOffsetPx = new Vector2(14, 42), ShadowAlpha = 0.22f },
            new PropType { Key = "Bench",       TextureName = "bench.png",            authoredSpriteScale = 0.374f, ColliderRadiusPx = 60f,  Type = ObstacleType.Bench,    ShadowScale = new Vector2(1.15f, 0.46f), ShadowOffsetPx = new Vector2(9, 26),  ShadowAlpha = 0.22f },
            new PropType { Key = "Planter",     TextureName = "planter_tropical.png", authoredSpriteScale = 0.50f,  ColliderRadiusPx = 92f,  Type = ObstacleType.Plant,    ShadowScale = new Vector2(1.58f, 0.54f), ShadowOffsetPx = new Vector2(12, 34), ShadowAlpha = 0.22f },
            new PropType { Key = "PalmTree",    TextureName = "palm_tree.png",        authoredSpriteScale = 0.47f,  ColliderRadiusPx = 74f,  Type = ObstacleType.Plant,    ShadowScale = new Vector2(1.40f, 0.44f), ShadowOffsetPx = new Vector2(9, 29),  ShadowAlpha = 0.20f },
            new PropType { Key = "TrashCan",    TextureName = "trash_can.png",        authoredSpriteScale = 0.315f, ColliderRadiusPx = 42f,  Type = ObstacleType.Cone,     ShadowScale = new Vector2(0.82f, 0.36f), ShadowOffsetPx = new Vector2(4, 19),  ShadowAlpha = 0.20f },
            new PropType { Key = "MallSign",    TextureName = null,                   authoredSpriteScale = 1f,     ColliderRadiusPx = 0f,   Type = ObstacleType.Plant,    ShadowScale = new Vector2(0.5f, 0.2f),   ShadowOffsetPx = new Vector2(4, 20),  ShadowAlpha = 0.20f },
        };

        private sealed class PropInstance
        {
            public string TypeKey;
            public string Name;
            public Vector2 authoredPos;
            public PropInstance(string typeKey, string name, float x, float y)
            { TypeKey = typeKey; Name = name; authoredPos = new Vector2(x, y); }
        }

        private static readonly PropInstance[] Instances =
        {
            // Fountains (5)
            new PropInstance("Fountain", "FountainCenter", 512, 400),
            new PropInstance("Fountain", "FountainNW", 200, 300),
            new PropInstance("Fountain", "FountainNE", 824, 300),
            new PropInstance("Fountain", "FountainSW", 200, 500),
            new PropInstance("Fountain", "FountainSE", 824, 500),
            // Burger stalls (2)
            new PropInstance("BurgerStall", "BurgerStall1", 180, 140),
            new PropInstance("BurgerStall", "BurgerStall2", 180, 660),
            // Taco stands (2)
            new PropInstance("TacoStand", "TacoStand1", 512, 100),
            new PropInstance("TacoStand", "TacoStand2", 512, 700),
            // Ice cream carts (2)
            new PropInstance("IceCream", "IceCream1", 844, 140),
            new PropInstance("IceCream", "IceCream2", 844, 660),
            // Kiosks (4)
            new PropInstance("Kiosk", "Kiosk1", 300, 280),
            new PropInstance("Kiosk", "Kiosk2", 724, 280),
            new PropInstance("Kiosk", "Kiosk3", 300, 520),
            new PropInstance("Kiosk", "Kiosk4", 724, 520),
            // Benches (10)
            new PropInstance("Bench", "BenchN1", 400, 300),
            new PropInstance("Bench", "BenchN2", 624, 300),
            new PropInstance("Bench", "BenchS1", 400, 500),
            new PropInstance("Bench", "BenchS2", 624, 500),
            new PropInstance("Bench", "BenchW1", 80, 250),
            new PropInstance("Bench", "BenchW2", 80, 400),
            new PropInstance("Bench", "BenchW3", 80, 550),
            new PropInstance("Bench", "BenchE1", 944, 250),
            new PropInstance("Bench", "BenchE2", 944, 400),
            new PropInstance("Bench", "BenchE3", 944, 550),
            // Planters (8)
            new PropInstance("Planter", "PlanterNW", 80, 80),
            new PropInstance("Planter", "PlanterNE", 944, 80),
            new PropInstance("Planter", "PlanterSW", 80, 720),
            new PropInstance("Planter", "PlanterSE", 944, 720),
            new PropInstance("Planter", "PlanterN", 350, 80),
            new PropInstance("Planter", "PlanterN2", 674, 80),
            new PropInstance("Planter", "PlanterS", 350, 720),
            new PropInstance("Planter", "PlanterS2", 674, 720),
            // Palm trees (8)
            new PropInstance("PalmTree", "PalmNW", 160, 180),
            new PropInstance("PalmTree", "PalmNE", 864, 180),
            new PropInstance("PalmTree", "PalmSW", 160, 620),
            new PropInstance("PalmTree", "PalmSE", 864, 620),
            new PropInstance("PalmTree", "PalmW1", 60, 330),
            new PropInstance("PalmTree", "PalmW2", 60, 470),
            new PropInstance("PalmTree", "PalmE1", 964, 330),
            new PropInstance("PalmTree", "PalmE2", 964, 470),
            // Trash cans (10)
            new PropInstance("TrashCan", "Trash1", 280, 180),
            new PropInstance("TrashCan", "Trash2", 744, 180),
            new PropInstance("TrashCan", "Trash3", 280, 620),
            new PropInstance("TrashCan", "Trash4", 744, 620),
            new PropInstance("TrashCan", "Trash5", 450, 350),
            new PropInstance("TrashCan", "Trash6", 574, 350),
            new PropInstance("TrashCan", "Trash7", 450, 450),
            new PropInstance("TrashCan", "Trash8", 574, 450),
            new PropInstance("TrashCan", "Trash9", 140, 400),
            new PropInstance("TrashCan", "Trash10", 884, 400),
            // Sign (1, decor)
            new PropInstance("MallSign", "MallSign", 512, 50),
        };

        private static readonly Vector2 FoodSpawnauthored = new Vector2(512, 400);
        private static readonly Vector2 BotSpawnauthored = new Vector2(768, 250);

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild Mall Arena Prefab")]
        public static void RebuildMenu()
        {
            BuildInternal();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("ArenaPrefabBuilder: rebuilt Mall prefab + props + registry.");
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
                Debug.Log("ArenaPrefabBuilder: BuildAll complete (Mall).");
                Console.WriteLine("arena_prefab_builder: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"ArenaPrefabBuilder: FAILED {e}");
                Console.WriteLine($"arena_prefab_builder: ERROR {e.GetType().Name}: {e.Message}");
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
            AssetDatabase.Refresh();

            var propPrefabs = new Dictionary<string, GameObject>();
            foreach (var type in PropTypes)
                propPrefabs[type.Key] = BuildPropPrefab(type);

            var mallPrefab = BuildMallPrefab(propPrefabs);
            BuildRegistry(mallPrefab);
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
                    sr.sprite = LoadSprite($"{RpgDir}/{type.TextureName}");
                    sr.sortingOrder = 0;
                }

                var shadowGo = new GameObject("Shadow");
                shadowGo.transform.SetParent(root.transform, false);
                shadowGo.transform.localScale = new Vector3(type.ShadowScale.x, type.ShadowScale.y, 1f);
                shadowGo.transform.localPosition = PixelOffsetToWorld(type.ShadowOffsetPx);
                var shadowSr = shadowGo.AddComponent<SpriteRenderer>();
                shadowSr.sprite = LoadSprite(ShadowPath);
                shadowSr.color = new Color(0f, 0f, 0f, type.ShadowAlpha);
                // -2 (not -1): matches PickupAssetBuilder's ShadowSortingOrder convention, reserving
                // -1 for a Glow child when a future Mall prop ever needs one (arena test-teeth
                // retrofit -- NightMarket's Shadow/Glow both sat at -1, an undefined tie).
                shadowSr.sortingOrder = -2;

                // Obstacle: CircleCollider2D on the (scale-1) root + ArenaObstacle metadata.
                if (type.IsObstacle)
                {
                    float radiusUnits = type.ColliderRadiusPx / PPU;
                    var col = root.AddComponent<CircleCollider2D>();
                    col.radius = radiusUnits;

                    var obstacle = root.AddComponent<ArenaObstacle>();
                    var so = new SerializedObject(obstacle);
                    so.FindProperty("_type").enumValueIndex = (int)type.Type;
                    so.FindProperty("_radius").floatValue = radiusUnits;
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

        private static GameObject BuildMallPrefab(Dictionary<string, GameObject> propPrefabs)
        {
            var arena = new GameObject("Mall");
            try
            {
                var def = arena.AddComponent<ArenaDefinition>();
                var defSo = new SerializedObject(def);
                defSo.FindProperty("_id").enumValueIndex = (int)ArenaId.Mall;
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
                }

                var spawnPoints = new GameObject(ArenaDefinition.SpawnPointsChildName);
                spawnPoints.transform.SetParent(arena.transform, false);
                AddSpawnMarker(spawnPoints.transform, "FoodSpawn", FoodSpawnauthored);
                AddStretchedSpawnMarker(spawnPoints.transform, "BotSpawn", BotSpawnauthored, stretch);

                var prefab = PrefabUtility.SaveAsPrefabAsset(arena, MallPrefabPath);
                if (prefab == null)
                    throw new InvalidOperationException($"Failed to save Mall prefab '{MallPrefabPath}'.");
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

            // Scale the tile so each 64px tile renders at FloorTargetTileUnits; size (pre-scale, in
            // local units) covers the full bounds. Keeps the Tiled mesh's vertex count bounded.
            float floorTexPx = 64f;
            float scale = FloorTargetTileUnits * PPU / floorTexPx; // = 4 for 64px @ 2.667 units
            bg.transform.localScale = new Vector3(scale, scale, 1f);
            bg.transform.localPosition = boundsUnits.center; // bounds are centered, so (0,0)

            var sr = bg.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite(FloorPath);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = new Vector2(boundsUnits.width / scale, boundsUnits.height / scale);
            sr.sortingOrder = -1000; // behind every prop/shadow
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

        // Upserts the Mall entry WITHOUT touching any other arena's registration (decision
        // to do — that wiped every OTHER arena's registry entry whenever Mall's builder ran after
        // OhioArenaPrefabBuilder.UpsertRegistry / NightMarketArenaPrefabBuilder.UpsertRegistry exactly).
        private static void BuildRegistry(GameObject mallPrefab)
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
                var candidate = arenas.GetArrayElementAtIndex(i);
                if (candidate.FindPropertyRelative("Id").enumValueIndex == (int)ArenaId.Mall)
                {
                    existingIndex = i;
                    break;
                }
            }

            int index = existingIndex >= 0 ? existingIndex : arenas.arraySize;
            if (existingIndex < 0)
                arenas.arraySize++;

            var entry = arenas.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("Id").enumValueIndex = (int)ArenaId.Mall;
            entry.FindPropertyRelative("Prefab").objectReferenceValue = mallPrefab;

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
