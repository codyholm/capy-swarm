using System;
using System.Collections.Generic;
using System.IO;
using CapySwarm.Game;
using CapySwarm.Rendering;
using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class NightMarketArenaPrefabBuilder
    {
        private const float PPU = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 10f;

        private const float MinSpawnClearancePx = 280f;

        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/NightMarket/Textures";
        // Shadow/solid-white paths + bake logic hoisted to ArenaSharedAssets (arena test-teeth
        // retrofit, before PoolParty) -- was duplicated across all three arena builders.
        private const string ShadowPath = ArenaSharedAssets.ShadowPath;
        private const string SolidWhitePath = ArenaSharedAssets.SolidWhitePath;
        private const string GlowPath = "Assets/CapySwarm/Content/Art/Pickups/glow.png"; // shared with PickupAssetBuilder.

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/NightMarket/Props";
        private const string NightMarketPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/NightMarket.prefab";
        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";

        private static readonly Color BackgroundColor = new Color(0.102f, 0.102f, 0.180f, 1f);

        // Glow-ring combined scale, identical for all 3 glow props here: authored node scale (2.0) x
        // (GlowRadius 24 / 32, "texture is 64x64 radius 32" for the authored glow texture) = 1.5.
        private const float GlowChildScale = 1.5f;

        private enum ColliderShape { None, Circle, Box }

        private sealed class PropType
        {
            public string Key;
            public string TextureName; // always under TexDir for this arena.
            public float authoredSpriteScale;
            public ColliderShape Shape;
            public Vector2 BoxSizePx;
            public float ColliderRadiusPx;  // Circle: THE collider radius. Box: config/spawn-clearance
                                             // radius (half the longer rect dim) -- see
                                             // OhioArenaPrefabBuilder's class doc "COLLISION SHAPE".
            // Nullable: only meaningful (and only ever read) for obstacle props -- see
            // "byte-identical" actually meant for the resulting prefab rebuild (YAML document
            // order + fileID anchors differ; semantic content does not).
            public ObstacleType? Type;
            public Vector2 ShadowScale;
            public Vector2 ShadowOffsetPx;
            public float ShadowAlpha;
            public bool HasGlow;
            public Color GlowColor;
            public bool IsObstacle => Shape != ColliderShape.None;
        }

        private static readonly PropType[] PropTypes =
        {
            // --- Obstacles (StaticBody2D, collision_layer=1 collision_mask=0, groups=["obstacle"]) ---

            // TraditionalGate (crop 02, 194x197px @ 0.6 = ~116x118px rendered): RectangleShape2D
            // 140x100 -> BoxCollider2D 140x100; config radius = 70 (half the longer dim, 140).
            new PropType { Key = "Gate", TextureName = "night_market_02.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(140, 100), ColliderRadiusPx = 70f, Type = ObstacleType.Gate, ShadowScale = new Vector2(2.0f, 0.5f), ShadowOffsetPx = new Vector2(10, 45), ShadowAlpha = 0.22f },

            // Food stalls (all RectangleShape2D 120x80 -> BoxCollider2D 120x80; config radius = 60):
            // 3 distinct crops/textures sharing the same collider footprint.
            new PropType { Key = "FoodStall",     TextureName = "night_market_03.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 80), ColliderRadiusPx = 60f, Type = ObstacleType.Stall, ShadowScale = new Vector2(1.6f, 0.45f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },
            new PropType { Key = "FoodStallAlt",  TextureName = "night_market_04.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 80), ColliderRadiusPx = 60f, Type = ObstacleType.Stall, ShadowScale = new Vector2(1.6f, 0.45f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },
            new PropType { Key = "FoodStallAlt2", TextureName = "night_market_05.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(120, 80), ColliderRadiusPx = 60f, Type = ObstacleType.Stall, ShadowScale = new Vector2(1.6f, 0.45f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.22f },

            // Barrel (crop 06, 36x62px @ 0.6 = ~22x37px rendered): CircleShape2D radius=45 --
            // see class doc "NUMBERED SPRITESHEET CROPS", the most extreme scale mismatch found
            // (collider more than 2x the visual footprint). Retained as authored.
            new PropType { Key = "Barrel", TextureName = "night_market_06.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 45f, Type = ObstacleType.Barrel, ShadowScale = new Vector2(1.0f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },

            // CrateStack (crop 07, 143x149px @ 0.6 = ~86x89px rendered): RectangleShape2D 80x80 --
            // reasonably matched. Config radius = 40 (half the longer dim, 80).
            new PropType { Key = "CrateStack", TextureName = "night_market_07.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(80, 80), ColliderRadiusPx = 40f, Type = ObstacleType.Crate, ShadowScale = new Vector2(1.1f, 0.45f), ShadowOffsetPx = new Vector2(8, 30), ShadowAlpha = 0.2f },

            // TakoyakiGrill (crop 09, 119x122px @ 0.6 = ~71x73px rendered): CircleShape2D radius=50 --
            // moderately oversized vs. visual (see class doc "NUMBERED SPRITESHEET CROPS").
            new PropType { Key = "TakoyakiGrill", TextureName = "night_market_09.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.CookingStation, ShadowScale = new Vector2(1.1f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },

            // DumplingSteamer (crop 10, 202x262px @ 0.6 = ~121x157px rendered): CircleShape2D
            // radius=50 -- collider smaller than visual (typical: footprint narrower than full sprite
            // height), no mismatch flagged.
            new PropType { Key = "DumplingSteamer", TextureName = "night_market_10.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 50f, Type = ObstacleType.CookingStation, ShadowScale = new Vector2(1.1f, 0.4f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.2f },

            // FoodCart (crop 11, 278x231px @ 0.6 = ~167x139px rendered): RectangleShape2D 100x70 --
            // collider smaller than visual (cart's wheels/handle extend visual bounds beyond its
            // footprint), no mismatch flagged. Config radius = 50 (half the longer dim, 100).
            new PropType { Key = "FoodCart", TextureName = "night_market_11.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(100, 70), ColliderRadiusPx = 50f, Type = ObstacleType.Cart, ShadowScale = new Vector2(1.4f, 0.45f), ShadowOffsetPx = new Vector2(10, 32), ShadowAlpha = 0.22f },

            // --- Decor (no collider/obstacle) --------------------------------------------------

            // StreetLamp (crop 01) + Lantern (crop 00): both warm-orange glow.
            new PropType { Key = "StreetLamp", TextureName = "night_market_01.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(6, 22), ShadowAlpha = 0.18f, HasGlow = true, GlowColor = new Color(1.0f, 0.533f, 0.2f, 0.6f) },
            new PropType { Key = "Lantern", TextureName = "night_market_00.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.6f, 0.3f), ShadowOffsetPx = new Vector2(5, 18), ShadowAlpha = 0.16f, HasGlow = true, GlowColor = new Color(1.0f, 0.533f, 0.2f, 0.6f) },
            // LanternAlt (crop 12, shared with Banner below) -- red glow variant.
            new PropType { Key = "LanternAlt", TextureName = "night_market_12.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.6f, 0.3f), ShadowOffsetPx = new Vector2(5, 18), ShadowAlpha = 0.16f, HasGlow = true, GlowColor = new Color(1.0f, 0.2f, 0.2f, 0.5f) },

            // RamenBowl (crop 08): no glow.
            new PropType { Key = "RamenBowl", TextureName = "night_market_08.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.7f, 0.3f), ShadowOffsetPx = new Vector2(5, 15), ShadowAlpha = 0.15f },
            // Banner (crop 12, shared with LanternAlt above) -- no glow.
            new PropType { Key = "Banner", TextureName = "night_market_12.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.0f, 0.25f), ShadowOffsetPx = new Vector2(5, 12), ShadowAlpha = 0.12f },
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
            // === Stalls (9 obstacle instances) ===
            new PropInstance("Gate", "Gate1", 512, 80),
            new PropInstance("FoodStall", "FoodStall1", 120, 280, 0.05f),
            new PropInstance("FoodStallAlt", "FoodStallAlt1", 120, 440),
            new PropInstance("FoodStall", "FoodStall2", 900, 300, -0.05f),
            new PropInstance("FoodStallAlt2", "FoodStallAlt2_1", 900, 480),
            new PropInstance("FoodStallAlt", "FoodStallAlt1_2", 200, 680, 0.1f),
            new PropInstance("FoodCart", "FoodCart1", 820, 160, -0.08f),
            new PropInstance("TakoyakiGrill", "TakoyakiGrill1", 300, 560),
            new PropInstance("DumplingSteamer", "DumplingSteamer1", 720, 600),

            // === Lighting (7 decor instances) ===
            new PropInstance("StreetLamp", "StreetLamp1", 500, 200),
            new PropInstance("StreetLamp", "StreetLamp2", 500, 600),
            new PropInstance("Lantern", "Lantern1", 280, 140),
            new PropInstance("Lantern", "Lantern2", 730, 140),
            new PropInstance("Lantern", "Lantern3", 100, 580),
            new PropInstance("LanternAlt", "LanternAlt1", 920, 100),
            new PropInstance("LanternAlt", "LanternAlt2", 80, 140),

            // === Decorations (8 instances: 4 obstacle Barrel/CrateStack, 4 decor RamenBowl/Banner) ===
            new PropInstance("Barrel", "Barrel1", 820, 680),
            new PropInstance("Barrel", "Barrel2", 60, 360),
            new PropInstance("CrateStack", "CrateStack1", 940, 650, 0.15f),
            new PropInstance("CrateStack", "CrateStack2", 60, 680),
            new PropInstance("RamenBowl", "RamenBowl1", 400, 350),
            new PropInstance("RamenBowl", "RamenBowl2", 650, 450),
            new PropInstance("Banner", "Banner1", 350, 80),
            new PropInstance("Banner", "Banner2", 680, 80),
        };

        private static readonly Vector2 FoodSpawnauthored = new Vector2(512, 400);
        private static readonly Vector2 BotSpawnauthored = new Vector2(300, 500);

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild NightMarket Arena Prefab")]
        public static void RebuildMenu()
        {
            BuildInternal();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("NightMarketArenaPrefabBuilder: rebuilt NightMarket prefab + props + registry entry.");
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
                Debug.Log("NightMarketArenaPrefabBuilder: BuildAll complete (NightMarket).");
                Console.WriteLine("nightmarket_arena_prefab_builder: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"NightMarketArenaPrefabBuilder: FAILED {e}");
                Console.WriteLine($"nightmarket_arena_prefab_builder: ERROR {e.GetType().Name}: {e.Message}");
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
            RequireGlowSprite();
            AssetDatabase.Refresh();

            var propPrefabs = new Dictionary<string, GameObject>();
            foreach (var type in PropTypes)
                propPrefabs[type.Key] = BuildPropPrefab(type);

            var nightMarketPrefab = BuildNightMarketPrefab(propPrefabs);
            UpsertRegistry(nightMarketPrefab);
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

                if (type.HasGlow)
                    AddGlowChild(root.transform, type);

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
            // -2 (not -1): matches PickupAssetBuilder's Shadow(-2)/Glow(-1)/Icon(0) convention -- see
            // class doc "ARENA TEST-TEETH RETROFIT". Shadow and Glow previously both sat at -1, an
            // undefined same-order tie.
            shadowSr.sortingOrder = -2;
        }

        private static void AddGlowChild(Transform parent, PropType type)
        {
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(parent, false);
            glowGo.transform.localScale = new Vector3(GlowChildScale, GlowChildScale, 1f);
            var glowSr = glowGo.AddComponent<SpriteRenderer>();
            glowSr.sprite = LoadSprite(GlowPath);
            glowSr.color = type.GlowColor;
            glowSr.sortingOrder = -1;

            var pulse = glowGo.AddComponent<GlowPulse>();
            var so = new SerializedObject(pulse);
            so.FindProperty("_pulseSpeed").floatValue = 1.5f;
            so.FindProperty("_pulseAmount").floatValue = 0.3f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject BuildNightMarketPrefab(Dictionary<string, GameObject> propPrefabs)
        {
            var arena = new GameObject("NightMarket");
            try
            {
                var def = arena.AddComponent<ArenaDefinition>();
                var defSo = new SerializedObject(def);
                defSo.FindProperty("_id").enumValueIndex = (int)ArenaId.NightMarket;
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

                var prefab = PrefabUtility.SaveAsPrefabAsset(arena, NightMarketPrefabPath);
                if (prefab == null)
                    throw new InvalidOperationException($"Failed to save NightMarket prefab '{NightMarketPrefabPath}'.");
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

        // Upserts the NightMarket entry WITHOUT touching any other arena's registration (Ohio's
        // UpsertRegistry precedent) -- Mall's and Ohio's entries must survive re-running this builder.
        private static void UpsertRegistry(GameObject nightMarketPrefab)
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
                if (entry.FindPropertyRelative("Id").enumValueIndex == (int)ArenaId.NightMarket)
                {
                    existingIndex = i;
                    break;
                }
            }

            int index = existingIndex >= 0 ? existingIndex : arenas.arraySize;
            if (existingIndex < 0)
                arenas.arraySize++;

            var target = arenas.GetArrayElementAtIndex(index);
            target.FindPropertyRelative("Id").enumValueIndex = (int)ArenaId.NightMarket;
            target.FindPropertyRelative("Prefab").objectReferenceValue = nightMarketPrefab;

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


        // this builder only requires it to already exist rather than baking its own duplicate copy.
        // Run PickupAssetBuilder.BuildAll first if this throws.
        private static void RequireGlowSprite()
        {
            if (AssetDatabase.LoadAssetAtPath<Sprite>(GlowPath) == null)
                throw new InvalidOperationException(
                    $"Expected a Sprite at '{GlowPath}' (run CapySwarm.Editor.Build.PickupAssetBuilder.BuildAll first).");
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
