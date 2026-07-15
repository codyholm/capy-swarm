namespace CapySwarm.Tests
{
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class AchievementsHelperTests
    {
        [TestCase]
        public void ComputeAchievements_FullRecovery_EndlessFullLivesAndHerd10()
        {
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                LivesRemaining = 3,
                MaxHerdSize = 10,
                BotsDefeated = 0,
                CoinsCollected = 0,
                ElapsedTime = 0
            };

            var achievements = AchievementsHelper.ComputeAchievements(state);
            AssertBool(achievements.Exists(a => a.Id == "full_recovery")).IsTrue();
        }

        [TestCase]
        public void ComputeAchievements_Survivor_Endless120Seconds()
        {
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                LivesRemaining = 1,
                MaxHerdSize = 1,
                BotsDefeated = 0,
                CoinsCollected = 0,
                ElapsedTime = 120
            };

            var achievements = AchievementsHelper.ComputeAchievements(state);
            AssertBool(achievements.Exists(a => a.Id == "survivor")).IsTrue();
        }

        [TestCase]
        public void ComputeAchievements_SpeedRunner_ArcadeSize15AndBots3()
        {
            var state = new RoundState
            {
                Mode = GameMode.Arcade,
                LivesRemaining = 0,
                MaxHerdSize = 15,
                BotsDefeated = 3,
                CoinsCollected = 0,
                ElapsedTime = 0
            };

            var achievements = AchievementsHelper.ComputeAchievements(state);
            AssertBool(achievements.Exists(a => a.Id == "speed_runner")).IsTrue();
        }
    }
}
