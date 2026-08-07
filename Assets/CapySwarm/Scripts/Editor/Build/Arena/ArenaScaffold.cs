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
    // Selects the obstacle prop's blocking collider. Box props use their authored dimensions;
    // circular props use their authored radius.
    internal enum ColliderShape { None, Circle, Box }

    internal enum BackgroundKind { Tiled, Flat }

    /// <summary>
    /// An arena's background: either a tiled, PPU-scaled texture (Mall's floor, Ohio's road, both
    /// tinted or not) or a single flat-tinted rect using the shared solid-white sprite (every other
    /// arena). Two variants of one concept, not two unrelated background systems -- see
    /// <see cref="ArenaScaffold"/>'s background builder for how each is rendered.
    /// </summary>
    internal sealed class BackgroundSpec
    {
        public BackgroundKind Kind { get; }
        public string TexturePath { get; }
        public Color Tint { get; }
        public Color Color { get; }

        private BackgroundSpec(BackgroundKind kind, string texturePath, Color tint, Color color)
        {
            Kind = kind;
            TexturePath = texturePath;
            Tint = tint;
            Color = color;
        }

        public static BackgroundSpec Tiled(string texturePath, Color tint)
            => new BackgroundSpec(BackgroundKind.Tiled, texturePath, tint, default);

        public static BackgroundSpec Flat(Color color)
            => new BackgroundSpec(BackgroundKind.Flat, null, default, color);
    }

    /// <summary>
    /// One distinct authored prop type used by an arena. <see cref="Type"/> is nullable because decor
    /// entries never have one (only <see cref="IsObstacle"/> gates the read); <see cref="CustomVisual"/>
    /// is set only by props whose visual isn't a plain sprite (e.g. Ohio's StreetLight, drawn from two
    /// tinted rects instead of a texture).
    /// </summary>
    internal sealed class ArenaPropSpec
    {
        public string Key;
        public string TexturePath;      // full asset path; null => no sprite child (decor or CustomVisual)
        public float SpriteScale;
        public ColliderShape Shape;     // None => decor, no collider/obstacle
        public Vector2 BoxSizePx;       // authored box-collider size (px); Box only
        public float ColliderRadiusPx;  // Circle: THE collider radius. Box: ArenaObstacle's
                                         // config/spawn-clearance-only radius (half the longer rect
                                         // dimension) used by ArenaObstacle for spawn clearance.
        public ObstacleType? Type;      // null for decor; always set when IsObstacle
        public Vector2 ShadowScale;
        public Vector2 ShadowOffsetPx;
        public float ShadowAlpha;
        public bool HasGlow;
        public Color GlowColor;
        public float GlowNodeScale;     // authored glow-node scale; the engine applies the
                                         // shared GlowRadius ratio (24/32) on top of this.
        public float PulseSpeed;
        public float PulseAmount;

        // Builds this prop's visual children in place of the standard sprite child (e.g. Ohio's
        // StreetLight Post+Light rects). Null for every prop with a plain texture.
        public Action<GameObject, ArenaPropSpec> CustomVisual;

        public bool IsObstacle => Shape != ColliderShape.None;
    }

    /// <summary>One placed instance of an <see cref="ArenaPropSpec"/> in centered arena-local Unity
    /// units (+X right, +Y up), with an optional signed Unity Z rotation in degrees.</summary>
    internal sealed class ArenaPropInstance
    {
        public string TypeKey;
        public string Name;
        public Vector2 PositionUnits;
        public float RotationDegrees;

        public ArenaPropInstance(string typeKey, string name, float positionXUnits, float positionYUnits,
            float rotationDegrees = 0f)
        {
            TypeKey = typeKey;
            Name = name;
            PositionUnits = new Vector2(positionXUnits, positionYUnits);
            RotationDegrees = rotationDegrees;
        }
    }

    /// <summary>
    /// One arena's authored identity, background, and prop tables.
    /// <see cref="PropTypes"/> and <see cref="Instances"/> default to empty so a props-free arena
    /// (SpriteShowcase) needs neither set.
    /// </summary>
    internal sealed class ArenaSpec
    {
        public ArenaId Id;
        public string Name;                // arena root GameObject name; also used in log text
        public string Marker;              // authored headless Console.WriteLine marker prefix
        public BackgroundSpec Background;
        public string PropPrefabDir;       // null/empty when the arena has no props (SpriteShowcase)
        public string ArenaPrefabPath;
        public ArenaPropSpec[] PropTypes = Array.Empty<ArenaPropSpec>();
        public ArenaPropInstance[] Instances = Array.Empty<ArenaPropInstance>();
    }

    /// <summary>
    /// Shared arena-agnostic pipeline for folder setup, art reimport, background construction,
    /// prop-prefab construction (sprite/custom
    /// visual, shadow, glow, collider, <see cref="ArenaObstacle"/> metadata), direct instance placement,
    /// and the upsert-safe <see cref="ArenaRegistry"/> write. Each
    /// arena builder (<see cref="ArenaPrefabBuilder"/> for Mall, <see cref="OhioArenaPrefabBuilder"/>,
    /// <see cref="NightMarketArenaPrefabBuilder"/>, <see cref="PoolPartyArenaPrefabBuilder"/>,
    /// <see cref="VolcanoValleyArenaPrefabBuilder"/>, <see cref="BackroomsArenaPrefabBuilder"/>,
    /// <see cref="SpriteShowcaseArenaPrefabBuilder"/>) supplies its per-arena content through an
    /// <see cref="ArenaSpec"/> and delegates its two stable entry points here, so a cross-arena
    /// mechanism change is one edit instead of seven.
    ///
    /// Construction order: prop prefab is visual (sprite or
    /// <see cref="ArenaPropSpec.CustomVisual"/>) -> shadow -> glow -> collider + <see cref="ArenaObstacle"/>
    /// -> save; arena prefab is <see cref="ArenaDefinition"/> -> background -> instances.
    /// </summary>
    internal static class ArenaScaffold
    {
        private const float PPU = ViewScale.PixelsPerUnit;

        // Owned by PickupAssetBuilder (a different domain) -- arena builders only require it exists
        // rather than baking a duplicate copy (see RequireGlowSprite).
        private const string GlowPath = "Assets/CapySwarm/Content/Art/Pickups/glow.png";

        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";

        // Floor tiling (Mall/Ohio, the two Tiled backgrounds): render each 64px source tile at
        // FloorTargetTileUnits world units so the Tiled mesh stays far under the 65k-vertex limit (a
        // naive 96-PPU tile would repeat ~152x and blow past it) -- full-bounds, crisp, deliberate
        // full-bounds tiled-floor authoring choice.
        private const float FloorTargetTileUnits = 2.6666667f;
        private const float TiledSourceTilePx = 64f;

        // Glow combined scale = authored node scale x (GlowRadius 24 / texture size 32). Every
        // glow prop across every arena authors GlowRadius=24, so this ratio is a shared constant even
        // though the node scale itself varies per prop (VolcanoValley) or is uniform (NightMarket).
        private const float GlowRadiusRatio = 24f / 32f;

        // ======================================================================================
        //  Entry points
        // ======================================================================================

        /// <summary>Runs the full pipeline for one arena: folders, art reimport, shared bakes, prop
        /// prefabs, the arena prefab, and the registry upsert.</summary>
        internal static void Build(ArenaSpec spec)
        {
            if (!string.IsNullOrEmpty(spec.PropPrefabDir))
                EnsureFolder(spec.PropPrefabDir);
            EnsureFolder("Assets/CapySwarm/Content/Prefabs/Arenas");

            ForceReimportArenaArt();
            ArenaSharedAssets.EnsureShadowSprite();
            ArenaSharedAssets.EnsureSolidWhiteSprite();
            if (AnyPropHasGlow(spec.PropTypes))
                RequireGlowSprite();
            AssetDatabase.Refresh();

            var propPrefabs = new Dictionary<string, GameObject>();
            foreach (var propType in spec.PropTypes)
                propPrefabs[propType.Key] = BuildPropPrefab(spec, propType);

            var arenaPrefab = BuildArenaPrefab(spec, propPrefabs);
            UpsertRegistry(spec.Id, arenaPrefab);
        }

        /// <summary>Menu-item entry point: build, save, refresh, log.</summary>
        internal static void RunMenu(ArenaSpec spec)
        {
            Build(spec);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"ArenaScaffold: rebuilt {spec.Name} prefab + props + registry entry.");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        internal static void RunHeadless(ArenaSpec spec)
        {
            int exit = 1;
            try
            {
                Build(spec);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"ArenaScaffold: BuildAll complete ({spec.Name}).");
                Console.WriteLine($"{spec.Marker}: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"ArenaScaffold: FAILED ({spec.Name}) {e}");
                Console.WriteLine($"{spec.Marker}: ERROR {e.GetType().Name}: {e.Message}");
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

        private static GameObject BuildPropPrefab(ArenaSpec spec, ArenaPropSpec type)
        {
            var root = new GameObject(type.Key);
            try
            {
                if (type.IsObstacle)
                    root.layer = RequireLayer("Obstacle");

                if (type.CustomVisual != null)
                    type.CustomVisual(root, type);
                else if (!string.IsNullOrEmpty(type.TexturePath))
                {
                    var spriteGo = new GameObject("Sprite");
                    spriteGo.transform.SetParent(root.transform, false);
                    spriteGo.transform.localScale = new Vector3(type.SpriteScale, type.SpriteScale, 1f);
                    var sr = spriteGo.AddComponent<SpriteRenderer>();
                    sr.sprite = LoadSprite(type.TexturePath);
                    sr.sortingOrder = 0;
                }

                AddShadowChild(root.transform, type);

                if (type.HasGlow)
                    AddGlowChild(root.transform, type);

                if (type.IsObstacle)
                {
                    // The authored blocking collider:
                    // box props use their authored BoxCollider2D dimensions; circle props
                    // keep a CircleCollider2D. The collider is present regardless of whether the prop has a Glow
                    // child (VolcanoValley's LavaPoolLarge/LavaRiver both do -- glow and collider are
                    // independent).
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

                    // ArenaObstacle.Radius is config/spawn-clearance-ONLY metadata on the physics path
                    // (the collider above is the actual blocking geometry) -- always the half-longer-
                    // rect-dimension value, even for Box shapes.
                    float configRadiusUnits = type.ColliderRadiusPx / PPU;
                    var obstacle = root.AddComponent<ArenaObstacle>();
                    var so = new SerializedObject(obstacle);
                    so.FindProperty("_type").enumValueIndex = (int)type.Type.Value;
                    so.FindProperty("_radius").floatValue = configRadiusUnits;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                string path = $"{spec.PropPrefabDir}/{type.Key}.prefab";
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

        private static void AddShadowChild(Transform parent, ArenaPropSpec type)
        {
            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(parent, false);
            shadowGo.transform.localScale = new Vector3(type.ShadowScale.x, type.ShadowScale.y, 1f);
            shadowGo.transform.localPosition = PixelOffsetToLocalUnits(type.ShadowOffsetPx);
            var shadowSr = shadowGo.AddComponent<SpriteRenderer>();
            shadowSr.sprite = LoadSprite(ArenaSharedAssets.ShadowPath);
            shadowSr.color = new Color(0f, 0f, 0f, type.ShadowAlpha);
            // -2 (not -1): matches PickupAssetBuilder's Shadow(-2)/Glow(-1)/Icon(0) convention.
            shadowSr.sortingOrder = -2;
        }

        // Glow child: reuses the shared baked glow.png. Combined scale is the authored GlowNodeScale
        // times GlowRadiusRatio (0.75) -- identical formula whether a prop's node scale is uniform
        // (NightMarket) or varies per prop (VolcanoValley).
        private static void AddGlowChild(Transform parent, ArenaPropSpec type)
        {
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(parent, false);
            float combinedScale = type.GlowNodeScale * GlowRadiusRatio;
            glowGo.transform.localScale = new Vector3(combinedScale, combinedScale, 1f);
            var glowSr = glowGo.AddComponent<SpriteRenderer>();
            glowSr.sprite = LoadSprite(GlowPath);
            glowSr.color = type.GlowColor;
            glowSr.sortingOrder = -1; // Authored behind the prop icon.

            var pulse = glowGo.AddComponent<GlowPulse>();
            var so = new SerializedObject(pulse);
            so.FindProperty("_pulseSpeed").floatValue = type.PulseSpeed;
            so.FindProperty("_pulseAmount").floatValue = type.PulseAmount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject BuildArenaPrefab(ArenaSpec spec, Dictionary<string, GameObject> propPrefabs)
        {
            var arena = new GameObject(spec.Name);
            try
            {
                var def = arena.AddComponent<ArenaDefinition>();
                var defSo = new SerializedObject(def);
                defSo.FindProperty("_id").enumValueIndex = (int)spec.Id;
                defSo.FindProperty("_worldBounds").rectValue = ArenaDefinition.DefaultWorldBoundsUnits;
                defSo.ApplyModifiedPropertiesWithoutUndo();

                BuildBackground(spec.Background, arena.transform, def.WorldBounds);

                // Specs without instances intentionally omit the Props child.
                if (spec.Instances.Length > 0)
                {
                    var props = new GameObject("Props");
                    props.transform.SetParent(arena.transform, false);
                    foreach (var inst in spec.Instances)
                    {
                        if (!propPrefabs.TryGetValue(inst.TypeKey, out var propPrefab))
                            throw new InvalidOperationException($"Unknown prop type '{inst.TypeKey}'.");

                        var go = (GameObject)PrefabUtility.InstantiatePrefab(propPrefab, props.transform);
                        go.name = inst.Name;

                        go.transform.localPosition = new Vector3(inst.PositionUnits.x, inst.PositionUnits.y, 0f);

                        if (inst.RotationDegrees != 0f)
                            go.transform.localRotation = Quaternion.Euler(0f, 0f, inst.RotationDegrees);
                    }
                }

                var prefab = PrefabUtility.SaveAsPrefabAsset(arena, spec.ArenaPrefabPath);
                if (prefab == null)
                    throw new InvalidOperationException($"Failed to save '{spec.Name}' prefab '{spec.ArenaPrefabPath}'.");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(arena);
            }
        }

        private static void BuildBackground(BackgroundSpec background, Transform parent, Rect boundsUnits)
        {
            var bg = new GameObject("Background");
            bg.transform.SetParent(parent, false);

            var sr = bg.AddComponent<SpriteRenderer>();
            sr.sortingOrder = -1000; // behind every prop/shadow

            if (background.Kind == BackgroundKind.Tiled)
            {
                // Scale the tile so each source px renders at FloorTargetTileUnits; size (pre-scale, in
                // local units) covers the full bounds. Keeps the Tiled mesh's vertex count bounded.
                float scale = FloorTargetTileUnits * PPU / TiledSourceTilePx;
                bg.transform.localScale = new Vector3(scale, scale, 1f);
                bg.transform.localPosition = boundsUnits.center; // bounds are centered, so (0,0)

                sr.sprite = LoadSprite(background.TexturePath);
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                sr.size = new Vector2(boundsUnits.width / scale, boundsUnits.height / scale);
                sr.color = background.Tint; // white for an untinted tile (Mall).
            }
            else
            {
                // The shared solid-white sprite is a single native pixel imported at PPU, so scaling by
                // the raw bounds-in-pixels covers exactly the arena bounds.
                bg.transform.localScale = new Vector3(boundsUnits.width * PPU, boundsUnits.height * PPU, 1f);
                bg.transform.localPosition = boundsUnits.center;

                sr.sprite = LoadSprite(ArenaSharedAssets.SolidWhitePath);
                sr.color = background.Color;
            }
        }

        // Upserts one arena's entry without touching any other arena registration.
        private static void UpsertRegistry(ArenaId id, GameObject prefab)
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
                if (candidate.FindPropertyRelative("Id").enumValueIndex == (int)id)
                {
                    existingIndex = i;
                    break;
                }
            }

            int index = existingIndex >= 0 ? existingIndex : arenas.arraySize;
            if (existingIndex < 0)
                arenas.arraySize++;

            var entry = arenas.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("Id").enumValueIndex = (int)id;
            entry.FindPropertyRelative("Prefab").objectReferenceValue = prefab;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(registry);
        }

        // ======================================================================================
        //  Shared helpers
        // ======================================================================================

        // Ohio's street light uses two solid rectangles instead of a sprite. Internal so an arena's own CustomVisual delegate can call it from its own file.
        internal static void AddSolidRect(Transform parent, string name, Sprite whiteSprite, Color color,
            Vector2 sizePx, Vector2 centerOffsetPx, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            // The shared sprite is a single native pixel imported at the arena PPU, so scaling by the
            // RAW pixel size converts it to exactly sizePx/PPU world units.
            go.transform.localScale = new Vector3(sizePx.x, sizePx.y, 1f);
            go.transform.localPosition = PixelOffsetToLocalUnits(centerOffsetPx);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = whiteSprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
        }

        // Internal so an arena's own CustomVisual delegate can load the shared solid-white sprite
        // (or any other sprite) without duplicating this null-check.
        internal static Sprite LoadSprite(string path)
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

        // Unlike the shadow/solid-white sprites, glow.png is owned by PickupAssetBuilder -- this only
        // requires it to already exist rather than baking a duplicate copy.
        private static void RequireGlowSprite()
        {
            if (AssetDatabase.LoadAssetAtPath<Sprite>(GlowPath) == null)
                throw new InvalidOperationException(
                    $"Expected a Sprite at '{GlowPath}' (run CapySwarm.Editor.Build.PickupAssetBuilder.BuildAll first).");
        }

        private static bool AnyPropHasGlow(ArenaPropSpec[] propTypes)
        {
            foreach (var type in propTypes)
                if (type.HasGlow)
                    return true;
            return false;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        // Prop-internal pixel offsets use their source art's +Y-down frame; Unity local units use +Y up.
        private static Vector3 PixelOffsetToLocalUnits(Vector2 offsetPx)
            => new Vector3(offsetPx.x / PPU, -offsetPx.y / PPU, 0f);
    }
}
