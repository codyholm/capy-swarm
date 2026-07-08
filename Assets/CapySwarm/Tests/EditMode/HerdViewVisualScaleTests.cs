namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Types;

    [TestFixture]
    public sealed class HerdViewVisualScaleTests
    {
        private const string CapybaraSetPath = "Assets/CapySwarm/Content/Art/Characters/Player/Base/CapybaraAnimationSet.asset";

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

        // ============================== player (capybara) ==============================

        [Test]
        public void PlayerHerd_HeroAndFollowerRoots_RenderAtUniversalCharacterScale()
        {
            var view = BuildHerd(isPlayer: true);
            view.Grow(1); // one follower, to assert the follower root too

            // Player default: UniversalCharacterScale 1.5 × category 1.0 × SizeMultiplier 1.0 × skinNorm 1.0.
            float expected = GameConstants.UniversalCharacterScale;

            Transform heroRoot = view.transform.Find("HeroBody/HeroSprite");
            Assert.IsNotNull(heroRoot, "hero segment root 'HeroBody/HeroSprite' must exist.");
            AssertVisualScale(heroRoot, expected, "player hero");

            Transform followerRoot = view.transform.Find("Follower0");
            Assert.IsNotNull(followerRoot, "follower segment root 'Follower0' must exist.");
            AssertVisualScale(followerRoot, expected, "player follower");
        }

        [Test]
        public void PlayerHerd_SetCategoryScale_ReAppliesVisualScaleToRoots()
        {
            var view = BuildHerd(isPlayer: true);
            view.Grow(1);
            Transform heroRoot = view.transform.Find("HeroBody/HeroSprite");
            Transform followerRoot = view.transform.Find("Follower0");
            Assert.IsNotNull(heroRoot);
            Assert.IsNotNull(followerRoot);

            view.SetCategoryScale(2f, 1.5f);

            AssertVisualScale(heroRoot, GameConstants.UniversalCharacterScale * 2f, "player hero after SetCategoryScale(2,1.5)");
            AssertVisualScale(followerRoot, GameConstants.UniversalCharacterScale * 1.5f, "player follower after SetCategoryScale(2,1.5)");
        }

        [Test]
        public void PlayerHerd_WithRealCapybaraAnimationSet_RendersAtUniversalCharacterScale()
        {
            // The faithful "known animation set" case: hero + follower both use the real capybara set,
            // so heroFootprint == followerFootprint -> ComputeSkinNormalizationFactor = 1.0 -> scale 1.5.
            var capySet = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(CapybaraSetPath);
            Assert.IsNotNull(capySet, $"CharacterAnimationSet not found at {CapybaraSetPath}.");

            var go = new GameObject("PlayerHerd");
            _spawned.Add(go);
            go.SetActive(false);
            var view = go.AddComponent<HerdView>();
            view.Configure(isPlayer: true, capySet, capySet, null);
            go.SetActive(true);
            view.Grow(1);

            Transform heroRoot = view.transform.Find("HeroBody/HeroSprite");
            Assert.IsNotNull(heroRoot);
            AssertVisualScale(heroRoot, GameConstants.UniversalCharacterScale, "player hero (real capybara set)");

            Transform followerRoot = view.transform.Find("Follower0");
            Assert.IsNotNull(followerRoot);
            AssertVisualScale(followerRoot, GameConstants.UniversalCharacterScale, "player follower (real capybara set)");
        }

        // ============================== bot (hedgehog) ==============================

        [Test]
        public void BotHerd_HeroAndFollowerRoots_RenderAtGameplaySize()
        {
            var view = BuildHerd(isPlayer: false);
            view.SetEnemyType(EnemyType.Hedgehog);
            view.Grow(1);

            // Hedgehog bot: GameplaySize[Hedgehog] 0.50 × category 1.0 × SizeMultiplier 1.0.
            float expected = GameConstants.GetGameplaySize(EnemyType.Hedgehog);

            Transform heroRoot = view.transform.Find("HeroBody/HeroSprite");
            Assert.IsNotNull(heroRoot, "bot hero segment root must exist.");
            AssertVisualScale(heroRoot, expected, "hedgehog bot hero");

            Transform followerRoot = view.transform.Find("Follower0");
            Assert.IsNotNull(followerRoot, "bot follower segment root must exist.");
            AssertVisualScale(followerRoot, expected, "hedgehog bot follower");
        }

        [Test]
        public void BotHerd_SetSizeMultiplier_ReAppliesVisualScaleToRoots()
        {
            var view = BuildHerd(isPlayer: false);
            view.SetEnemyType(EnemyType.Hedgehog);
            view.Grow(1);
            Transform heroRoot = view.transform.Find("HeroBody/HeroSprite");
            Assert.IsNotNull(heroRoot);

            view.SetSizeMultiplier(2f);

            AssertVisualScale(heroRoot, GameConstants.GetGameplaySize(EnemyType.Hedgehog) * 2f, "hedgehog bot hero after SetSizeMultiplier(2)");
        }

        // ============================== helpers ==============================

        /// <summary>Build a HerdView with the given player flag configured BEFORE Awake (inactive-GO
        /// pattern) so EnsureInitialized reads the right _isPlayer. Null animation sets -> footprint 0
        /// (the visual-scale factor is config-driven, so this is a valid test input).</summary>
        private HerdView BuildHerd(bool isPlayer)
        {
            var go = new GameObject(isPlayer ? "PlayerHerd" : "BotHerd");
            _spawned.Add(go);
            go.SetActive(false);                  // defer Awake so Configure runs first
            var view = go.AddComponent<HerdView>();
            view.Configure(isPlayer, null, null, null);
            go.SetActive(true);                   // Awake -> EnsureInitialized reads _isPlayer
            return view;
        }

        private static void AssertVisualScale(Transform segmentRoot, float expected, string label)
        {
            Assert.AreEqual(expected, segmentRoot.localScale.x, 1e-4f,
                $"{label}: segment root localScale.x must equal the visual scale " +
                "(GameConstants.GetCharacterVisualScale × CategoryScale × SizeMultiplier × skinNorm).");
            Assert.AreEqual(expected, segmentRoot.localScale.y, 1e-4f,
                $"{label}: segment root localScale.y must equal the visual scale.");
            Assert.AreEqual(expected, segmentRoot.localScale.z, 1e-4f,
                $"{label}: segment root localScale.z must equal the visual scale (uniform Vector3.one * scale).");
        }
    }
}
