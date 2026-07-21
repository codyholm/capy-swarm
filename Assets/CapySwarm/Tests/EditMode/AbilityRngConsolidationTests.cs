namespace CapySwarm.Tests
{
    using System;
    using CapySwarm.Testing;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// Runtime integration half of the shared-RNG contract. AbilityEffectContext uses Unity value
    /// types and stays in Runtime, while the Choice/Reroll cases live in the engine-free companion
    /// fixture. These cases prove its default still resolves through the one DemoRng-aware
    /// <see cref="GameRng.Shared"/> source.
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
