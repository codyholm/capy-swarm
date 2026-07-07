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
    }
}
