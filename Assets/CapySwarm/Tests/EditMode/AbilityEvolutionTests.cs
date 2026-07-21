namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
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
    using Before = NUnit.Framework.SetUpAttribute;
    using After = NUnit.Framework.TearDownAttribute;

    /// <summary>
    /// Evolution core: stage-from-tier mapping, per-stage catalog identity, and the
    /// ability_evolved telemetry bridge (AbilitySystem.OnAbilityTierChanged's old-tier return feeding
    /// AbilitiesOrchestrator's 3 tier-mutation call sites). No behavior/visual changes.
    /// </summary>
    [TestSuite]
    public class AbilityEvolutionTests
    {
        [Before]
        public void Setup()
        {
            // Same isolation convention as CapyTestLogTests: no-op the Unity print sink and start
            // disabled so an assertion failure in one test can't leak an enabled logger into the next.
            CapyTestLog.PrintAction = _ => { };
            CapyTestLog.Disable();
        }

        [After]
        public void Teardown()
        {
            CapyTestLog.Disable();
            DemoReport.Enable(null);
        }

        // ==================== stage-from-tier mapping ====================

        [TestCase]
        public void GetStageForTier_MapsEveryTierToTheSettledStage()
        {
            AssertInt(AbilityChoiceSystem.GetStageForTier(0)).IsEqual(0);
            AssertInt(AbilityChoiceSystem.GetStageForTier(1)).IsEqual(0);
            AssertInt(AbilityChoiceSystem.GetStageForTier(2)).IsEqual(0);
            AssertInt(AbilityChoiceSystem.GetStageForTier(3)).IsEqual(1);
            AssertInt(AbilityChoiceSystem.GetStageForTier(4)).IsEqual(1);
            AssertInt(AbilityChoiceSystem.GetStageForTier(5)).IsEqual(2);
        }

        [TestCase]
        public void DidCrossStageBoundary_TrueOnlyForRealTwoToThreeAndFourToFiveTransitions()
        {
            AssertThat(AbilityChoiceSystem.DidCrossStageBoundary(1, 2)).IsFalse();
            AssertThat(AbilityChoiceSystem.DidCrossStageBoundary(2, 3)).IsTrue();
            AssertThat(AbilityChoiceSystem.DidCrossStageBoundary(3, 4)).IsFalse();
            AssertThat(AbilityChoiceSystem.DidCrossStageBoundary(4, 5)).IsTrue();
        }

        [TestCase]
        public void DidCrossStageBoundary_FreshGrantNeverCounts()
        {
            // Semantics pinned here: AbilitySystem.OnAbilityTierChanged returns 0 for a fresh grant
            // (the ability had no prior tier), so even a big jump straight to an evolved tier (e.g. a
            // DemoLab "Grant" to tier 3) must stay silent -- it's the ability's first pick, not a
            // stage transition on one it already had.
            AssertThat(AbilityChoiceSystem.DidCrossStageBoundary(0, 1)).IsFalse();
            AssertThat(AbilityChoiceSystem.DidCrossStageBoundary(0, 3)).IsFalse();
            AssertThat(AbilityChoiceSystem.DidCrossStageBoundary(0, 5)).IsFalse();
        }

        // ==================== catalog identity ====================

        [TestCase]
        public void Catalog_CarriesStageNameOnlyAtTiersThreeFourAndFive()
        {
            foreach (AbilityId id in (AbilityId[])Enum.GetValues(typeof(AbilityId)))
            {
                var tiers = AbilityCatalog.Definitions[id].Tiers;

                AssertThat(string.IsNullOrEmpty(tiers[0].StageName)).IsTrue(); // tier 1
                AssertThat(string.IsNullOrEmpty(tiers[1].StageName)).IsTrue(); // tier 2
                AssertThat(string.IsNullOrEmpty(tiers[2].StageName)).IsFalse(); // tier 3
                AssertThat(string.IsNullOrEmpty(tiers[3].StageName)).IsFalse(); // tier 4
                AssertThat(string.IsNullOrEmpty(tiers[4].StageName)).IsFalse(); // tier 5

                // Evolution 1 (tiers 3-4) shares one identity name; Evolution 2 (tier 5) is distinct.
                AssertString(tiers[3].StageName).IsEqual(tiers[2].StageName);
                AssertThat(tiers[4].StageName != tiers[2].StageName).IsTrue();
            }
        }

        [TestCase]
        public void Catalog_UsesTheApprovedEvolutionNames()
        {
            AssertEvolutionNames(AbilityId.SnackToss, "Snack Volley", "Buffet Barrage");
            AssertEvolutionNames(AbilityId.MudPuddle, "Swamp Patch", "Quagmire");
            AssertEvolutionNames(AbilityId.ThunderLash, "Storm Lash", "Twin Tempest");
            AssertEvolutionNames(AbilityId.PicnicPatch, "Garden Patch", "Grand Picnic");
            AssertEvolutionNames(AbilityId.BubbleGuard, "Bubble Wall", "Fortress Pop");
            AssertEvolutionNames(AbilityId.HerdRoar, "Battle Cry", "Stampede Roar");
        }

        private static void AssertEvolutionNames(AbilityId id, string evolution1Name, string evolution2Name)
        {
            var tiers = AbilityCatalog.Definitions[id].Tiers;
            AssertString(tiers[2].StageName).IsEqual(evolution1Name);
            AssertString(tiers[3].StageName).IsEqual(evolution1Name);
            AssertString(tiers[4].StageName).IsEqual(evolution2Name);
        }

        // ==================== DemoLab debug snapshot ====================

        [TestCase]
        public void GetDebugSnapshot_StageMatchesTierMapping()
        {
            var state = new RoundState { Mode = GameMode.Endless };
            AbilityChoiceSystem.ResetForNewRound(state);
            for (int i = 0; i < 3; i++)
                AbilityChoiceSystem.Apply(state, AbilityId.SnackToss);

            var system = new AbilitySystem(CreateContext());
            system.ResetFromState(state);

            var snapshot = system.GetDebugSnapshot().First(s => s.Id == AbilityId.SnackToss);

            AssertInt(snapshot.Tier).IsEqual(3);
            AssertInt(snapshot.Stage).IsEqual(1);
        }

        // ==================== OnAbilityTierChanged old-tier return ====================

        [TestCase]
        public void OnAbilityTierChanged_FreshGrant_ReturnsZero()
        {
            var system = new AbilitySystem(CreateContext());

            int oldTier = system.OnAbilityTierChanged(AbilityId.HerdRoar, 1);

            AssertInt(oldTier).IsEqual(0);
        }

        [TestCase]
        public void OnAbilityTierChanged_Upgrade_ReturnsThePreviousTier()
        {
            var system = new AbilitySystem(CreateContext());
            system.OnAbilityTierChanged(AbilityId.HerdRoar, 1);

            int oldTier = system.OnAbilityTierChanged(AbilityId.HerdRoar, 2);

            AssertInt(oldTier).IsEqual(1);
        }

        // ==================== ability_evolved telemetry, through the real orchestrator pick path ====================

        [TestCase]
        public void PickAbility_TwoToThreeTransition_EmitsAbilityEvolved()
        {
            RunPickTransitionTest(fromTier: 2, expectEvolved: true, expectedFromStage: 0, expectedToStage: 1);
        }

        [TestCase]
        public void PickAbility_FourToFiveTransition_EmitsAbilityEvolved()
        {
            RunPickTransitionTest(fromTier: 4, expectEvolved: true, expectedFromStage: 1, expectedToStage: 2);
        }

        [TestCase]
        public void PickAbility_OneToTwoTransition_DoesNotEmitAbilityEvolved()
        {
            RunPickTransitionTest(fromTier: 1, expectEvolved: false);
        }

        [TestCase]
        public void PickAbility_ThreeToFourTransition_DoesNotEmitAbilityEvolved()
        {
            RunPickTransitionTest(fromTier: 3, expectEvolved: false);
        }

        private void RunPickTransitionTest(int fromTier, bool expectEvolved, int expectedFromStage = 0, int expectedToStage = 0)
        {
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless } };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                // Max out every OTHER ability so RollChoices' only remaining candidate is SnackToss --
                // guarantees the deterministic auto-pick lands on the ability under test regardless of
                // the shared weighted-RNG roll (same trick as AbilityChoiceSystemTests.
                // RollChoices_ExcludesMaxTierAbilities).
                foreach (AbilityId other in (AbilityId[])Enum.GetValues(typeof(AbilityId)))
                {
                    if (other == AbilityId.SnackToss)
                        continue;
                    for (int i = 0; i < 5; i++)
                        AbilityChoiceSystem.Apply(ctx.State, other);
                }

                for (int i = 0; i < fromTier; i++)
                {
                    AssertThat(orchestrator.TryOpenChoice(ctx)).IsTrue();
                    AssertThat(orchestrator.PickAbility(ctx, AbilityId.SnackToss)).IsTrue();
                }
                AssertInt(AbilityChoiceSystem.GetTier(ctx.State, AbilityId.SnackToss)).IsEqual(fromTier);

                CapyTestLog.Enable();
                DemoReport.Enable("memory://ability_evolution_test.json");
                DemoReport.Begin("test", "endless", seed: null, runSeconds: 1);

                AssertThat(orchestrator.TryOpenChoice(ctx)).IsTrue();
                AssertThat(orchestrator.PickAbility(ctx, AbilityId.SnackToss)).IsTrue();

                var evolved = GetAbilityEvents().Where(e => (string)e["event"] == "ability_evolved").ToList();

                if (expectEvolved)
                {
                    AssertInt(evolved.Count).IsEqual(1);
                    AssertString((string)evolved[0]["ability_id"]).IsEqual("SnackToss");
                    AssertInt((int)evolved[0]["from_stage"]).IsEqual(expectedFromStage);
                    AssertInt((int)evolved[0]["to_stage"]).IsEqual(expectedToStage);
                    AssertInt((int)evolved[0]["tier"]).IsEqual(fromTier + 1);
                    AssertString(CapyTestLog.LastFormattedLine).Contains("event=ability_evolved");
                }
                else
                {
                    AssertInt(evolved.Count).IsEqual(0);
                }
            }
            finally
            {
                CapyTestLog.Disable();
                DemoReport.Enable(null);
                CleanUpEffectsContainer();
            }
        }

        // ==================== ability_evolved telemetry, through RunDemoAbilityChoice ====================

        [TestCase]
        public void RunDemoAbilityChoice_TwoToThreeTransition_EmitsAbilityEvolved()
        {
            // RunDemoAbilityChoice is the --demo_open_ability_choice_at / --demo_ability_plan path --
            // it bypasses the overlay entirely (never touches _isChoosingAbility), so unlike
            // PickAbility it needs no TryOpenChoice call before each application.
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless } };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                // Same single-candidate trick as RunPickTransitionTest: max every OTHER ability so
                // RollChoices' only remaining candidate -- and therefore choices[0] -- is SnackToss.
                foreach (AbilityId other in (AbilityId[])Enum.GetValues(typeof(AbilityId)))
                {
                    if (other == AbilityId.SnackToss)
                        continue;
                    for (int i = 0; i < 5; i++)
                        AbilityChoiceSystem.Apply(ctx.State, other);
                }

                AssertThat(orchestrator.RunDemoAbilityChoice(ctx, rerollBeforePick: 0)).IsTrue();
                AssertThat(orchestrator.RunDemoAbilityChoice(ctx, rerollBeforePick: 0)).IsTrue();
                AssertInt(AbilityChoiceSystem.GetTier(ctx.State, AbilityId.SnackToss)).IsEqual(2);

                CapyTestLog.Enable();
                DemoReport.Enable("memory://ability_evolution_demo_flag_test.json");
                DemoReport.Begin("test", "endless", seed: null, runSeconds: 1);

                AssertThat(orchestrator.RunDemoAbilityChoice(ctx, rerollBeforePick: 0)).IsTrue();

                var evolved = GetAbilityEvents().Where(e => (string)e["event"] == "ability_evolved").ToList();
                AssertInt(evolved.Count).IsEqual(1);
                AssertString((string)evolved[0]["ability_id"]).IsEqual("SnackToss");
                AssertInt((int)evolved[0]["from_stage"]).IsEqual(0);
                AssertInt((int)evolved[0]["to_stage"]).IsEqual(1);
                AssertInt((int)evolved[0]["tier"]).IsEqual(3);
                AssertString((string)evolved[0]["source"]).IsEqual("demo_flag");
            }
            finally
            {
                CapyTestLog.Disable();
                DemoReport.Enable(null);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void RunDemoAbilityChoice_ThreeToFourTransition_DoesNotEmitAbilityEvolved()
        {
            // The 2->3 transition
            // above is covered through RunDemoAbilityChoice, but 4->5 (below) was only ever proven
            // through PickAbility -- this negative/positive pair closes that gap through
            // RunDemoAbilityChoice specifically. 3->4 stays within stage 1 (Evolution 1 spans tiers
            // 3-4), so it must NOT emit -- the negative half of the pair.
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless } };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                // Same single-candidate trick as the 2->3 test: max every OTHER ability so RollChoices'
                // only remaining candidate -- and therefore choices[0] -- is SnackToss.
                foreach (AbilityId other in (AbilityId[])Enum.GetValues(typeof(AbilityId)))
                {
                    if (other == AbilityId.SnackToss)
                        continue;
                    for (int i = 0; i < 5; i++)
                        AbilityChoiceSystem.Apply(ctx.State, other);
                }

                for (int i = 0; i < 3; i++)
                    AssertThat(orchestrator.RunDemoAbilityChoice(ctx, rerollBeforePick: 0)).IsTrue();
                AssertInt(AbilityChoiceSystem.GetTier(ctx.State, AbilityId.SnackToss)).IsEqual(3);

                CapyTestLog.Enable();
                DemoReport.Enable("memory://ability_evolution_demo_flag_three_to_four_test.json");
                DemoReport.Begin("test", "endless", seed: null, runSeconds: 1);

                AssertThat(orchestrator.RunDemoAbilityChoice(ctx, rerollBeforePick: 0)).IsTrue();
                AssertInt(AbilityChoiceSystem.GetTier(ctx.State, AbilityId.SnackToss)).IsEqual(4);

                AssertInt(GetAbilityEvents().Count(e => (string)e["event"] == "ability_evolved")).IsEqual(0);
            }
            finally
            {
                CapyTestLog.Disable();
                DemoReport.Enable(null);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void RunDemoAbilityChoice_FourToFiveTransition_EmitsAbilityEvolved()
        {
            // Positive half of the pair above: 4->5 crosses stage 1 -> stage 2 (Evolution 2, tier 5
            // only), so it MUST emit -- proving RunDemoAbilityChoice's stage-boundary check isn't
            // somehow special-cased to only fire on the FIRST evolution (2->3).
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless } };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                foreach (AbilityId other in (AbilityId[])Enum.GetValues(typeof(AbilityId)))
                {
                    if (other == AbilityId.SnackToss)
                        continue;
                    for (int i = 0; i < 5; i++)
                        AbilityChoiceSystem.Apply(ctx.State, other);
                }

                for (int i = 0; i < 4; i++)
                    AssertThat(orchestrator.RunDemoAbilityChoice(ctx, rerollBeforePick: 0)).IsTrue();
                AssertInt(AbilityChoiceSystem.GetTier(ctx.State, AbilityId.SnackToss)).IsEqual(4);

                CapyTestLog.Enable();
                DemoReport.Enable("memory://ability_evolution_demo_flag_four_to_five_test.json");
                DemoReport.Begin("test", "endless", seed: null, runSeconds: 1);

                AssertThat(orchestrator.RunDemoAbilityChoice(ctx, rerollBeforePick: 0)).IsTrue();
                AssertInt(AbilityChoiceSystem.GetTier(ctx.State, AbilityId.SnackToss)).IsEqual(5);

                var evolved = GetAbilityEvents().Where(e => (string)e["event"] == "ability_evolved").ToList();
                AssertInt(evolved.Count).IsEqual(1);
                AssertString((string)evolved[0]["ability_id"]).IsEqual("SnackToss");
                AssertInt((int)evolved[0]["from_stage"]).IsEqual(1);
                AssertInt((int)evolved[0]["to_stage"]).IsEqual(2);
                AssertInt((int)evolved[0]["tier"]).IsEqual(5);
                AssertString((string)evolved[0]["source"]).IsEqual("demo_flag");
            }
            finally
            {
                CapyTestLog.Disable();
                DemoReport.Enable(null);
                CleanUpEffectsContainer();
            }
        }

        // ==================== fresh-grant semantics through SetAbilityTier (DemoLab path) ====================

        [TestCase]
        public void SetAbilityTier_FreshGrantZeroToThree_DoesNotEmitAbilityEvolved()
        {
            // Pinned semantics: SetAbilityTier is one of the same 3 OnAbilityTierChanged call sites as
            // a real pick, so a DemoLab "Grant" straight to tier 3 goes through the identical
            // stage-crossing check -- but because the ability had no prior tier (old tier == 0), it is
            // a grant, not an evolution, and must stay silent even though tier 0 and tier 3 sit in
            // different stages.
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless } };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                CapyTestLog.Enable();
                DemoReport.Enable("memory://ability_evolution_grant_test.json");
                DemoReport.Begin("test", "endless", seed: null, runSeconds: 1);

                bool applied = orchestrator.SetAbilityTier(ctx, AbilityId.SnackToss, 3);

                AssertThat(applied).IsTrue();
                AssertInt(AbilityChoiceSystem.GetTier(ctx.State, AbilityId.SnackToss)).IsEqual(3);
                AssertInt(GetAbilityEvents().Count(e => (string)e["event"] == "ability_evolved")).IsEqual(0);
            }
            finally
            {
                CapyTestLog.Disable();
                DemoReport.Enable(null);
                CleanUpEffectsContainer();
            }
        }

        [TestCase]
        public void SetAbilityTier_GenuineUpgradeAcrossBoundary_EmitsAbilityEvolved()
        {
            // Positive control for the grant test above: SetAbilityTier upgrading an ALREADY-owned
            // ability across a boundary (old tier > 0, not a fresh grant) DOES emit -- proving the
            // guard is keyed on the returned old tier, not on which of the 3 call sites fired.
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Endless } };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());
                orchestrator.SetAbilityTier(ctx, AbilityId.SnackToss, 2);

                CapyTestLog.Enable();
                DemoReport.Enable("memory://ability_evolution_upgrade_test.json");
                DemoReport.Begin("test", "endless", seed: null, runSeconds: 1);

                orchestrator.SetAbilityTier(ctx, AbilityId.SnackToss, 3);

                var evolved = GetAbilityEvents().Where(e => (string)e["event"] == "ability_evolved").ToList();
                AssertInt(evolved.Count).IsEqual(1);
                AssertInt((int)evolved[0]["from_stage"]).IsEqual(0);
                AssertInt((int)evolved[0]["to_stage"]).IsEqual(1);
                AssertString((string)evolved[0]["source"]).IsEqual("demo_lab");
            }
            finally
            {
                CapyTestLog.Disable();
                DemoReport.Enable(null);
                CleanUpEffectsContainer();
            }
        }

        // ==================== mode guard intact ====================

        [TestCase]
        public void ArcadeMode_NeverOpensAChoice_SoEvolutionTelemetryCanNeverFireThroughPickAbility()
        {
            // Unchanged pre-existing guard (TryOpenChoice/TryOpenChoiceIfThresholdReached both gate on
            // GameMode.Endless): proves the new evolution path rides the SAME guard as every other
            // ability-choice telemetry rather than needing (or accidentally bypassing) one of its own.
            var ctx = new GameContext { State = new RoundState { Mode = GameMode.Arcade } };
            var orchestrator = new AbilitiesOrchestrator();
            try
            {
                orchestrator.BuildFor(ctx, new CollisionsOrchestrator());

                bool opened = orchestrator.TryOpenChoice(ctx);

                AssertThat(opened).IsFalse();
                AssertThat(orchestrator.IsChoosingAbility).IsFalse();
            }
            finally
            {
                CleanUpEffectsContainer();
            }
        }

        // ==================== helpers ====================

        private static AbilityEffectContext CreateContext()
        {
            return new AbilityEffectContext(
                rng: new System.Random(123),
                getPlayerLeaderPosition: () => Vector2.zero,
                getPlayerDirection: () => Vector2.zero,
                getPlayerHerdSize: () => 0,
                getBotSnapshots: () => Array.Empty<AbilityBotSnapshot>(),
                copyBotSegmentPositions: (_, results) => results?.Clear(),
                getCurrentBattleScore: () => 0,
                addEffectNode: _ => { },
                spawnPopup: (_, _, _) => { },
                applyPlayerFoodTick: (_, _) => { },
                damageBotHerd: (_, _, _, _) => false,
                nudgeBotHerd: (_, _) => { },
                grantTimedShield: _ => { },
                refreshShieldVisual: () => { },
                createVisualEffectNodes: false);
        }

        private static List<Dictionary<string, object>> GetAbilityEvents()
        {
            var field = typeof(DemoReport).GetField("_abilityEvents", BindingFlags.NonPublic | BindingFlags.Static);
            return (List<Dictionary<string, object>>)field.GetValue(null);
        }

        private static void CleanUpEffectsContainer()
        {
            var leftover = GameObject.Find("AbilityEffects");
            if (leftover != null)
                UnityEngine.Object.DestroyImmediate(leftover);
        }
    }
}
