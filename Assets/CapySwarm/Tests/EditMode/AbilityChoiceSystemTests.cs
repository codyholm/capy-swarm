namespace CapySwarm.Tests
{
    using System;
    using System.Linq;
    using CapySwarm.Testing;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// Unit tests for AbilityChoiceSystem choice state.
    /// </summary>
    [TestSuite]
    public class AbilityChoiceSystemTests
    {
        [TestCase]
        public void ResetForNewRound_InitializesThresholdAndClearsTiers()
        {
            var state = new RoundState();
            state.AbilityTiers[AbilityId.SnackToss] = 3;
            state.AbilitiesChosen = 5;
            state.NextAbilityScoreThreshold = 999;

            AbilityChoiceSystem.ResetForNewRound(state);

            AssertInt(state.AbilitiesChosen).IsEqual(0);
            AssertInt(state.NextAbilityScoreThreshold).IsEqual(GameConstants.BattleAbilityScoreThresholdCurve[0]);
            AssertInt(state.AbilityTiers.Count).IsEqual(0);
        }

        [TestCase]
        public void Apply_RespectsMaxTier()
        {
            var state = new RoundState();
            AbilityChoiceSystem.ResetForNewRound(state);

            for (int i = 0; i < 12; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            AssertInt(AbilityChoiceSystem.GetTier(state, AbilityId.SnackToss)).IsEqual(5);
        }

        [TestCase]
        public void Apply_UpgradesOwnedAbilityWithoutDuplicateEntry()
        {
            var state = new RoundState();
            AbilityChoiceSystem.ResetForNewRound(state);

            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            AssertInt(state.AbilityTiers.Count).IsEqual(1);
            AssertInt(AbilityChoiceSystem.GetTier(state, AbilityId.SnackToss)).IsEqual(2);
        }

        [TestCase]
        public void GetCurrentTier_ReturnsCurrentDefinitionSnapshot()
        {
            var state = new RoundState();
            AbilityChoiceSystem.ResetForNewRound(state);

            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var tier = AbilityChoiceSystem.GetCurrentTier(state, AbilityId.SnackToss);

            AssertThat(tier).IsNotNull();
            AssertInt(tier.Tier).IsEqual(3);
            AssertInt(tier.ProjectileCount).IsEqual(2);
        }

        [TestCase]
        public void GetCurrentTier_ReturnsNullForUnownedAbility()
        {
            var state = new RoundState();
            AbilityChoiceSystem.ResetForNewRound(state);

            AssertThat(AbilityChoiceSystem.GetCurrentTier(state, AbilityId.SnackToss)).IsNull();
        }

        [TestCase]
        public void RollChoices_IsDeterministicForSeededRandom()
        {
            var state = new RoundState();
            AbilityChoiceSystem.ResetForNewRound(state);

            var rngA = new Random(123);
            var rngB = new Random(123);

            var a = AbilityChoiceSystem.RollChoices(state, 3, rngA);
            var b = AbilityChoiceSystem.RollChoices(state, 3, rngB);

            AssertInt(a.Count).IsEqual(3);
            AssertThat(a.SequenceEqual(b)).IsTrue();
        }

        [TestCase]
        public void RollChoices_ExcludesMaxTierAbilities()
        {
            var state = new RoundState();
            AbilityChoiceSystem.ResetForNewRound(state);

            for (int i = 0; i < 12; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var choices = AbilityChoiceSystem.RollChoices(state, 6, new Random(123));

            AssertThat(choices.Contains(AbilityId.SnackToss)).IsFalse();
        }

        [TestCase]
        public void AdvanceThreshold_IncrementsChosenAndMovesThresholdForward()
        {
            var state = new RoundState();
            AbilityChoiceSystem.ResetForNewRound(state);

            int t0 = state.NextAbilityScoreThreshold;
            AbilityChoiceSystem.AdvanceThreshold(state);
            int t1 = state.NextAbilityScoreThreshold;

            AssertInt(state.AbilitiesChosen).IsEqual(1);
            AssertThat(t1 > t0).IsTrue();
        }

        [TestCase]
        public void Catalog_DefinesAllAbilitiesWithFiveTiersAndDisplayText()
        {
            var allAbilityIds = (AbilityId[])Enum.GetValues(typeof(AbilityId));

            AssertInt(AbilityCatalog.Definitions.Count).IsEqual(allAbilityIds.Length);

            foreach (var id in allAbilityIds)
            {
                AssertThat(AbilityCatalog.Definitions.TryGetValue(id, out var def)).IsTrue();
                AssertThat(string.IsNullOrWhiteSpace(def.Name)).IsFalse();
                AssertThat(string.IsNullOrWhiteSpace(def.Description)).IsFalse();
                AssertInt(def.MaxTier).IsEqual(5);
                AssertInt(def.Tiers.Count).IsEqual(5);

                for (int i = 0; i < def.Tiers.Count; i++)
                {
                    AssertInt(def.Tiers[i].Tier).IsEqual(i + 1);
                    AssertThat(string.IsNullOrWhiteSpace(def.Tiers[i].Summary)).IsFalse();
                }
            }
        }

        [TestCase]
        public void Catalog_ContainsRequestedTierTuning()
        {
            var snack = AbilityCatalog.Definitions[AbilityId.SnackToss].Tiers;
            AssertFloat(snack[0].CooldownSeconds).IsEqual(4.5f);
            AssertFloat(snack[0].Damage).IsEqual(1f);
            AssertInt(snack[0].ProjectileCount).IsEqual(1);
            AssertFloat(snack[0].ProjectileSpeed).IsEqual(360f);
            AssertFloat(snack[4].Damage).IsEqual(2f);
            AssertInt(snack[4].ProjectileCount).IsEqual(3);
            AssertFloat(snack[4].ProjectileSpeed).IsEqual(360f);
            AssertInt(snack[4].MaxActiveEffects).IsEqual(3);

            var mud = AbilityCatalog.Definitions[AbilityId.MudPuddle].Tiers;
            AssertFloat(mud[0].Radius).IsEqual(72f);
            AssertFloat(mud[0].DurationSeconds).IsEqual(4f);
            AssertFloat(mud[0].TickSeconds).IsEqual(1.25f);
            AssertFloat(mud[3].SlowMultiplier).IsEqual(0.75f);
            AssertFloat(mud[4].DurationSeconds).IsEqual(6f);
            AssertInt(mud[4].MaxActiveEffects).IsEqual(3);

            var thunder = AbilityCatalog.Definitions[AbilityId.ThunderLash].Tiers;
            AssertFloat(thunder[0].CooldownSeconds).IsEqual(6f);
            AssertFloat(thunder[0].Range).IsEqual(220f);
            AssertFloat(thunder[0].Radius).IsEqual(34f);
            AssertFloat(thunder[4].ExtraCastDelaySeconds).IsEqual(0.18f);

            var picnic = AbilityCatalog.Definitions[AbilityId.PicnicPatch].Tiers;
            AssertInt(picnic[0].MaxActiveEffects).IsEqual(1);
            AssertFloat(picnic[0].Radius).IsEqual(80f);
            AssertFloat(picnic[0].PatchRelocateSeconds).IsEqual(30f);
            AssertFloat(picnic[0].PlayerFeedCooldownSeconds).IsEqual(8f);
            AssertFloat(picnic[0].TickSeconds).IsEqual(3f);
            AssertInt(picnic[3].EveryOtherFeedBonus).IsEqual(1);
            AssertFloat(picnic[4].Radius).IsEqual(112f);
            AssertFloat(picnic[4].PatchRelocateSeconds).IsEqual(60f);

            var bubble = AbilityCatalog.Definitions[AbilityId.BubbleGuard].Tiers;
            AssertInt(bubble[0].MaxCharges).IsEqual(1);
            AssertFloat(bubble[0].RechargeSeconds).IsEqual(30f);
            AssertInt(bubble[4].MaxCharges).IsEqual(3);
            AssertFloat(bubble[4].RechargeSeconds).IsEqual(18f);

            var roar = AbilityCatalog.Definitions[AbilityId.HerdRoar].Tiers;
            AssertFloat(roar[0].CooldownSeconds).IsEqual(14f);
            AssertFloat(roar[0].Radius).IsEqual(110f);
            AssertFloat(roar[0].KnockbackDistance).IsEqual(90f);
            AssertFloat(roar[0].Damage).IsEqual(0f);
            AssertFloat(roar[4].Radius).IsEqual(155f);
            AssertFloat(roar[4].KnockbackDistance).IsEqual(125f);
        }
    }
}
