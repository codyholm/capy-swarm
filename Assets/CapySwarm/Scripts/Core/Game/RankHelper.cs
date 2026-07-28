using System.Collections.Generic;

namespace CapySwarm.Game
{
    /// <summary>Player rank tiers based on best score, in ascending progression order.</summary>
    public enum PlayerRank
    {
        Bronze,
        Silver,
        Gold,
        Platinum,
        Emerald,
        Diamond,
        Master,
        Legendary,
        Mythic,
        Celestial
    }

    public class RankInfo
    {
        public PlayerRank Rank { get; set; }
        public string Label { get; set; }
        public string ColorHex { get; set; }
        public int MinScore { get; set; }
    }

    /// <summary>Derived progress through the tier selected for a best score.</summary>
    public readonly struct RankProgress
    {
        public RankInfo Tier { get; }
        public int PointsIntoTier { get; }
        public int? PointsToNextTier { get; }
        public float Progress01 { get; }

        public RankProgress(
            RankInfo tier,
            int pointsIntoTier,
            int? pointsToNextTier,
            float progress01)
        {
            Tier = tier;
            PointsIntoTier = pointsIntoTier;
            PointsToNextTier = pointsToNextTier;
            Progress01 = progress01;
        }
    }

    public static class RankHelper
    {
        private static readonly RankInfo[] OrderedRankTiers =
        {
            new RankInfo
            {
                Rank = PlayerRank.Bronze,
                Label = "Bronze Capy",
                ColorHex = "B87333",
                MinScore = 0
            },
            new RankInfo
            {
                Rank = PlayerRank.Silver,
                Label = "Silver Capy",
                ColorHex = "C0C6CC",
                MinScore = 150
            },
            new RankInfo
            {
                Rank = PlayerRank.Gold,
                Label = "Gold Capy",
                ColorHex = "FFD700",
                MinScore = 350
            },
            new RankInfo
            {
                Rank = PlayerRank.Platinum,
                Label = "Platinum Capy",
                ColorHex = "BFEFE3",
                MinScore = 600
            },
            new RankInfo
            {
                Rank = PlayerRank.Emerald,
                Label = "Emerald Capy",
                ColorHex = "3DDC84",
                MinScore = 900
            },
            new RankInfo
            {
                Rank = PlayerRank.Diamond,
                Label = "Diamond Capy",
                ColorHex = "66E0FF",
                MinScore = 1250
            },
            new RankInfo
            {
                Rank = PlayerRank.Master,
                Label = "Master Capy",
                ColorHex = "9E7BFF",
                MinScore = 1650
            },
            new RankInfo
            {
                Rank = PlayerRank.Legendary,
                Label = "Legendary Capy",
                ColorHex = "FF6B35",
                MinScore = 2100
            },
            new RankInfo
            {
                Rank = PlayerRank.Mythic,
                Label = "Mythic Capy",
                ColorHex = "E680FF",
                MinScore = 2600
            },
            new RankInfo
            {
                Rank = PlayerRank.Celestial,
                Label = "Celestial Capy",
                ColorHex = "B48CFF",
                MinScore = 3200
            }
        };

        /// <summary>
        /// Rank metadata keyed by tier. Ordering-sensitive calculations use <see cref="OrderedRankTiers"/>
        /// rather than relying on dictionary enumeration order.
        /// </summary>
        public static readonly Dictionary<PlayerRank, RankInfo> RankTiers = BuildRankTiers();

        /// <summary>Gets rank info based on best score.</summary>
        public static RankInfo GetRankFromScore(int bestScore)
        {
            for (int i = OrderedRankTiers.Length - 1; i >= 0; i--)
            {
                if (bestScore >= OrderedRankTiers[i].MinScore)
                    return OrderedRankTiers[i];
            }

            return OrderedRankTiers[0];
        }

        /// <summary>
        /// Gets the tier immediately above <paramref name="current"/>, or null for Celestial and
        /// values that do not identify a configured tier.
        /// </summary>
        public static PlayerRank? GetNextRank(PlayerRank current)
        {
            int currentIndex = FindTierIndex(current);
            int nextIndex = currentIndex + 1;
            return currentIndex >= 0 && nextIndex < OrderedRankTiers.Length
                ? (PlayerRank?)OrderedRankTiers[nextIndex].Rank
                : null;
        }

        /// <summary>Calculates rank progress from one best-score snapshot.</summary>
        public static RankProgress GetProgress(int bestScore)
        {
            RankInfo tier = GetRankFromScore(bestScore);
            int tierIndex = FindTierIndex(tier.Rank);
            int pointsIntoTier = bestScore - tier.MinScore;
            if (pointsIntoTier < 0)
                pointsIntoTier = 0;

            if (tierIndex == OrderedRankTiers.Length - 1)
            {
                return new RankProgress(
                    tier,
                    pointsIntoTier,
                    pointsToNextTier: null,
                    progress01: 1f);
            }

            RankInfo nextTier = OrderedRankTiers[tierIndex + 1];
            int interval = nextTier.MinScore - tier.MinScore;
            int pointsToNextTier = nextTier.MinScore - bestScore;
            if (pointsToNextTier < 0)
                pointsToNextTier = 0;

            float progress01 = interval > 0 ? (float)pointsIntoTier / interval : 1f;
            if (progress01 < 0f)
                progress01 = 0f;
            else if (progress01 > 1f)
                progress01 = 1f;

            return new RankProgress(
                tier,
                pointsIntoTier,
                pointsToNextTier,
                progress01);
        }

        /// <summary>
        /// Gets the points needed to reach the next tier, or null at the terminal Celestial tier.
        /// </summary>
        public static int? GetPointsToNextRank(int bestScore)
            => GetProgress(bestScore).PointsToNextTier;

        private static Dictionary<PlayerRank, RankInfo> BuildRankTiers()
        {
            var rankTiers = new Dictionary<PlayerRank, RankInfo>(OrderedRankTiers.Length);
            foreach (RankInfo rankInfo in OrderedRankTiers)
                rankTiers.Add(rankInfo.Rank, rankInfo);
            return rankTiers;
        }

        private static int FindTierIndex(PlayerRank rank)
        {
            for (int i = 0; i < OrderedRankTiers.Length; i++)
            {
                if (OrderedRankTiers[i].Rank == rank)
                    return i;
            }

            return -1;
        }
    }
}
