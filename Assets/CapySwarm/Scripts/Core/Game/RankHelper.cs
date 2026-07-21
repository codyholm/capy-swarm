using System.Collections.Generic;

namespace CapySwarm.Game
{
    public enum PlayerRank
    {
        Bronze,
        Silver,
        Gold,
        Diamond,
        Legendary,
        Mythic
    }

    public class RankInfo
    {
        public PlayerRank Rank { get; set; }
        public string Label { get; set; }
        public string Emoji { get; set; }
        public string ColorHex { get; set; }
        public int MinScore { get; set; }
    }

    public static class RankHelper
    {
        public static readonly Dictionary<PlayerRank, RankInfo> RankTiers = new()
        {
            [PlayerRank.Bronze] = new RankInfo
            {
                Rank = PlayerRank.Bronze,
                Label = "Bronze Capy",
                Emoji = "🥉",
                ColorHex = "B87333",
                MinScore = 0
            },
            [PlayerRank.Silver] = new RankInfo
            {
                Rank = PlayerRank.Silver,
                Label = "Silver Capy",
                Emoji = "🥈",
                ColorHex = "BFBFBF",
                MinScore = 200
            },
            [PlayerRank.Gold] = new RankInfo
            {
                Rank = PlayerRank.Gold,
                Label = "Gold Capy",
                Emoji = "🥇",
                ColorHex = "FFD700",
                MinScore = 500
            },
            [PlayerRank.Diamond] = new RankInfo
            {
                Rank = PlayerRank.Diamond,
                Label = "Diamond Capy",
                Emoji = "💎",
                ColorHex = "66E0FF",
                MinScore = 900
            },
            [PlayerRank.Legendary] = new RankInfo
            {
                Rank = PlayerRank.Legendary,
                Label = "Legendary Capy",
                Emoji = "🌟",
                ColorHex = "FF6B35",
                MinScore = 1400
            },
            [PlayerRank.Mythic] = new RankInfo
            {
                Rank = PlayerRank.Mythic,
                Label = "Mythic Capy",
                Emoji = "👑",
                ColorHex = "E680FF",
                MinScore = 2000
            }
        };

        /// <summary>
        /// Get rank info based on best score. Checks from the highest tier down.
        /// </summary>
        public static RankInfo GetRankFromScore(int bestScore)
        {
            if (bestScore >= RankTiers[PlayerRank.Mythic].MinScore)
                return RankTiers[PlayerRank.Mythic];
            if (bestScore >= RankTiers[PlayerRank.Legendary].MinScore)
                return RankTiers[PlayerRank.Legendary];
            if (bestScore >= RankTiers[PlayerRank.Diamond].MinScore)
                return RankTiers[PlayerRank.Diamond];
            if (bestScore >= RankTiers[PlayerRank.Gold].MinScore)
                return RankTiers[PlayerRank.Gold];
            if (bestScore >= RankTiers[PlayerRank.Silver].MinScore)
                return RankTiers[PlayerRank.Silver];
            return RankTiers[PlayerRank.Bronze];
        }

        /// <summary>
        /// <paramref name="current"/> is the terminal tier (Mythic). Relies on <see cref="PlayerRank"/>'s
        /// declaration order matching tier order (Bronze..Mythic), which the enum already guarantees.
        /// </summary>
        public static PlayerRank? GetNextRank(PlayerRank current)
        {
            int next = (int)current + 1;
            return next <= (int)PlayerRank.Mythic ? (PlayerRank?)next : null;
        }

        /// <summary>
        /// <see cref="RankInfo.MinScore"/>, or null if already at the terminal tier (Mythic — no next
        /// tier to dangle). Never negative (clamped to 0 if <paramref name="bestScore"/> somehow
        /// already meets/exceeds the next tier's threshold).
        /// </summary>
        public static int? GetPointsToNextRank(int bestScore)
        {
            var currentRank = GetRankFromScore(bestScore).Rank;
            var nextRank = GetNextRank(currentRank);
            if (nextRank == null) return null;

            int remaining = RankTiers[nextRank.Value].MinScore - bestScore;
            return remaining > 0 ? remaining : 0;
        }
    }
}
