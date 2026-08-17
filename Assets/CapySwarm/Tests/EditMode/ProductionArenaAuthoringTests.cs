namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;

    [TestFixture]
    public sealed class ProductionArenaAuthoringTests
    {
        private GameObject _instance;

        private static readonly ProductionArenaAuthoringCase[] DefinitionCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] IdentityCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case, OhioArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] BoundsCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] ObstacleCountCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] PropsCountCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case, OhioArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] RadiusCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case, OhioArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] ExtentCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] AnchorCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] PropCloudCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] CenterClearanceCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] ConfigPixelsCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] ConfigLocalCases =
        {
            BackroomsArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] DuplicateDecorCases =
        {
            BackroomsArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] RotationCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case, OhioArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] UnrotatedCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case, OhioArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] MergeCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] PhysicsCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] DecorCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case, OhioArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] BoxCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case, OhioArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] CircleCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] ColliderRootCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] ShadowAlphaCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case, OhioArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] SortingCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case, OhioArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] ShadowTransformCases =
        {
            BackroomsArenaAuthoringData.Case, MallArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            OhioArenaAuthoringData.Case, PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] SpriteCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case, OhioArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] GlowCases =
        {
            NightMarketArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] NonGlowCases =
        {
            NightMarketArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] YOrderingCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case, OhioArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };
        private static readonly ProductionArenaAuthoringCase[] BackgroundCases =
        {
            BackroomsArenaAuthoringData.Case, NightMarketArenaAuthoringData.Case,
            PoolPartyArenaAuthoringData.Case, VolcanoValleyArenaAuthoringData.Case,
        };

        [TearDown]
        public void TearDown()
        {
            if (_instance != null)
            {
                Object.DestroyImmediate(_instance);
                _instance = null;
            }
        }

        private GameObject Instantiate(ProductionArenaAuthoringCase data)
        {
            _instance = ProductionArenaAuthoringTestSupport.Instantiate(data);
            return _instance;
        }

        [Test]
        public void ArenaDefinition_HasCenteredUnitBounds(
            [ValueSource(nameof(DefinitionCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertDefinition(data);

        [Test]
        public void PrefabRoot_IsAuthoredAtIdentity(
            [ValueSource(nameof(IdentityCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertIdentity(data);

        [Test]
        public void Load_ConvertsBoundsToGameplayPixels(
            [ValueSource(nameof(BoundsCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertBounds(data, ArenaLoader.ReadInstance(Instantiate(data)));

        [Test]
        public void Load_ObstacleScanCount_MatchesAuthoredLayout(
            [ValueSource(nameof(ObstacleCountCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertObstacleCount(data, ArenaLoader.ReadInstance(Instantiate(data)));

        [Test]
        public void Props_TotalAndDecorCount_MatchesAuthoredLayout(
            [ValueSource(nameof(PropsCountCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertPropsCount(data, Instantiate(data));

        [Test]
        public void Load_ObstacleRadii_PinnedPerType(
            [ValueSource(nameof(RadiusCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertRadii(data, ArenaLoader.ReadInstance(Instantiate(data)));

        [Test]
        public void Load_AllObstacles_WithinBounds(
            [ValueSource(nameof(ExtentCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertExtent(data, ArenaLoader.ReadInstance(Instantiate(data)));

        [Test]
        public void PropLayout_AnchorPropMatchesAuthoredLocalPosition(
            [ValueSource(nameof(AnchorCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertAnchor(data, Instantiate(data));

        [Test]
        public void PropLayout_SpreadsPropsAcrossArena(
            [ValueSource(nameof(PropCloudCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertPropCloud(data, Instantiate(data));

        [Test]
        public void DirectLayout_ObstaclesClearCenterRadius(
            [ValueSource(nameof(CenterClearanceCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertCenterClearance(data, ArenaLoader.ReadInstance(Instantiate(data)));

        [Test]
        public void Load_KnownProps_MapToExpectedConfigCoords(
            [ValueSource(nameof(ConfigPixelsCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertConfigPixels(data, ArenaLoader.ReadInstance(Instantiate(data)));

        [Test]
        public void Load_DuplicateObstacleInstances_HaveDistinctConfigCoords(
            [ValueSource(nameof(ConfigLocalCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertConfigLocal(data, ArenaLoader.ReadInstance(Instantiate(data)));

        [Test]
        public void Load_DuplicateDecorInstances_HaveDistinctLocalPositions(
            [ValueSource(nameof(DuplicateDecorCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertDuplicateLocal(data, Instantiate(data));

        [Test]
        public void RotatedProps_MatchAuthoredUnityDegrees(
            [ValueSource(nameof(RotationCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertRotations(data, Instantiate(data));

        [Test]
        public void UnrotatedProp_HasIdentityLocalRotation(
            [ValueSource(nameof(UnrotatedCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertUnrotated(data, Instantiate(data));

        [Test]
        public void Merge_RealPrefab_ProducesFullConfig(
            [ValueSource(nameof(MergeCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertMerge(data, ArenaLoader.ReadInstance(Instantiate(data)));

        [Test]
        public void ObstacleProps_AreOnObstacleLayer(
            [ValueSource(nameof(PhysicsCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertPhysics(data, Instantiate(data));

        [Test]
        public void DecorProps_HaveNoCollider(
            [ValueSource(nameof(DecorCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertDecor(data, Instantiate(data));

        [Test]
        public void RectProps_UseBoxCollider_SizedToAuthoredDimensions(
            [ValueSource(nameof(BoxCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertBoxes(data, Instantiate(data));

        [Test]
        public void CircleProps_UseCircleCollider_SizedToAuthoredRadius(
            [ValueSource(nameof(CircleCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertCircles(data, Instantiate(data));

        [Test]
        public void AllPropColliders_LiveOnThePropRoot(
            [ValueSource(nameof(ColliderRootCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertCollidersAtRoot(data, Instantiate(data));

        [Test]
        public void PropShadows_MatchPerTypeAlpha(
            [ValueSource(nameof(ShadowAlphaCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertShadowAlphaValues(data, Instantiate(data));

        [Test]
        public void PropShadows_SortBehindEverything(
            [ValueSource(nameof(SortingCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertSorting(data, Instantiate(data));

        [Test]
        public void PropShadows_MatchPerTypeScaleAndPosition(
            [ValueSource(nameof(ShadowTransformCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertShadowTransforms(data, Instantiate(data));

        [Test]
        public void PropSprites_MapToExpectedTextureAndScale(
            [ValueSource(nameof(SpriteCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertSprites(data, Instantiate(data));

        [Test]
        public void GlowProps_HaveGlowChild_WithPulseAndCorrectColorAndScale(
            [ValueSource(nameof(GlowCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertGlows(data, Instantiate(data));

        [Test]
        public void NonGlowProps_HaveNoGlowChild(
            [ValueSource(nameof(NonGlowCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertNonGlow(data, Instantiate(data));

        [Test]
        public void YOrdering_MatchesAuthoredWorldPositions(
            [ValueSource(nameof(YOrderingCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertYOrdering(data, Instantiate(data));

        [Test]
        public void Background_IsFlatTintedColor_NoTexture(
            [ValueSource(nameof(BackgroundCases))] ProductionArenaAuthoringCase data) => ProductionArenaAuthoringTestSupport.AssertBackground(data, Instantiate(data));
    }
}
