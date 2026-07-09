namespace CapySwarm.Tests
{
    using UnityEngine;
    using CapySwarm.Testing;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// EditMode coverage for <see cref="AbilitiesOrchestrator.BuildFor"/> that doesn't need a loaded
    /// RNG wiring end-to-end (the ~19 per-callback behavioral tests that DO need live scene objects
    /// live in PlayMode — see AbilitiesOrchestratorWiringTests).
    /// </summary>
    [TestSuite]
    public class AbilitiesOrchestratorBuildForTests
    {
        [TestCase]
        public void BuildFor_WiresContextRng_ToDemoRngSharedWhenInitialized()
        {
            DemoRng.Reset();
            try
            {
                DemoRng.Initialize(7);

                var ctx = new GameContext { State = new RoundState() };
                var orchestrator = new AbilitiesOrchestrator();
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                AssertThat(ctx.Abilities).IsNotNull();
                AssertThat(ReferenceEquals(ctx.Abilities.EffectContext.Rng, DemoRng.Shared)).IsTrue();
            }
            finally
            {
                DemoRng.Reset();
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void BuildFor_DoesNotThrow_WithNoLivePlayerOrBotManager()
        {
            // The silent-no-op trap runs both ways: a callback wired against a null-heavy context must
            // degrade to a safe no-op rather than throwing, since GameController itself constructs a
            // fresh GameContext before PlayerHerd/BotManager/Pickups are assigned.
            var ctx = new GameContext { State = new RoundState() };
            var orchestrator = new AbilitiesOrchestrator();

            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                AssertThat(ctx.Abilities).IsNotNull();
                AssertThat(ctx.Abilities.EffectContext.GetBotSnapshots()).IsNotNull();
                AssertVector2(ctx.Abilities.EffectContext.GetPlayerLeaderPosition()).IsEqual(Vector2.zero);
            }
            finally
            {
                CleanUpEffectsContainer();
            }
        }

        // ==================== adversarial-review SHOULD-FIX 2 (belt-and-suspenders): Tick's own Mode guard ====================

        [TestCase]
        public void Tick_InArcadeMode_NeverTicksAbilities_EvenIfATierWasSomehowSet()
        {
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Arcade } };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                // Equip the ability the SAME way Endless would (Apply + OnAbilityTierChanged), so it is
                // genuinely active/tickable — then prove the Arcade guard blocks the tick that WOULD
                // otherwise happen (a bare SetAbilityTier grant wouldn't tick regardless, a false positive).
                AbilityChoiceSystem.Apply(ctx.State, AbilityId.SnackToss);
                ctx.Abilities.OnAbilityTierChanged(AbilityId.SnackToss, AbilityChoiceSystem.GetTier(ctx.State, AbilityId.SnackToss));
                ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState);
                float initialCooldown = runtimeState.CooldownRemaining; // snapshot as a float (runtimeState is a live ref)

                orchestrator.Tick(ctx, 5f); // large dt — would drain the cooldown if the Arcade guard let it tick

                AssertFloat(runtimeState.CooldownRemaining).IsEqual(initialCooldown); // guard blocked the tick
            }
            finally
            {
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void Tick_InEndlessMode_StillTicksAbilities()
        {
            // Positive control for the SF2 Tick guard: in Endless a properly-equipped ability's cooldown
            // MUST still tick down (the guard doesn't regress the normal path). Uses AbilityChoiceSystem.
            // Apply + OnAbilityTierChanged — the same equip path the existing AbilitySystemTests use — so
            // the ability is actually active/tickable (a bare SetAbilityTier grant is not).
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless } };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                AbilityChoiceSystem.Apply(ctx.State, AbilityId.SnackToss);
                ctx.Abilities.OnAbilityTierChanged(AbilityId.SnackToss, AbilityChoiceSystem.GetTier(ctx.State, AbilityId.SnackToss));
                ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState);
                float initialCooldown = runtimeState.CooldownRemaining; // snapshot as a float (runtimeState is a live ref)

                orchestrator.Tick(ctx, 1.25f);

                AssertFloat(runtimeState.CooldownRemaining).IsEqual(initialCooldown - 1.25f);
            }
            finally
            {
                CleanUpEffectsContainer();
            }
        }

        private static void CleanUpEffectsContainer()
        {
            var leftover = GameObject.Find("AbilityEffects");
            if (leftover != null)
                Object.DestroyImmediate(leftover);
        }
    }
}
