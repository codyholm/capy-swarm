using System;
using System.Collections.Generic;
using System.Linq;
using CapySwarm.Game;
using CapySwarm.Types;
using UnityEditor;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    public static class CharacterAnimationSetBuilder
    {
        private const string CapyDir = "Assets/CapySwarm/Content/Art/Characters/Player/Base";
        private const string HedgehogDir = "Assets/CapySwarm/Content/Art/Characters/Enemies/Hedgehog";
        private const string EnemiesRoot = "Assets/CapySwarm/Content/Art/Characters/Enemies";

        private const string CapyAssetPath = CapyDir + "/CapybaraAnimationSet.asset";
        private const string HedgehogAssetPath = HedgehogDir + "/HedgehogAnimationSet.asset";
        private const float PlayerAuthoredFootprintPx = 46f;

        private const string CatalogPath = "Assets/CapySwarm/Content/Prefabs/Herd/EnemyAnimationCatalog.asset";

        private const string SkinsRoot = "Assets/CapySwarm/Content/Art/Characters/Player/Skins";

        private sealed class PlayerSkinSpec
        {
            public string FolderName;
            public string Prefix;
            public float AuthoredFootprintPx;
            public string Dir => $"{SkinsRoot}/{FolderName}";
            public string AssetPath => $"{Dir}/{FolderName}AnimationSet.asset";
        }

        private static readonly PlayerSkinSpec[] PlayerSkinSpecs =
        {
            new PlayerSkinSpec { FolderName = "Frog", Prefix = "frog", AuthoredFootprintPx = PlayerAuthoredFootprintPx },
            new PlayerSkinSpec { FolderName = "Banana", Prefix = "banana", AuthoredFootprintPx = PlayerAuthoredFootprintPx },
            new PlayerSkinSpec { FolderName = "Party", Prefix = "party", AuthoredFootprintPx = PlayerAuthoredFootprintPx },
            new PlayerSkinSpec { FolderName = "Sunglasses", Prefix = "sunglasses", AuthoredFootprintPx = PlayerAuthoredFootprintPx },
            new PlayerSkinSpec { FolderName = "FighterHair", Prefix = "fighter_hair", AuthoredFootprintPx = PlayerAuthoredFootprintPx },
            new PlayerSkinSpec { FolderName = "Bee", Prefix = "bee", AuthoredFootprintPx = PlayerAuthoredFootprintPx },
            new PlayerSkinSpec { FolderName = "Crown", Prefix = "crown", AuthoredFootprintPx = PlayerAuthoredFootprintPx },
            new PlayerSkinSpec { FolderName = "FrogSuit", Prefix = "frog_suit", AuthoredFootprintPx = PlayerAuthoredFootprintPx },
            new PlayerSkinSpec { FolderName = "Astronaut", Prefix = "astronaut", AuthoredFootprintPx = PlayerAuthoredFootprintPx },
        };

        private sealed class EnemySpec
        {
            public EnemyType Type;
            public string FolderName;   // e.g. "Bear" — Assets/CapySwarm/Content/Art/Characters/Enemies/<FolderName>
            public string Prefix;       // e.g. "bear" — file-name token: bear_left_0.png etc.
            public int LastFrameIndexInclusive; // 0-based; frame count = this + 1
            public float Fps;
            public string Dir => $"{EnemiesRoot}/{FolderName}";
            public string AssetPath => $"{Dir}/{FolderName}AnimationSet.asset";
        }

        private static readonly EnemySpec[] EnemySpecs =
        {
            new EnemySpec { Type = EnemyType.Bear,     FolderName = "Bear",     Prefix = "bear",     LastFrameIndexInclusive = 4, Fps = 10f },
            new EnemySpec { Type = EnemyType.Beaver,   FolderName = "Beaver",   Prefix = "beaver",   LastFrameIndexInclusive = 4, Fps = 10f },
            new EnemySpec { Type = EnemyType.Koala,    FolderName = "Koala",    Prefix = "koala",    LastFrameIndexInclusive = 4, Fps = 10f },
            new EnemySpec { Type = EnemyType.Lion,     FolderName = "Lion",     Prefix = "lion",     LastFrameIndexInclusive = 6, Fps = 10f },
            new EnemySpec { Type = EnemyType.Otter,    FolderName = "Otter",    Prefix = "otter",    LastFrameIndexInclusive = 4, Fps = 10f },
            new EnemySpec { Type = EnemyType.RedPanda, FolderName = "RedPanda", Prefix = "redpanda", LastFrameIndexInclusive = 6, Fps = 10f },
            new EnemySpec { Type = EnemyType.Tiger,    FolderName = "Tiger",    Prefix = "tiger",    LastFrameIndexInclusive = 6, Fps = 10f },
            new EnemySpec { Type = EnemyType.Zebra,    FolderName = "Zebra",    Prefix = "zebra",    LastFrameIndexInclusive = 6, Fps = 10f },
        };

        [MenuItem("CapySwarm/Rebuild Character Animation Sets")]
        public static void RebuildMenu()
        {
            ForceReimport(CapyDir);
            ForceReimport(HedgehogDir);
            ForceReimportSkins();
            BuildCapybara();
            BuildHedgehog();
            foreach (var spec in EnemySpecs)
            {
                ForceReimport(spec.Dir);
                BuildSideFacingEnemy(spec);
            }
            BuildEnemyAnimationCatalog();
            BuildSkins();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("CharacterAnimationSetBuilder: rebuilt Capybara + Hedgehog + 8 enemy species + catalog + 9 player skins.");
        }

        /// <summary>Headless -executeMethod entry point. Exits the editor with 0 (ok) / 1 (fail).</summary>
        public static void BuildAll()
        {
            int exit = 1;
            try
            {
                ForceReimport(CapyDir);
                ForceReimport(HedgehogDir);
                foreach (var spec in EnemySpecs)
                    ForceReimport(spec.Dir);
                ForceReimportSkins();
                AssetDatabase.Refresh();

                BuildCapybara();
                BuildHedgehog();
                foreach (var spec in EnemySpecs)
                    BuildSideFacingEnemy(spec);
                BuildEnemyAnimationCatalog();
                BuildSkins();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("CharacterAnimationSetBuilder: BuildAll complete (Capybara + Hedgehog + 8 enemy species + catalog + 9 player skins).");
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
            BuildFourDirectionPlayerSet(
                CapyDir,
                "capybara",
                CapyAssetPath,
                PlayerAuthoredFootprintPx);
        }

        private static void BuildHedgehog()
        {
            var set = LoadOrCreate(HedgehogAssetPath);
            set.WalkFps = 10f;
            set.AuthoredFootprintPx = 0f;
            set.IdleFrame = LoadSprite(HedgehogDir, "hedgehog_forward_0"); // idle -> forward_0
            set.WalkAnimations = new[]
            {
                Walk(AnimDirection.Left,  Frames(HedgehogDir, "hedgehog_left",  0, 5)), // walk_left
                Walk(AnimDirection.Right, Frames(HedgehogDir, "hedgehog_right", 0, 5)), // walk_right
            };
            EditorUtility.SetDirty(set);
        }

        private static CharacterAnimationSet BuildSideFacingEnemy(EnemySpec spec)
        {
            var set = LoadOrCreate(spec.AssetPath);
            set.WalkFps = spec.Fps;
            set.AuthoredFootprintPx = 0f;
            set.IdleFrame = LoadSprite(spec.Dir, $"{spec.Prefix}_forward_0"); // idle -> forward_0
            set.WalkAnimations = new[]
            {
                Walk(AnimDirection.Left,  Frames(spec.Dir, $"{spec.Prefix}_left",  0, spec.LastFrameIndexInclusive)),  // walk_left
                Walk(AnimDirection.Right, Frames(spec.Dir, $"{spec.Prefix}_right", 0, spec.LastFrameIndexInclusive)),  // walk_right
            };
            EditorUtility.SetDirty(set);
            return set;
        }

        // --- EnemyAnimationCatalog: EnemyType -> CharacterAnimationSet dispatch consumed by HerdView.
        // Registers every species this builder authors (Hedgehog + the 8 enemy species) so the
        // registry-completeness EditMode test (CharacterImportValidatorTests) has a single source of
        // truth to check against EnemyTypes.Configs.Keys.
        private static void BuildEnemyAnimationCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<EnemyAnimationCatalog>(CatalogPath);
            if (catalog == null)
            {
                EnsureFolder("Assets/CapySwarm/Content/Prefabs/Herd");
                catalog = ScriptableObject.CreateInstance<EnemyAnimationCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            var hedgehogSet = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(HedgehogAssetPath);
            if (hedgehogSet == null)
                throw new InvalidOperationException($"Expected a CharacterAnimationSet at '{HedgehogAssetPath}'.");

            var entries = new List<EnemyAnimationCatalog.Entry>
            {
                new EnemyAnimationCatalog.Entry { Type = EnemyType.Hedgehog, AnimationSet = hedgehogSet },
            };
            foreach (var spec in EnemySpecs)
            {
                var set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(spec.AssetPath);
                if (set == null)
                    throw new InvalidOperationException($"Expected a CharacterAnimationSet at '{spec.AssetPath}'.");
                entries.Add(new EnemyAnimationCatalog.Entry { Type = spec.Type, AnimationSet = set });
            }

            var so = new SerializedObject(catalog);
            var entriesProp = so.FindProperty("_entries");
            entriesProp.ClearArray();
            entriesProp.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++)
            {
                var element = entriesProp.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Type").enumValueIndex = (int)entries[i].Type;
                element.FindPropertyRelative("AnimationSet").objectReferenceValue = entries[i].AnimationSet;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
        }

        // --- player skins: speed 12, four directions + idle=forward_0 -----------------------------
        private static void BuildSkins()
        {
            foreach (var spec in PlayerSkinSpecs)
                BuildFourDirectionPlayerSet(
                    spec.Dir,
                    spec.Prefix,
                    spec.AssetPath,
                    spec.AuthoredFootprintPx);
        }

        // Shared 4-direction player-character shape (base capybara + every skin): speed 12,
        // walk_down/up/left/right = <baseName>_{forward,back,left,right}_0..6, idle = forward_0.
        private static void BuildFourDirectionPlayerSet(
            string dir,
            string baseName,
            string assetPath,
            float authoredFootprintPx)
        {
            var set = LoadOrCreate(assetPath);
            set.WalkFps = 12f;
            set.AuthoredFootprintPx = authoredFootprintPx;
            set.IdleFrame = LoadSprite(dir, $"{baseName}_forward_0"); // idle -> forward_0
            set.WalkAnimations = new[]
            {
                Walk(AnimDirection.Down,  Frames(dir, $"{baseName}_forward", 0, 6)), // walk_down
                Walk(AnimDirection.Up,    Frames(dir, $"{baseName}_back",    0, 6)), // walk_up
                Walk(AnimDirection.Left,  Frames(dir, $"{baseName}_left",    0, 6)), // walk_left
                Walk(AnimDirection.Right, Frames(dir, $"{baseName}_right",   0, 6)), // walk_right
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

        private static void ForceReimportSkins()
        {
            foreach (var spec in PlayerSkinSpecs)
                ForceReimport(spec.Dir);
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;
            string parent = folder.Substring(0, folder.LastIndexOf('/'));
            string leaf = folder.Substring(folder.LastIndexOf('/') + 1);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
