namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using CapySwarm.Config;
    using CapySwarm.Game;

    [TestFixture]
    public sealed class HerdViewBodyGroundingTests
    {
        private const string CapybaraSetPath = "Assets/CapySwarm/Content/Art/Characters/Player/Base/CapybaraAnimationSet.asset";
        private const string PropShadowPath = "Assets/CapySwarm/Content/Art/Arenas/Shared/prop_shadow.png";

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly List<Object> _createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null)
                    Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();

            // Runtime-created textures/sprites/ScriptableObjects from the synthetic-set test — never
            // the AssetDatabase-loaded prop shadow sprite, which is a real project asset.
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                    Object.DestroyImmediate(_createdObjects[i]);
            }
            _createdObjects.Clear();
        }

        [Test]
        public void PlayerHerd_WithRealCapybaraSet_RecentersBodyChildrenOnSimPosition()
        {
            CharacterAnimationSet capySet = LoadCapybaraSet();
            var view = BuildHerd(capySet);
            view.Grow(1);

            float expected = ExpectedRecenterUnits(capySet);
            Assert.Less(expected, 0f, "capybara set must measure a non-zero recenter offset — a 0 here would make these assertions vacuous.");

            Transform heroBody = view.transform.Find("HeroBody/HeroSprite/Sprite");
            Assert.IsNotNull(heroBody, "hero body child 'HeroBody/HeroSprite/Sprite' must exist.");
            Assert.AreEqual(expected, heroBody.localPosition.y, 1e-4f,
                "hero body child must recenter by half the set's tallest frame canvas.");

            Transform followerBody = view.transform.Find("Follower0/Sprite");
            Assert.IsNotNull(followerBody, "follower body child 'Follower0/Sprite' must exist.");
            Assert.AreEqual(expected, followerBody.localPosition.y, 1e-4f,
                "follower body child must recenter by half the set's tallest frame canvas.");
        }

        [Test]
        public void BodyRenderers_SortByPivot_SoYDepthKeysOnTheFeet()
        {
            // With the Y-axis custom transparency sort, renderers tying on sorting layer + order break
            // the tie by their spriteSortPoint. Bodies must key on the Bottom-Center pivot (the feet),
            // not the height-dependent canvas center — otherwise a tall species sorts as if it stood
            // further back than a short one sharing the same ground line.
            CharacterAnimationSet capySet = LoadCapybaraSet();
            var view = BuildHerd(capySet);
            view.Grow(1);

            Transform heroBody = view.transform.Find("HeroBody/HeroSprite/Sprite");
            Transform followerBody = view.transform.Find("Follower0/Sprite");
            Assert.IsNotNull(heroBody, "hero body child 'HeroBody/HeroSprite/Sprite' must exist.");
            Assert.IsNotNull(followerBody, "follower body child 'Follower0/Sprite' must exist.");

            Assert.AreEqual(SpriteSortPoint.Pivot, heroBody.GetComponent<SpriteRenderer>().spriteSortPoint,
                "hero body must depth-sort by its feet (pivot), not the canvas center.");
            Assert.AreEqual(SpriteSortPoint.Pivot, followerBody.GetComponent<SpriteRenderer>().spriteSortPoint,
                "follower body must depth-sort by its feet (pivot), not the canvas center.");
        }

        [Test]
        public void PlayerHerd_ShadowTopEdgeSitsTuckAboveTheFeetLine()
        {
            CharacterAnimationSet capySet = LoadCapybaraSet();
            var view = BuildHerd(capySet, LoadPropShadowSprite());
            view.Grow(1);

            AssertShadowGroundedComposition(view, "HeroBody/HeroSprite", capySet);
            AssertShadowGroundedComposition(view, "Follower0", capySet);
        }

        [Test]
        public void SyntheticTallSet_ShadowCompositionScalesProportionally()
        {
            // A synthetic 140px-tall single-frame set (no bear/enemy assets needed in EditMode) —
            // proves the derivation SCALES with a taller set rather than being pinned to capybara's
            // measurements.
            CharacterAnimationSet tallSet = BuildSyntheticSet(100, 140, 0f);
            var view = BuildHerd(tallSet, LoadPropShadowSprite());
            view.Grow(1);

            AssertShadowGroundedComposition(view, "HeroBody/HeroSprite", tallSet);
            AssertShadowGroundedComposition(view, "Follower0", tallSet);
        }

        [Test]
        public void AuthoredPlayerFootprintFeedsHerdState_WhileZeroUsesMeasuredCanvas()
        {
            CharacterAnimationSet playerSet = BuildSyntheticSet(64, 64, 46f);
            Assert.AreEqual(46f, SpriteFootprintMath.ResolveFootprintPx(playerSet),
                "A positive authored footprint must override the fixed presentation canvas.");

            var view = BuildHerd(playerSet);
            view.Grow(0);
            float expectedRenderedFootprint =
                46f * GameConstants.GetCharacterVisualScale(true, false, null);
            Assert.AreEqual(expectedRenderedFootprint, view.FollowerRenderedFootprintPx, 1e-4f,
                "HerdState must receive the authored 46px footprint, not the 64px canvas.");

            CharacterAnimationSet measuredSet = BuildSyntheticSet(64, 64, 0f);
            Assert.AreEqual(64f, SpriteFootprintMath.ResolveFootprintPx(measuredSet),
                "A zero authored footprint must preserve measured-canvas behavior for enemy sets.");
        }

        [Test]
        public void NullAnimationSet_ShadowDegradesToZeroSizeWithoutNaN()
        {
            var view = BuildHerd(null, LoadPropShadowSprite());
            view.Grow(1);

            Transform heroShadow = view.transform.Find("HeroBody/HeroSprite/Shadow");
            Transform followerShadow = view.transform.Find("Follower0/Shadow");
            Assert.IsNotNull(heroShadow, "hero shadow child must exist even with no animation set.");
            Assert.IsNotNull(followerShadow, "follower shadow child must exist even with no animation set.");

            AssertFiniteZeroSizeShadow(heroShadow);
            AssertFiniteZeroSizeShadow(followerShadow);
        }

        [Test]
        public void ApplyAnimationSets_ReMeasuresRecenterOnExistingSegments()
        {
            // Build with no sets: measurement yields no offset, bodies sit at the segment origin.
            var view = BuildHerd(null);
            view.Grow(1);

            Transform heroBody = view.transform.Find("HeroBody/HeroSprite/Sprite");
            Transform followerBody = view.transform.Find("Follower0/Sprite");
            Assert.IsNotNull(heroBody);
            Assert.IsNotNull(followerBody);
            Assert.AreEqual(0f, heroBody.localPosition.y, 1e-4f, "no animation set -> no recenter offset.");

            // A skin/species swap after init must re-measure and move the already-built children.
            CharacterAnimationSet capySet = LoadCapybaraSet();
            view.ApplyAnimationSets(capySet, capySet);

            float expected = ExpectedRecenterUnits(capySet);
            Assert.AreEqual(expected, heroBody.localPosition.y, 1e-4f,
                "ApplyAnimationSets must re-apply the recenter offset to the existing hero body child.");
            Assert.AreEqual(expected, followerBody.localPosition.y, 1e-4f,
                "ApplyAnimationSets must re-apply the recenter offset to existing follower body children.");
        }

        // ============================== helpers ==============================

        private static CharacterAnimationSet LoadCapybaraSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(CapybaraSetPath);
            Assert.IsNotNull(set, $"CharacterAnimationSet not found at {CapybaraSetPath}.");
            return set;
        }

        private static Sprite LoadPropShadowSprite()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PropShadowPath);
            Assert.IsNotNull(sprite, $"Shadow sprite not found at {PropShadowPath}.");
            return sprite;
        }

        private static float ExpectedRecenterUnits(CharacterAnimationSet set)
        {
            return -SpriteFootprintMath.MeasureMaxHeightPx(set.EnumerateAllSprites())
                / (2f * CapySwarm.Rendering.ViewScale.PixelsPerUnit);
        }

        /// <summary>
        /// Builds a single-direction, single-frame CharacterAnimationSet backed by a runtime
        /// Texture2D/Sprite (140px-tall canvas) —
        /// no bear/enemy art needs to be loadable in EditMode to prove the derivation is
        /// species-proportional. Created objects are torn down in TearDown.
        /// </summary>
        private CharacterAnimationSet BuildSyntheticSet(
            int width, int height, float authoredFootprintPx)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            _createdObjects.Add(texture);
            var sprite = Sprite.Create(
                texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0f),
                CapySwarm.Rendering.ViewScale.PixelsPerUnit);
            _createdObjects.Add(sprite);

            var set = ScriptableObject.CreateInstance<CharacterAnimationSet>();
            _createdObjects.Add(set);
            set.AuthoredFootprintPx = authoredFootprintPx;
            set.WalkAnimations = new[] { new DirectionalWalk { Direction = AnimDirection.Down, Frames = new[] { sprite } } };
            return set;
        }

        /// <summary>
        /// Asserts the shadow-composition invariant for one segment: the shadow child's TOP edge
        /// (localPosition.y + rendered half-height) sits <c>_shadowTuckPx</c> above the feet line (the
        /// body's recenter offset plus the frame contract's margin), and the shadow's rendered width
        /// equals the set's measured footprint times the overhang ratio. Reads the body's ACTUAL
        /// recentered position as the feet-line source of truth (proven correct by the recenter tests
        /// above) rather than re-deriving it, so this test isolates the shadow derivation specifically.
        /// The expected top edge and width reference HerdView's live knobs, so tuning them never
        /// silently drifts the invariant.
        /// </summary>
        private static void AssertShadowGroundedComposition(HerdView view, string segmentPath, CharacterAnimationSet set)
        {
            Transform body = view.transform.Find($"{segmentPath}/Sprite");
            Transform shadow = view.transform.Find($"{segmentPath}/Shadow");
            Assert.IsNotNull(body, $"{segmentPath}/Sprite must exist.");
            Assert.IsNotNull(shadow, $"{segmentPath}/Shadow must exist.");

            var shadowRenderer = shadow.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(shadowRenderer.sprite, $"{segmentPath}/Shadow must have a sprite to measure the composition against.");

            float ppu = CapySwarm.Rendering.ViewScale.PixelsPerUnit;
            float expectedFeetY = body.localPosition.y + CharacterFrameContract.MarginPx / ppu;
            float expectedTopEdge = expectedFeetY + view.ShadowTuckPx / ppu;

            Vector2 spriteBoundsSize = shadowRenderer.sprite.bounds.size;
            float halfHeight = shadow.localScale.y * spriteBoundsSize.y / 2f;
            Assert.AreEqual(expectedTopEdge, shadow.localPosition.y + halfHeight, 1e-4f,
                $"{segmentPath}: shadow top edge must sit _shadowTuckPx above the feet line (canvas bottom + frame margin).");

            float footprintPx = SpriteFootprintMath.ResolveFootprintPx(set);
            float expectedWidth = footprintPx * view.ShadowOverhang / ppu;
            float actualWidth = shadow.localScale.x * spriteBoundsSize.x;
            Assert.AreEqual(expectedWidth, actualWidth, 1e-4f,
                $"{segmentPath}: shadow width must equal footprint x overhang / PPU.");
        }

        private static void AssertFiniteZeroSizeShadow(Transform shadow)
        {
            Vector3 scale = shadow.localScale;
            Assert.IsFalse(float.IsNaN(scale.x) || float.IsNaN(scale.y), "shadow scale must never be NaN.");
            Assert.AreEqual(0f, scale.x, 1e-4f, "zero footprint must degrade to a zero-width shadow.");
            Assert.AreEqual(0f, scale.y, 1e-4f, "zero footprint must degrade to a zero-height shadow.");
            Assert.IsFalse(float.IsNaN(shadow.localPosition.y), "shadow position must never be NaN.");
        }

        /// <summary>Configure-before-Awake via the inactive-GO pattern (see HerdViewVisualScaleTests).</summary>
        private HerdView BuildHerd(CharacterAnimationSet set, Sprite shadow = null)
        {
            var go = new GameObject("PlayerHerd");
            _spawned.Add(go);
            go.SetActive(false);
            var view = go.AddComponent<HerdView>();
            view.Configure(isPlayer: true, set, set, shadow);
            go.SetActive(true);
            return view;
        }
    }
}
