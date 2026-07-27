namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class SpriteShowcaseArenaAuthoringTests
    {
        private const string PrefabPath = "Assets/CapySwarm/Content/Prefabs/Arenas/SpriteShowcase.prefab";
        private const string RegistryPath = "Assets/CapySwarm/Content/Prefabs/Arenas/ArenaRegistry.asset";
        private const string EnemyCatalogPath = "Assets/CapySwarm/Content/Prefabs/Herd/EnemyAnimationCatalog.asset";

        private const float ExpectedBoundsPx = 9720f; // 101.25 units x 96 PPU, same default as every arena.
        private const float PosTol = 0.5f;

        private GameObject _instance;

        [TearDown]
        public void TearDown()
        {
            if (_instance != null)
            {
                Object.DestroyImmediate(_instance);
                _instance = null;
            }
        }

        private GameObject InstantiateSpriteShowcase()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"SpriteShowcase prefab not found at {PrefabPath}.");
            _instance = Object.Instantiate(prefab);
            return _instance;
        }

        // ============================== registry + definition =====================================

        [Test]
        public void ArenaRegistry_ResolvesSpriteShowcasePrefab()
        {
            var registry = AssetDatabase.LoadAssetAtPath<ArenaRegistry>(RegistryPath);
            Assert.IsNotNull(registry, $"ArenaRegistry not found at {RegistryPath}.");
            Assert.IsTrue(registry.Contains(ArenaId.SpriteShowcase), "Registry must contain SpriteShowcase.");
            Assert.IsNotNull(registry.GetPrefab(ArenaId.SpriteShowcase), "Registry must resolve the SpriteShowcase prefab.");
        }

        [Test]
        public void SpriteShowcasePrefab_HasArenaDefinition_WithCenteredUnitBounds()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"SpriteShowcase prefab not found at {PrefabPath}.");

            var def = prefab.GetComponent<ArenaDefinition>();
            Assert.IsNotNull(def, "SpriteShowcase prefab root must carry an ArenaDefinition.");
            Assert.AreEqual(ArenaId.SpriteShowcase, def.Id, "ArenaDefinition.Id must be SpriteShowcase.");

            Rect b = def.WorldBounds;
            Assert.AreEqual(101.25f, b.width, 1e-3f, "WorldBounds width must be 101.25 units (9720px / 96).");
            Assert.AreEqual(101.25f, b.height, 1e-3f, "WorldBounds height must be 101.25 units.");
            Assert.AreEqual(0f, b.center.x, 1e-3f, "WorldBounds must be centered on origin (x).");
            Assert.AreEqual(0f, b.center.y, 1e-3f, "WorldBounds must be centered on origin (y).");
        }

        [Test]
        public void SpriteShowcasePrefabRoot_IsAuthoredAtIdentity()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"SpriteShowcase prefab not found at {PrefabPath}.");

            Assert.AreEqual(Vector3.zero, (Vector3)prefab.transform.localPosition, "Root position must be zero.");
            Assert.AreEqual(Quaternion.identity, prefab.transform.localRotation, "Root rotation must be identity.");
            Assert.AreEqual(Vector3.one, prefab.transform.localScale, "Root scale must be one.");
        }

        // ==================== progression guard: never in the production arena order ====================

        [Test]
        public void SpriteShowcase_IsExcludedFromProgressionHelperArenaOrder()
        {
            Assert.IsFalse(ProgressionHelper.IsInArenaOrder(ArenaId.SpriteShowcase),
                "SpriteShowcase must stay out of ProgressionHelper.ArenaOrder so it never participates in " +
                "production progression, unlocks, or the six-arena player flow — the dev-flag-gated Arena " +
                "Select card is derived separately and never extends this array.");
            CollectionAssert.DoesNotContain(ProgressionHelper.ArenaOrder, ArenaId.SpriteShowcase);
        }

        [Test]
        public void SpriteShowcase_IsLockedUnderEndlessUnlockPredicate_ByDefaultDevFlags()
        {
            var state = new GamePersistentState();
            Assert.IsFalse(ProgressionHelper.IsEndlessArenaUnlocked(state, ArenaId.SpriteShowcase),
                "ArenaOrder exclusion alone doesn't guard the actual player-reach gate — pin the " +
                "DevFlags-gated branch in IsEndlessArenaUnlocked so SpriteShowcase stays locked under " +
                "default dev flags.");
        }

        [Test]
        public void SpriteShowcase_IsLockedUnderArcadeUnlockPredicate_ByDefaultDevFlags()
        {
            var state = new GamePersistentState();
            Assert.IsFalse(ProgressionHelper.IsArcadeArenaUnlocked(state, ArenaId.SpriteShowcase),
                "Same DevFlags-gated branch exists in IsArcadeArenaUnlocked; pin it too so both unlock " +
                "predicates stay locked under default dev flags.");
        }

        // ================================ loader (unit->pixel seam) ================================

        [Test]
        public void Load_ConvertsBoundsToGameplayPixels()
        {
            var loaded = ArenaLoader.ReadInstance(InstantiateSpriteShowcase());
            Assert.AreEqual(ExpectedBoundsPx, loaded.WidthPx, 1e-2f);
            Assert.AreEqual(ExpectedBoundsPx, loaded.HeightPx, 1e-2f);
        }

        [Test]
        public void Load_HasZeroObstacles()
        {
            var loaded = ArenaLoader.ReadInstance(InstantiateSpriteShowcase());
            Assert.AreEqual(0, loaded.Obstacles.Count, "SpriteShowcase must have zero obstacles (no prop tree in the source scene).");
        }

        // ==================================== background ==================================

        [Test]
        public void Background_IsFlatTintedColor_NoTexture()
        {
            var instance = InstantiateSpriteShowcase();
            var background = instance.transform.Find("Background");
            Assert.IsNotNull(background, "SpriteShowcase prefab must have a Background child.");

            var sr = background.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(sr, "Background must have a SpriteRenderer.");
            Assert.AreEqual(SpriteDrawMode.Simple, sr.drawMode, "Background must NOT be Tiled (it's a flat color, not a texture).");
            Assert.AreEqual(0.753f, sr.color.r, 1e-3f, "Background color.r mismatch.");
            Assert.AreEqual(0.753f, sr.color.g, 1e-3f, "Background color.g mismatch.");
            Assert.AreEqual(0.753f, sr.color.b, 1e-3f, "Background color.b mismatch.");
        }

        // ============================== merge (ArenaConfigAssembler) ==============================

        [Test]
        public void Merge_RealSpriteShowcasePrefab_ProducesFullConfig()
        {
            var loaded = ArenaLoader.ReadInstance(InstantiateSpriteShowcase());
            ArenaConfig config = ArenaConfigAssembler.Merge(loaded, Arenas.BaseArenas[ArenaId.SpriteShowcase]);

            Assert.AreEqual(ArenaId.SpriteShowcase, config.Id);
            Assert.AreEqual(ExpectedBoundsPx, config.Width, 1e-2f);
            Assert.AreEqual(ExpectedBoundsPx, config.Height, 1e-2f);
            Assert.AreEqual(0, config.ObstacleConfigs.Count, "Merged config must carry zero obstacles.");
            Assert.AreEqual("Sprite/Demo Showcase", config.DisplayName);

            CollectionAssert.AreEqual(
                new[]
                {
                    EnemyType.Hedgehog, EnemyType.Koala, EnemyType.Beaver, EnemyType.Otter, EnemyType.Bear,
                    EnemyType.RedPanda, EnemyType.Lion, EnemyType.Tiger, EnemyType.Zebra,
                },
                config.EnemyTypes, "SpriteShowcase's roster must be all 9 species (Arenas.BaseArenas source order).");

            Assert.AreEqual(0, config.Tuning.ArcadeBotCountOverride,
                "Tuning.ArcadeBotCountOverride must be 0 so Arcade starts without default bots.");
            Assert.AreEqual(0, config.Tuning.EndlessMaxBotCountOverride,
                "Tuning.EndlessMaxBotCountOverride must be 0 so Endless starts without default bots.");
            Assert.IsNull(config.UnlockThreshold, "SpriteShowcase must have no unlock threshold (always available dev arena).");
            Assert.IsNull(config.PrerequisiteArenaId, "SpriteShowcase must have no prerequisite arena.");
        }

        // ================== roster resolution: every species this arena carries must render ==================

        [Test]
        public void SpriteShowcaseRoster_AllNineSpeciesResolveThroughEnemyAnimationCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<EnemyAnimationCatalog>(EnemyCatalogPath);
            Assert.IsNotNull(catalog, $"EnemyAnimationCatalog not found at {EnemyCatalogPath}.");

            var roster = Arenas.BaseArenas[ArenaId.SpriteShowcase].EnemyTypes;
            Assert.AreEqual(9, roster.Length, "test assumption: SpriteShowcase carries all 9 species.");

            foreach (var type in roster)
            {
                var set = catalog.GetAnimationSet(type);
                Assert.IsNotNull(set,
                    $"EnemyAnimationCatalog is missing an entry for EnemyType.{type}, which SpriteShowcase's " +
                    "roster carries -- DemoLab's per-species look-pass would silently render nothing for it.");
            }
        }
    }
}
