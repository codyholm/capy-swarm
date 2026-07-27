namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class SkinEquipVisualScaleTests
    {
        private const string ArtCatalogPath = "Assets/CapySwarm/Content/Prefabs/ArtCatalog.asset";

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();
        }

        // ================ resolution contract: hero != follower, follower always default ================

        [Test]
        public void EveryNonDefaultSkin_ResolvesDistinctHeroSet_WithFollowerAlwaysDefault()
        {
            var catalog = LoadCatalog();
            var defaultSet = ResolveDefaultSet(catalog);

            foreach (var skin in Skins.DefaultSkins)
            {
                if (skin.Id == "default")
                    continue;

                var heroSet = catalog.GetCharacterAnimationSet(skin.SpriteFramesPath);
                Assert.IsNotNull(heroSet, $"Catalog must resolve skin '{skin.Id}'.");

                // Contract: GameController.ApplyEquippedPlayerSkin must pass heroSet for the
                // hero and the EXPLICIT default set for the follower -- never the same set for both
                // (that degenerates ComputeSkinNormalizationFactor to 1.0 and balloons the whole herd).
                Assert.AreNotSame(defaultSet, heroSet,
                    $"Skin '{skin.Id}' must resolve to a DIFFERENT CharacterAnimationSet than the default " +
                    "(a hero==follower resolution is exactly the regression this pins).");
            }
        }

        [Test]
        public void FollowerArgument_AlwaysResolvesToTheCapybaraDefaultAsset()
        {
            var catalog = LoadCatalog();
            var defaultSet = ResolveDefaultSet(catalog);

            const string capybaraDefaultAssetPath = "Assets/CapySwarm/Content/Art/Characters/Player/Base/CapybaraAnimationSet.asset";
            string actualPath = AssetDatabase.GetAssetPath(defaultSet);
            Assert.AreEqual(capybaraDefaultAssetPath, actualPath,
                "The follower argument must resolve to the actual CapybaraAnimationSet asset, not some " +
                "other stand-in -- followers always render the default capybara regardless of equipped skin.");
        }

        // ========================= ComputeSkinNormalizationFactor: real numbers =========================

        [Test]
        public void SkinNormalization_RealSkinFootprintVsDefaultFollower_MatchesDerivedValue()
        {
            // Arbitrary representative numbers exercising the hero > follower branch of the formula --
            // not snapshotted from any real character's current measured footprint.
            const float heroFootprintPx = 200f;
            const float followerFootprintPx = 64f; // arbitrary, smaller than heroFootprintPx above.

            float factor = HerdFormationMath.ComputeSkinNormalizationFactor(true, heroFootprintPx, followerFootprintPx);

            // Derived, not snapshotted: whenever hero > follower, ComputeSkinNormalizationFactor's own
            // contract is exactly followerFootprintPx / heroFootprintPx (64/200 = 0.32).
            Assert.AreEqual(followerFootprintPx / heroFootprintPx, factor, 1e-6f);
        }

        // ================== end-to-end: hero renders at PlayerBaseline for EVERY skin ==================

        [Test]
        public void EveryEquippedSkin_HeroRendersAtPlayerBaseline_NoHerdBallooning()
        {
            var catalog = LoadCatalog();
            var defaultSet = ResolveDefaultSet(catalog);

            float defaultRawFootprintPx = SpriteFootprintMath.MeasureMaxFootprintPx(defaultSet.EnumerateAllSprites());
            float expectedHeroRenderedPx =
                defaultRawFootprintPx * GameConstants.GetCharacterVisualScale(true, true, (EnemyType?)null);

            foreach (var skin in Skins.DefaultSkins)
            {
                var heroSet = catalog.GetCharacterAnimationSet(skin.SpriteFramesPath);
                Assert.IsNotNull(heroSet, $"Catalog must resolve skin '{skin.Id}'.");

                var view = BuildPlayerHerd(heroSet, defaultSet);

                Transform heroRoot = view.transform.Find("HeroBody/HeroSprite");
                Assert.IsNotNull(heroRoot, $"hero segment root must exist for skin '{skin.Id}'.");

                float rawHeroFootprintPx = SpriteFootprintMath.MeasureMaxFootprintPx(heroSet.EnumerateAllSprites());
                float actualRenderedPx = rawHeroFootprintPx * heroRoot.localScale.x;

                Assert.AreEqual(expectedHeroRenderedPx, actualRenderedPx, 0.5f,
                    $"Skin '{skin.Id}': hero must render at the default capybara's baseline " +
                    $"({expectedHeroRenderedPx}px) regardless of the skin's raw footprint -- a mismatch " +
                    "means the herd visually balloons/shrinks.");
            }
        }

        // ============== follower footprint (and therefore formation spacing) invariant ==============

        // HerdState.GetRowSpacingPx/GetLateralSpacing (both private) derive SOLELY from
        // FollowerRenderedFootprintPx + CollisionScale -- neither depends on the hero's equipped skin
        // (followers always render the default capybara; CollisionScale is category/size-driven, not
        // footprint-driven). Asserting FollowerRenderedFootprintPx invariance is therefore equivalent to
        // asserting the row/lateral spacing invariant those private methods can't be asserted on directly
        // (and unlike LeaderRenderedFootprintPx above, this property IS a truthful measure here, since
        // FollowerVisualScale never includes skin normalization in the first place -- follower's
        // footprint genuinely never changes across skins by design).
        [Test]
        public void EveryEquippedSkin_FollowerRenderedFootprintStaysConstant()
        {
            var catalog = LoadCatalog();
            var defaultSet = ResolveDefaultSet(catalog);

            float? expected = null;
            foreach (var skin in Skins.DefaultSkins)
            {
                var heroSet = catalog.GetCharacterAnimationSet(skin.SpriteFramesPath);
                Assert.IsNotNull(heroSet, $"Catalog must resolve skin '{skin.Id}'.");

                var view = BuildPlayerHerd(heroSet, defaultSet);
                float actual = view.FollowerRenderedFootprintPx;

                if (expected == null)
                {
                    expected = actual;
                }
                else
                {
                    Assert.AreEqual(expected.Value, actual, 1e-3f,
                        $"Skin '{skin.Id}': FollowerRenderedFootprintPx must stay constant across every " +
                        "equipped skin (followers always render the default capybara, never the skin).");
                }
            }
        }

        // ====================================== helpers ===========================================

        private static ArtCatalog LoadCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalogPath);
            Assert.IsNotNull(catalog, $"ArtCatalog not found at {ArtCatalogPath} (run ArtCatalogBuilder.BuildAll).");
            return catalog;
        }

        private static CharacterAnimationSet ResolveDefaultSet(ArtCatalog catalog)
        {
            var defaultSkin = Skins.GetSkin("default");
            var defaultSet = catalog.GetCharacterAnimationSet(defaultSkin.SpriteFramesPath);
            Assert.IsNotNull(defaultSet, "Catalog must resolve the default skin's animation set.");
            return defaultSet;
        }

        /// <summary>Mirrors HerdViewVisualScaleTests' inactive-GO pattern so Configure runs BEFORE Awake
        /// (Awake -> EnsureInitialized reads the stored fields). Awake is NOT guaranteed to run
        /// synchronously off SetActive(true) in an EditMode test (no engine update tick pumps it) --
        /// Grow(0) forces EnsureInitialized() explicitly (the same reason HerdViewVisualScaleTests
        /// always calls Grow(...) right after building), which is what actually constructs
        /// HeroBody/HeroSprite.</summary>
        private HerdView BuildPlayerHerd(CharacterAnimationSet heroSet, CharacterAnimationSet followerSet)
        {
            var go = new GameObject("PlayerHerd");
            _spawned.Add(go);
            go.SetActive(false);
            var view = go.AddComponent<HerdView>();
            view.Configure(isPlayer: true, heroSet, followerSet, null);
            go.SetActive(true);
            view.Grow(0);
            return view;
        }
    }
}
