namespace CapySwarm.Tests
{
    using System;
    using System.Linq;
    using CapySwarm.Testing;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// <see cref="AbilityEffectContext"/>'s ctor, <see cref="AbilityRerollService.Reroll"/>, and
    /// <see cref="AbilityChoiceSystem"/>'s static Rng property — must all resolve through the ONE
    /// shared DemoRng-aware source (<see cref="GameRng.Shared"/>) instead of each minting an
    /// independent, unseeded <see cref="System.Random"/> when the caller passes none. Before this
    /// wave, <c>AbilityEffectContext.cs:60</c> in particular was NOT DemoRng-aware at all (scout
    /// report §5) — a seeded <c>--seed 42</c> harness run would silently stop reproducing the moment
    /// an ability actually consumed <c>context.Rng</c>. These tests drive
    /// <see cref="DemoRng.Initialize"/>/<see cref="DemoRng.Reset"/> directly (mirroring how
    /// <c>GameController.InitializeDemoAutotest</c> seeds it for real demo runs) to prove each
    /// fallback site draws from that ONE shared seeded stream instead of an independent one.
    /// </summary>
    [TestSuite]
    public class AbilityRngConsolidationTests
    {
        [TestCase]
        public void AbilityEffectContext_DefaultRng_IsDemoRngSharedInstanceWhenInitialized()
        {
            DemoRng.Reset();
            try
            {
                DemoRng.Initialize(42);
                var context = BuildMinimalContext(rng: null);

                AssertThat(ReferenceEquals(context.Rng, DemoRng.Shared)).IsTrue();
            }
            finally
            {
                DemoRng.Reset();
            }
        }

        [TestCase]
        public void AbilityEffectContext_DefaultRng_FallsBackToGameRngSharedWhenDemoRngUninitialized()
        {
            DemoRng.Reset();
            var context = BuildMinimalContext(rng: null);

            AssertThat(ReferenceEquals(context.Rng, GameRng.Shared)).IsTrue();
        }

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

        private static AbilityEffectContext BuildMinimalContext(Random rng)
        {
            return new AbilityEffectContext(
                rng: rng,
                getPlayerLeaderPosition: null,
                getPlayerDirection: null,
                getPlayerHerdSize: null,
                getBotSnapshots: null,
                copyBotSegmentPositions: null,
                getCurrentBattleScore: null,
                addEffectNode: null,
                spawnPopup: null,
                applyPlayerFoodTick: null,
                damageBotHerd: null,
                nudgeBotHerd: null,
                grantTimedShield: null,
                refreshShieldVisual: null,
                createVisualEffectNodes: false);
        }
    }
}
