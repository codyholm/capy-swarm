using System.Collections.Generic;
using CapySwarm.Types;

namespace CapySwarm.Config
{
    public enum MissionType
    {
        Score,
        BotsDefeated,
        HerdSize,
        Coins,
        TimeSurvived
    }

    public class Mission
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public MissionType Type { get; set; }
        public int Target { get; set; }
        public GameMode? Mode { get; set; }      // null = both modes
        public ArenaId? ArenaId { get; set; }    // null = all arenas
    }

    public static class Missions
    {
        public static readonly List<Mission> All = new()
        {
            new Mission
            {
                Id = "score_300_arcade",
                Title = "Score Chaser",
                Description = "Reach 300+ score in a single Arcade run.",
                Type = MissionType.Score,
                Target = 300,
                Mode = GameMode.Arcade
            },
            new Mission
            {
                Id = "score_500_any",
                Title = "Supreme Champion",
                Description = "Reach 500+ score in any mode.",
                Type = MissionType.Score,
                Target = 500
            },
            new Mission
            {
                Id = "herd_25_any",
                Title = "Capy Train",
                Description = "Reach a herd size of 25 or more.",
                Type = MissionType.HerdSize,
                Target = 25
            },
            new Mission
            {
                Id = "herd_50_any",
                Title = "Mega Swarm",
                Description = "Reach a herd size of 50 or more.",
                Type = MissionType.HerdSize,
                Target = 50
            },
            new Mission
            {
                Id = "bots_5_any",
                Title = "Hunter",
                Description = "Defeat 5 enemy herds in one run.",
                Type = MissionType.BotsDefeated,
                Target = 5
            },
            new Mission
            {
                Id = "bots_10_any",
                Title = "Apex Predator",
                Description = "Defeat 10 enemy herds in one run.",
                Type = MissionType.BotsDefeated,
                Target = 10
            },
            new Mission
            {
                Id = "coins_40_any",
                Title = "Coin Hoarder",
                Description = "Collect 40+ coins in a single run.",
                Type = MissionType.Coins,
                Target = 40
            },
            new Mission
            {
                Id = "coins_100_any",
                Title = "Treasury Raider",
                Description = "Collect 100+ coins in a single run.",
                Type = MissionType.Coins,
                Target = 100
            },
            new Mission
            {
                Id = "endless_60s",
                Title = "Endurance Tester",
                Description = "Survive 60+ seconds in Battle.",
                Type = MissionType.TimeSurvived,
                Target = 60,  // seconds
                Mode = GameMode.Endless
            },
            new Mission
            {
                Id = "endless_120s",
                Title = "Battle Survivor",
                Description = "Survive 120+ seconds in Battle.",
                Type = MissionType.TimeSurvived,
                Target = 120,  // seconds
                Mode = GameMode.Endless
            }
        };

        /// <summary>
        /// Get missions completed in a round
        /// </summary>
        public static List<Mission> GetCompletedMissions(RoundState state)
        {
            var completed = new List<Mission>();

            foreach (var mission in All)
            {
                // Filter by mode
                if (mission.Mode.HasValue && mission.Mode.Value != state.Mode)
                    continue;

                // Filter by arena
                if (mission.ArenaId.HasValue && mission.ArenaId.Value != state.ArenaId)
                    continue;

                // Check target
                bool met = mission.Type switch
                {
                    MissionType.Score => GameConstants.CalculateScore(state.MaxHerdSize, state.BotsDefeated) >= mission.Target,
                    MissionType.BotsDefeated => state.BotsDefeated >= mission.Target,
                    MissionType.HerdSize => state.MaxHerdSize >= mission.Target,
                    MissionType.Coins => state.CoinPickupsCollected >= mission.Target,
                    MissionType.TimeSurvived => state.ElapsedTime >= mission.Target,
                    _ => false
                };

                if (met) completed.Add(mission);
            }

            return completed;
        }
    }
}
