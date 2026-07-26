namespace CapySwarm.Tests
{
    using UnityEngine;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using CapySwarm.Testing;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// Unit tests for battle ability runtime state.
    /// </summary>
    [TestSuite]
    public class AbilitySystemTests
    {
        [TestCase]
        public void Constructor_ThrowsForMissingEffectContext()
        {
            var exception = NUnit.Framework.Assert.Throws<ArgumentNullException>(
                () => new AbilitySystem(null));

            AssertThat(exception.ParamName).IsEqual("context");
        }

        [TestCase]
        public void ResetFromState_CreatesRuntimeStateForEquippedAbility()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var system = new AbilitySystem(CreateContext());
            system.ResetFromState(state);

            AssertThat(system.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState)).IsTrue();
            AssertInt(runtimeState.Tier).IsEqual(2);
            AssertFloat(runtimeState.CooldownRemaining).IsEqual(4.0f);
            AssertInt(runtimeState.ChargeCount).IsEqual(0);
            AssertInt(runtimeState.ActiveEffectCount).IsEqual(0);
        }

        [TestCase]
        public void Tick_CountsDownEquippedAbilityCooldownOnlyWhenCalled()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var system = new AbilitySystem(CreateContext());
            system.ResetFromState(state);
            AssertThat(system.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState)).IsTrue();

            float initialCooldown = runtimeState.CooldownRemaining;

            AssertFloat(runtimeState.CooldownRemaining).IsEqual(initialCooldown);

            system.Tick(1.25f);

            AssertFloat(runtimeState.CooldownRemaining).IsEqual(initialCooldown - 1.25f);
        }

        [TestCase]
        public void Tick_DoesNotCreateRuntimeStateForUnequippedAbility()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);

            var system = new AbilitySystem(CreateContext());
            system.ResetFromState(state);

            system.Tick(10f);

            AssertThat(system.TryGetRuntimeState(AbilityId.SnackToss, out _)).IsFalse();
        }

        [TestCase]
        public void OnAbilityTierChanged_AddsRuntimeStateForNewlyEquippedAbility()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            var system = new AbilitySystem(CreateContext());
            system.ResetFromState(state);

            AbilityChoiceSystem.Apply(state, AbilityId.HerdRoar);
            system.OnAbilityTierChanged(AbilityId.HerdRoar, AbilityChoiceSystem.GetTier(state, AbilityId.HerdRoar));

            AssertThat(system.TryGetRuntimeState(AbilityId.HerdRoar, out var runtimeState)).IsTrue();
            AssertInt(runtimeState.Tier).IsEqual(1);
            AssertFloat(runtimeState.CooldownRemaining).IsEqual(14f);
        }

        [TestCase]
        public void Tick_DoesNotInvokeGameplayCallbacksForEquippedInactiveAbilities()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var counters = new AbilityCallbackCounters();
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(20f);

            AssertInt(counters.EffectsAdded).IsEqual(0);
            AssertInt(counters.PopupsSpawned).IsEqual(0);
            AssertInt(counters.PlayerFoodTicksApplied).IsEqual(0);
            AssertInt(counters.BotDamageApplied).IsEqual(0);
            AssertInt(counters.TimedShieldsGranted).IsEqual(0);
            AssertInt(counters.ShieldVisualRefreshes).IsEqual(0);
        }

        [TestCase]
        public void BubbleGuard_EquipsWithChargesAndConsumesUntilEmpty()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.BubbleGuard);
            AbilityChoiceSystem.Apply(state, AbilityId.BubbleGuard);

            var counters = new AbilityCallbackCounters();
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            AssertThat(system.TryGetRuntimeState(AbilityId.BubbleGuard, out var runtimeState)).IsTrue();
            AssertInt(runtimeState.ChargeCount).IsEqual(2);
            AssertThat(system.HasBubbleGuardCharges).IsTrue();

            AssertThat(system.TryConsumeBubbleGuardCharge()).IsTrue();
            AssertInt(runtimeState.ChargeCount).IsEqual(1);
            AssertThat(system.HasBubbleGuardCharges).IsTrue();

            AssertThat(system.TryConsumeBubbleGuardCharge()).IsTrue();
            AssertInt(runtimeState.ChargeCount).IsEqual(0);
            AssertThat(system.HasBubbleGuardCharges).IsFalse();
            AssertFloat(runtimeState.RechargeRemaining).IsEqual(25f);

            AssertThat(system.TryConsumeBubbleGuardCharge()).IsFalse();
            AssertInt(counters.ShieldVisualRefreshes).IsEqual(2);
            // The invulnerability grant is gated the same as the break pop itself (Tier >= 5) --
            // stage 0/1 charge depletion (tier 2 here) must never reach it.
            AssertInt(counters.TimedShieldsGranted).IsEqual(0);
        }

        [TestCase]
        public void BubbleGuard_RechargesOnlyAfterAllChargesAreConsumed()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.BubbleGuard);
            AbilityChoiceSystem.Apply(state, AbilityId.BubbleGuard);

            var counters = new AbilityCallbackCounters();
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            AssertThat(system.TryGetRuntimeState(AbilityId.BubbleGuard, out var runtimeState)).IsTrue();

            AssertThat(system.TryConsumeBubbleGuardCharge()).IsTrue();
            system.Tick(30f);
            AssertInt(runtimeState.ChargeCount).IsEqual(1);
            AssertFloat(runtimeState.RechargeRemaining).IsEqual(0f);

            AssertThat(system.TryConsumeBubbleGuardCharge()).IsTrue();
            system.Tick(24.5f);
            AssertInt(runtimeState.ChargeCount).IsEqual(0);
            AssertThat(system.HasBubbleGuardCharges).IsFalse();

            system.Tick(0.5f);
            AssertInt(runtimeState.ChargeCount).IsEqual(2);
            AssertThat(system.HasBubbleGuardCharges).IsTrue();
            AssertInt(counters.ShieldVisualRefreshes).IsEqual(3);
        }

        [TestCase]
        public void ResetCooldowns_ReadiesOwnedAbilitiesWithoutChangingTiersOrActiveEffects()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var system = new AbilitySystem(CreateContext());
            system.ResetFromState(state);

            AssertThat(system.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState)).IsTrue();
            runtimeState.CooldownRemaining = 2.5f;
            runtimeState.ActiveEffectCount = 2;

            system.ResetCooldowns();

            AssertInt(runtimeState.Tier).IsEqual(2);
            AssertFloat(runtimeState.CooldownRemaining).IsEqual(0f);
            AssertInt(runtimeState.ActiveEffectCount).IsEqual(2);
            AssertInt(AbilityChoiceSystem.GetTier(state, AbilityId.SnackToss)).IsEqual(2);
        }

        [TestCase]
        public void ResetCooldowns_CompletesBubbleGuardRecharge()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.BubbleGuard);
            AbilityChoiceSystem.Apply(state, AbilityId.BubbleGuard);

            var system = new AbilitySystem(CreateContext());
            system.ResetFromState(state);

            AssertThat(system.TryGetRuntimeState(AbilityId.BubbleGuard, out var runtimeState)).IsTrue();
            AssertThat(system.TryConsumeBubbleGuardCharge()).IsTrue();
            AssertThat(system.TryConsumeBubbleGuardCharge()).IsTrue();
            AssertInt(runtimeState.ChargeCount).IsEqual(0);
            AssertFloat(runtimeState.RechargeRemaining).IsEqual(25f);

            system.ResetCooldowns();

            AssertInt(runtimeState.Tier).IsEqual(2);
            AssertInt(runtimeState.ChargeCount).IsEqual(2);
            AssertFloat(runtimeState.RechargeRemaining).IsEqual(0f);
        }

        [TestCase]
        public void GetDebugSnapshot_ReturnsOwnedAbilityRuntimeState()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(state, AbilityId.BubbleGuard);

            var system = new AbilitySystem(CreateContext());
            system.ResetFromState(state);

            AssertThat(system.TryGetRuntimeState(AbilityId.SnackToss, out var snack)).IsTrue();
            snack.CooldownRemaining = 1.25f;
            snack.ActiveEffectCount = 1;

            var snapshots = system.GetDebugSnapshot();
            var snackSnapshot = snapshots.First(s => s.Id == AbilityId.SnackToss);
            var bubbleSnapshot = snapshots.First(s => s.Id == AbilityId.BubbleGuard);

            AssertInt(snapshots.Count).IsEqual(2);
            AssertInt(snackSnapshot.Tier).IsEqual(1);
            AssertFloat(snackSnapshot.CooldownRemaining).IsEqual(1.25f);
            AssertInt(snackSnapshot.ActiveEffectCount).IsEqual(1);
            AssertInt(bubbleSnapshot.ChargeCount).IsEqual(1);
            AssertFloat(bubbleSnapshot.RechargeRemaining).IsEqual(0f);
        }

        [TestCase]
        public void BubbleGuard_TierFiveBreakPopKnocksWithoutDamaging()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.BubbleGuard);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    new FakeBot(0, new Vector2(20f, 0f), 4, new[] { new Vector2(20f, 0f) }),
                    new FakeBot(1, new Vector2(160f, 0f), 4, new[] { new Vector2(160f, 0f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            AssertThat(system.TryGetRuntimeState(AbilityId.BubbleGuard, out var runtimeState)).IsTrue();
            while (runtimeState.ChargeCount > 0)
                AssertThat(system.TryConsumeBubbleGuardCharge()).IsTrue();

            AssertInt(counters.EffectsAdded).IsEqual(1);
            AssertInt(counters.BotNudgesApplied).IsEqual(1);
            AssertInt(counters.BotDamageApplied).IsEqual(0);
            AssertFloat(counters.Bots[0].LastNudgeTarget.x).IsEqual(92f);
        }

        [TestCase]
        public void HerdRoar_TierThreeKnocksVisibleBotsWithoutDamage()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 3; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.HerdRoar);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    new FakeBot(0, new Vector2(200f, 0f), 5, new[] { new Vector2(120f, 0f) }),
                    new FakeBot(1, new Vector2(220f, 0f), 5, new[] { new Vector2(170f, 0f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(11f);

            AssertInt(counters.EffectsAdded).IsEqual(1);
            AssertInt(counters.BotNudgesApplied).IsEqual(1);
            AssertInt(counters.BotDamageApplied).IsEqual(0);
            AssertFloat(counters.Bots[0].LastNudgeTarget.x).IsEqual(290f);
        }

        [TestCase]
        public void HerdRoar_TierFourDamagesEachHitBotOnce()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 4; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.HerdRoar);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    new FakeBot(0, new Vector2(70f, 0f), 5, new[] { new Vector2(70f, 0f), new Vector2(80f, 0f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(11f);

            AssertInt(counters.EffectsAdded).IsEqual(1);
            AssertInt(counters.BotNudgesApplied).IsEqual(1);
            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.LastBotDamage).IsEqual(1);
            AssertThat(counters.LastDamageSource).IsEqual(AbilityId.HerdRoar);
        }

        [TestCase]
        public void HerdRoar_UsesCopiedSegmentPositionsForRadius()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.HerdRoar);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    new FakeBot(0, new Vector2(240f, 0f), 5, new[] { new Vector2(100f, 0f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(14f);

            AssertInt(counters.BotSegmentCopies).IsEqual(1);
            AssertInt(counters.BotNudgesApplied).IsEqual(1);
            AssertThat(system.TryConsumeBubbleGuardCharge()).IsFalse();
        }

        [TestCase]
        public void SnackToss_TargetsNearestVisibleBotAndDamagesOnCollision()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    new FakeBot(0, new Vector2(220f, 0f), 5, new[] { new Vector2(220f, 0f) }),
                    new FakeBot(1, new Vector2(90f, 0f), 5, new[] { new Vector2(90f, 0f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(4.5f);
            AssertThat(system.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState)).IsTrue();
            AssertInt(runtimeState.ActiveEffectCount).IsEqual(1);

            system.Tick(0.25f);

            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.LastDamagedBotIndex).IsEqual(1);
            AssertInt(counters.LastBotDamage).IsEqual(1);
            AssertThat(counters.LastDamageSource).IsEqual(AbilityId.SnackToss);
            AssertInt(runtimeState.ActiveEffectCount).IsEqual(0);
        }

        [TestCase]
        public void SnackToss_TierFiveProjectileCapSkipsExtraProjectiles()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    new FakeBot(0, new Vector2(500f, 0f), 5, new[] { new Vector2(500f, 0f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            AssertThat(system.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState)).IsTrue();
            runtimeState.ActiveEffectCount = 2;

            system.Tick(4f);

            AssertInt(counters.EffectsAdded).IsEqual(1);
            AssertInt(runtimeState.ActiveEffectCount).IsEqual(3);
        }

        [TestCase]
        public void SnackToss_MissedProjectileExpiresAfterLifetime()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    new FakeBot(0, new Vector2(1500f, 0f), 5, new[] { new Vector2(1500f, 0f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(4.5f);
            AssertThat(system.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState)).IsTrue();
            AssertInt(runtimeState.ActiveEffectCount).IsEqual(1);

            // The target sits at 1500px, further than a snack can be thrown, so the throw is spent
            // when it has flown its full authored reach. Derived from the catalog rather than a fixed
            // duration so that retuning the reach retunes this expiry along with it.
            var snackTier = AbilityCatalog.Definitions[AbilityId.SnackToss].Tiers[0];
            float flightSeconds = snackTier.ProjectileRangePx / snackTier.ProjectileSpeed;
            system.Tick(flightSeconds + 0.05f);

            AssertInt(counters.BotDamageApplied).IsEqual(0);
            AssertInt(runtimeState.ActiveEffectCount).IsEqual(0);
        }

        [TestCase]
        public void ThunderLash_UsesCurrentPlayerDirection()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.ThunderLash);

            var counters = new AbilityCallbackCounters
            {
                PlayerDirection = Vector2.right,
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    new FakeBot(0, new Vector2(120f, 0f), 5, new[] { new Vector2(120f, 0f) }),
                    new FakeBot(1, new Vector2(0f, 120f), 5, new[] { new Vector2(0f, 120f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(6f);

            AssertInt(counters.EffectsAdded).IsEqual(1);
            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.LastDamagedBotIndex).IsEqual(0);
            AssertThat(counters.LastDamageSource).IsEqual(AbilityId.ThunderLash);
        }

        [TestCase]
        public void ThunderLash_StationaryUsesLastNonZeroDirection()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.ThunderLash);

            var counters = new AbilityCallbackCounters
            {
                PlayerDirection = Vector2.right,
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    new FakeBot(0, new Vector2(120f, 0f), 5, new[] { new Vector2(120f, 0f) }),
                    new FakeBot(1, new Vector2(0f, 120f), 5, new[] { new Vector2(0f, 120f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(1f);
            counters.PlayerDirection = Vector2.zero;
            system.Tick(5f);

            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.LastDamagedBotIndex).IsEqual(0);
        }

        [TestCase]
        public void ThunderLash_TierFourDealsCatalogDamage()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 4; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.ThunderLash);

            var counters = new AbilityCallbackCounters
            {
                PlayerDirection = Vector2.right,
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    new FakeBot(0, new Vector2(120f, 0f), 5, new[] { new Vector2(120f, 0f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(5.2f);

            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.LastBotDamage).IsEqual(2);
        }

        [TestCase]
        public void ThunderLash_TierFiveSecondLashForksFromTheFirstAndIgnoresLaterDirectionChanges()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.ThunderLash);

            // The tier-5 second lash forks by ThunderLashTwinTempestForkDegrees (20 degrees) off the
            // first cast's direction instead of repeating it dead-on. Bot 0 sits on
            // the FIRST lash's line (player direction "right"); bot 1 sits exactly on the SECOND
            // lash's forked line -- each lash can only ever reach its own bot, proving the fork
            // geometrically rather than by coupling to the private constant's exact value.
            const float forkDegrees = 20f;
            float forkRadians = forkDegrees * Mathf.Deg2Rad;
            var forkedDirection = new Vector2(Mathf.Cos(forkRadians), Mathf.Sin(forkRadians));
            var secondLashBotPosition = forkedDirection * 120f;

            var counters = new AbilityCallbackCounters
            {
                PlayerDirection = Vector2.right,
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    new FakeBot(0, new Vector2(120f, 0f), 5, new[] { new Vector2(120f, 0f) }),
                    new FakeBot(1, secondLashBotPosition, 5, new[] { secondLashBotPosition }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(5.2f);
            counters.PlayerDirection = Vector2.down; // must NOT affect the already-pending forked second lash
            system.Tick(0.17f);
            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.LastDamagedBotIndex).IsEqual(0);

            system.Tick(0.01f);

            AssertInt(counters.BotDamageApplied).IsEqual(2);
            AssertInt(counters.EffectsAdded).IsEqual(2);
            AssertInt(counters.LastDamagedBotIndex).IsEqual(1);
        }

        [TestCase]
        public void MudPuddle_SkipsSpawnWhenActiveCapIsFull()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.MudPuddle);

            var counters = new AbilityCallbackCounters { PlayerDirection = Vector2.right };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            AssertThat(system.TryGetRuntimeState(AbilityId.MudPuddle, out var runtimeState)).IsTrue();
            runtimeState.ActiveEffectCount = 3;

            system.Tick(10f);

            AssertInt(counters.EffectsAdded).IsEqual(0);
            AssertInt(runtimeState.ActiveEffectCount).IsEqual(3);
            AssertFloat(runtimeState.CooldownRemaining).IsEqual(10f);
        }

        [TestCase]
        public void MudPuddle_DamagesBotsOnTickAndExpires()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.MudPuddle);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = new Vector2(500f, 500f),
                PlayerDirection = Vector2.right,
                Bots =
                {
                    new FakeBot(0, new Vector2(422f, 518f), 5, new[] { new Vector2(422f, 518f) }),
                    new FakeBot(1, new Vector2(220f, 0f), 5, new[] { new Vector2(220f, 0f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(10f);
            AssertThat(system.TryGetRuntimeState(AbilityId.MudPuddle, out var runtimeState)).IsTrue();
            AssertInt(runtimeState.ActiveEffectCount).IsEqual(1);
            AssertInt(counters.BotDamageApplied).IsEqual(0);

            system.Tick(1.25f);

            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.LastDamagedBotIndex).IsEqual(0);
            AssertThat(counters.LastDamageSource).IsEqual(AbilityId.MudPuddle);

            system.Tick(2.75f);

            AssertInt(runtimeState.ActiveEffectCount).IsEqual(0);
        }

        [TestCase]
        public void MudPuddle_TierFourAppliesAndRestoresSlow()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 4; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.MudPuddle);

            var bot = new FakeBot(0, new Vector2(422f, 518f), 5, new[] { new Vector2(422f, 518f) });
            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = new Vector2(500f, 500f),
                PlayerDirection = Vector2.right,
                Bots = { bot }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(10f);
            system.Tick(0.1f);

            AssertFloat(bot.SpeedMultiplier).IsEqual(0.75f);

            bot.SegmentPositions = new[] { new Vector2(400f, 400f) };
            system.Tick(0.1f);

            AssertFloat(bot.SpeedMultiplier).IsEqual(1f);
        }

        [TestCase]
        public void MudPuddle_ResetClearsSlowFromHiddenBots()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 4; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.MudPuddle);

            var bot = new FakeBot(0, new Vector2(422f, 518f), 5, new[] { new Vector2(422f, 518f) });
            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = new Vector2(500f, 500f),
                PlayerDirection = Vector2.right,
                Bots = { bot }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(10f);
            system.Tick(0.1f);
            AssertFloat(bot.SpeedMultiplier).IsEqual(0.75f);

            bot.Visible = false;
            var emptyState = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(emptyState);

            system.ResetFromState(emptyState);

            AssertFloat(bot.SpeedMultiplier).IsEqual(1f);
        }

        [TestCase]
        public void ContextSnapshots_FilterInvisibleBotsInTests()
        {
            var counters = new AbilityCallbackCounters
            {
                Bots =
                {
                    new FakeBot(0, Vector2.zero, 3, new[] { Vector2.zero }) { Visible = false },
                    new FakeBot(1, Vector2.right, 4, new[] { Vector2.right }),
                }
            };

            var snapshots = CreateContext(counters).GetBotSnapshots();

            AssertInt(snapshots.Count).IsEqual(1);
            AssertInt(snapshots[0].Handle.Index).IsEqual(1);
        }

        [TestCase]
        public void PicnicPatch_UsesOneActivePatchAndRelocatesWithClamp()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.PicnicPatch);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = new Vector2(25f, 25f),
                PlayerDirection = -Vector2.right,
                ClampMax = new Vector2(300f, 260f)
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(0.1f);
            AssertThat(system.TryGetRuntimeState(AbilityId.PicnicPatch, out var runtimeState)).IsTrue();
            AssertInt(runtimeState.ActiveEffectCount).IsEqual(1);
            AssertInt(counters.EffectsAdded).IsEqual(1);
            AssertInt(counters.ClampCalls).IsEqual(1);
            AssertFloat(counters.LastClampedPosition.x).IsEqual(80f);

            counters.PlayerLeaderPosition = new Vector2(250f, 220f);
            counters.PlayerDirection = Vector2.right;
            system.Tick(30f);

            AssertInt(runtimeState.ActiveEffectCount).IsEqual(1);
            AssertInt(counters.EffectsAdded).IsEqual(2);
            AssertInt(counters.ClampCalls).IsEqual(2);
        }

        [TestCase]
        public void PicnicPatch_AppliesPlayerFeedCooldownAndTierFourBonus()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 4; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.PicnicPatch);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = new Vector2(500f, 500f),
                PlayerDirection = Vector2.right
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(0.1f);
            counters.PlayerLeaderPosition = new Vector2(618f, 542f);
            system.Tick(0.1f);
            AssertInt(counters.PlayerFoodTicksApplied).IsEqual(1);
            AssertThat(counters.LastPlayerFoodSource).IsEqual("picnic_patch_feed");

            system.Tick(4.9f);
            AssertInt(counters.PlayerFoodTicksApplied).IsEqual(1);

            system.Tick(0.1f);
            AssertInt(counters.PlayerFoodTicksApplied).IsEqual(3);
        }

        [TestCase]
        public void PicnicPatch_DamagesEnemiesOnTick()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.PicnicPatch);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                PlayerDirection = Vector2.right,
                Bots =
                {
                    new FakeBot(0, new Vector2(118f, 42f), 5, new[] { new Vector2(118f, 42f) }),
                    new FakeBot(1, new Vector2(360f, 0f), 5, new[] { new Vector2(360f, 0f) }),
                }
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(0.1f);
            system.Tick(3f);

            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.LastDamagedBotIndex).IsEqual(0);
            AssertThat(counters.LastDamageSource).IsEqual(AbilityId.PicnicPatch);
        }

        [TestCase]
        public void PicnicPatch_ExplicitlyDisabledVisualNodes_DoesNotAcquireOrAddGameObject()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.PicnicPatch);

            int acquireCalls = 0;
            var counters = new AbilityCallbackCounters();
            var system = new AbilitySystem(CreateContext(
                counters,
                acquireEffectVisual: (_, _, _) =>
                {
                    acquireCalls++;
                    return null;
                }));
            system.ResetFromState(state);

            system.Tick(0.1f);

            AssertInt(acquireCalls).IsEqual(0);
            AssertInt(counters.EffectsAdded).IsEqual(1);
            AssertThat(counters.LastEffectNode == null).IsTrue();
        }

        private static AbilityEffectContext CreateContext(
            AbilityCallbackCounters counters = null,
            Func<GameObject, Vector2, float, GameObject> acquireEffectVisual = null)
        {
            counters ??= new AbilityCallbackCounters();

            return new AbilityEffectContext(
                rng: new System.Random(123),
                getPlayerLeaderPosition: () => counters.PlayerLeaderPosition,
                getPlayerDirection: () => counters.PlayerDirection,
                getPlayerHerdSize: () => 0,
                getBotSnapshots: () =>
                {
                    var snapshots = new List<AbilityBotSnapshot>(counters.Bots.Count);
                    foreach (var bot in counters.Bots)
                    {
                        if (bot.Visible)
                            snapshots.Add(new AbilityBotSnapshot(bot.Handle, bot.LeaderPosition, bot.HerdSize));
                    }
                    return snapshots;
                },
                copyBotSegmentPositions: (handle, results) =>
                {
                    counters.BotSegmentCopies++;
                    results?.Clear();
                    var bot = counters.FindBot(handle);
                    if (bot == null || results == null)
                        return;
                    foreach (var position in bot.SegmentPositions)
                        results.Add(position);
                },
                getCurrentBattleScore: () => 0,
                addEffectNode: effectNode =>
                {
                    counters.EffectsAdded++;
                    counters.LastEffectNode = effectNode;
                    // Headless visual creation passes null, so there is nothing to destroy.
                },
                spawnPopup: (_, _, _) => counters.PopupsSpawned++,
                applyPlayerFoodTick: (_, source) =>
                {
                    counters.PlayerFoodTicksApplied++;
                    counters.LastPlayerFoodSource = source;
                },
                damageBotHerd: (handle, damage, source, _) =>
                {
                    counters.BotDamageApplied++;
                    counters.LastBotDamage = damage;
                    counters.LastDamageSource = source;
                    counters.LastDamagedBotIndex = handle.Index;
                    return false;
                },
                nudgeBotHerd: (handle, targetPosition) =>
                {
                    counters.BotNudgesApplied++;
                    var bot = counters.FindBot(handle);
                    if (bot != null)
                        bot.LastNudgeTarget = targetPosition;
                },
                grantTimedShield: _ => counters.TimedShieldsGranted++,
                refreshShieldVisual: () => counters.ShieldVisualRefreshes++,
                createVisualEffectNodes: false,
                setBotSpeedMultiplier: (handle, multiplier) =>
                {
                    var bot = counters.FindBot(handle);
                    if (bot != null)
                        bot.SpeedMultiplier = multiplier;
                },
                setAllBotSpeedMultipliers: multiplier =>
                {
                    foreach (var bot in counters.Bots)
                        bot.SpeedMultiplier = multiplier;
                },
                clampArenaPosition: (position, margin) =>
                {
                    counters.ClampCalls++;
                    var clamped = new Vector2(
                        Mathf.Clamp(position.x, margin, counters.ClampMax.x - margin),
                        Mathf.Clamp(position.y, margin, counters.ClampMax.y - margin));
                    counters.LastClampedPosition = clamped;
                    return clamped;
                },
                acquireEffectVisual: acquireEffectVisual);
        }

        private sealed class AbilityCallbackCounters
        {
            public Vector2 PlayerLeaderPosition { get; set; } = Vector2.zero;
            public Vector2 PlayerDirection { get; set; } = Vector2.zero;
            public List<FakeBot> Bots { get; } = new();
            public int EffectsAdded { get; set; }
            public GameObject LastEffectNode { get; set; }
            public int PopupsSpawned { get; set; }
            public int PlayerFoodTicksApplied { get; set; }
            public int BotDamageApplied { get; set; }
            public int LastBotDamage { get; set; }
            public int LastDamagedBotIndex { get; set; } = -1;
            public AbilityId LastDamageSource { get; set; }
            public int BotNudgesApplied { get; set; }
            public int BotSegmentCopies { get; set; }
            public int TimedShieldsGranted { get; set; }
            public int ShieldVisualRefreshes { get; set; }
            public int ClampCalls { get; set; }
            public Vector2 ClampMax { get; set; } = new Vector2(2000f, 2000f);
            public Vector2 LastClampedPosition { get; set; }
            public string LastPlayerFoodSource { get; set; }

            public FakeBot FindBot(AbilityBotHandle handle)
            {
                foreach (var bot in Bots)
                {
                    if (bot.Handle.Index == handle.Index)
                        return bot;
                }

                return null;
            }
        }

        private sealed class FakeBot
        {
            public FakeBot(int index, Vector2 leaderPosition, int herdSize, IReadOnlyList<Vector2> segmentPositions)
            {
                Handle = new AbilityBotHandle(index);
                LeaderPosition = leaderPosition;
                HerdSize = herdSize;
                SegmentPositions = segmentPositions;
            }

            public AbilityBotHandle Handle { get; }
            public Vector2 LeaderPosition { get; }
            public int HerdSize { get; }
            public IReadOnlyList<Vector2> SegmentPositions { get; set; }
            public Vector2 LastNudgeTarget { get; set; }
            public float SpeedMultiplier { get; set; } = 1f;
            public bool Visible { get; set; } = true;
        }
    }
}
