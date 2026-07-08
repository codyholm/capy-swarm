using System;
using System.Collections.Generic;
using System.Linq;
using CapySwarm.Game;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    public static class CharacterAnimationSetBuilder
    {
        private const string CapyDir = "Assets/CapySwarm/Content/Art/Characters/Player/Base";
        private const string HedgehogDir = "Assets/CapySwarm/Content/Art/Characters/Enemies/Hedgehog";

        private const string CapyAssetPath = CapyDir + "/CapybaraAnimationSet.asset";
        private const string HedgehogAssetPath = HedgehogDir + "/HedgehogAnimationSet.asset";

        [MenuItem("CapySwarm/Rebuild Character Animation Sets")]
        public static void RebuildMenu()
        {
            ForceReimport(CapyDir);
            ForceReimport(HedgehogDir);
            BuildCapybara();
            BuildHedgehog();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("CharacterAnimationSetBuilder: rebuilt Capybara + Hedgehog sets.");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll()
        {
            int exit = 1;
            try
            {
                ForceReimport(CapyDir);
                ForceReimport(HedgehogDir);
                AssetDatabase.Refresh();

                BuildCapybara();
                BuildHedgehog();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("CharacterAnimationSetBuilder: BuildAll complete (Capybara + Hedgehog).");
                Console.WriteLine("character_anim_builder: OK");
                exit = 0;
            }
            catch (Exception e)
            {
                Debug.LogError($"CharacterAnimationSetBuilder: FAILED {e}");
                Console.WriteLine($"character_anim_builder: ERROR {e.GetType().Name}: {e.Message}");
                exit = 1;
            }
            finally
            {
                EditorApplication.Exit(exit);
            }
        }

        private static void BuildCapybara()
        {
            var set = LoadOrCreate(CapyAssetPath);
            set.WalkFps = 12f;
            set.IdleFrame = LoadSprite(CapyDir, "capybara_forward_0"); // idle -> forward_0
            set.WalkAnimations = new[]
            {
                Walk(AnimDirection.Down,  Frames(CapyDir, "capybara_forward", 0, 6)), // walk_down
                Walk(AnimDirection.Up,    Frames(CapyDir, "capybara_back",    0, 6)), // walk_up
                Walk(AnimDirection.Left,  Frames(CapyDir, "capybara_left",    0, 6)), // walk_left
                Walk(AnimDirection.Right, Frames(CapyDir, "capybara_right",   0, 6)), // walk_right
            };
            EditorUtility.SetDirty(set);
        }

        private static void BuildHedgehog()
        {
            var set = LoadOrCreate(HedgehogAssetPath);
            set.WalkFps = 10f;
            set.IdleFrame = LoadSprite(HedgehogDir, "hedgehog_forward_0"); // idle -> forward_0
            set.WalkAnimations = new[]
            {
                Walk(AnimDirection.Left,  Frames(HedgehogDir, "hedgehog_left",  0, 5)), // walk_left
                Walk(AnimDirection.Right, Frames(HedgehogDir, "hedgehog_right", 0, 5)), // walk_right
            };
            EditorUtility.SetDirty(set);
        }

        // --- helpers ----------------------------------------------------------------------------

        private static DirectionalWalk Walk(AnimDirection dir, Sprite[] frames)
            => new DirectionalWalk { Direction = dir, Frames = frames };

        private static Sprite[] Frames(string dir, string baseName, int firstInclusive, int lastInclusive)
        {
            var list = new List<Sprite>(lastInclusive - firstInclusive + 1);
            for (int i = firstInclusive; i <= lastInclusive; i++)
                list.Add(LoadSprite(dir, $"{baseName}_{i}"));
            return list.ToArray();
        }

        private static Sprite LoadSprite(string dir, string fileNameNoExt)
        {
            string path = $"{dir}/{fileNameNoExt}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                throw new InvalidOperationException(
                    $"Expected a Sprite at '{path}' (is the art imported and set to Sprite type?).");
            return sprite;
        }

        private static CharacterAnimationSet LoadOrCreate(string assetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(assetPath);
            if (existing != null)
                return existing;

            var created = ScriptableObject.CreateInstance<CharacterAnimationSet>();
            AssetDatabase.CreateAsset(created, assetPath);
            return created;
        }

        private static void ForceReimport(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder))
                throw new InvalidOperationException($"Character art folder not found: '{folder}'.");

            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }
    }
}
