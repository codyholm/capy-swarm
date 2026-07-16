namespace CapySwarm.Tests
{
    using CapySwarm.Game;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class BattleHelperTests
    {
        // --- player larger: steals one from the bot ---

        [TestCase]
        public void ResolveBattle_PlayerBigger_PlayerStealsOneBotLosesOne()
        {
            var (playerDelta, botDelta) = BattleHelper.ResolveBattle(playerSize: 10, botSize: 4);
            AssertInt(playerDelta).IsEqual(1);
            AssertInt(botDelta).IsEqual(-1);
        }

        // --- equal sizes: both lose one ---

        [TestCase]
        public void ResolveBattle_EqualSize_BothLoseOne()
        {
            var (playerDelta, botDelta) = BattleHelper.ResolveBattle(playerSize: 4, botSize: 4);
            AssertInt(playerDelta).IsEqual(-1);
            AssertInt(botDelta).IsEqual(-1);
        }

        // --- bot larger: bot gains one, player takes herd-size-scaled damage ---

        [TestCase]
        public void ResolveBattle_BotBigger_BotGainsOne()
        {
            var (_, botDelta) = BattleHelper.ResolveBattle(playerSize: 4, botSize: 10);
            AssertInt(botDelta).IsEqual(1);
        }

        [TestCase]
        public void ResolveBattle_BotBigger_PlayerDamageMatchesHerdSizeTier()
        {
            // Damage tiers verified against GameConstants.CalculatePlayerBattleDamageByHerdSize:
            //   size > 50 -> ceil(size*0.5);  size > 20 -> ceil(size*0.25);  size <= 10 -> 5;  else 10.
            // botSize is always > playerSize here so the bot-bigger branch is taken.

            // size 60 (>50): ceil(60*0.5) = 30
            AssertInt(BattleHelper.ResolveBattle(playerSize: 60, botSize: 100).playerDelta).IsEqual(-30);

            // size 30 (>20): ceil(30*0.25) = ceil(7.5) = 8
            AssertInt(BattleHelper.ResolveBattle(playerSize: 30, botSize: 40).playerDelta).IsEqual(-8);

            // size 15 (11..20): flat 10
            AssertInt(BattleHelper.ResolveBattle(playerSize: 15, botSize: 20).playerDelta).IsEqual(-10);

            // size 8 (<=10): flat 5
            AssertInt(BattleHelper.ResolveBattle(playerSize: 8, botSize: 10).playerDelta).IsEqual(-5);
        }

        [TestCase]
        public void ResolveBattle_BotBigger_PlayerDamageAgreesWithConstant()
        {
            foreach (int playerSize in new[] { 8, 15, 30, 60 })
            {
                var (playerDelta, _) = BattleHelper.ResolveBattle(playerSize, botSize: playerSize + 100);
                AssertInt(playerDelta).IsEqual(-GameConstants.CalculatePlayerBattleDamageByHerdSize(playerSize));
            }
        }

        // --- defeat threshold ---

        [TestCase]
        public void IsDefeated_Size1OrLess_IsDefeated()
        {
            AssertBool(BattleHelper.IsDefeated(1)).IsTrue();
            AssertBool(BattleHelper.IsDefeated(0)).IsTrue();
            AssertBool(BattleHelper.IsDefeated(2)).IsFalse();
        }

        // --- coin payout ---

        [TestCase]
        public void GetDefeatCoins_ScalesWithBotSizeButAtLeastOne()
        {
            AssertInt(BattleHelper.GetDefeatCoins(1)).IsEqual(1);
            AssertInt(BattleHelper.GetDefeatCoins(2)).IsEqual(1);
            AssertInt(BattleHelper.GetDefeatCoins(3)).IsEqual(1);
            AssertInt(BattleHelper.GetDefeatCoins(4)).IsEqual(2);
            AssertInt(BattleHelper.GetDefeatCoins(10)).IsEqual(5);
        }

    }
}
