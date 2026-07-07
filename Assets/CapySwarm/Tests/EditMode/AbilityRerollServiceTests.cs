namespace CapySwarm.Tests
{
    using System;
    using System.Linq;
    using CapySwarm.Testing;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// Unit tests for dev and future player-facing ability rerolls.
    /// </summary>
    [TestSuite]
    public class AbilityRerollServiceTests
    {
        [TestCase]
        public void Reroll_ReturnsCatalogDrivenEligibleChoices()
        {
            var state = CreateState();
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var current = new[] { AbilityId.SnackToss, AbilityId.MudPuddle, AbilityId.ThunderLash };

            var result = AbilityRerollService.Reroll(
                state,
                current,
                GameConstants.BattleAbilityChoicesCount,
                new Random(42),
                AbilityRerollPolicy.DevUnlimited);

            AssertThat(result.Success).IsTrue();
            AssertInt(result.Choices.Count).IsEqual(GameConstants.BattleAbilityChoicesCount);
            AssertThat(result.Choices.Contains(AbilityId.SnackToss)).IsFalse();
            foreach (var id in result.Choices)
                AssertThat(AbilityChoiceSystem.CanTake(state, id)).IsTrue();
        }

        [TestCase]
        public void Reroll_DoesNotAdvanceThresholdOrChosenCount()
        {
            var state = CreateState();
            state.AbilitiesChosen = 2;
            state.NextAbilityScoreThreshold = 1234;
            var current = new[] { AbilityId.SnackToss, AbilityId.MudPuddle, AbilityId.ThunderLash };

            var result = AbilityRerollService.Reroll(
                state,
                current,
                GameConstants.BattleAbilityChoicesCount,
                new Random(7),
                AbilityRerollPolicy.DevUnlimited);

            AssertThat(result.Success).IsTrue();
            AssertInt(state.AbilitiesChosen).IsEqual(2);
            AssertInt(state.NextAbilityScoreThreshold).IsEqual(1234);
        }

        [TestCase]
        public void Reroll_AvoidsExactSameSetWhenAlternativesExist()
        {
            var state = CreateState();
            var current = new[] { AbilityId.SnackToss, AbilityId.MudPuddle, AbilityId.ThunderLash };

            var result = AbilityRerollService.Reroll(
                state,
                current,
                GameConstants.BattleAbilityChoicesCount,
                new Random(1),
                AbilityRerollPolicy.DevUnlimited);

            AssertThat(result.Success).IsTrue();
            AssertThat(result.Choices.OrderBy(id => id).SequenceEqual(current.OrderBy(id => id))).IsFalse();
        }

        [TestCase]
        public void Reroll_FailsWhenNoChoicesRemain()
        {
            var state = CreateState();
            foreach (AbilityId id in (AbilityId[])Enum.GetValues(typeof(AbilityId)))
            {
                for (int i = 0; i < 5; i++)
                    AbilityChoiceSystem.Apply(state, id);
            }

            var result = AbilityRerollService.Reroll(
                state,
                Array.Empty<AbilityId>(),
                GameConstants.BattleAbilityChoicesCount,
                new Random(123),
                AbilityRerollPolicy.DevUnlimited);

            AssertThat(result.Success).IsFalse();
            AssertInt(result.Choices.Count).IsEqual(0);
            AssertThat(string.IsNullOrWhiteSpace(result.FailureReason)).IsFalse();
        }

        private static RoundState CreateState()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            return state;
        }
    }
}
