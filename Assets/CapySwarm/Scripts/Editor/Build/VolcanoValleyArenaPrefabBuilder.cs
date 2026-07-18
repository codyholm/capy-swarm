using System;
using System.Collections.Generic;
using CapySwarm.Game;
using CapySwarm.Rendering;
using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class VolcanoValleyArenaPrefabBuilder
    {
        private const float PPU = CapySwarm.Rendering.ViewScale.PixelsPerUnit;

        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const float MaxStretch = 10f;

        private const float MinSpawnClearancePx = 300f;

        // --- asset paths ------------------------------------------------------------------------
        private const string TexDir = "Assets/CapySwarm/Content/Art/Arenas/VolcanoValley/Textures";
        private const string ShadowPath = ArenaSharedAssets.ShadowPath;
        private const string SolidWhitePath = ArenaSharedAssets.SolidWhitePath;
        private const string GlowPath = "Assets/CapySwarm/Content/Art/Pickups/glow.png"; // shared with PickupAssetBuilder/NightMarket.

        private const string PropPrefabDir = "Assets/CapySwarm/Content/Prefabs/Arenas/VolcanoValley/Props";
        private const string VolcanoValleyPrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/VolcanoValley.prefab";
        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";

        private static readonly Color BackgroundColor = new Color(0.239f, 0.157f, 0.090f, 1f);

        // Glow-ring combined scale formula (same as NightMarket): authored node scale x
        // (GlowRadius 24 / 32, "texture is 64x64 radius 32" for the authored glow texture). Every VolcanoValley
        // glow prop authors GlowRadius=24, so this ratio (0.75) is constant even though the node scale
        // itself varies per prop (unlike NightMarket, where node scale was also uniform).
        private const float GlowRadiusRatio = 24f / 32f;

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
            // Nullable: only meaningful (and only ever read) for obstacle props -- see
            public ObstacleType? Type;
            public Vector2 ShadowScale;
            public Vector2 ShadowOffsetPx;
            public float ShadowAlpha;
            public bool IsObstacle => Shape != ColliderShape.None;

            // Glow (a first for obstacle props here -- see class doc "GLOW ON OBSTACLE PROPS").
            public bool HasGlow;
            public Color GlowColor;
            public float GlowNodeScale;   // authored glow-ring scale (varies per prop here).
            public float PulseSpeed;
            public float PulseAmount;
        }

        private static readonly PropType[] PropTypes =
        {
            new PropType { Key = "Volcano", TextureName = "volcano_06.png", authoredSpriteScale = 0.65f, Shape = ColliderShape.Circle, ColliderRadiusPx = 120f, Type = ObstacleType.Volcano, ShadowScale = new Vector2(2.4f, 0.8f), ShadowOffsetPx = new Vector2(12, 60), ShadowAlpha = 0.3f },
            // VolcanoSmall (crop 20, CircleShape2D radius=70) -- see class doc, most extreme oversize mismatch (~2.05x).
            new PropType { Key = "VolcanoSmall", TextureName = "volcano_20.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 70f, Type = ObstacleType.Volcano, ShadowScale = new Vector2(1.4f, 0.5f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.26f },
            // VolcanoStump (crop 05, CircleShape2D radius=80) -- ~1.89x oversize, see class doc.
            new PropType { Key = "VolcanoStump", TextureName = "volcano_05.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 80f, Type = ObstacleType.Volcano, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.26f },

            // --- Obstacles: lava --------------------------------------------------------------------
            // LavaPoolLarge (crop 03, CircleShape2D radius=70) -- glowing obstacle, a first (see class doc).
            new PropType { Key = "LavaPoolLarge", TextureName = "volcano_03.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 70f, Type = ObstacleType.LavaPool, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(10, 30), ShadowAlpha = 0.22f, HasGlow = true, GlowColor = new Color(1.0f, 0.4f, 0.0f, 0.6f), GlowNodeScale = 2.5f, PulseSpeed = 1.2f, PulseAmount = 0.3f },
            // LavaRiver (crop 14, RectangleShape2D 110x50 -> BoxCollider2D 110x50; config radius 55) -- glowing obstacle;
            // collider notably SMALLER than the rendered crop on both axes, see class doc.
            new PropType { Key = "LavaRiver", TextureName = "volcano_14.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Box, BoxSizePx = new Vector2(110, 50), ColliderRadiusPx = 55f, Type = ObstacleType.LavaRiver, ShadowScale = new Vector2(1.8f, 0.4f), ShadowOffsetPx = new Vector2(8, 25), ShadowAlpha = 0.2f, HasGlow = true, GlowColor = new Color(1.0f, 0.4f, 0.0f, 0.6f), GlowNodeScale = 2.2f, PulseSpeed = 1.0f, PulseAmount = 0.25f },

            // --- Obstacles: rocks ---------------------------------------------------------------
            new PropType { Key = "RockLarge", TextureName = "volcano_10.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 80f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.4f, 0.5f), ShadowOffsetPx = new Vector2(10, 35), ShadowAlpha = 0.24f },
            new PropType { Key = "RockFormation", TextureName = "volcano_11.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 85f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.6f, 0.6f), ShadowOffsetPx = new Vector2(10, 45), ShadowAlpha = 0.26f },
            new PropType { Key = "RockTerrain", TextureName = "volcano_21.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 90f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.8f, 0.6f), ShadowOffsetPx = new Vector2(10, 40), ShadowAlpha = 0.24f },
            new PropType { Key = "RockMedium", TextureName = "volcano_09.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.Circle, ColliderRadiusPx = 60f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.1f, 0.45f), ShadowOffsetPx = new Vector2(8, 28), ShadowAlpha = 0.22f },
            new PropType { Key = "RockBoulder", TextureName = "volcano_15.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 65f, Type = ObstacleType.Rock, ShadowScale = new Vector2(1.2f, 0.45f), ShadowOffsetPx = new Vector2(8, 30), ShadowAlpha = 0.24f },

            // --- Obstacles: dead tree -------------------------------------------------------------
            new PropType { Key = "DeadTree", TextureName = "volcano_12.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.Circle, ColliderRadiusPx = 30f, Type = ObstacleType.DeadTree, ShadowScale = new Vector2(0.6f, 0.35f), ShadowOffsetPx = new Vector2(6, 35), ShadowAlpha = 0.18f },

            // --- Decor (no collider/obstacle) -----------------------------------------------------
            // CrackedGround (crop 16) -- glowing decor (unlike NightMarket, glow node scale differs per prop).
            new PropType { Key = "CrackedGround", TextureName = "volcano_16.png", authoredSpriteScale = 0.5f, Shape = ColliderShape.None, ShadowScale = new Vector2(1.6f, 0.5f), ShadowOffsetPx = new Vector2(8, 20), ShadowAlpha = 0.14f, HasGlow = true, GlowColor = new Color(1.0f, 0.3f, 0.0f, 0.4f), GlowNodeScale = 2.8f, PulseSpeed = 0.8f, PulseAmount = 0.2f },
            new PropType { Key = "SulfurDeposit", TextureName = "volcano_00.png", authoredSpriteScale = 0.55f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.8f, 0.35f), ShadowOffsetPx = new Vector2(5, 15), ShadowAlpha = 0.14f },
            new PropType { Key = "SulfurPatch", TextureName = "volcano_01.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.3f), ShadowOffsetPx = new Vector2(4, 10), ShadowAlpha = 0.12f },
            new PropType { Key = "Fissure", TextureName = "volcano_02.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.4f), ShadowOffsetPx = new Vector2(4, 12), ShadowAlpha = 0.14f },
            new PropType { Key = "ObsidianShard", TextureName = "volcano_04.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.25f), ShadowOffsetPx = new Vector2(3, 8), ShadowAlpha = 0.12f },
            // LavaSpout -- glowing decor.
            new PropType { Key = "LavaSpout", TextureName = "volcano_17.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.5f, 0.3f), ShadowOffsetPx = new Vector2(4, 12), ShadowAlpha = 0.14f, HasGlow = true, GlowColor = new Color(1.0f, 0.4f, 0.0f, 0.5f), GlowNodeScale = 1.5f, PulseSpeed = 2.0f, PulseAmount = 0.4f },
            // EmberPatch -- glowing decor.
            new PropType { Key = "EmberPatch", TextureName = "volcano_18.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.25f), ShadowOffsetPx = new Vector2(3, 8), ShadowAlpha = 0.1f, HasGlow = true, GlowColor = new Color(1.0f, 0.5f, 0.0f, 0.5f), GlowNodeScale = 1.2f, PulseSpeed = 1.8f, PulseAmount = 0.35f },
            new PropType { Key = "Crack", TextureName = "volcano_19.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.3f), ShadowOffsetPx = new Vector2(3, 10), ShadowAlpha = 0.12f },
            new PropType { Key = "BoneFrag", TextureName = "volcano_07.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.2f), ShadowOffsetPx = new Vector2(3, 6), ShadowAlpha = 0.1f },
            new PropType { Key = "SmallCrack", TextureName = "volcano_08.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.3f, 0.2f), ShadowOffsetPx = new Vector2(2, 5), ShadowAlpha = 0.1f },
            new PropType { Key = "Pebbles", TextureName = "volcano_13.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.3f, 0.15f), ShadowOffsetPx = new Vector2(2, 4), ShadowAlpha = 0.1f },
            new PropType { Key = "BoneScatter", TextureName = "volcano_23.png", authoredSpriteScale = 0.6f, Shape = ColliderShape.None, ShadowScale = new Vector2(0.4f, 0.2f), ShadowOffsetPx = new Vector2(3, 5), ShadowAlpha = 0.1f },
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
            // === Volcanic (7 instances, all obstacle) ===
            new PropInstance("Volcano", "Volcano1", 512, 160),
            new PropInstance("VolcanoSmall", "VolcanoSmall1", 160, 620),
            new PropInstance("VolcanoStump", "VolcanoStump1", 820, 280),
            new PropInstance("LavaPoolLarge", "LavaPool1", 380, 380),
            new PropInstance("LavaPoolLarge", "LavaPool2", 720, 500),
            new PropInstance("LavaRiver", "LavaRiver1", 500, 600, 0.15f),
            new PropInstance("LavaRiver", "LavaRiver2", 850, 650, -0.1f),

            // === Terrain (9 instances, all obstacle) ===
            new PropInstance("RockLarge", "RockLarge1", 120, 300),
            new PropInstance("RockFormation", "RockFormation1", 900, 420),
            new PropInstance("RockTerrain", "RockTerrain1", 280, 520),
            new PropInstance("RockMedium", "RockMedium1", 650, 280),
            new PropInstance("RockMedium", "RockMedium2", 350, 200, 0.1f),
            new PropInstance("RockBoulder", "Boulder1", 940, 180),
            new PropInstance("RockBoulder", "Boulder2", 580, 700),
            new PropInstance("DeadTree", "DeadTree1", 80, 500),
            new PropInstance("DeadTree", "DeadTree2", 700, 150),

            // === Decorations (18 instances, all decor) ===
            new PropInstance("CrackedGround", "CrackedGround1", 512, 450),
            new PropInstance("CrackedGround", "CrackedGround2", 200, 700),
            new PropInstance("SulfurDeposit", "SulfurDeposit1", 420, 250),
            new PropInstance("SulfurDeposit", "SulfurDeposit2", 780, 580),
            new PropInstance("SulfurPatch", "SulfurPatch1", 600, 420),
            new PropInstance("SulfurPatch", "SulfurPatch2", 160, 180),
            new PropInstance("Fissure", "Fissure1", 300, 650, 0.3f),
            new PropInstance("ObsidianShard", "ObsidianShard1", 460, 550),
            new PropInstance("ObsidianShard", "ObsidianShard2", 870, 350),
            new PropInstance("LavaSpout", "LavaSpout1", 550, 200),
            new PropInstance("LavaSpout", "LavaSpout2", 150, 440),
            new PropInstance("EmberPatch", "EmberPatch1", 680, 620),
            new PropInstance("EmberPatch", "EmberPatch2", 340, 480),
            new PropInstance("Crack", "Crack1", 750, 380, -0.2f),
            new PropInstance("BoneFrag", "BoneFrag1", 900, 550),
            new PropInstance("SmallCrack", "SmallCrack1", 100, 650),
            new PropInstance("Pebbles", "Pebbles1", 450, 700),
            new PropInstance("BoneScatter", "BoneScatter1", 830, 120),
        };

        private static readonly Vector2 FoodSpawnauthored = new Vector2(512, 400);
        private static readonly Vector2 BotSpawnauthored = new Vector2(300, 500);

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        [MenuItem("CapySwarm/Rebuild VolcanoValley Arena Prefab")]
        public static void RebuildMenu()
        {
            BuildInternal();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("VolcanoValleyArenaPrefabBuilder: rebuilt VolcanoValley prefab + props + registry entry.");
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
                Debug.Log("VolcanoValleyArenaPrefabBuilder: BuildAll complete (VolcanoValley).");
                Console.WriteLine("volcanovalley_arena_prefab_builder: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"VolcanoValleyArenaPrefabBuilder: FAILED {e}");
                Console.WriteLine($"volcanovalley_arena_prefab_builder: ERROR {e.GetType().Name}: {e.Message}");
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

            var volcanoValleyPrefab = BuildVolcanoValleyPrefab(propPrefabs);
            UpsertRegistry(volcanoValleyPrefab);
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
            shadowSr.sortingOrder = -2; // PickupAssetBuilder convention (arena test-teeth retrofit).
        }

        // Glow child: reuses the shared baked glow.png (same as NightMarket). Unlike NightMarket
        // (one constant GlowChildScale for all 3 glow props), each VolcanoValley glow prop authors its
        // own glow-ring scale -- combined scale = type.GlowNodeScale * GlowRadiusRatio (0.75,
        // since GlowRadius=24 for all 5 glow props here).
        private static void AddGlowChild(Transform parent, PropType type)
        {
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(parent, false);
            float combinedScale = type.GlowNodeScale * GlowRadiusRatio;
            glowGo.transform.localScale = new Vector3(combinedScale, combinedScale, 1f);
            var glowSr = glowGo.AddComponent<SpriteRenderer>();
            glowSr.sprite = LoadSprite(GlowPath);
            glowSr.color = type.GlowColor;
            glowSr.sortingOrder = -1;

            var pulse = glowGo.AddComponent<GlowPulse>();
            var so = new SerializedObject(pulse);
            so.FindProperty("_pulseSpeed").floatValue = type.PulseSpeed;
            so.FindProperty("_pulseAmount").floatValue = type.PulseAmount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject BuildVolcanoValleyPrefab(Dictionary<string, GameObject> propPrefabs)
        {
            var arena = new GameObject("VolcanoValley");
            try
            {
                var def = arena.AddComponent<ArenaDefinition>();
                var defSo = new SerializedObject(def);
                defSo.FindProperty("_id").enumValueIndex = (int)ArenaId.VolcanoValley;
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

                var prefab = PrefabUtility.SaveAsPrefabAsset(arena, VolcanoValleyPrefabPath);
                if (prefab == null)
                    throw new InvalidOperationException($"Failed to save VolcanoValley prefab '{VolcanoValleyPrefabPath}'.");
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

        // Upserts the VolcanoValley entry WITHOUT touching any other arena's registration (Ohio/
        // NightMarket/PoolParty precedent) -- Mall's/Ohio's/NightMarket's/PoolParty's entries must
        // survive re-running this builder.
        private static void UpsertRegistry(GameObject volcanoValleyPrefab)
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
                if (entry.FindPropertyRelative("Id").enumValueIndex == (int)ArenaId.VolcanoValley)
                {
                    existingIndex = i;
                    break;
                }
            }

            int index = existingIndex >= 0 ? existingIndex : arenas.arraySize;
            if (existingIndex < 0)
                arenas.arraySize++;

            var target = arenas.GetArrayElementAtIndex(index);
            target.FindPropertyRelative("Id").enumValueIndex = (int)ArenaId.VolcanoValley;
            target.FindPropertyRelative("Prefab").objectReferenceValue = volcanoValleyPrefab;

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

            string parent = System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
