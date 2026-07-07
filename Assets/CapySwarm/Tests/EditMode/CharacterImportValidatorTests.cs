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
    using CapySwarm.Types;

    /// <summary>
    /// Import validators + CharacterAnimationSet load/footprint checks.
    ///
    /// The per-direction uniform-dimension test RE-MATERIALIZES the skipped
    /// AnimationAssetsTests.SkinFrames_HaveUniformDimensionsPerDirection as a Unity asset-import
    /// validator over the two characters imported here.
    ///
    /// The footprint tests are a silent-killer guard: a PPU/pivot/downscale drift would detune
    /// formation spacing with NO runtime error, so we pin the numbers here.
    /// </summary>
    [TestFixture]
    public sealed class CharacterImportValidatorTests
    {
        private const string CapyDir = "Assets/CapySwarm/Content/Art/Characters/Player/Base";
        private const string HedgehogDir = "Assets/CapySwarm/Content/Art/Characters/Enemies/Hedgehog";

        private const string CapyAsset = CapyDir + "/CapybaraAnimationSet.asset";
        private const string HedgehogAsset = HedgehogDir + "/HedgehogAnimationSet.asset";

        // ============================ per-direction uniform dimensions ============================

        [Test]
        public void CapybaraFrames_HaveUniformDimensionsPerDirection()
        {
            AssertUniformDimensionsPerDirection(CapyDir, "capybara");
        }

        [Test]
        public void HedgehogFrames_HaveUniformDimensionsPerDirection()
        {
            AssertUniformDimensionsPerDirection(HedgehogDir, "hedgehog");
        }

        // Groups the folder's PNGs by their direction token (e.g. capybara_<dir>_<n>.png) and asserts
        // every frame within a direction shares identical pixel width AND height — the invariant the
        // footprint/formation math depends on.
        private static void AssertUniformDimensionsPerDirection(string dir, string prefix)
        {
            var byDirection = new Dictionary<string, List<string>>();
            foreach (string path in PngPaths(dir))
            {
                string name = Path.GetFileNameWithoutExtension(path); // e.g. capybara_left_3
                string[] parts = name.Split('_');
                Assert.GreaterOrEqual(parts.Length, 3,
                    $"Unexpected sprite name '{name}' (expected <char>_<direction>_<index>).");
                string direction = parts[parts.Length - 2]; // token before the frame index
                if (!byDirection.TryGetValue(direction, out var list))
                    byDirection[direction] = list = new List<string>();
                list.Add(path);
            }

            Assert.IsNotEmpty(byDirection, $"No '{prefix}' sprites found under {dir}.");

            foreach (var group in byDirection)
            {
                var dims = group.Value
                    .Select(p => AssetDatabase.LoadAssetAtPath<Texture2D>(p))
                    .Select(t => (t.width, t.height))
                    .Distinct()
                    .ToList();

                Assert.AreEqual(1, dims.Count,
                    $"'{prefix}' direction '{group.Key}' has non-uniform frame dimensions: " +
                    string.Join(", ", dims.Select(d => $"{d.width}x{d.height}")) +
                    " (footprint math requires per-direction uniformity).");
            }
        }

        // ================================ enforced import preset ==================================

        [Test]
        public void CapybaraTextures_UseEnforcedImportPreset()
        {
            AssertEnforcedPreset(CapyDir, "capybara");
        }

        [Test]
        public void HedgehogTextures_UseEnforcedImportPreset()
        {
            AssertEnforcedPreset(HedgehogDir, "hedgehog");
        }

        // Asserts the CharacterSpriteImporter preset actually landed on every texture: Sprite/Single,
        // PPU 96, bottom-center pivot, Point filter, no mipmaps. Import drift here is the silent killer.
        private static void AssertEnforcedPreset(string dir, string prefix)
        {
            var paths = PngPaths(dir).ToList();
            Assert.IsNotEmpty(paths, $"No '{prefix}' sprites found under {dir}.");

            var settings = new TextureImporterSettings();
            foreach (string path in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.IsNotNull(importer, $"No TextureImporter for {path}.");

                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType,
                    $"{path}: textureType must be Sprite.");
                Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode,
                    $"{path}: spriteImportMode must be Single.");
                Assert.AreEqual(96f, importer.spritePixelsPerUnit,
                    $"{path}: PPU must be 96 (PlayerBaseline). Drift silently detunes formation spacing.");
                Assert.IsFalse(importer.mipmapEnabled, $"{path}: mipmaps must be off.");
                Assert.AreEqual(FilterMode.Point, importer.filterMode,
                    $"{path}: filter must be Point (crisp pixel art at gameplay zoom).");

                importer.ReadTextureSettings(settings);
                Assert.AreEqual((int)SpriteAlignment.BottomCenter, settings.spriteAlignment,
                    $"{path}: pivot must be Bottom-Center (feet-anchored). Drift breaks footprint math.");
            }
        }

        // ============================== CharacterAnimationSet load ================================

        [Test]
        public void CapybaraAnimationSet_LoadsWithFourDirectionsAndIdle()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(CapyAsset);
            Assert.IsNotNull(set, $"CharacterAnimationSet not found at {CapyAsset}.");

            Assert.AreEqual(12f, set.WalkFps, "Capybara walk speed must be 12 fps.");
            Assert.IsNotNull(set.IdleFrame, "Capybara idle frame (forward_0) must be assigned.");
            Assert.AreEqual(4, set.DirectionCount, "Capybara is a 4-direction character.");

            foreach (var dir in new[] { AnimDirection.Down, AnimDirection.Up, AnimDirection.Left, AnimDirection.Right })
            {
                var frames = set.GetWalkFrames(dir);
                Assert.AreEqual(7, frames.Count, $"Capybara {dir} must have 7 walk frames.");
                CollectionAssert.AllItemsAreNotNull(frames.ToArray(), $"Capybara {dir} has a null frame.");
            }
        }

        [Test]
        public void HedgehogAnimationSet_LoadsWithTwoSideDirectionsAndIdle()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(HedgehogAsset);
            Assert.IsNotNull(set, $"CharacterAnimationSet not found at {HedgehogAsset}.");

            Assert.AreEqual(10f, set.WalkFps, "Hedgehog walk speed must be 10 fps.");
            Assert.IsNotNull(set.IdleFrame, "Hedgehog idle frame (forward_0) must be assigned.");
            Assert.AreEqual(2, set.DirectionCount, "Hedgehog is a 2-direction (side-facing) enemy.");

            Assert.AreEqual(6, set.GetWalkFrames(AnimDirection.Left).Count, "Hedgehog Left must have 6 frames.");
            Assert.AreEqual(6, set.GetWalkFrames(AnimDirection.Right).Count, "Hedgehog Right must have 6 frames.");
            Assert.IsFalse(set.HasDirection(AnimDirection.Up), "Hedgehog must not author an Up walk.");
            Assert.IsFalse(set.HasDirection(AnimDirection.Down), "Hedgehog must not author a Down walk.");
        }

        // ================================ footprint (silent killer) ===============================

        [Test]
        public void CapybaraFootprint_UsesAuthored46PxWithFixed64PxCanvas()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(CapyAsset);
            Assert.IsNotNull(set, $"CharacterAnimationSet not found at {CapyAsset}.");

            float measuredCanvasPx = SpriteFootprintMath.MeasureMaxFootprintPx(set.EnumerateAllSprites());
            Assert.AreEqual(CharacterFrameContract.PlayerCanvasSizePx, measuredCanvasPx,
                "Capybara presentation frames must retain the fixed 64px canvas.");

            float rawPx = SpriteFootprintMath.ResolveFootprintPx(set);
            Assert.AreEqual(46f, rawPx,
                "Capybara gameplay footprint must stay at the authored 46px value even though its " +
                "presentation canvas is 64px.");

            // Player leader visual scale = UniversalCharacterScale(1.5) x DefaultPlayerLeaderScale(1.0).
            float visualScale = GameConstants.GetCharacterVisualScale(true, true, (EnemyType?)null);
            float renderedPx = rawPx * visualScale;
            Assert.AreEqual(69f, renderedPx, 1e-3f,
                "Rendered capybara footprint must remain 69px (46px authored x 1.5 visual scale). " +
                "If this fails, the presentation canvas leaked into formation geometry.");
        }

        [Test]
        public void HedgehogFootprint_MeasuresExpectedPixels()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(HedgehogAsset);
            Assert.IsNotNull(set, $"CharacterAnimationSet not found at {HedgehogAsset}.");

            // Max over the SET's referenced sprites: left 142x121, right 142x122, idle forward_0 118x139.
            // Left/right's 142px width is now the largest single dimension (the idle frame's height
            // shrank below it once its dead padding was trimmed to the union-of-opaque-art contract).
            Assert.AreEqual(0f, set.AuthoredFootprintPx,
                "Enemy sets must keep zero authored footprint so their existing measured behavior remains.");
            float rawPx = SpriteFootprintMath.ResolveFootprintPx(set);
            Assert.AreEqual(142f, rawPx, "Hedgehog raw footprint must be 142px (left/right width).");

            // Enemy leader visual scale = GameplaySize.Hedgehog(0.5) x DefaultBotLeaderScale(1.0).
            float visualScale = GameConstants.GetCharacterVisualScale(false, true, (EnemyType?)EnemyType.Hedgehog);
            float renderedPx = rawPx * visualScale;
            Assert.AreEqual(71.0f, renderedPx, 1e-3f, "Hedgehog rendered footprint must be 71px.");
        }


        private const string EnemiesRoot = "Assets/CapySwarm/Content/Art/Characters/Enemies";
        private const string EnemyCatalogPath = "Assets/CapySwarm/Content/Prefabs/Herd/EnemyAnimationCatalog.asset";

        public sealed class EnemySpeciesCase
        {
            public EnemyType Type;
            public string FolderName;
            public string Prefix;
            public int FrameCount; // per direction (Left/Right)
            public float Fps;
            public float RawFootprintPx;
            public float RenderedFootprintPx;

            public override string ToString() => FolderName; // readable NUnit ValueSource test names
        }

        // RawFootprintPx values are post-frame-contract measurements (max(width,height) over every
        // left/right/idle frame the built set references, per the derivation note above); Rendered =
        // Raw x GameConstants.GameplaySize[Type] (category scale is the enemy leader default, 1.0).
        // Bear's widest dimension is its 208px right-frame WIDTH, which the frame contract didn't
        // touch (only heights shrank), so its numbers are unchanged from before conversion.
        private static readonly EnemySpeciesCase[] M7Species =
        {
            new EnemySpeciesCase { Type = EnemyType.Bear,     FolderName = "Bear",     Prefix = "bear",     FrameCount = 5, Fps = 10f, RawFootprintPx = 208f, RenderedFootprintPx = 120.64f },
            new EnemySpeciesCase { Type = EnemyType.Beaver,   FolderName = "Beaver",   Prefix = "beaver",   FrameCount = 5, Fps = 10f, RawFootprintPx = 203f, RenderedFootprintPx = 85.26f },
            new EnemySpeciesCase { Type = EnemyType.Koala,    FolderName = "Koala",    Prefix = "koala",    FrameCount = 5, Fps = 10f, RawFootprintPx = 157f, RenderedFootprintPx = 58.09f },
            new EnemySpeciesCase { Type = EnemyType.Lion,     FolderName = "Lion",     Prefix = "lion",     FrameCount = 7, Fps = 10f, RawFootprintPx = 162f, RenderedFootprintPx = 106.92f },
            new EnemySpeciesCase { Type = EnemyType.Otter,    FolderName = "Otter",    Prefix = "otter",    FrameCount = 5, Fps = 10f, RawFootprintPx = 221f, RenderedFootprintPx = 137.02f },
            new EnemySpeciesCase { Type = EnemyType.RedPanda, FolderName = "RedPanda", Prefix = "redpanda", FrameCount = 7, Fps = 10f, RawFootprintPx = 162f, RenderedFootprintPx = 92.34f },
            new EnemySpeciesCase { Type = EnemyType.Tiger,    FolderName = "Tiger",    Prefix = "tiger",    FrameCount = 7, Fps = 10f, RawFootprintPx = 162f, RenderedFootprintPx = 108.54f },
            new EnemySpeciesCase { Type = EnemyType.Zebra,    FolderName = "Zebra",    Prefix = "zebra",    FrameCount = 7, Fps = 10f, RawFootprintPx = 145f, RenderedFootprintPx = 82.65f },
        };

        [Test]
        public void EnemySpecies_FramesHaveUniformDimensionsPerDirection(
            [ValueSource(nameof(M7Species))] EnemySpeciesCase species)
        {
            AssertUniformDimensionsPerDirection($"{EnemiesRoot}/{species.FolderName}", species.Prefix);
        }

        [Test]
        public void EnemySpecies_TexturesUseEnforcedImportPreset(
            [ValueSource(nameof(M7Species))] EnemySpeciesCase species)
        {
            AssertEnforcedPreset($"{EnemiesRoot}/{species.FolderName}", species.Prefix);
        }

        [Test]
        public void EnemySpecies_AnimationSetsLoadWithTwoSideDirectionsAndIdle(
            [ValueSource(nameof(M7Species))] EnemySpeciesCase species)
        {
            string assetPath = $"{EnemiesRoot}/{species.FolderName}/{species.FolderName}AnimationSet.asset";
            var set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(assetPath);
            Assert.IsNotNull(set, $"CharacterAnimationSet not found at {assetPath}.");

            Assert.AreEqual(species.Fps, set.WalkFps, $"{species.FolderName} walk speed must match its authored value.");
            Assert.IsNotNull(set.IdleFrame, $"{species.FolderName} idle frame (forward_0) must be assigned.");
            Assert.AreEqual(2, set.DirectionCount, $"{species.FolderName} is a 2-direction (side-facing) enemy.");

            Assert.AreEqual(species.FrameCount, set.GetWalkFrames(AnimDirection.Left).Count, $"{species.FolderName} Left frame count.");
            Assert.AreEqual(species.FrameCount, set.GetWalkFrames(AnimDirection.Right).Count, $"{species.FolderName} Right frame count.");
            Assert.IsFalse(set.HasDirection(AnimDirection.Up), $"{species.FolderName} must NOT author an Up walk (side-facing enemy rule).");
            Assert.IsFalse(set.HasDirection(AnimDirection.Down), $"{species.FolderName} must NOT author a Down walk (side-facing enemy rule).");
        }

        [Test]
        public void EnemySpecies_FootprintsMeasureExpectedPixels(
            [ValueSource(nameof(M7Species))] EnemySpeciesCase species)
        {
            string assetPath = $"{EnemiesRoot}/{species.FolderName}/{species.FolderName}AnimationSet.asset";
            var set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(assetPath);
            Assert.IsNotNull(set, $"CharacterAnimationSet not found at {assetPath}.");

            Assert.AreEqual(0f, set.AuthoredFootprintPx,
                $"{species.FolderName} must keep zero authored footprint.");
            float rawPx = SpriteFootprintMath.ResolveFootprintPx(set);
            Assert.AreEqual(species.RawFootprintPx, rawPx, $"{species.FolderName} raw footprint (px).");

            float visualScale = GameConstants.GetCharacterVisualScale(false, true, (EnemyType?)species.Type);
            float renderedPx = rawPx * visualScale;
            Assert.AreEqual(species.RenderedFootprintPx, renderedPx, 1e-2f,
                $"{species.FolderName} rendered footprint must match the pinned value. If this fails, " +
                "import PPU/pivot/downscale drifted — STOP before touching formation math.");
        }

        // FOOTPRINT WATCH: Bear/Lion are the largest imported sprites and must
        // render with a visibly wider rendered footprint than the small species (Koala/Zebra/Beaver) —
        // if this regresses to "all species look the same size", the import silently detuned formation
        // spacing and must be investigated before anything else lands.
        [Test]
        public void EnemySpecies_BearAndLion_RenderWiderThanSmallSpecies()
        {
            var bySpecies = M7Species.ToDictionary(s => s.Type, s => s.RenderedFootprintPx);

            Assert.Greater(bySpecies[EnemyType.Bear], bySpecies[EnemyType.Koala],
                "Bear must render wider than Koala (largest vs smallest imported enemy sprite).");
            Assert.Greater(bySpecies[EnemyType.Bear], bySpecies[EnemyType.Zebra],
                "Bear must render wider than Zebra.");
            Assert.Greater(bySpecies[EnemyType.Bear], bySpecies[EnemyType.Beaver],
                "Bear must render wider than Beaver.");
            Assert.Greater(bySpecies[EnemyType.Lion], bySpecies[EnemyType.Koala],
                "Lion must render wider than Koala.");
        }

        // ================== registry completeness: EnemyAnimationCatalog vs EnemyTypes ==================
        //
        // The BotManager species-dispatch guard: every EnemyType configured for gameplay
        // (EnemyTypes.Configs — formation tuning) must ALSO resolve through EnemyAnimationCatalog to a
        // non-null CharacterAnimationSet with BOTH side directions populated. Covers every species
        // (including the pre-existing Hedgehog), not just the 8 above, so a future
        // species added to EnemyTypes.Configs but never registered in the art catalog fails HERE
        // instead of silently rendering as whatever the Bot prefab's fallback set happens to be.
        [Test]
        public void EnemyAnimationCatalog_HasCompleteEntryForEveryConfiguredSpecies()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<EnemyAnimationCatalog>(EnemyCatalogPath);
            Assert.IsNotNull(catalog, $"EnemyAnimationCatalog not found at {EnemyCatalogPath}.");

            foreach (var type in EnemyTypes.Configs.Keys)
            {
                var set = catalog.GetAnimationSet(type);
                Assert.IsNotNull(set, $"EnemyAnimationCatalog is missing an entry for EnemyType.{type}.");
                Assert.IsTrue(set.HasDirection(AnimDirection.Left), $"EnemyType.{type}'s set has no Left walk frames.");
                Assert.IsTrue(set.HasDirection(AnimDirection.Right), $"EnemyType.{type}'s set has no Right walk frames.");
                Assert.IsNotNull(set.IdleFrame, $"EnemyType.{type}'s set has no idle frame.");

                // Without this, a Bear<->Otter (or any two same-shaped species)
                // catalog mis-map still passes every assertion above (both are valid, complete,
                // 2-direction sets — just the WRONG one). Pin the resolved set to the asset path its
                // own species' folder/file-naming convention produces (CharacterAnimationSetBuilder's
                // EnemySpecs.AssetPath / the Hedgehog convention), so a swapped catalog entry fails
                // here even though every other assertion in this test would still pass.
                string expectedAssetPath = $"{EnemiesRoot}/{type}/{type}AnimationSet.asset";
                string actualAssetPath = AssetDatabase.GetAssetPath(set);
                Assert.AreEqual(expectedAssetPath, actualAssetPath,
                    $"EnemyAnimationCatalog entry for EnemyType.{type} resolves to the WRONG species' " +
                    "CharacterAnimationSet (catalog entries are mis-mapped).");

                // Without this, a Left<->Right frame-swap in the catalog's resolved
                // set still passes every assertion above (both directions are non-empty, still 2 dirs,
                // still the right species' asset) — only the FRAME CONTENT is wrong, which silently
                // makes the bot walk backwards / mirrored. Assert the frame filenames actually carry
                // the direction token their AnimDirection claims.
                string leftFrameName = set.GetWalkFrames(AnimDirection.Left)[0].name;
                string rightFrameName = set.GetWalkFrames(AnimDirection.Right)[0].name;
                StringAssert.Contains("_left_", leftFrameName,
                    $"EnemyType.{type}'s Left walk direction resolves to a frame ('{leftFrameName}') " +
                    "that isn't a '_left_' sprite — Left/Right may be swapped.");
                StringAssert.Contains("_right_", rightFrameName,
                    $"EnemyType.{type}'s Right walk direction resolves to a frame ('{rightFrameName}') " +
                    "that isn't a '_right_' sprite — Left/Right may be swapped.");
            }
        }

        // ============================= frame canvas contracts =====================================
        //
        // Player Base + Skins use fixed 64x64 canvases with a two-pixel clear bottom margin and a
        // shared ground row. Enemies retain the per-direction union-of-opaque-bounds + margin
        // contract enforced by normalize_character_frames.py. Source PNG bytes are the authority
        // because imported textures may be compressed and are not CPU-readable.

        private const int FrameMarginPx = CharacterFrameContract.MarginPx;
        private const string PlayerSkinsRoot = "Assets/CapySwarm/Content/Art/Characters/Player/Skins";

        public sealed class SkinCase
        {
            public string Id;
            public string FolderName;
            public string Prefix;
            public string CatalogKey;

            public override string ToString() => FolderName; // readable NUnit ValueSource test names
        }

        // This explicit mapping prevents directory discovery from passing when an intended configured
        // skin folder is absent. PlayerSkinCases_MatchConfiguredPaidSkinRows independently proves the
        // table covers every non-default config row exactly once.
        private static readonly SkinCase[] PlayerSkinSpecies =
        {
            new SkinCase { Id = "frog", FolderName = "Frog", Prefix = "frog", CatalogKey = "character.spriteframes.player.capy_frog" },
            new SkinCase { Id = "banana", FolderName = "Banana", Prefix = "banana", CatalogKey = "character.spriteframes.player.capy_banana" },
            new SkinCase { Id = "party", FolderName = "Party", Prefix = "party", CatalogKey = "character.spriteframes.player.capy_party" },
            new SkinCase { Id = "sunglasses", FolderName = "Sunglasses", Prefix = "sunglasses", CatalogKey = "character.spriteframes.player.capy_sunglasses" },
            new SkinCase { Id = "fighter_hair", FolderName = "FighterHair", Prefix = "fighter_hair", CatalogKey = "character.spriteframes.player.capy_fighter_hair" },
            new SkinCase { Id = "bee", FolderName = "Bee", Prefix = "bee", CatalogKey = "character.spriteframes.player.capy_bee" },
            new SkinCase { Id = "crown", FolderName = "Crown", Prefix = "crown", CatalogKey = "character.spriteframes.player.capy_crown" },
            new SkinCase { Id = "frog_suit", FolderName = "FrogSuit", Prefix = "frog_suit", CatalogKey = "character.spriteframes.player.capy_frog_suit" },
            new SkinCase { Id = "astronaut", FolderName = "Astronaut", Prefix = "astronaut", CatalogKey = "character.spriteframes.player.capy_astronaut" },
        };

        public sealed class FrameContractCase
        {
            public string Dir;
            public string Prefix;

            public override string ToString() => Prefix; // readable NUnit ValueSource test names
        }

        private static readonly FrameContractCase[] PlayerFrameContractCases =
            BuildPlayerFrameContractCases();
        private static readonly FrameContractCase[] EnemyFrameContractCases =
            BuildEnemyFrameContractCases();

        private static FrameContractCase[] BuildPlayerFrameContractCases()
        {
            var cases = new List<FrameContractCase>
            {
                new FrameContractCase { Dir = CapyDir, Prefix = "capybara" },
            };
            cases.AddRange(PlayerSkinSpecies.Select(s =>
                new FrameContractCase { Dir = $"{PlayerSkinsRoot}/{s.FolderName}", Prefix = s.Prefix }));
            return cases.ToArray();
        }

        private static FrameContractCase[] BuildEnemyFrameContractCases()
        {
            var cases = new List<FrameContractCase>
            {
                new FrameContractCase { Dir = HedgehogDir, Prefix = "hedgehog" },
            };
            cases.AddRange(M7Species.Select(s =>
                new FrameContractCase { Dir = $"{EnemiesRoot}/{s.FolderName}", Prefix = s.Prefix }));
            return cases.ToArray();
        }

        [Test]
        public void PlayerSkinCases_MatchConfiguredPaidSkinRows()
        {
            var expected = PlayerSkinSpecies.ToDictionary(s => s.Id, s => s.CatalogKey);
            var actual = Skins.DefaultSkins
                .Where(s => s.Id != "default")
                .ToDictionary(s => s.Id, s => s.SpriteFramesPath);

            CollectionAssert.AreEquivalent(expected.Keys, actual.Keys,
                "Every configured paid skin must map to exactly one explicit on-disk frame case.");
            foreach (var pair in expected)
                Assert.AreEqual(pair.Value, actual[pair.Key],
                    $"Skin '{pair.Key}' must use the catalog key paired with its explicit frame case.");
        }

        [Test]
        public void PlayerFrames_UseFixedCanvasGroundAndBinaryAlpha(
            [ValueSource(nameof(PlayerFrameContractCases))] FrameContractCase testCase)
        {
            var paths = PngPaths(testCase.Dir).ToList();
            Assert.AreEqual(28, paths.Count,
                $"{testCase.Prefix}: player sets must contain exactly four seven-frame directions.");

            var byDirection = GroupFramePathsByDirection(paths, testCase.Prefix);
            CollectionAssert.AreEquivalent(
                new[] { "forward", "back", "left", "right" },
                byDirection.Keys,
                $"{testCase.Prefix}: player directions must be forward/back/left/right.");

            foreach (var group in byDirection)
            {
                var indices = group.Value
                    .Select(path => int.Parse(Path.GetFileNameWithoutExtension(path).Split('_').Last()))
                    .OrderBy(index => index)
                    .ToArray();
                CollectionAssert.AreEqual(Enumerable.Range(0, 7).ToArray(), indices,
                    $"{testCase.Prefix}/{group.Key}: frame indices must be exactly 0..6.");

                foreach (string path in group.Value)
                    AssertPlayerFrameContract(path, $"{testCase.Prefix}/{group.Key}");
            }
        }

        [Test]
        public void EnemyFrames_CanvasEqualsUnionOfOpaqueBoundsPlusMargin(
            [ValueSource(nameof(EnemyFrameContractCases))] FrameContractCase testCase)
        {
            var byDirection = GroupFramePathsByDirection(
                PngPaths(testCase.Dir), testCase.Prefix);

            Assert.IsNotEmpty(byDirection, $"No '{testCase.Prefix}' sprites found under {testCase.Dir}.");

            foreach (var group in byDirection)
                AssertEnemyGroupCanvasEqualsUnionPlusMargin(
                    group.Value, $"{testCase.Prefix}/{group.Key}");
        }

        private static Dictionary<string, List<string>> GroupFramePathsByDirection(
            IEnumerable<string> paths, string prefix)
        {
            var byDirection = new Dictionary<string, List<string>>();
            foreach (string path in paths)
            {
                string name = Path.GetFileNameWithoutExtension(path);
                string[] parts = name.Split('_');
                Assert.GreaterOrEqual(parts.Length, 3,
                    $"Unexpected sprite name '{name}' (expected <char>_<direction>_<index>).");
                string direction = parts[parts.Length - 2];
                if (!byDirection.TryGetValue(direction, out var list))
                    byDirection[direction] = list = new List<string>();
                list.Add(path);
            }

            Assert.IsNotEmpty(byDirection, $"No '{prefix}' frame directions found.");
            return byDirection;
        }

        private static void AssertPlayerFrameContract(string path, string label)
        {
            var tex = LoadReadableTexture(path);
            try
            {
                Assert.AreEqual(CharacterFrameContract.PlayerCanvasSizePx, tex.width,
                    $"{label}: {path} width must be 64px.");
                Assert.AreEqual(CharacterFrameContract.PlayerCanvasSizePx, tex.height,
                    $"{label}: {path} height must be 64px.");

                Color32[] pixels = tex.GetPixels32();
                int minOpaqueY = tex.height;
                bool foundOpaque = false;
                for (int y = 0; y < tex.height; y++)
                {
                    int rowBase = y * tex.width;
                    for (int x = 0; x < tex.width; x++)
                    {
                        byte alpha = pixels[rowBase + x].a;
                        Assert.IsTrue(alpha == 0 || alpha == 255,
                            $"{label}: {path} contains non-binary alpha {alpha} at ({x},{y}).");
                        if (alpha == 0)
                            continue;

                        foundOpaque = true;
                        minOpaqueY = Mathf.Min(minOpaqueY, y);
                        Assert.IsTrue(x > 0 && x < tex.width - 1,
                            $"{label}: {path} touches a horizontal canvas edge.");
                        Assert.Less(y, tex.height - 1,
                            $"{label}: {path} touches the top canvas edge.");
                    }
                }

                Assert.IsTrue(foundOpaque, $"{label}: {path} has no opaque pixels.");
                Assert.AreEqual(FrameMarginPx, minOpaqueY,
                    $"{label}: {path} must ground its lowest opaque row at top-origin y=" +
                    $"{CharacterFrameContract.PlayerGroundRowPx}, leaving two clear bottom rows.");
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        // Texture2D.GetPixels32 is bottom-up. The enemy contract uses the same margin on every side,
        // so the axis naming does not affect the verdict.
        private static void AssertEnemyGroupCanvasEqualsUnionPlusMargin(
            List<string> paths, string label)
        {
            int width = -1, height = -1;
            int unionMinX = int.MaxValue, unionMinY = int.MaxValue;
            int unionMaxX = int.MinValue, unionMaxY = int.MinValue;

            foreach (string path in paths)
            {
                var tex = LoadReadableTexture(path);
                try
                {
                    if (width < 0)
                    {
                        width = tex.width;
                        height = tex.height;
                    }
                    Assert.AreEqual(width, tex.width, $"{label}: {path} width differs within the direction group.");
                    Assert.AreEqual(height, tex.height, $"{label}: {path} height differs within the direction group.");

                    var (minX, minY, maxX, maxY) = OpaqueBoundsPx(tex, path, label);
                    unionMinX = Mathf.Min(unionMinX, minX);
                    unionMinY = Mathf.Min(unionMinY, minY);
                    unionMaxX = Mathf.Max(unionMaxX, maxX);
                    unionMaxY = Mathf.Max(unionMaxY, maxY);
                }
                finally
                {
                    Object.DestroyImmediate(tex);
                }
            }

            Assert.AreEqual(FrameMarginPx, unionMinX, $"{label}: left margin must be exactly {FrameMarginPx}px.");
            Assert.AreEqual(FrameMarginPx, unionMinY, $"{label}: margin must be exactly {FrameMarginPx}px on this axis' low side.");
            Assert.AreEqual(width - FrameMarginPx, unionMaxX, $"{label}: right margin must be exactly {FrameMarginPx}px.");
            Assert.AreEqual(height - FrameMarginPx, unionMaxY, $"{label}: margin must be exactly {FrameMarginPx}px on this axis' high side.");
        }

        private static Texture2D LoadReadableTexture(string assetPath)
        {
            byte[] bytes = File.ReadAllBytes(Path.GetFullPath(assetPath));
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(bytes); // resizes to the PNG's actual dimensions
            return tex;
        }

        private static (int MinX, int MinY, int MaxX, int MaxY) OpaqueBoundsPx(Texture2D tex, string path, string label)
        {
            Color32[] pixels = tex.GetPixels32();
            int w = tex.width, h = tex.height;
            int minX = w, minY = h, maxX = -1, maxY = -1;

            for (int y = 0; y < h; y++)
            {
                int rowBase = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (pixels[rowBase + x].a == 0) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }

            Assert.IsTrue(maxX >= 0, $"{label}: {path} has no opaque pixels.");
            return (minX, minY, maxX + 1, maxY + 1); // exclusive right/bottom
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
