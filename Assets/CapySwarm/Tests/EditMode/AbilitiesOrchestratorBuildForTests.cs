namespace CapySwarm.Tests
{
    using System.Reflection;
    using UnityEngine;
    using CapySwarm.Testing;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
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

        // ==================== review fix cycle #1: shared AbilityEffectPool reordering bug ====================

        [TestCase]
        public void BuildFor_SecondRound_AfterASelfReleasedEffectInstance_DoesNotThrow()
        {
            // Same root-cause bug the DefeatBurst pool review found, shared by this class's own
            // _effectPool (identical AbilityEffectPool type, identical destroy-container-then-reset
            // pattern): the OLD BuildFor called ReleaseAll() AFTER DestroyImmediate-ing _effectsContainer,
            // which left any already-self-released instance's now-destroyed reference sitting in the
            // pool's _inactive stack forever -- the next round's first Acquire from that stack would
            // then throw MissingReferenceException. Nothing rents from _effectPool through any PUBLIC
            // so this reaches the private pool via reflection (the project's established
            // private-member test convention) to prove BuildFor's own reordering fix holds too.
            var ctx = new GameContext { State = new RoundState() };
            var orchestrator = new AbilitiesOrchestrator();
            var template = new GameObject("EffectTemplate");
            template.SetActive(false);
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                var pool = GetEffectPool(orchestrator);

                var instance = pool.Acquire(template, Vector3.zero, Quaternion.identity);
                pool.Release(instance); // self-released into _inactive, still parented under round 1's container.

                NUnit.Framework.Assert.DoesNotThrow(
                    () => orchestrator.BuildFor(ctx, new CollisionsOrchestrator()),
                    "BuildFor's second-round teardown must not choke on a pool holding a self-released instance from round 1.");

                var poolAfterRebuild = GetEffectPool(orchestrator);
                GameObject second = null;
                NUnit.Framework.Assert.DoesNotThrow(
                    () => second = poolAfterRebuild.Acquire(template, Vector3.zero, Quaternion.identity),
                    "the first Acquire of round 2 must return a live instance, not a destroyed one from round 1.");
                NUnit.Framework.Assert.IsNotNull(second);
                NUnit.Framework.Assert.IsTrue(second.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(template);
                CleanUpEffectsContainer();
            }
        }

        // AbilityEvolutionBehaviorsTests exercises AbilitySystem's PURE side (the grant call fires at
        // the right stage/gate); these three prove the ORCHESTRATOR half -- the actual HerdView
        // multiplier -- since that's exactly where the round-restart leak lived (BuildFor reset its
        // own _hasActivePlayerSpeedBuff/_playerSpeedBuffExpiresAt flags but never the herd's own
        // multiplier, which survives as a reused scene object across restarts).

        [TestCase]
        public void GrantTimedPlayerSpeedBuff_AppliesTheMultiplierToThePlayerHerd()
        {
            var playerHerd = BuildPlayerHerd();
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless }, PlayerHerd = playerHerd };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(1.4f, 2f);

                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(140f); // 100 base * 1.4 multiplier
            }
            finally
            {
                Object.DestroyImmediate(playerHerd.gameObject);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void GrantTimedPlayerSpeedBuff_ExpiresBackToOneAfterItsDuration()
        {
            var playerHerd = BuildPlayerHerd();
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless }, PlayerHerd = playerHerd };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(1.4f, 2f);
                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(140f); // precondition: buff is live

                ctx.State.ElapsedTime = 2.1f; // simulate the 2s duration having elapsed
                orchestrator.Tick(ctx, 0.1f); // TickPlayerSpeedBuffExpiry runs inside Tick, after ctx.Abilities?.Tick

                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(100f);
            }
            finally
            {
                Object.DestroyImmediate(playerHerd.gameObject);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void BuildFor_SecondRound_ClearsAPlayerSpeedBuffThatLeakedFromRoundOne()
        {
            // Regression for the bot-review blocker: dying mid-buff skips TickPlayerSpeedBuffExpiry
            // entirely (GameController's top-of-frame IsGameOver guard stops all ticking, so the
            // expiry check above never runs), so BuildFor's own reset -- not natural expiry -- is the
            // ONLY thing that can clear a leaked buff before round 2 starts. ctx.PlayerHerd is a
            // REUSED scene object across restarts (StartRound assigns the same serialized field every
            // round), so this simulates that reuse by calling BuildFor a second time against the SAME
            // playerHerd instance without ever letting the buff expire naturally.
            var playerHerd = BuildPlayerHerd();
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless }, PlayerHerd = playerHerd };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(1.4f, 2f);
                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(140f); // precondition: buff is live, nowhere near expiry

                orchestrator.BuildFor(ctx, new CollisionsOrchestrator()); // round 2's bootstrap, same reused PlayerHerd

                AssertFloat(playerHerd.EffectiveMoveSpeedPx).IsEqual(100f); // must not carry the leaked multiplier into round 2
            }
            finally
            {
                Object.DestroyImmediate(playerHerd.gameObject);
                CleanUpEffectsContainer();
            }
        }

        private static HerdView BuildPlayerHerd()
        {
            var go = new GameObject("PlayerHerd");
            var view = go.AddComponent<HerdView>();
            view.SetMoveSpeedPx(100f); // forces EnsureInitialized + gives EffectiveMoveSpeedPx a known base to assert the multiplier against
            return view;
        }

        private static AbilityEffectPool GetEffectPool(AbilitiesOrchestrator orchestrator)
        {
            var field = typeof(AbilitiesOrchestrator).GetField("_effectPool", BindingFlags.NonPublic | BindingFlags.Instance);
            AssertThat(field).IsNotNull();
            return (AbilityEffectPool)field.GetValue(orchestrator);
        }

        private static void CleanUpEffectsContainer()
        {
            var leftover = GameObject.Find("AbilityEffects");
            if (leftover != null)
                Object.DestroyImmediate(leftover);
        }
    }
}
