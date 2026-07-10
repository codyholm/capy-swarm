namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Validation;

    [TestFixture]
    public sealed class SkinImportAndCatalogTests
    {
        private const string ArtCatalogPath = "Assets/CapySwarm/Content/Prefabs/ArtCatalog.asset";

        private static readonly Dictionary<string, (string Dir, string AssetPath)> SkinInfo =
            new Dictionary<string, (string Dir, string AssetPath)>
            {
                ["banana"] = ("Assets/CapySwarm/Content/Art/Characters/Player/Skins/Banana",
                    "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Banana/BananaAnimationSet.asset"),
                ["astronaut"] = ("Assets/CapySwarm/Content/Art/Characters/Player/Skins/Astronaut",
                    "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Astronaut/AstronautAnimationSet.asset"),
                ["bee"] = ("Assets/CapySwarm/Content/Art/Characters/Player/Skins/Bee",
                    "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Bee/BeeAnimationSet.asset"),
                ["crown"] = ("Assets/CapySwarm/Content/Art/Characters/Player/Skins/Crown",
                    "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Crown/CrownAnimationSet.asset"),
                ["fighter_hair"] = ("Assets/CapySwarm/Content/Art/Characters/Player/Skins/FighterHair",
                    "Assets/CapySwarm/Content/Art/Characters/Player/Skins/FighterHair/FighterHairAnimationSet.asset"),
                ["frog"] = ("Assets/CapySwarm/Content/Art/Characters/Player/Skins/Frog",
                    "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Frog/FrogAnimationSet.asset"),
                ["frog_suit"] = ("Assets/CapySwarm/Content/Art/Characters/Player/Skins/FrogSuit",
                    "Assets/CapySwarm/Content/Art/Characters/Player/Skins/FrogSuit/FrogSuitAnimationSet.asset"),
                ["party"] = ("Assets/CapySwarm/Content/Art/Characters/Player/Skins/Party",
                    "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Party/PartyAnimationSet.asset"),
                ["sunglasses"] = ("Assets/CapySwarm/Content/Art/Characters/Player/Skins/Sunglasses",
                    "Assets/CapySwarm/Content/Art/Characters/Player/Skins/Sunglasses/SunglassesAnimationSet.asset"),
            };

        private static readonly AnimDirection[] AllFourDirections =
            { AnimDirection.Down, AnimDirection.Up, AnimDirection.Left, AnimDirection.Right };

        private static readonly Dictionary<AnimDirection, string> DirectionFileToken =
            new Dictionary<AnimDirection, string>
            {
                [AnimDirection.Down] = "_forward_",
                [AnimDirection.Up] = "_back_",
                [AnimDirection.Left] = "_left_",
                [AnimDirection.Right] = "_right_",
            };

        // ================================= fixed player canvas ====================================
        [TestCase("banana")]
        [TestCase("astronaut")]
        [TestCase("bee")]
        [TestCase("crown")]
        [TestCase("fighter_hair")]
        [TestCase("frog")]
        [TestCase("frog_suit")]
        [TestCase("party")]
        [TestCase("sunglasses")]
        public void SkinFrames_UseFixed64PixelCanvas(string skinName)
        {
            var (dir, _) = SkinInfo[skinName];
            var paths = PngPaths(dir).ToList();
            Assert.AreEqual(28, paths.Count, $"Expected 28 '{skinName}' sprites under {dir}.");
            foreach (string path in paths)
            {
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.IsNotNull(texture, path);
                Assert.AreEqual(64, texture.width, $"{path}: player frames use a fixed 64x64 canvas.");
                Assert.AreEqual(64, texture.height, $"{path}: player frames use a fixed 64x64 canvas.");
            }
        }

        // ================================ enforced import preset ==================================

        [TestCase("banana")]
        [TestCase("astronaut")]
        [TestCase("bee")]
        [TestCase("crown")]
        [TestCase("fighter_hair")]
        [TestCase("frog")]
        [TestCase("frog_suit")]
        [TestCase("party")]
        [TestCase("sunglasses")]
        public void SkinTextures_UseEnforcedImportPreset(string skinName)
        {
            var (dir, _) = SkinInfo[skinName];
            var paths = PngPaths(dir).ToList();
            Assert.IsNotEmpty(paths, $"No '{skinName}' sprites found under {dir}.");

            var settings = new TextureImporterSettings();
            foreach (string path in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.IsNotNull(importer, $"No TextureImporter for {path}.");

                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, $"{path}: textureType must be Sprite.");
                Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode, $"{path}: spriteImportMode must be Single.");
                Assert.AreEqual(96f, importer.spritePixelsPerUnit,
                    $"{path}: PPU must be 96 (PlayerBaseline). Drift silently detunes formation spacing.");
                Assert.IsFalse(importer.mipmapEnabled, $"{path}: mipmaps must be off.");
                Assert.AreEqual(FilterMode.Point, importer.filterMode, $"{path}: filter must be Point (crisp pixel art at gameplay zoom).");

                importer.ReadTextureSettings(settings);
                Assert.AreEqual((int)SpriteAlignment.BottomCenter, settings.spriteAlignment,
                    $"{path}: pivot must be Bottom-Center (feet-anchored). Drift breaks footprint math.");
            }
        }

        // ============================== CharacterAnimationSet load ================================

        [TestCase("banana")]
        [TestCase("astronaut")]
        [TestCase("bee")]
        [TestCase("crown")]
        [TestCase("fighter_hair")]
        [TestCase("frog")]
        [TestCase("frog_suit")]
        [TestCase("party")]
        [TestCase("sunglasses")]
        public void SkinAnimationSet_LoadsWithFourDirectionsAndIdle(string skinName)
        {
            var (_, assetPath) = SkinInfo[skinName];
            var set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(assetPath);
            Assert.IsNotNull(set, $"CharacterAnimationSet not found at {assetPath} (run CharacterAnimationSetBuilder.BuildAll).");

            Assert.AreEqual(12f, set.WalkFps, $"{skinName} walk speed must be 12 fps.");
            Assert.AreEqual(46f, set.AuthoredFootprintPx,
                $"{skinName} must preserve the pre-refresh player gameplay footprint.");
            Assert.IsNotNull(set.IdleFrame, $"{skinName} idle frame (forward_0) must be assigned.");
            Assert.AreEqual(4, set.DirectionCount, $"{skinName} is a 4-direction player skin.");

            foreach (var direction in AllFourDirections)
            {
                var frames = set.GetWalkFrames(direction);
                Assert.AreEqual(7, frames.Count, $"{skinName} {direction} must have 7 walk frames.");
                CollectionAssert.AllItemsAreNotNull(frames.ToArray(), $"{skinName} {direction} has a null frame.");

                // Same hardening the enemy sets take: without this, a
                // direction-slot mix-up in the builder (e.g. Left <-> Right, or Down <-> Up) still
                // passes every assertion above (still 4 dirs, still 7 frames, still non-null) — only
                // the FRAME CONTENT is wrong, which silently makes the character walk backwards/
                // mirrored/facing the wrong way. Bind each AnimDirection to the file-name token its own
                // convention requires (CharacterAnimationSet.cs: forward->Down, back->Up, left->Left,
                // right->Right).
                string frameName = frames[0].name;
                string expectedToken = DirectionFileToken[direction];
                StringAssert.Contains(expectedToken, frameName,
                    $"{skinName} {direction} resolves to a frame ('{frameName}') that isn't a " +
                    $"'{expectedToken}' sprite — direction slots may be mixed up.");
            }
        }

        // ============================ ArtCatalog: every skin resolves =============================

        // Verifies that every skin in Skins.DefaultSkins resolves through the catalog to a non-null
        // animation set with all four directions non-empty.
        [Test]
        public void ArtCatalog_EverySkinResolvesToACompleteFourDirectionAnimationSet()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalogPath);
            Assert.IsNotNull(catalog, $"ArtCatalog not found at {ArtCatalogPath} (run ArtCatalogBuilder.BuildAll).");
            Assert.IsNotEmpty(Skins.DefaultSkins, "Skins.DefaultSkins must not be empty.");

            foreach (var skin in Skins.DefaultSkins)
            {
                var set = catalog.GetCharacterAnimationSet(skin.SpriteFramesPath);
                Assert.IsNotNull(set,
                    $"ArtCatalog has no CharacterAnimationSet for skin '{skin.Id}' (key '{skin.SpriteFramesPath}').");
                Assert.IsNotNull(set.IdleFrame,
                    $"Skin '{skin.Id}' must provide an IdleFrame for menu preview fallback.");

                foreach (var direction in AllFourDirections)
                {
                    var frames = set.GetWalkFrames(direction);
                    Assert.IsNotEmpty(frames, $"Skin '{skin.Id}' direction '{direction}' has no walk frames.");
                    CollectionAssert.AllItemsAreNotNull(frames.ToArray(),
                        $"Skin '{skin.Id}' direction '{direction}' has a null frame.");
                }
            }
        }

        [Test]
        public void ArtCatalog_MapsDistinctSkinsToDistinctAnimationSets()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalogPath);
            Assert.IsNotNull(catalog, $"ArtCatalog not found at {ArtCatalogPath}.");

            var sets = Skins.DefaultSkins
                .Select(s => catalog.GetCharacterAnimationSet(s.SpriteFramesPath))
                .Where(s => s != null)
                .ToList();

            Assert.AreEqual(Skins.DefaultSkins.Count, sets.Count, "Every skin must resolve to a set.");
            Assert.AreEqual(sets.Count, sets.Distinct().Count(),
                "Different skins must map to DIFFERENT CharacterAnimationSet assets (a shared/aliased " +
                "asset would mean two skins render identically).");
        }

        [Test]
        public void ArtCatalogEntryAudit_FlagsEveryUnresolvablePreviewShape()
        {
            const string path = "Assets/TestCatalog.asset";
            var setWithoutIdle = ScriptableObject.CreateInstance<CharacterAnimationSet>();
            setWithoutIdle.name = "MissingIdle";

            try
            {
                StringAssert.Contains("neither a Key nor an AnimationSet",
                    AssetAudit.GetArtCatalogEntryGap(path, 0, default));
                StringAssert.Contains("no Key (unreachable)",
                    AssetAudit.GetArtCatalogEntryGap(path, 1, new ArtCatalog.CharacterEntry
                    {
                        AnimationSet = setWithoutIdle,
                    }));
                StringAssert.Contains("resolves to null",
                    AssetAudit.GetArtCatalogEntryGap(path, 2, new ArtCatalog.CharacterEntry
                    {
                        Key = "character.spriteframes.player.missing",
                    }));
                StringAssert.Contains("has no IdleFrame",
                    AssetAudit.GetArtCatalogEntryGap(path, 3, new ArtCatalog.CharacterEntry
                    {
                        Key = "character.spriteframes.player.no_idle",
                        AnimationSet = setWithoutIdle,
                    }));
            }
            finally
            {
                Object.DestroyImmediate(setWithoutIdle);
            }
        }

        [Test]
        public void ArtCatalogEntryAudit_AcceptsProductionEntries()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalogPath);
            Assert.IsNotNull(catalog, $"ArtCatalog not found at {ArtCatalogPath}.");

            for (int i = 0; i < catalog.CharacterAnimationSets.Count; i++)
            {
                Assert.IsNull(
                    AssetAudit.GetArtCatalogEntryGap(ArtCatalogPath, i, catalog.CharacterAnimationSets[i]),
                    $"Production ArtCatalog entry {i} should satisfy preview requirements.");
            }
        }

        // ====================================== helpers ===========================================

        private static IEnumerable<string> PngPaths(string dir)
        {
            return AssetDatabase.FindAssets("t:Texture2D", new[] { dir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, System.StringComparer.Ordinal);
        }
    }
}
