namespace CapySwarm.Tests
{
    using UnityEngine;
    using static CapySwarm.Testing.Assertions;
    using CapySwarm.Types;
    using CapySwarm.Game;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class ScalingArchitectureTests
    {
        // --- Universal Scale Tests ---

        [TestCase]
        public void UniversalCharacterScale_IsPositive()
        {
            AssertThat(GameConstants.UniversalCharacterScale).IsGreater(0f);
        }

        [TestCase]
        public void UniversalCharacterScale_IsReasonableSize()
        {
            // Universal scale should be > 1.0 (some magnification) and < 3.0 (not giant)
            AssertThat(GameConstants.UniversalCharacterScale).IsBetween(1.0f, 3.0f);
        }

        // --- Category Scale Tests ---

        [TestCase]
        public void CategoryScales_AreAtOnePointZeroBaseline()
        {
            // L2 defaults - baseline should be 1.0 for all
            AssertThat(GameConstants.DefaultPlayerLeaderScale).IsEqual(1.0f);
            AssertThat(GameConstants.DefaultPlayerFollowerScale).IsEqual(1.0f);
            AssertThat(GameConstants.DefaultBotLeaderScale).IsEqual(1.0f);
            AssertThat(GameConstants.DefaultBotFollowerScale).IsEqual(1.0f);
        }

        [TestCase]
        public void GetDefaultCategoryScale_ReturnsCorrectDefaultForEachRole()
        {
            AssertThat(GameConstants.GetDefaultCategoryScale(isPlayer: true, isLeader: true))
                .IsEqual(GameConstants.DefaultPlayerLeaderScale);
            AssertThat(GameConstants.GetDefaultCategoryScale(isPlayer: true, isLeader: false))
                .IsEqual(GameConstants.DefaultPlayerFollowerScale);
            AssertThat(GameConstants.GetDefaultCategoryScale(isPlayer: false, isLeader: true))
                .IsEqual(GameConstants.DefaultBotLeaderScale);
            AssertThat(GameConstants.GetDefaultCategoryScale(isPlayer: false, isLeader: false))
                .IsEqual(GameConstants.DefaultBotFollowerScale);
        }

        // --- Category Scale Applied to Visual/Collision ---

        [TestCase]
        public void CharacterVisualScale_AppliesCategoryScale()
        {
            float categoryScale = 1.3f;
            float lionBase = GameConstants.GetGameplaySize(EnemyType.Lion);

            float result = GameConstants.GetCharacterVisualScale(
                isPlayer: false, enemyType: EnemyType.Lion, categoryScale: categoryScale);

            AssertThat(result).IsEqual(lionBase * categoryScale);
        }

        [TestCase]
        public void CharacterVisualScale_PlayerAppliesCategoryScale()
        {
            float categoryScale = 0.8f;

            float result = GameConstants.GetCharacterVisualScale(
                isPlayer: true, enemyType: null, categoryScale: categoryScale);

            AssertThat(result).IsEqual(GameConstants.UniversalCharacterScale * categoryScale);
        }

        [TestCase]
        public void CollisionScale_AppliesCategoryScale()
        {
            float categoryScale = 1.5f;
            float lionBase = GameConstants.GetGameplaySize(EnemyType.Lion);

            float result = GameConstants.GetCollisionScale(
                isPlayer: false, enemyType: EnemyType.Lion, categoryScale: categoryScale);

            AssertThat(result).IsEqual(lionBase * categoryScale);
        }

        [TestCase]
        public void CollisionScale_PlayerWithCategoryScale_UsesOneAsBase()
        {
            // Player collision base is 1.0 (not UniversalCharacterScale)
            float categoryScale = 2.0f;

            float result = GameConstants.GetCollisionScale(
                isPlayer: true, enemyType: null, categoryScale: categoryScale);

            AssertThat(result).IsEqual(1.0f * categoryScale);
        }

        // --- Gameplay Size Tests ---

        [TestCase]
        public void GameplaySize_LionBiggerThanHedgehog()
        {
            float lionSize = GameConstants.GetGameplaySize(EnemyType.Lion);
            float hedgehogSize = GameConstants.GetGameplaySize(EnemyType.Hedgehog);

            AssertThat(lionSize).IsGreater(hedgehogSize);
        }

        [TestCase]
        public void GetGameplaySize_UnknownTypeReturnsPlayerSize()
        {
            float result = GameConstants.GetGameplaySize(null);
            AssertThat(result).IsEqual(1.0f);
        }

        // --- Collision Scale Tests ---

        [TestCase]
        public void CollisionScale_MatchesGameplaySizeRatio()
        {
            float lionCollision = GameConstants.GetCollisionScale(
                isPlayer: false,
                isLeader: true,
                enemyType: EnemyType.Lion);

            float hedgehogCollision = GameConstants.GetCollisionScale(
                isPlayer: false,
                isLeader: true,
                enemyType: EnemyType.Hedgehog);

            float lionSize = GameConstants.GetGameplaySize(EnemyType.Lion);
            float hedgehogSize = GameConstants.GetGameplaySize(EnemyType.Hedgehog);

            float expectedRatio = lionSize / hedgehogSize;
            float actualRatio = lionCollision / hedgehogCollision;
            AssertThat(actualRatio).IsBetween(expectedRatio - 0.01f, expectedRatio + 0.01f);
        }

        [TestCase]
        public void PlayerLeaderScale_MatchesExpectedSize()
        {
            float playerScale = GameConstants.GetCharacterVisualScale(
                isPlayer: true,
                isLeader: true,
                enemyType: null);

            AssertThat(playerScale).IsEqual(GameConstants.UniversalCharacterScale);
        }

        [TestCase]
        public void CharacterVisualScale_PlayerIgnoresEnemyType()
        {
            // Player scale should not change regardless of what EnemyType is passed
            float playerWithNull = GameConstants.GetCharacterVisualScale(
                isPlayer: true,
                isLeader: true,
                enemyType: null);

            float playerWithLion = GameConstants.GetCharacterVisualScale(
                isPlayer: true,
                isLeader: true,
                enemyType: EnemyType.Lion);

            AssertThat(playerWithLion).IsEqual(playerWithNull);
        }

        // --- Spacing + Detection Scale Tests ---

        [TestCase]
        public void FormationSpacing_UsesRenderedFootprintWhenProvided()
        {
            float collisionScale = 0.25f;
            float measuredRenderedFootprintPx = GameConstants.PlayerBaseline * 2f;

            float chosen = HerdFormationMath.GetRenderedWidthPxOrFallback(measuredRenderedFootprintPx, collisionScale);
            AssertThat(chosen).IsEqual(measuredRenderedFootprintPx);

            float fallback = HerdFormationMath.GetRenderedWidthPxOrFallback(0f, collisionScale);
            AssertThat(fallback).IsEqual(GameConstants.PlayerBaseline * collisionScale);

            float formationScale = HerdFormationMath.GetFormationScaleOrFallback(measuredRenderedFootprintPx, collisionScale);
            AssertThat(formationScale).IsEqual(2f);
            // (The dead self-validating `spacingIndex` block that referenced the
            // orphaned GameConstants.FormationRowSpacingIndex was removed here — the constant is wired
            // to nothing; real row spacing is HerdState.GetRowSpacingPx via FormationProfile, tested in
            // HerdStateTests. The chosen/fallback/formationScale assertions above are the live ones.)
        }

        [TestCase]
        public void InterimFormationSpacingFactor_WidensSpacingButStaysModest()
        {
            // Interim readability widening applied to BOTH formation-spacing axes in HerdState. Strictly
            // widens (> 1) yet stays modest. Loose bound (not pinned to one value) so the documented
            // tuning band can move without a spurious failure. The proof that row AND lateral spacing
            // actually fold in this factor lives in HerdStateTests (the private spacing methods are only
            // observable through follower geometry).
            AssertThat(GameConstants.InterimFormationSpacingFactor).IsGreater(1.0f);
            AssertThat(GameConstants.InterimFormationSpacingFactor).IsLess(2.0f);
        }

        [TestCase]
        public void DetectionRadii_ScaleWithCollisionScaleRatio_LionVsHedgehog()
        {
            float lionScale = GameConstants.GetCollisionScale(
                isPlayer: false,
                isLeader: true,
                enemyType: EnemyType.Lion);

            float hedgehogScale = GameConstants.GetCollisionScale(
                isPlayer: false,
                isLeader: true,
                enemyType: EnemyType.Hedgehog);

            float expectedRatio = lionScale / hedgehogScale;

            float baseFood = GameConstants.LeaderDetectionRadius + GameConstants.FoodCollisionRadius;
            float baseCoin = GameConstants.LeaderDetectionRadius + GameConstants.CoinCollisionRadius;
            float baseCollision = GameConstants.SegmentRadius;

            float lionFood = baseFood * lionScale;
            float hedgehogFood = baseFood * hedgehogScale;
            AssertThat(lionFood / hedgehogFood).IsBetween(expectedRatio - 0.01f, expectedRatio + 0.01f);

            float lionCoin = baseCoin * lionScale;
            float hedgehogCoin = baseCoin * hedgehogScale;
            AssertThat(lionCoin / hedgehogCoin).IsBetween(expectedRatio - 0.01f, expectedRatio + 0.01f);

            float lionCollision = baseCollision * lionScale;
            float hedgehogCollision = baseCollision * hedgehogScale;
            AssertThat(lionCollision / hedgehogCollision).IsBetween(expectedRatio - 0.01f, expectedRatio + 0.01f);
        }

        // --- Herd Separation Tests ---

        [TestCase]
        public void SeparationRadius_HeroLargerThanFollower()
        {
            AssertThat(GameConstants.HeroSeparationMultiplier).IsGreater(GameConstants.FollowerSeparationMultiplier);
        }

        [TestCase]
        public void SeparationMaxNudge_ScalesWithFormationScale_AndClamps()
        {
            float baseMaxNudge = GameConstants.SeparationMaxNudge;

            // Below 1x still clamps to the baseline.
            AssertThat(HerdFormationMath.ComputeSizeAwareSeparationMaxNudge(baseMaxNudge, 0.5f)).IsEqual(baseMaxNudge);

            // Scales up with footprint.
            AssertThat(HerdFormationMath.ComputeSizeAwareSeparationMaxNudge(baseMaxNudge, 2f)).IsEqual(baseMaxNudge * 2f);

            // Clamps to a reasonable upper bound.
            AssertThat(HerdFormationMath.ComputeSizeAwareSeparationMaxNudge(baseMaxNudge, 10f)).IsEqual(baseMaxNudge * 3f);
        }

        [TestCase]
        public void GridPosition_PlayerFormation_FirstTwoFlankHero()
        {
            HerdFormationMath.ComputeFollowerGridPosition(followerIndex: 0, columns: 3, out int row0, out int col0);
            AssertThat(row0).IsEqual(0);
            AssertThat(col0).IsEqual(0);

            HerdFormationMath.ComputeFollowerGridPosition(followerIndex: 1, columns: 3, out int row1, out int col1);
            AssertThat(row1).IsEqual(0);
            AssertThat(col1).IsEqual(2);

            HerdFormationMath.ComputeFollowerGridPosition(followerIndex: 2, columns: 3, out int row2, out int col2);
            AssertThat(row2).IsEqual(1);
            AssertThat(col2).IsEqual(0);
        }

        [TestCase]
        public void GridPosition_BotFormation_ThreeColumns_FirstTwoFlankHero()
        {
            HerdFormationMath.ComputeFollowerGridPosition(followerIndex: 0, columns: 3, out int row0, out int col0);
            AssertThat(row0).IsEqual(0);
            AssertThat(col0).IsEqual(0);

            HerdFormationMath.ComputeFollowerGridPosition(followerIndex: 1, columns: 3, out int row1, out int col1);
            AssertThat(row1).IsEqual(0);
            AssertThat(col1).IsEqual(2);

            HerdFormationMath.ComputeFollowerGridPosition(followerIndex: 2, columns: 3, out int row2, out int col2);
            AssertThat(row2).IsEqual(1);
            AssertThat(col2).IsEqual(0);
        }

        [TestCase]
        public void GridPosition_NonThreeColumns_UsesSimpleGridFill()
        {
            HerdFormationMath.ComputeFollowerGridPosition(followerIndex: 0, columns: 2, out int row0, out int col0);
            AssertThat(row0).IsEqual(0);
            AssertThat(col0).IsEqual(0);

            HerdFormationMath.ComputeFollowerGridPosition(followerIndex: 3, columns: 2, out int row3, out int col3);
            AssertThat(row3).IsEqual(1);
            AssertThat(col3).IsEqual(1);

            HerdFormationMath.ComputeFollowerGridPosition(followerIndex: 4, columns: 2, out int row4, out int col4);
            AssertThat(row4).IsEqual(2);
            AssertThat(col4).IsEqual(0);
        }

        [TestCase]
        public void GridPosition_BotFormation_OneColumn_AlwaysColZero()
        {
            HerdFormationMath.ComputeFollowerGridPosition(followerIndex: 5, columns: 1, out int row, out int col);
            AssertThat(row).IsEqual(5);
            AssertThat(col).IsEqual(0);
        }

        // --- Skin Sprite Normalization ---

        [TestCase]
        public void SkinNormalization_HeroLargerThanFollower_ScalesDown()
        {
            float factor = HerdFormationMath.ComputeSkinNormalizationFactor(
                isPlayer: true, heroFootprintPx: 120f, followerFootprintPx: 100f);
            AssertThat(factor).IsLess(1.0f);
            AssertThat(factor).IsEqual(100f / 120f);
        }

        [TestCase]
        public void SkinNormalization_HeroSameAsFollower_NoScaling()
        {
            float factor = HerdFormationMath.ComputeSkinNormalizationFactor(
                isPlayer: true, heroFootprintPx: 100f, followerFootprintPx: 100f);
            AssertThat(factor).IsEqual(1.0f);
        }

        [TestCase]
        public void SkinNormalization_HeroSmallerThanFollower_NoScaling()
        {
            float factor = HerdFormationMath.ComputeSkinNormalizationFactor(
                isPlayer: true, heroFootprintPx: 80f, followerFootprintPx: 100f);
            AssertThat(factor).IsEqual(1.0f);
        }

        [TestCase]
        public void SkinNormalization_Bot_NeverNormalized()
        {
            float factor = HerdFormationMath.ComputeSkinNormalizationFactor(
                isPlayer: false, heroFootprintPx: 200f, followerFootprintPx: 100f);
            AssertThat(factor).IsEqual(1.0f);
        }

        [TestCase]
        public void SkinNormalization_ZeroHeroFootprint_NoScaling()
        {
            float factor = HerdFormationMath.ComputeSkinNormalizationFactor(
                isPlayer: true, heroFootprintPx: 0f, followerFootprintPx: 100f);
            AssertThat(factor).IsEqual(1.0f);
        }

        [TestCase]
        public void SkinNormalization_ZeroFollowerFootprint_NoScaling()
        {
            float factor = HerdFormationMath.ComputeSkinNormalizationFactor(
                isPlayer: true, heroFootprintPx: 120f, followerFootprintPx: 0f);
            AssertThat(factor).IsEqual(1.0f);
        }

        [TestCase]
        public void SkinNormalization_NegativeFootprint_NoScaling()
        {
            float factor = HerdFormationMath.ComputeSkinNormalizationFactor(
                isPlayer: true, heroFootprintPx: -50f, followerFootprintPx: 100f);
            AssertThat(factor).IsEqual(1.0f);
        }
    }
}
