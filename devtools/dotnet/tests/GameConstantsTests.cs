namespace CapySwarm.Tests
{
    using static CapySwarm.Testing.Assertions;
    using NUnitAssert = NUnit.Framework.Assert;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// Unit tests for GameConstants pure calculation functions
    /// </summary>
    [TestSuite]
    public class GameConstantsTests
    {
        [TestCase]
        public void EndlessConstants_MatchSpec()
        {
            AssertInt(GameConstants.EndlessInitialBotCount).IsEqual(3);
            AssertInt(GameConstants.EndlessMaxBotCount).IsEqual(20);
        }

        [TestCase]
        public void ArcadeScaling_MatchesSpecExamples()
        {
            // Mall (index 0): 3 bots at 1.00x
            AssertInt(GameConstants.ArcadeBaseBotCount + (0 * GameConstants.ArcadeBotIncrement)).IsEqual(3);
            AssertFloat(1.0f + (0 * GameConstants.ArcadeSpeedIncrementPercent)).IsEqual(1.0f);

            // Ohio (index 1): 4 bots at 1.05x
            AssertInt(GameConstants.ArcadeBaseBotCount + (1 * GameConstants.ArcadeBotIncrement)).IsEqual(4);
            AssertFloat(1.0f + (1 * GameConstants.ArcadeSpeedIncrementPercent)).IsEqual(1.05f);

            // VolcanoValley (index 5): 8 bots at 1.25x
            AssertInt(GameConstants.ArcadeBaseBotCount + (5 * GameConstants.ArcadeBotIncrement)).IsEqual(8);
            AssertFloat(1.0f + (5 * GameConstants.ArcadeSpeedIncrementPercent)).IsEqual(1.25f);
        }

        [TestCase]
        public void CalculateCoinsSpawned_BotSize5_Returns3()
        {
            // 5 * 0.5 + 1 = 3.5 → truncated to 3
            var result = GameConstants.CalculateCoinsSpawned(5);
            AssertInt(result).IsEqual(3);
        }

        [TestCase]
        public void CalculateCoinsSpawned_BotSize1_Returns1()
        {
            // 1 * 0.5 + 1 = 1.5 → truncated to 1
            var result = GameConstants.CalculateCoinsSpawned(1);
            AssertInt(result).IsEqual(1);
        }

        [TestCase]
        public void CalculateBattleGrowth_BotSize10_Returns7()
        {
            // 10 * 0.75 = 7.5 → truncated to 7
            var result = GameConstants.CalculateBattleGrowth(10);
            AssertInt(result).IsEqual(7);
        }

        [TestCase]
        public void CalculateBattleLoss_Size10_Returns5()
        {
            // 10 * 0.5 = 5
            var result = GameConstants.CalculateBattleLoss(10);
            AssertInt(result).IsEqual(5);
        }

        [TestCase]
        public void FoodGrowth_IsOnePerFood()
        {
            AssertFloat(GameConstants.FoodSpawnRatePerSecond).IsEqual(3f);
            AssertInt(GameConstants.FoodPerSegment).IsEqual(1);
            AssertInt(GameConstants.FoodGrowthAmount).IsEqual(1);
        }

        [TestCase]
        public void FoodDistributionTuning_MatchesApprovedValues()
        {
            AssertFloat(GameConstants.PickupSpawnSpreadFactor).IsEqual(0.9f);
            AssertFloat(GameConstants.BotSpawnSpreadFactor).IsEqual(0.9f);
        }

        [TestCase]
        public void PickupStreamTuning_MatchesApprovedValues()
        {
            AssertFloat(GameConstants.AmbientReplacementMinimumAgeSeconds).IsEqual(15f);
            AssertFloat(GameConstants.AmbientReplacementProtectedRangePx).IsEqual(1400f);
            AssertInt(GameConstants.AmbientCoinMaxCount).IsEqual(100);
            AssertFloat(GameConstants.AmbientCoinSpawnIntervalSeconds).IsEqual(4f);
            AssertInt(GameConstants.AmbientCoinRequestCount).IsEqual(1);
            AssertInt(GameConstants.ShieldMaxCount).IsEqual(3);
            AssertFloat(GameConstants.ShieldSpawnInterval).IsEqual(20f);
            AssertFloat(GameConstants.RewardCoinExpiryMinimumAgeSeconds).IsEqual(60f);
            AssertFloat(GameConstants.RewardCoinExpiryProtectedRangePx).IsEqual(1400f);
            AssertInt(GameConstants.RewardCoinHardCap).IsEqual(200);
        }

        [TestCase]
        public void CalculateScore_MaxHerd10_Bots5_Returns200()
        {
            // 10*10 + 5*20 = 100 + 100 = 200
            var result = GameConstants.CalculateScore(10, 5);
            AssertInt(result).IsEqual(200);
        }

        [TestCase]
        public void BattleAbilityThresholdCurve_FirstTenMatchCurve()
        {
            for (int i = 0; i < GameConstants.BattleAbilityScoreThresholdCurve.Length; i++)
            {
                int expected = GameConstants.BattleAbilityScoreThresholdCurve[i];
                AssertInt(GameConstants.GetBattleAbilityScoreThreshold(i)).IsEqual(expected);
            }
        }

        [TestCase]
        public void BattleAbilityThresholdCurve_AfterCurveUsesStep()
        {
            int lastIndex = GameConstants.BattleAbilityScoreThresholdCurve.Length - 1;
            int last = GameConstants.BattleAbilityScoreThresholdCurve[lastIndex];

            // When abilitiesChosen == lastIndex + 1, we should add exactly 1 step.
            int tNext = GameConstants.GetBattleAbilityScoreThreshold(lastIndex + 1);
            AssertInt(tNext).IsEqual(last + GameConstants.BattleAbilityScoreThresholdStepAfterCurve);

            // Two steps beyond.
            int tNext2 = GameConstants.GetBattleAbilityScoreThreshold(lastIndex + 2);
            AssertInt(tNext2).IsEqual(last + (2 * GameConstants.BattleAbilityScoreThresholdStepAfterCurve));
        }

        [TestCase]
        public void BattleAbilityThresholdCurve_MatchesMediumCandidate()
        {
            var expected = new[] { 100, 280, 520, 750, 1010, 1300, 1620, 1970, 2350, 2760 };

            NUnitAssert.AreEqual(expected, GameConstants.BattleAbilityScoreThresholdCurve);
            AssertInt(GameConstants.BattleAbilityScoreThresholdStepAfterCurve).IsEqual(450);
        }

        [TestCase]
        public void GetEndlessEnergySpawnInterval_UsesEnergySpawnRateLevelAndMinCap()
        {
            AssertFloat(GameConstants.GetEndlessEnergySpawnInterval(0)).IsEqual(8.0f);
            AssertFloat(GameConstants.GetEndlessEnergySpawnInterval(3)).IsEqual(6.5f);
            AssertFloat(GameConstants.GetEndlessEnergySpawnInterval(99)).IsEqual(GameConstants.EndlessEnergySpawnIntervalMin);
        }

        [TestCase]
        public void VisualScale_Layer2IsNeutralBaseline()
        {
            // Layer 2 defaults should be 1.0 for all categories.
            // Runtime values live on HerdController (LeaderCategoryScale, FollowerCategoryScale).
            AssertFloat(GameConstants.DefaultPlayerLeaderScale).IsEqual(1.0f);
            AssertFloat(GameConstants.DefaultPlayerFollowerScale).IsEqual(1.0f);
            AssertFloat(GameConstants.DefaultBotLeaderScale).IsEqual(1.0f);
            AssertFloat(GameConstants.DefaultBotFollowerScale).IsEqual(1.0f);
        }

    }
}
