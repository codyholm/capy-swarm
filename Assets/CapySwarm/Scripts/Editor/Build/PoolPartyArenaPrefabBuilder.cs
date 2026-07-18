using System;
using System.Collections.Generic;
using CapySwarm.Game;
using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class PoolPartyArenaPrefabBuilder
    {
        private const float PPU = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 10f;

        private const float MinSpawnClearancePx = 260f;

        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/PoolParty/Textures";
        private const string ShadowPath = ArenaSharedAssets.ShadowPath;
        private const string SolidWhitePath = ArenaSharedAssets.SolidWhitePath;

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/PoolParty/Props";
        private const string PoolPartyPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/PoolParty.prefab";
        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";

        private static readonly Color BackgroundColor = new Color(0.208f, 0.714f, 1.0f, 1f);

        private enum ColliderShape { None, Circle, Box }

        private sealed class PropType
        {
            public string Key;
            public string TextureName; // always under TexDir for this arena.
            public float authoredSpriteScale;
            public ColliderShape Shape;
            public Vector2 BoxSizePx;
            public float ColliderRadiusPx;  // Circle: THE collider radius. Box: config/spawn-clearance
                                             // radius (half the longer rect dim).
            // Nullable: only meaningful (and only ever read) for obstacle props -- see
            // on decor entries elsewhere; avoided here from the start).
            public ObstacleType? Type;
            public Vector2 ShadowScale;
            public Vector2 ShadowOffsetPx;
            public float ShadowAlpha;
            public bool IsObstacle => Shape != ColliderShape.None;
        }

        private static readonly PropType[] PropTypes =
        {
            // TikiBar (crop 02, CircleShape2D radius=90).
            new PropType { Key = "TikiBar", TextureName = "pool_party_02.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 90f, Type = ObstacleType.TikiBar, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },

            // Loungers (crops 03/04, RectangleShape2D 100x60 -> BoxCollider2D 100x60; config radius 50).
            new PropType { Key = "Lounger",    TextureName = "pool_party_03.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 60), ColliderRadiusPx = 50f, Type = ObstacleType.Lounger, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(10, 28), ShadowAlpha = 0.22f },
            new PropType { Key = "LoungerAlt", TextureName = "pool_party_04.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 60), ColliderRadiusPx = 50f, Type = ObstacleType.Lounger, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(10, 28), ShadowAlpha = 0.22f },

            // Umbrella (crop 14, CircleShape2D radius=70) -- see class doc, the most extreme scale
            // mismatch found (a 15x172px crop against a 140px-diameter collider).
            new PropType { Key = "Umbrella", TextureName = "pool_party_14.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 70f, Type = ObstacleType.Umbrella, ShadowScale = new Vector2(1.3f, 0.5f), ShadowOffsetPx = new Vector2(10, 32), ShadowAlpha = 0.22f },

            // Floats (crops 10/11, CircleShape2D radius=40 each).
            new PropType { Key = "FlamingoFloat", TextureName = "pool_party_10.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 40f, Type = ObstacleType.Float, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },
            new PropType { Key = "DuckFloat",     TextureName = "pool_party_11.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 40f, Type = ObstacleType.Float, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },

            // Beach balls (crops 07/08/09, CircleShape2D radius=25 each).
            new PropType { Key = "BeachBallYellow", TextureName = "pool_party_07.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 25f, Type = ObstacleType.BeachBall, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 18), ShadowAlpha = 0.2f },
            new PropType { Key = "BeachBallRed",    TextureName = "pool_party_08.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 25f, Type = ObstacleType.BeachBall, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 18), ShadowAlpha = 0.2f },
            new PropType { Key = "BeachBallBlue",   TextureName = "pool_party_09.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.Circle, ColliderRadiusPx = 25f, Type = ObstacleType.BeachBall, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 18), ShadowAlpha = 0.2f },

            // PoolLadder (crop 12, RectangleShape2D 40x80 -> BoxCollider2D 40x80; config radius 40).
            new PropType { Key = "PoolLadder", TextureName = "pool_party_12.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(40, 80), ColliderRadiusPx = 40f, Type = ObstacleType.Ladder, ShadowScale = new Vector2(0.8f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.22f },

            // DivingBoard (crop 13, RectangleShape2D 120x50 -> BoxCollider2D 120x50; config radius 60)
            // -- see class doc, collider aspect ratio is the transpose of the crop's own.
            new PropType { Key = "DivingBoard", TextureName = "pool_party_13.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 50), ColliderRadiusPx = 60f, Type = ObstacleType.DivingBoard, ShadowScale = new Vector2(1.5f, 0.45f), ShadowOffsetPx = new Vector2(12, 30), ShadowAlpha = 0.22f },

            // Cooler (crop 16, RectangleShape2D 60x50 -> BoxCollider2D 60x50; config radius 30).
            new PropType { Key = "Cooler", TextureName = "pool_party_16.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(60, 50), ColliderRadiusPx = 30f, Type = ObstacleType.Cooler, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 22), ShadowAlpha = 0.22f },

            // --- Decor (no collider/obstacle) --------------------------------------------------
            new PropType { Key = "PalmTreePotted", TextureName = "pool_party_00.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.2f },
            new PropType { Key = "PalmTreeTall",   TextureName = "pool_party_01.png", authoredSpriteScale = 0.6f,  Shape = ColliderShape.None, ShadowScale = new Vector2(0.9f, 0.4f), ShadowOffsetPx = new Vector2(8, 30), ShadowAlpha = 0.2f },
            new PropType { Key = "SideTable",      TextureName = "pool_party_06.png", authoredSpriteScale = 0.5f,  Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.35f), ShadowOffsetPx = new Vector2(6, 20), ShadowAlpha = 0.2f },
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
            // === PoolArea (4 obstacle instances) ===
            new PropInstance("FlamingoFloat", "FlamingoFloat", 480, 350, 0.15f),
            new PropInstance("DuckFloat", "DuckFloat", 560, 370, -0.1f),
            new PropInstance("DivingBoard", "DivingBoard", 50, 380),
            new PropInstance("PoolLadder", "PoolLadder", 960, 400),

            // === Lounging (12 instances: 10 obstacle [TikiBar x2, Lounger x2, LoungerAlt x2,
            // Umbrella x3, Cooler x1] + 2 decor [SideTable x2]) ===
            new PropInstance("TikiBar", "TikiBar1", 180, 400),
            new PropInstance("TikiBar", "TikiBar2", 850, 420, 0.3f),
            new PropInstance("Lounger", "Lounger1", 200, 180),
            new PropInstance("Lounger", "Lounger2", 800, 200, -0.2f),
            new PropInstance("LoungerAlt", "LoungerAlt1", 220, 650, 0.15f),
            new PropInstance("LoungerAlt", "LoungerAlt2", 780, 620),
            new PropInstance("Umbrella", "Umbrella1", 200, 160),
            new PropInstance("Umbrella", "Umbrella2", 800, 180),
            new PropInstance("Umbrella", "Umbrella3", 500, 700),
            new PropInstance("SideTable", "SideTable1", 230, 180),
            new PropInstance("SideTable", "SideTable2", 750, 200),
            new PropInstance("Cooler", "Cooler", 180, 230),

            // === Decorations (8 instances: 3 obstacle [BeachBall x3] + 5 decor [PalmTreeTall x2,
            // obstacle" -- off by one on both the total and the obstacle subset.)
            new PropInstance("PalmTreeTall", "PalmTall1", 100, 100),
            new PropInstance("PalmTreeTall", "PalmTall2", 920, 700),
            new PropInstance("PalmTreePotted", "PalmPotted1", 300, 150),
            new PropInstance("PalmTreePotted", "PalmPotted2", 700, 140),
            new PropInstance("PalmTreePotted", "PalmPotted3", 510, 640),
            new PropInstance("BeachBallBlue", "BeachBallBlue", 350, 300),
            new PropInstance("BeachBallRed", "BeachBallRed", 650, 320, 0.4f),
            new PropInstance("BeachBallYellow", "BeachBallYellow", 500, 520, -0.3f),
        };

        private static readonly Vector2 FoodSpawnauthored = new Vector2(512, 400);
        private static readonly Vector2 BotSpawnauthored = new Vector2(300, 500);

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild PoolParty Arena Prefab")]
        public static void RebuildMenu()
        {
            BuildInternal();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("PoolPartyArenaPrefabBuilder: rebuilt PoolParty prefab + props + registry entry.");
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
                Debug.Log("PoolPartyArenaPrefabBuilder: BuildAll complete (PoolParty).");
                Console.WriteLine("poolparty_arena_prefab_builder: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"PoolPartyArenaPrefabBuilder: FAILED {e}");
                Console.WriteLine($"poolparty_arena_prefab_builder: ERROR {e.GetType().Name}: {e.Message}");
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

            var poolPartyPrefab = BuildPoolPartyPrefab(propPrefabs);
            UpsertRegistry(poolPartyPrefab);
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

        private static GameObject BuildPoolPartyPrefab(Dictionary<string, GameObject> propPrefabs)
        {
            var arena = new GameObject("PoolParty");
            try
            {
                var def = arena.AddComponent<ArenaDefinition>();
                var defSo = new SerializedObject(def);
                defSo.FindProperty("_id").enumValueIndex = (int)ArenaId.PoolParty;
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

                var prefab = PrefabUtility.SaveAsPrefabAsset(arena, PoolPartyPrefabPath);
                if (prefab == null)
                    throw new InvalidOperationException($"Failed to save PoolParty prefab '{PoolPartyPrefabPath}'.");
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

        // Upserts the PoolParty entry WITHOUT touching any other arena's registration (Ohio/NightMarket
        // precedent) -- Mall's/Ohio's/NightMarket's entries must survive re-running this builder.
        private static void UpsertRegistry(GameObject poolPartyPrefab)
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
                if (entry.FindPropertyRelative("Id").enumValueIndex == (int)ArenaId.PoolParty)
                {
                    existingIndex = i;
                    break;
                }
            }

            int index = existingIndex >= 0 ? existingIndex : arenas.arraySize;
            if (existingIndex < 0)
                arenas.arraySize++;

            var target = arenas.GetArrayElementAtIndex(index);
            target.FindPropertyRelative("Id").enumValueIndex = (int)ArenaId.PoolParty;
            target.FindPropertyRelative("Prefab").objectReferenceValue = poolPartyPrefab;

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
