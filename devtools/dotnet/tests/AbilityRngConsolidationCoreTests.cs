namespace CapySwarm.Tests
{
    using System.Linq;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// Engine-free half of the shared-RNG contract. Choice and reroll defaults must consume the one
    /// DemoRng-aware GameRng stream so equal seeds reproduce equal results.
    /// </summary>
    [TestSuite]
    public class AbilityRngConsolidationCoreTests
    {
        [TestCase]
        public void AbilityChoiceSystem_RollChoices_NoExplicitRng_IsDeterministicAcrossMatchingDemoRngSeeds()
        {
            DemoRng.Reset();
            try
            {
                DemoRng.Initialize(4242);
                var stateA = new RoundState();
                AbilityChoiceSystem.ResetForNewRound(stateA);
                var choicesA = AbilityChoiceSystem.RollChoices(stateA, 3);

                DemoRng.Reset();
                DemoRng.Initialize(4242);
                var stateB = new RoundState();
                AbilityChoiceSystem.ResetForNewRound(stateB);
                var choicesB = AbilityChoiceSystem.RollChoices(stateB, 3);

                AssertInt(choicesA.Count).IsEqual(3);
                AssertThat(choicesA.SequenceEqual(choicesB)).IsTrue();
            }
            finally
            {
                DemoRng.Reset();
            }
        }

        [TestCase]
        public void AbilityRerollService_Reroll_NoExplicitRng_IsDeterministicAcrossMatchingDemoRngSeeds()
        {
            DemoRng.Reset();
            try
            {
                var current = new[] { AbilityId.SnackToss, AbilityId.MudPuddle, AbilityId.ThunderLash };

                DemoRng.Initialize(99);
                var stateA = new RoundState { Mode = GameMode.Endless };
                AbilityChoiceSystem.ResetForNewRound(stateA);
                var resultA = AbilityRerollService.Reroll(
                    stateA, current, GameConstants.BattleAbilityChoicesCount, null, AbilityRerollPolicy.DevUnlimited);

                DemoRng.Reset();
                DemoRng.Initialize(99);
                var stateB = new RoundState { Mode = GameMode.Endless };
                AbilityChoiceSystem.ResetForNewRound(stateB);
                var resultB = AbilityRerollService.Reroll(
                    stateB, current, GameConstants.BattleAbilityChoicesCount, null, AbilityRerollPolicy.DevUnlimited);

                AssertThat(resultA.Success).IsTrue();
                AssertThat(resultB.Success).IsTrue();
                AssertThat(resultA.Choices.SequenceEqual(resultB.Choices)).IsTrue();
            }
            finally
            {
                DemoRng.Reset();
            }
        }
    }
}
