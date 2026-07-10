using System;
using System.IO;
using CapySwarm.Game;
using CapySwarm.Rendering;
using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    public static class SpriteShowcaseArenaPrefabBuilder
    {
        private const float PPU = ViewScale.PixelsPerUnit;

        private static readonly Color BackgroundColor = new Color(0.753f, 0.753f, 0.753f, 1f);

        private static readonly Vector2 authoredCenter = new Vector2(512f, 400f);

        private const string SolidWhitePath = ArenaSharedAssets.SolidWhitePath;
        private const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/SpriteShowcase.prefab";
        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";

        private static readonly Vector2 FoodSpawnauthored = new Vector2(512f, 400f);
        private static readonly Vector2 BotSpawnauthored = new Vector2(300f, 500f);

        [MenuItem("CapySwarm/Rebuild SpriteShowcase Arena Prefab")]
        public static void RebuildMenu()
        {
            BuildInternal();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("SpriteShowcaseArenaPrefabBuilder: rebuilt SpriteShowcase prefab + registry.");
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
                Debug.Log("SpriteShowcaseArenaPrefabBuilder: BuildAll complete.");
                Console.WriteLine("sprite_showcase_arena_prefab_builder: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"SpriteShowcaseArenaPrefabBuilder: FAILED {e}");
                Console.WriteLine($"sprite_showcase_arena_prefab_builder: ERROR {e.GetType().Name}: {e.Message}");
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
            EnsureFolder("Assets/CapySwarm/Content/Prefabs/Arenas");

            ForceReimportArenaArt();
            ArenaSharedAssets.EnsureSolidWhiteSprite();
            AssetDatabase.Refresh();

            var prefab = BuildPrefab();
            UpsertRegistry(prefab);
        }

        private static GameObject BuildPrefab()
        {
            var arena = new GameObject("SpriteShowcase");
            try
            {
                var def = arena.AddComponent<ArenaDefinition>();
                var defSo = new SerializedObject(def);
                defSo.FindProperty("_id").enumValueIndex = (int)ArenaId.SpriteShowcase;
                defSo.FindProperty("_worldBounds").rectValue = ArenaDefinition.DefaultWorldBoundsUnits;
                defSo.ApplyModifiedPropertiesWithoutUndo();

                BuildBackground(arena.transform, def.WorldBounds);

                var spawnPoints = new GameObject(ArenaDefinition.SpawnPointsChildName);
                spawnPoints.transform.SetParent(arena.transform, false);
                AddSpawnMarker(spawnPoints.transform, "FoodSpawn", FoodSpawnauthored);
                AddSpawnMarker(spawnPoints.transform, "BotSpawn", BotSpawnauthored);

                var prefab = PrefabUtility.SaveAsPrefabAsset(arena, PrefabPath);
                if (prefab == null)
                    throw new InvalidOperationException($"Failed to save SpriteShowcase prefab '{PrefabPath}'.");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(arena);
            }
        }

        // Flat tinted color, no texture — matches Backrooms'/VolcanoValley's flat-color pattern (a
        // shared 1x1 solid_white sprite tinted via SpriteRenderer.color), NOT Mall's Tiled floor
        // texture (Mall is the only arena with an actual floor texture to tile).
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

        // -- upsert is the norm; every prior arena builder carries an identical copy of this method).
        private static void UpsertRegistry(GameObject prefab)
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
                if (entry.FindPropertyRelative("Id").enumValueIndex == (int)ArenaId.SpriteShowcase)
                {
                    existingIndex = i;
                    break;
                }
            }

            int index = existingIndex >= 0 ? existingIndex : arenas.arraySize;
            if (existingIndex < 0)
                arenas.arraySize++;

            var target = arenas.GetArrayElementAtIndex(index);
            target.FindPropertyRelative("Id").enumValueIndex = (int)ArenaId.SpriteShowcase;
            target.FindPropertyRelative("Prefab").objectReferenceValue = prefab;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(registry);
        }

        // ======================================================================================
        //  Conversion + asset helpers
        // ======================================================================================

        private static Vector3 AuthoredPositionToUnity(Vector2 authoredPosition)
            => AuthoredCoordinateConverter.PosToUnity(authoredPosition, authoredCenter, PPU);

        private static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                throw new InvalidOperationException(
                    $"Expected a Sprite at '{path}' (is the texture imported as Sprite type?).");
            return sprite;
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
