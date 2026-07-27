namespace CapySwarm.Tests
{
    using UnityEngine;
    using System.Collections.Generic;
    using CapySwarm.Testing;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    /// <summary>
    /// Evolution behaviors: per-ability structural additions gated on
    /// <see cref="AbilityChoiceSystem.GetStageForTier"/>. SnackToss's Buffet Barrage crumb zones
    /// and MudPuddle's Quagmire defeat-sink-burst here; BubbleGuard's Fortress Pop invuln grant here
    /// too. ThunderLash's Twin Tempest fork is covered in AbilitySystemTests (it directly supersedes a
    /// pre-existing tier-5 test there, since it changes the second lash's direction). PicnicPatch's
    /// Garden Patch pickup spawn / Grand Picnic speed aura, and HerdRoar's Battle Cry bot stagger /
    /// Stampede Roar speed surge -- including the stagger's composition with MudPuddle's per-tick
    /// speed-multiplier reset. Stage 0 (tiers 1-2) is proven unaffected
    /// by each new hook inline.
    /// </summary>
    [TestSuite]
    public class AbilityEvolutionBehaviorsTests
    {
        // ==================== SnackToss: Buffet Barrage crumb zones (stage 2 only) ====================

        [TestCase]
        public void SnackToss_StageZeroTierOne_NeverLeavesACrumbZone()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss); // tier 1

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots = { new FakeBot(0, new Vector2(180f, 0f), 5, new[] { new Vector2(180f, 0f) }) },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(4.5f); // fires the tier-1 projectile (cooldown 4.5s)
            AssertInt(counters.EffectsAdded).IsEqual(1);

            system.Tick(0.5f); // travel time at ProjectileSpeed 360 to reach (180,0) exactly
            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.EffectsAdded).IsEqual(1); // stage 0 -- no crumb zone added on hit

            system.Tick(1.0f); // well past any crumb-zone tick window; nothing lingers to damage again
            AssertInt(counters.BotDamageApplied).IsEqual(1);
        }

        [TestCase]
        public void SnackToss_TierFiveBuffetBarrage_LeavesCrumbZoneThatLaterDamagesAgain()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots = { new FakeBot(0, new Vector2(144f, 0f), 5, new[] { new Vector2(144f, 0f) }) },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            // Cap MaxActiveEffects (3 at tier 5) down to 1 available slot -- same trick as
            // SnackToss_TierFiveProjectileCapSkipsExtraProjectiles -- so exactly one projectile flies,
            // travelling straight at the only bot with no spread.
            AssertThat(system.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState)).IsTrue();
            runtimeState.ActiveEffectCount = 2;

            system.Tick(4f); // fires (cooldown 4.0s at tier 5)
            AssertInt(counters.EffectsAdded).IsEqual(1);

            system.Tick(0.4f); // travel time at ProjectileSpeed 360 to reach (144,0) exactly -- hits
            AssertInt(counters.BotDamageApplied).IsEqual(1);
            // Stage 2: the hit leaves a crumb zone -- a second, distinct AddEffectNode call.
            AssertInt(counters.EffectsAdded).IsEqual(2);

            system.Tick(0.1f); // crumb zone's own first tick (0.5s placeholder cadence) damages again
            AssertInt(counters.BotDamageApplied).IsEqual(2);
            AssertInt(counters.LastDamagedBotIndex).IsEqual(0);
            AssertThat(counters.LastDamageSource).IsEqual(AbilityId.SnackToss);
        }

        // ==================== MudPuddle: Quagmire defeat-sink-burst (stage 2 only) ====================

        [TestCase]
        public void MudPuddle_StageZeroTierOne_DefeatInsidePuddleNeverBurstsASinkVisual()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.MudPuddle); // tier 1

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = new Vector2(500f, 500f),
                PlayerDirection = Vector2.right,
                AlwaysReportDefeated = true, // proves the gate, not just "no defeat happened"
                Bots = { new FakeBot(0, new Vector2(422f, 518f), 5, new[] { new Vector2(422f, 518f) }) },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(10f); // places the puddle (cooldown 10s at every tier)
            int effectsAfterPuddle = counters.EffectsAdded;

            system.Tick(1.25f); // first damage tick -- bot0 is inside the radius and "defeated"

            AssertInt(counters.BotDamageApplied).IsEqual(1);
            // Stage 0: even though this hit IS a defeat (AlwaysReportDefeated), no sink burst fires --
            // the gate is spawnDefeatSinkVisual: stage >= 2, and this ability is tier 1.
            AssertInt(counters.EffectsAdded).IsEqual(effectsAfterPuddle);
        }

        [TestCase]
        public void MudPuddle_TierFiveQuagmire_DefeatInsidePuddleBurstsASinkVisual()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.MudPuddle);

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = new Vector2(500f, 500f),
                PlayerDirection = Vector2.right,
                AlwaysReportDefeated = true,
                Bots = { new FakeBot(0, new Vector2(422f, 518f), 5, new[] { new Vector2(422f, 518f) }) },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(10f); // places the puddle (cooldown 10s at every tier; radius 88 at tier 5)
            int effectsAfterPuddle = counters.EffectsAdded;

            system.Tick(1.25f); // first damage tick -- bot0 is inside the radius and defeated

            AssertInt(counters.BotDamageApplied).IsEqual(1);
            // The sink burst is a SECOND, separate AddEffectNode call beyond the puddle's own visual,
            // fired only because this hit is a real defeat at stage 2.
            AssertInt(counters.EffectsAdded).IsEqual(effectsAfterPuddle + 1);
        }

        // ==================== BubbleGuard: Fortress Pop invuln grant (tier 5 only) ====================

        [TestCase]
        public void BubbleGuard_TierFiveFortressPop_GrantsABriefInvulnShieldOnBreak()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.BubbleGuard);

            var counters = new AbilityCallbackCounters();
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            AssertThat(system.TryGetRuntimeState(AbilityId.BubbleGuard, out var runtimeState)).IsTrue();
            while (runtimeState.ChargeCount > 0)
                AssertThat(system.TryConsumeBubbleGuardCharge()).IsTrue();

            AssertInt(counters.TimedShieldsGranted).IsEqual(1);
        }

        // ==================== PicnicPatch: Garden Patch pickup spawn / Grand Picnic aura ====================
        // Both evolutions land inside TickPicnicPatch; the patch is route-anchored 118px ahead of the
        // player and 42px to the side (GetRouteAnchoredPosition, fallback direction Vector2.right when
        // PlayerDirection is unset) -- every test below walks the player there afterward so the
        // Grand Picnic aura's "player inside the patch" gate is actually exercised.

        [TestCase]
        public void PicnicPatch_StageZeroTierOne_NeverSpawnsAPickupOrGrantsASpeedBuff()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.PicnicPatch); // tier 1

            var counters = new AbilityCallbackCounters { PlayerLeaderPosition = Vector2.zero };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(0.02f); // places the patch
            counters.PlayerLeaderPosition = new Vector2(118f, 42f); // walk the player into the patch's center

            system.Tick(20f); // well past several placeholder Garden Patch cadences (6s) -- stage 0 gate must hold

            AssertInt(counters.PickupsSpawned).IsEqual(0);
            AssertInt(counters.PlayerSpeedBuffGrants).IsEqual(0);
        }

        [TestCase]
        public void PicnicPatch_TierThreeGardenPatch_SpawnsAFoodPickupInsideItsRadiusButGrantsNoSpeedBuff()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 3; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.PicnicPatch); // tier 3 -- Garden Patch (stage 1)

            var counters = new AbilityCallbackCounters { PlayerLeaderPosition = Vector2.zero };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(0.02f); // places the patch
            var patchCenter = new Vector2(118f, 42f);
            counters.PlayerLeaderPosition = patchCenter; // walk the player into the patch's center

            system.Tick(6f); // the placeholder Garden Patch cadence

            AssertInt(counters.PickupsSpawned).IsGreaterEqual(1);
            AssertThat(counters.LastPickupSpawnType).IsEqual(PickupType.Food);

            float radius = AbilityCatalog.Definitions[AbilityId.PicnicPatch].Tiers[2].Radius; // tier 3 (index 2)
            AssertFloat(Vector2.Distance(counters.LastPickupSpawnPosition, patchCenter)).IsLessEqual(radius);

            AssertInt(counters.PlayerSpeedBuffGrants).IsEqual(0); // Garden Patch alone has no aura -- that's Grand Picnic (stage 2)
        }

        [TestCase]
        public void PicnicPatch_TierFiveGrandPicnic_GrantsASpeedBuffWhileInsideAndStillSpawnsPickups()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.PicnicPatch); // tier 5 -- Grand Picnic (stage 2)

            var counters = new AbilityCallbackCounters { PlayerLeaderPosition = Vector2.zero };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(0.02f); // places the patch
            counters.PlayerLeaderPosition = new Vector2(118f, 42f); // walk the player into the patch's center

            system.Tick(0.02f); // player is now inside -- the aura grants immediately, every tick they stay

            AssertInt(counters.PlayerSpeedBuffGrants).IsGreaterEqual(1);
            AssertThat(counters.LastPlayerSpeedBuffSource).IsEqual(AbilityId.PicnicPatch);
            AssertFloat(counters.LastPlayerSpeedBuffMultiplier).IsGreater(1f); // a buff, not a nerf

            system.Tick(6f); // Garden Patch's own pickup cadence persists at stage 2 too
            AssertInt(counters.PickupsSpawned).IsGreaterEqual(1);
        }

        // ==================== HerdRoar: Battle Cry stagger / Stampede Roar speed surge ====================
        // Every roar-cast test below splits the approach into two Tick() calls (a big one that gets
        // within a fraction of a second of the cooldown boundary, then a small one that crosses it) --
        // a single Tick() spanning the whole cooldown would ALSO hand that same large dt to the
        // stagger's own just-registered countdown and expire it before ever applying, since both live
        // inside the same Tick(dt) call.

        [TestCase]
        public void HerdRoar_StageZeroTierOne_NeverStaggersABotOrGrantsAPlayerSpeedBuff()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.HerdRoar); // tier 1

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots = { new FakeBot(0, new Vector2(50f, 0f), 5, new[] { new Vector2(50f, 0f) }) }, // inside the tier-1 radius (110)
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(14f); // fires the roar (tier-1 cooldown 14s)

            AssertFloat(counters.Bots[0].SpeedMultiplier).IsEqual(1f); // stage 0 -- no stagger ever registered
            AssertInt(counters.PlayerSpeedBuffGrants).IsEqual(0);
        }

        [TestCase]
        public void HerdRoar_TierThreeBattleCry_StaggersEveryBotInRadiusButGrantsNoPlayerSpeedBuff()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 3; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.HerdRoar); // tier 3 -- Battle Cry (stage 1)

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots = { new FakeBot(0, new Vector2(50f, 0f), 5, new[] { new Vector2(50f, 0f) }) }, // inside the tier-3 radius (135)
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(10.9f); // approaches the tier-3 cooldown boundary (11s) without crossing it
            system.Tick(0.15f); // crosses it -- fires the roar and registers the stagger

            AssertFloat(counters.Bots[0].SpeedMultiplier).IsEqual(0.15f); // Battle Cry's placeholder fear-stagger
            AssertInt(counters.PlayerSpeedBuffGrants).IsEqual(0); // Stampede Roar's surge is stage 2 only
        }

        [TestCase]
        public void HerdRoar_TierFiveStampedeRoar_GrantsAPlayerSpeedBuffAndStillStaggersBots()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.HerdRoar); // tier 5 -- Stampede Roar (stage 2)

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots = { new FakeBot(0, new Vector2(50f, 0f), 5, new[] { new Vector2(50f, 0f) }) }, // inside the tier-5 radius (155)
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(10.9f); // approaches the tier-5 cooldown boundary (11s) without crossing it
            system.Tick(0.15f); // crosses it -- fires the roar

            AssertInt(counters.PlayerSpeedBuffGrants).IsEqual(1);
            AssertThat(counters.LastPlayerSpeedBuffSource).IsEqual(AbilityId.HerdRoar);
            AssertFloat(counters.LastPlayerSpeedBuffMultiplier).IsGreater(1f); // Stampede Roar's surge
            AssertFloat(counters.Bots[0].SpeedMultiplier).IsEqual(0.15f); // Battle Cry's stagger persists at stage 2 too
        }

        [TestCase]
        public void HerdRoar_BattleCryStagger_SurvivesMudPuddlesPerTickResetWhenBothEquipped()
        {
            // TickMudPuddle calls
            // ResetVisibleBotSpeedMultipliers() every tick, unconditionally, whenever MudPuddle is
            // equipped -- this proves a Battle Cry stagger keeps winning across MULTIPLE subsequent
            // ticks of that reset, then clears cleanly to 1x when its own duration elapses.
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 3; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.HerdRoar); // tier 3 -- Battle Cry (stage 1)
            AbilityChoiceSystem.Apply(state, AbilityId.MudPuddle); // tier 1 -- equipped alongside, per the RISK note

            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                PlayerDirection = Vector2.right, // keeps MudPuddle's own puddle (and its slow) well clear of bot0
                Bots = { new FakeBot(0, new Vector2(50f, 0f), 5, new[] { new Vector2(50f, 0f) }) },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(10.9f); // approaches both cooldowns (HerdRoar 11s, MudPuddle 10s) without crossing either
            system.Tick(0.15f); // crosses both -- MudPuddle resets every bot to 1x AND HerdRoar casts + registers
                                 // the stagger in this SAME tick; the stagger's own post-pass runs last regardless.
            AssertFloat(counters.Bots[0].SpeedMultiplier).IsEqual(0.15f);

            system.Tick(0.5f); // MudPuddle resets again (unconditional, every tick while equipped) -- stagger still active
            AssertFloat(counters.Bots[0].SpeedMultiplier).IsEqual(0.15f);

            system.Tick(0.6f); // the stagger's 1.2s placeholder duration elapses (0.15 + 0.5 + 0.6 since registration)
            AssertFloat(counters.Bots[0].SpeedMultiplier).IsEqual(1f); // cleared explicitly on expiry (also matches MudPuddle's own reset)
        }

        // ==================== enemy activation protection eligibility ====================

        [TestCase]
        public void SnackToss_ProjectileSkipsNearerProtectedBotAndHitsNearestEligibleBot()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var protectedNear = new FakeBot(0, new Vector2(36f, 0f), 5, new[] { new Vector2(36f, 0f) })
            {
                IsSpawnProtected = true,
            };
            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    protectedNear,
                    new FakeBot(1, new Vector2(180f, 0f), 5, new[] { new Vector2(180f, 0f) }),
                },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(4.5f);
            system.Tick(0.1f);
            AssertInt(counters.BotDamageApplied).IsEqual(0);

            system.Tick(0.4f);

            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.LastDamagedBotIndex).IsEqual(1);
        }

        [TestCase]
        public void ThunderLash_DamagesUnprotectedBotButSkipsProtectedBotOnSameLash()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.ThunderLash);

            var protectedBot = new FakeBot(0, new Vector2(80f, 0f), 5, new[] { new Vector2(80f, 0f) })
            {
                IsSpawnProtected = true,
            };
            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                PlayerDirection = Vector2.right,
                Bots =
                {
                    protectedBot,
                    new FakeBot(1, new Vector2(160f, 0f), 5, new[] { new Vector2(160f, 0f) }),
                },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(6f);

            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.LastDamagedBotIndex).IsEqual(1);
            AssertThat(counters.LastDamageSource).IsEqual(AbilityId.ThunderLash);
        }

        [TestCase]
        public void HerdRoar_DamageAndKnockbackSkipProtectedBotButReachEligibleBot()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 4; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.HerdRoar);

            var protectedBot = new FakeBot(0, new Vector2(50f, 0f), 5, new[] { new Vector2(50f, 0f) })
            {
                IsSpawnProtected = true,
            };
            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots =
                {
                    protectedBot,
                    new FakeBot(1, new Vector2(80f, 0f), 5, new[] { new Vector2(80f, 0f) }),
                },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(10.9f);
            system.Tick(0.15f);

            AssertInt(counters.BotNudgesApplied).IsEqual(1);
            AssertInt(counters.LastNudgedBotIndex).IsEqual(1);
            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertInt(counters.LastDamagedBotIndex).IsEqual(1);
        }

        [TestCase]
        public void SnackCrumbZone_MissedProtectedTickKeepsClockAndNextScheduledEligibleTickDamages()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var bot = new FakeBot(0, new Vector2(144f, 0f), 5, new[] { new Vector2(144f, 0f) });
            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots = { bot },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);
            AssertThat(system.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState)).IsTrue();
            runtimeState.ActiveEffectCount = 2;

            system.Tick(4f);
            system.Tick(0.4f);
            AssertInt(counters.BotDamageApplied).IsEqual(1);

            bot.IsSpawnProtected = true;
            system.Tick(0.11f);
            AssertInt(counters.BotDamageApplied).IsEqual(1);

            bot.IsSpawnProtected = false;
            system.Tick(0.48f);
            AssertInt(counters.BotDamageApplied).IsEqual(1);
            system.Tick(0.03f);

            AssertInt(counters.BotDamageApplied).IsEqual(2);
        }

        [TestCase]
        public void SnackCrumbZone_ProtectionDoesNotExtendLifetime()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 5; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var bot = new FakeBot(0, new Vector2(144f, 0f), 5, new[] { new Vector2(144f, 0f) });
            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots = { bot },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);
            AssertThat(system.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState)).IsTrue();
            runtimeState.ActiveEffectCount = 2;

            system.Tick(4f);
            system.Tick(0.4f);
            AssertInt(counters.BotDamageApplied).IsEqual(1);

            bot.IsSpawnProtected = true;
            system.Tick(1.4f);
            bot.IsSpawnProtected = false;
            system.Tick(0.6f);

            AssertInt(counters.BotDamageApplied).IsEqual(1);
        }

        [TestCase]
        public void MudPuddle_ProtectedOverlapMissesTickButZoneClockAndSlowBehaviorContinue()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 4; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.MudPuddle);

            var bot = new FakeBot(0, new Vector2(422f, 518f), 5, new[] { new Vector2(422f, 518f) })
            {
                IsSpawnProtected = true,
            };
            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = new Vector2(500f, 500f),
                PlayerDirection = Vector2.right,
                Bots = { bot },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(10f);
            system.Tick(1.25f);
            AssertInt(counters.BotDamageApplied).IsEqual(0);
            AssertFloat(bot.SpeedMultiplier).IsEqual(1f);

            bot.IsSpawnProtected = false;
            system.Tick(1.2f);
            AssertInt(counters.BotDamageApplied).IsEqual(0);
            AssertFloat(bot.SpeedMultiplier).IsEqual(0.75f);
            system.Tick(0.06f);

            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertThat(counters.LastDamageSource).IsEqual(AbilityId.MudPuddle);
        }

        [TestCase]
        public void PicnicPatch_ProtectedOverlapMissesTickAndNextOriginalCadenceDamages()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            AbilityChoiceSystem.Apply(state, AbilityId.PicnicPatch);

            var bot = new FakeBot(0, new Vector2(118f, 42f), 5, new[] { new Vector2(118f, 42f) })
            {
                IsSpawnProtected = true,
            };
            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                PlayerDirection = Vector2.right,
                Bots = { bot },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(0.1f);
            system.Tick(2.91f);
            AssertInt(counters.BotDamageApplied).IsEqual(0);

            bot.IsSpawnProtected = false;
            system.Tick(2.89f);
            AssertInt(counters.BotDamageApplied).IsEqual(0);
            system.Tick(0.12f);

            AssertInt(counters.BotDamageApplied).IsEqual(1);
            AssertThat(counters.LastDamageSource).IsEqual(AbilityId.PicnicPatch);
        }

        [TestCase]
        public void HerdRoar_StoredStaggerExpiresDuringProtectionWithoutMutatingOrReapplyingLater()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 3; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.HerdRoar);

            var bot = new FakeBot(0, new Vector2(50f, 0f), 5, new[] { new Vector2(50f, 0f) });
            var counters = new AbilityCallbackCounters
            {
                PlayerLeaderPosition = Vector2.zero,
                Bots = { bot },
            };
            var system = new AbilitySystem(CreateContext(counters));
            system.ResetFromState(state);

            system.Tick(10.9f);
            system.Tick(0.15f);
            AssertFloat(bot.SpeedMultiplier).IsEqual(0.15f);

            bot.IsSpawnProtected = true;
            bot.SpeedMultiplier = 1f; // mirrors respawn's baseline reset
            system.Tick(0.5f);
            AssertFloat(bot.SpeedMultiplier).IsEqual(1f);
            system.Tick(0.6f);

            bot.IsSpawnProtected = false;
            bot.SpeedMultiplier = 0.8f;
            system.Tick(0.1f);

            AssertFloat(bot.SpeedMultiplier).IsEqual(0.8f);
        }

        // ==================== helpers (mirrors AbilitySystemTests' local context/counter/bot pattern) ====================

        private static AbilityEffectContext CreateContext(AbilityCallbackCounters counters = null)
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
                        if (bot.Visible && !bot.IsSpawnProtected)
                            snapshots.Add(new AbilityBotSnapshot(bot.Handle, bot.LeaderPosition, bot.HerdSize));
                    }
                    return snapshots;
                },
                copyBotSegmentPositions: (handle, results) =>
                {
                    results?.Clear();
                    var bot = counters.FindBot(handle);
                    if (bot == null || results == null)
                        return;
                    foreach (var position in bot.SegmentPositions)
                        results.Add(position);
                },
                getCurrentBattleScore: () => 0,
                addEffectNode: _ => counters.EffectsAdded++,
                spawnPopup: (_, _, _) => { },
                applyPlayerFoodTick: (_, _) => { },
                damageBotHerd: (handle, damage, source, _) =>
                {
                    var bot = counters.FindBot(handle);
                    if (bot == null || bot.IsSpawnProtected)
                        return false;
                    counters.BotDamageApplied++;
                    counters.LastDamageSource = source;
                    counters.LastDamagedBotIndex = handle.Index;
                    return counters.AlwaysReportDefeated;
                },
                nudgeBotHerd: (handle, _) =>
                {
                    var bot = counters.FindBot(handle);
                    if (bot == null || bot.IsSpawnProtected)
                        return;
                    counters.BotNudgesApplied++;
                    counters.LastNudgedBotIndex = handle.Index;
                },
                grantTimedShield: _ => counters.TimedShieldsGranted++,
                refreshShieldVisual: () => { },
                createVisualEffectNodes: false,
                setBotSpeedMultiplier: (handle, multiplier) =>
                {
                    var bot = counters.FindBot(handle);
                    if (bot != null && !bot.IsSpawnProtected)
                        bot.SpeedMultiplier = multiplier;
                },
                trySpawnPickup: (position, type) =>
                {
                    counters.PickupsSpawned++;
                    counters.LastPickupSpawnPosition = position;
                    counters.LastPickupSpawnType = type;
                    return AbilityPickupSpawnAttemptResult.Spawned;
                },
                grantTimedPlayerSpeedBuff: (source, multiplier, durationSeconds) =>
                {
                    counters.PlayerSpeedBuffGrants++;
                    counters.LastPlayerSpeedBuffSource = source;
                    counters.LastPlayerSpeedBuffMultiplier = multiplier;
                    counters.LastPlayerSpeedBuffDurationSeconds = durationSeconds;
                },
                grantTimedBotStagger: (handle, multiplier, _) =>
                {
                    var bot = counters.FindBot(handle);
                    if (bot != null && !bot.IsSpawnProtected)
                        bot.SpeedMultiplier = multiplier;
                });
        }

        private sealed class AbilityCallbackCounters
        {
            public Vector2 PlayerLeaderPosition { get; set; } = Vector2.zero;
            public Vector2 PlayerDirection { get; set; } = Vector2.zero;
            public List<FakeBot> Bots { get; } = new();
            public int EffectsAdded { get; set; }
            public int BotDamageApplied { get; set; }
            public int LastDamagedBotIndex { get; set; } = -1;
            public AbilityId LastDamageSource { get; set; }
            public int BotNudgesApplied { get; set; }
            public int LastNudgedBotIndex { get; set; } = -1;
            public int TimedShieldsGranted { get; set; }
            public bool AlwaysReportDefeated { get; set; }

            public int PickupsSpawned { get; set; }
            public Vector2 LastPickupSpawnPosition { get; set; }
            public PickupType LastPickupSpawnType { get; set; }
            public int PlayerSpeedBuffGrants { get; set; }
            public AbilityId LastPlayerSpeedBuffSource { get; set; }
            public float LastPlayerSpeedBuffMultiplier { get; set; }
            public float LastPlayerSpeedBuffDurationSeconds { get; set; }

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
            public bool Visible { get; set; } = true;
            public bool IsSpawnProtected { get; set; }

            // Mirrors AbilitySystemTests' own FakeBot field of the same name -- lets the
            // stagger-composition test observe the LAST value either SetBotSpeedMultiplier or
            // GrantTimedBotStagger applied, exactly like AbilitiesOrchestrator's real wiring funnels
            // both onto the SAME underlying HerdView.SetSpeedMultiplier call.
            public float SpeedMultiplier { get; set; } = 1f;
        }
    }
}
