namespace CapySwarm.Tests
{
    using CapySwarm.Game;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class RankHelperTests
    {
        [TestCase]
        public void RankTiers_Has6Ranks()
        {
            AssertInt(RankHelper.RankTiers.Count).IsEqual(6);
        }

        [TestCase]
        public void GetRankFromScore_0_ReturnsBronze()
        {
            var rank = RankHelper.GetRankFromScore(0);
            AssertThat(rank.Rank).IsEqual(PlayerRank.Bronze);
        }

        [TestCase]
        public void GetRankFromScore_200_ReturnsSilver()
        {
            var rank = RankHelper.GetRankFromScore(200);
            AssertThat(rank.Rank).IsEqual(PlayerRank.Silver);
        }

        [TestCase]
        public void GetRankFromScore_500_ReturnsGold()
        {
            var rank = RankHelper.GetRankFromScore(500);
            AssertThat(rank.Rank).IsEqual(PlayerRank.Gold);
        }

        [TestCase]
        public void GetRankFromScore_900_ReturnsDiamond()
        {
            var rank = RankHelper.GetRankFromScore(900);
            AssertThat(rank.Rank).IsEqual(PlayerRank.Diamond);
        }

        [TestCase]
        public void GetRankFromScore_1400_ReturnsLegendary()
        {
            var rank = RankHelper.GetRankFromScore(1400);
            AssertThat(rank.Rank).IsEqual(PlayerRank.Legendary);
        }

        [TestCase]
        public void GetRankFromScore_2000_ReturnsMythic()
        {
            var rank = RankHelper.GetRankFromScore(2000);
            AssertThat(rank.Rank).IsEqual(PlayerRank.Mythic);
        }


        [TestCase]
        public void GetNextRank_Bronze_ReturnsSilver()
        {
            AssertThat(RankHelper.GetNextRank(PlayerRank.Bronze)).IsEqual(PlayerRank.Silver);
        }

        [TestCase]
        public void GetNextRank_Legendary_ReturnsMythic()
        {
            AssertThat(RankHelper.GetNextRank(PlayerRank.Legendary)).IsEqual(PlayerRank.Mythic);
        }

        [TestCase]
        public void GetNextRank_Mythic_ReturnsNull()
        {
            AssertThat(RankHelper.GetNextRank(PlayerRank.Mythic)).IsNull();
        }

        [TestCase]
        public void GetPointsToNextRank_AtBronzeZero_Returns200ToSilver()
        {
            AssertInt(RankHelper.GetPointsToNextRank(0).Value).IsEqual(200);
        }

        [TestCase]
        public void GetPointsToNextRank_JustBelowSilverBoundary_Returns1()
        {
            AssertInt(RankHelper.GetPointsToNextRank(199).Value).IsEqual(1);
        }

        [TestCase]
        public void GetPointsToNextRank_AtSilverBoundary_Returns300ToGold()
        {
            AssertInt(RankHelper.GetPointsToNextRank(200).Value).IsEqual(300);
        }

        [TestCase]
        public void GetPointsToNextRank_AtDiamondBoundary_Returns500ToLegendary()
        {
            AssertInt(RankHelper.GetPointsToNextRank(900).Value).IsEqual(500);
        }

        [TestCase]
        public void GetPointsToNextRank_AtMythicBoundary_ReturnsNull_TerminalTier()
        {
            AssertThat(RankHelper.GetPointsToNextRank(2000)).IsNull();
        }

        [TestCase]
        public void GetPointsToNextRank_WellAboveMythic_ReturnsNull_TerminalTier()
        {
            AssertThat(RankHelper.GetPointsToNextRank(999999)).IsNull();
        }
    }
}
