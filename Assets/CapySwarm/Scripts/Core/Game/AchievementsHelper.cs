using System.Collections.Generic;
using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    public class Achievement
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public string Emoji { get; set; }
        public string Description { get; set; }
    }

    public static class AchievementsHelper
    {
        /// <summary>
        /// Compute achievements earned in a round
        /// </summary>
        public static List<Achievement> ComputeAchievements(RoundState state)
        {
            var achievements = new List<Achievement>();

            // "Full Recovery" - ended at max lives in Battle (Endless) with decent herd
            if (state.Mode == GameMode.Endless
                && state.LivesRemaining == GameConstants.EndlessMaxLives
                && state.MaxHerdSize >= 10)
            {
                achievements.Add(new Achievement
                {
                    Id = "full_recovery",
                    Label = "Full Recovery",
                    Emoji = "🛡️",
                    Description = "Ended with full hearts and a strong herd"
                });
            }

            // "Capy Train" - max herd size >= 25
            if (state.MaxHerdSize >= 25)
            {
                achievements.Add(new Achievement
                {
                    Id = "capy_train",
                    Label = "Capy Train",
                    Emoji = "🚂",
                    Description = $"Built a massive herd of {state.MaxHerdSize} capybaras"
                });
            }

            // "Hunter" - bots defeated >= 5
            if (state.BotsDefeated >= 5)
            {
                achievements.Add(new Achievement
                {
                    Id = "hunter",
                    Label = "Hunter",
                    Emoji = "⚔️",
                    Description = $"Defeated {state.BotsDefeated} enemy herds"
                });
            }

            // "Coin Collector" - coins >= 30
            if (state.CoinsCollected >= 30)
            {
                achievements.Add(new Achievement
                {
                    Id = "coin_collector",
                    Label = "Coin Collector",
                    Emoji = "💰",
                    Description = $"Collected {state.CoinsCollected} coins"
                });
            }

            // "Speed Runner" - Arcade with large herd and aggressive play
            if (state.Mode == GameMode.Arcade && state.MaxHerdSize >= 15 && state.BotsDefeated >= 3)
            {
                achievements.Add(new Achievement
                {
                    Id = "speed_runner",
                    Label = "Speed Runner",
                    Emoji = "⚡",
                    Description = "Built a strong herd with aggressive play"
                });
            }

            // "Survivor" - Battle (Endless) 2+ minutes
            if (state.Mode == GameMode.Endless && state.ElapsedTime >= 120)
            {
                achievements.Add(new Achievement
                {
                    Id = "survivor",
                    Label = "Survivor",
                    Emoji = "🏕️",
                    Description = $"Survived {(int)state.ElapsedTime}+ seconds in Battle mode"
                });
            }

            return achievements;
        }
    }
}
