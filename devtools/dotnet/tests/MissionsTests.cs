namespace CapySwarm.Tests
{
    using CapySwarm.Config;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class MissionsTests
    {
        [TestCase]
        public void GetCompletedMissions_FiltersByMode()
        {
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                ArenaId = ArenaId.Mall,
                MaxHerdSize = 100,
                BotsDefeated = 100,
                CoinsCollected = 100,
                CoinPickupsCollected = 100,
                ElapsedTime = 999
            };

            var completed = Missions.GetCompletedMissions(state);

            // The Arcade-only mission should not be included for Endless.
            AssertBool(completed.Exists(m => m.Id == "score_300_arcade")).IsFalse();

            // Endless-only time missions should be included.
            AssertBool(completed.Exists(m => m.Id == "endless_60s")).IsTrue();
            AssertBool(completed.Exists(m => m.Id == "endless_120s")).IsTrue();
        }

        [TestCase]
        public void GetCompletedMissions_ScoreUsesCalculatedScoreNotFinalScoreField()
        {
            // Score = MaxHerdSize*10 + BotsDefeated*20 = 10*10 + 0 = 100 (below 300)
            var state = new RoundState
            {
                Mode = GameMode.Arcade,
                ArenaId = ArenaId.Mall,
                MaxHerdSize = 10,
                BotsDefeated = 0,
                CoinsCollected = 0,
                ElapsedTime = 0
            };

            var completed = Missions.GetCompletedMissions(state);
            AssertBool(completed.Exists(m => m.Id == "score_300_arcade")).IsFalse();
            AssertBool(completed.Exists(m => m.Id == "score_500_any")).IsFalse();
        }

        [TestCase]
        public void GetCompletedMissions_CoinsUsePickupCount_NotBankableCoinTotal()
        {
            var state = new RoundState
            {
                Mode = GameMode.Endless,
                ArenaId = ArenaId.Mall,
                CoinsCollected = 100,
                CoinPickupsCollected = 39,
            };

            var beforePickupTarget = Missions.GetCompletedMissions(state);

            AssertBool(beforePickupTarget.Exists(m => m.Id == "coins_40_any")).IsFalse();
            AssertBool(beforePickupTarget.Exists(m => m.Id == "coins_100_any")).IsFalse();

            state.CoinPickupsCollected = 40;
            var atPickupTarget = Missions.GetCompletedMissions(state);

            AssertBool(atPickupTarget.Exists(m => m.Id == "coins_40_any")).IsTrue();
            AssertBool(atPickupTarget.Exists(m => m.Id == "coins_100_any")).IsFalse();
        }
    }
}
