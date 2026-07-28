namespace CapySwarm.Tests
{
    using System;
    using CapySwarm.Game;
    using NUnit.Framework;

    [TestFixture]
    public sealed class RankHelperTests
    {
        private static readonly TierExpectation[] ExpectedTiers =
        {
            new TierExpectation(PlayerRank.Bronze, "Bronze Capy", "B87333", 0),
            new TierExpectation(PlayerRank.Silver, "Silver Capy", "C0C6CC", 150),
            new TierExpectation(PlayerRank.Gold, "Gold Capy", "FFD700", 350),
            new TierExpectation(PlayerRank.Platinum, "Platinum Capy", "BFEFE3", 600),
            new TierExpectation(PlayerRank.Emerald, "Emerald Capy", "3DDC84", 900),
            new TierExpectation(PlayerRank.Diamond, "Diamond Capy", "66E0FF", 1250),
            new TierExpectation(PlayerRank.Master, "Master Capy", "9E7BFF", 1650),
            new TierExpectation(PlayerRank.Legendary, "Legendary Capy", "FF6B35", 2100),
            new TierExpectation(PlayerRank.Mythic, "Mythic Capy", "E680FF", 2600),
            new TierExpectation(PlayerRank.Celestial, "Celestial Capy", "B48CFF", 3200),
        };

        [Test]
        public void RankTiers_MatchAcceptedOrderedMetadata()
        {
            Assert.AreEqual(ExpectedTiers.Length, RankHelper.RankTiers.Count);
            CollectionAssert.AreEqual(
                Array.ConvertAll(ExpectedTiers, tier => tier.Rank),
                (PlayerRank[])Enum.GetValues(typeof(PlayerRank)));

            foreach (TierExpectation expected in ExpectedTiers)
            {
                Assert.IsTrue(RankHelper.RankTiers.TryGetValue(expected.Rank, out RankInfo actual));
                Assert.AreEqual(expected.Rank, actual.Rank);
                Assert.AreEqual(expected.Label, actual.Label);
                Assert.AreEqual(expected.ColorHex, actual.ColorHex);
                Assert.AreEqual(expected.MinScore, actual.MinScore);
            }
        }

        [Test]
        public void GetRankFromScore_SelectsEveryBoundaryAndPreviousScore()
        {
            Assert.AreEqual(PlayerRank.Bronze, RankHelper.GetRankFromScore(-1).Rank);

            for (int i = 0; i < ExpectedTiers.Length; i++)
            {
                TierExpectation expected = ExpectedTiers[i];
                Assert.AreEqual(expected.Rank, RankHelper.GetRankFromScore(expected.MinScore).Rank,
                    $"exact threshold {expected.MinScore}");

                if (i > 0)
                {
                    Assert.AreEqual(ExpectedTiers[i - 1].Rank,
                        RankHelper.GetRankFromScore(expected.MinScore - 1).Rank,
                        $"score immediately below {expected.Rank}");
                }
            }

            Assert.AreEqual(PlayerRank.Celestial, RankHelper.GetRankFromScore(int.MaxValue).Rank);
        }

        [Test]
        public void GetNextRank_ReturnsEveryTransitionAndNullAtCelestial()
        {
            for (int i = 0; i < ExpectedTiers.Length - 1; i++)
            {
                Assert.AreEqual(ExpectedTiers[i + 1].Rank, RankHelper.GetNextRank(ExpectedTiers[i].Rank),
                    $"next tier after {ExpectedTiers[i].Rank}");
            }

            Assert.IsNull(RankHelper.GetNextRank(PlayerRank.Celestial));
        }

        [Test]
        public void GetProgress_CoversStartMidpointAndLastScoreOfEveryNonterminalTier()
        {
            for (int i = 0; i < ExpectedTiers.Length - 1; i++)
            {
                TierExpectation current = ExpectedTiers[i];
                TierExpectation next = ExpectedTiers[i + 1];
                int interval = next.MinScore - current.MinScore;

                AssertProgress(
                    current.MinScore,
                    current.Rank,
                    pointsIntoTier: 0,
                    pointsToNextTier: interval,
                    progress01: 0f);

                AssertProgress(
                    current.MinScore + interval / 2,
                    current.Rank,
                    pointsIntoTier: interval / 2,
                    pointsToNextTier: interval / 2,
                    progress01: 0.5f);

                AssertProgress(
                    next.MinScore - 1,
                    current.Rank,
                    pointsIntoTier: interval - 1,
                    pointsToNextTier: 1,
                    progress01: (float)(interval - 1) / interval);
            }
        }

        [Test]
        public void GetProgress_NegativeScore_ClampsPointsAndProgressToZero()
        {
            AssertProgress(
                bestScore: -25,
                expectedRank: PlayerRank.Bronze,
                pointsIntoTier: 0,
                pointsToNextTier: 175,
                progress01: 0f);
        }

        [Test]
        public void GetProgress_Celestial_IsTerminalAndFullAtThresholdAndAbove()
        {
            RankProgress atThreshold = RankHelper.GetProgress(3200);
            Assert.AreEqual(PlayerRank.Celestial, atThreshold.Tier.Rank);
            Assert.AreEqual(0, atThreshold.PointsIntoTier);
            Assert.IsNull(atThreshold.PointsToNextTier);
            Assert.AreEqual(1f, atThreshold.Progress01);

            RankProgress aboveThreshold = RankHelper.GetProgress(999999);
            Assert.AreEqual(PlayerRank.Celestial, aboveThreshold.Tier.Rank);
            Assert.AreEqual(996799, aboveThreshold.PointsIntoTier);
            Assert.IsNull(aboveThreshold.PointsToNextTier);
            Assert.AreEqual(1f, aboveThreshold.Progress01);
        }

        [Test]
        public void GetPointsToNextRank_MatchesSharedProgressCalculation()
        {
            int[] scores = { -25, 0, 149, 150, 1249, 1250, 2599, 2600, 3199, 3200, 999999 };

            foreach (int score in scores)
            {
                Assert.AreEqual(
                    RankHelper.GetProgress(score).PointsToNextTier,
                    RankHelper.GetPointsToNextRank(score),
                    $"score {score}");
            }
        }

        private static void AssertProgress(
            int bestScore,
            PlayerRank expectedRank,
            int pointsIntoTier,
            int pointsToNextTier,
            float progress01)
        {
            RankProgress progress = RankHelper.GetProgress(bestScore);
            Assert.AreEqual(expectedRank, progress.Tier.Rank, $"score {bestScore}");
            Assert.AreEqual(pointsIntoTier, progress.PointsIntoTier, $"score {bestScore}");
            Assert.AreEqual(pointsToNextTier, progress.PointsToNextTier, $"score {bestScore}");
            Assert.AreEqual(progress01, progress.Progress01, 0.0001f, $"score {bestScore}");
        }

        private readonly struct TierExpectation
        {
            public readonly PlayerRank Rank;
            public readonly string Label;
            public readonly string ColorHex;
            public readonly int MinScore;

            public TierExpectation(PlayerRank rank, string label, string colorHex, int minScore)
            {
                Rank = rank;
                Label = label;
                ColorHex = colorHex;
                MinScore = minScore;
            }
        }
    }
}
