using System;
using System.Collections.Generic;
using System.IO;
using CapySwarm.Config;
using CapySwarm.Game;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Build
{
    /// <summary>
    /// Authors <c>Assets/CapySwarm/Content/Prefabs/ArtCatalog.asset</c>: one entry per
    /// <see cref="Skins.DefaultSkins"/> row, keyed by that row's
    /// <c>SpriteFramesPath</c> string (e.g. <c>"character.spriteframes.player.capy_banana"</c>),
    /// pointing at the matching <see cref="CharacterAnimationSet"/> asset authored by
    /// <c>CharacterAnimationSetBuilder</c>.
    ///
    /// Run <c>CharacterAnimationSetBuilder</c> FIRST — this builder loads each skin's
    /// CharacterAnimationSet by path and fails loudly if one is missing, rather than silently
    /// producing a catalog with holes (the SkinsResolveThroughCatalog EditMode test is the
    /// regression net for "holes never regress silently").
    ///
    /// Headless entry point:
    ///   Unity -batchmode -quit -executeMethod CapySwarm.Editor.Build.ArtCatalogBuilder.BuildAll
    /// </summary>
    public static class ArtCatalogBuilder
    {
        private const string CatalogPath = "Assets/CapySwarm/Content/Prefabs/ArtCatalog.asset";

        private static readonly Dictionary<string, string> AnimationSetPathBySkinId = new Dictionary<string, string>
        {
            ["default"] = "Assets/CapySwarm/Content/Art/Characters/Player/Base/CapybaraAnimationSet.asset",
            ["banana"] = "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Banana/BananaAnimationSet.asset",
            ["astronaut"] = "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Astronaut/AstronautAnimationSet.asset",
            ["bee"] = "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Bee/BeeAnimationSet.asset",
            ["crown"] = "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Crown/CrownAnimationSet.asset",
            ["fighter_hair"] = "Assets/CapySwarm/Content/Art/Characters/Player/Skins/FighterHair/FighterHairAnimationSet.asset",
            ["frog"] = "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Frog/FrogAnimationSet.asset",
            ["frog_suit"] = "Assets/CapySwarm/Content/Art/Characters/Player/Skins/FrogSuit/FrogSuitAnimationSet.asset",
            ["party"] = "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Party/PartyAnimationSet.asset",
            ["sunglasses"] = "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Sunglasses/SunglassesAnimationSet.asset",
        };

        [MenuItem("CapySwarm/Rebuild Art Catalog")]
        public static void RebuildMenu()
        {
            Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("ArtCatalogBuilder: rebuilt ArtCatalog.asset.");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll()
        {
            int exit = 1;
            try
            {
                Build();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("ArtCatalogBuilder: BuildAll complete.");
                Console.WriteLine("art_catalog_builder: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"ArtCatalogBuilder: FAILED {e}");
                Console.WriteLine($"art_catalog_builder: ERROR {e.GetType().Name}: {e.Message}");
                exit = 1;
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        private static void Build()
        {
            EnsureFolder("Assets/CapySwarm/Content/Prefabs");

            var catalog = LoadOrCreate(CatalogPath);
            var entries = new List<ArtCatalog.CharacterEntry>(Skins.DefaultSkins.Count);

            foreach (var skin in Skins.DefaultSkins)
            {
                if (!AnimationSetPathBySkinId.TryGetValue(skin.Id, out string assetPath))
                    throw new InvalidOperationException(
                        $"ArtCatalogBuilder: no CharacterAnimationSet path mapped for skin id '{skin.Id}'. " +
                        "Add it to AnimationSetPathBySkinId.");

                var set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(assetPath);
                if (set == null)
                    throw new InvalidOperationException(
                        $"ArtCatalogBuilder: CharacterAnimationSet not found at '{assetPath}' for skin " +
                        $"'{skin.Id}' (run CharacterAnimationSetBuilder.BuildAll first).");

                entries.Add(new ArtCatalog.CharacterEntry { Key = skin.SpriteFramesPath, AnimationSet = set });
            }

            var so = new SerializedObject(catalog);
            var listProp = so.FindProperty("_characterAnimationSets");
            listProp.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++)
            {
                var element = listProp.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Key").stringValue = entries[i].Key;
                element.FindPropertyRelative("AnimationSet").objectReferenceValue = entries[i].AnimationSet;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // SetDirty for the same reason every other builder in this folder needs it: the
            // AnimationSet references are ScriptableObject ASSET references, which silently revert to
            // {fileID: 0} through SaveAssets without an explicit dirty.
            EditorUtility.SetDirty(catalog);
        }

        private static ArtCatalog LoadOrCreate(string assetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<ArtCatalog>(assetPath);
            if (existing != null)
                return existing;

            var created = ScriptableObject.CreateInstance<ArtCatalog>();
            AssetDatabase.CreateAsset(created, assetPath);
            return created;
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
    }
}
