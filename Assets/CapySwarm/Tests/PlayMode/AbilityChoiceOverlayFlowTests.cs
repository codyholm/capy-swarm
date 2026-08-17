using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CapySwarm.Game;
using CapySwarm.Game.Abilities;
using CapySwarm.Game.Orchestrators;
using CapySwarm.Types;
using CapySwarm.UI;

namespace CapySwarm.Tests
{
    /// <summary>
    /// The ability choice overlay's threshold trigger, pause semantics, pick/auto-pick/
    /// reroll flow, and choice-lifecycle telemetry (ability_choice_opened/ability_choices_rolled/
    /// ability_rerolled/ability_picked). Follows the
    /// AbilitiesOrchestratorWiringTests pattern: load the real Game scene, drive real FixedUpdate
    /// frames, assert observable effects (the "silent no-op" trap these tests keep guarding
    /// against — a missed wire-up here would show as "score crosses the live threshold, nothing happens").
    /// </summary>
    [TestFixture]
    public sealed class AbilityChoiceOverlayFlowTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private GameController _controller;
        private GameContext _ctx;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null; // let GameController.Start() run (StartRound bootstraps the round).

            _controller = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(_controller, "the loaded Game scene must contain a GameController.");
            _ctx = _controller.Context;
            Assert.IsNotNull(_ctx?.State, "StartRound must have produced a live RoundState by Start().");
            Assert.IsNotNull(_controller.AbilityOverlay, "GameController._abilityOverlay must be wired.");

            CapyTestLog.Enable();
            DemoReport.Enable("ability-choice-overlay-test-report.json"); // Write() is never called; no file touched.
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Time.timeScale is a global engine setting, not scene-scoped — an assertion failure mid
            // pause test must not bleed timeScale=0 into every later test in the same batch run.
            Time.timeScale = 1f;

            CapyTestLog.Disable();
            DemoReport.Enable(null);

            // AbilitiesOrchestrator.BuildFor's per-round effects container is a scene-less root
            // GameObject (created via `new GameObject(...)`, not parented into the additively-loaded
            // Game scene) — SceneManager.UnloadSceneAsync below does NOT destroy it. Same leak guard as
            // AbilitiesOrchestratorWiringTests/AbilityVisualCaptureTests' TearDown: without this, a
            // leaked "AbilityEffects" container from one test can be the one GameObject.Find("AbilityEffects")
            // resolves to in a LATER, unrelated test.
            var leftoverEffects = GameObject.Find("AbilityEffects");
            if (leftoverEffects != null)
                Object.Destroy(leftoverEffects);

            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            if (gameScene.IsValid())
                yield return SceneManager.UnloadSceneAsync(gameScene);
        }

        /// <summary>Forces the live battle score to the round's current threshold without waiting
        /// for real gameplay. The herd-size component is derived after accounting for any current
        /// bot-defeat score, so this fixture follows the configured threshold curve.</summary>
        private void ForceScoreAboveCurrentThreshold()
        {
            int requiredScore = _ctx.State.NextAbilityScoreThreshold -
                (_ctx.State.BotsDefeated * GameConstants.ScoreBotDefeatedMultiplier);
            if (requiredScore < 0)
                requiredScore = 0;

            int requiredHerdSize = (requiredScore + GameConstants.ScoreHerdSizeMultiplier - 1) /
                GameConstants.ScoreHerdSizeMultiplier;
            _ctx.State.MaxHerdSize = requiredHerdSize < 1 ? 1 : requiredHerdSize;
        }

        // ==================== threshold trigger + pause ====================

        [UnityTest]
        public IEnumerator ThresholdCrossing_OpensOverlayPausesRoundAndRollsThreeChoices()
        {
            ForceScoreAboveCurrentThreshold();
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(_controller.IsPaused, "crossing the threshold must pause the round.");
            Assert.IsTrue(_controller.Abilities.IsChoosingAbility);
            Assert.IsTrue(_controller.AbilityOverlay.IsVisible, "the overlay must be shown.");
            Assert.AreEqual(GameConstants.BattleAbilityChoicesCount, _controller.Abilities.CurrentChoices.Count);
            Assert.AreEqual(GameConstants.BattleAbilityChoicesCount, _controller.AbilityOverlay.CurrentChoices.Count);
        }

        [UnityTest]
        public IEnumerator ThresholdCrossing_EmitsChoiceOpenedAndChoicesRolledTelemetry()
        {
            int eventsBefore = DemoReport.GetCounter("ability_events");

            ForceScoreAboveCurrentThreshold();
            yield return new WaitForFixedUpdate();

            Assert.AreEqual(eventsBefore + 2, DemoReport.GetCounter("ability_events"),
                "opening a choice must emit exactly ability_choice_opened + ability_choices_rolled.");
            StringAssert.Contains("event=ability_choices_rolled", CapyTestLog.LastFormattedLine);
            StringAssert.Contains("source=threshold_overlay", CapyTestLog.LastFormattedLine);
        }

        [UnityTest]
        public IEnumerator ThresholdCrossing_DoesNotReopenWhileAlreadyChoosing()
        {
            ForceScoreAboveCurrentThreshold();
            yield return new WaitForFixedUpdate();

            var firstChoices = new List<AbilityId>(_controller.Abilities.CurrentChoices);

            bool reopened = _controller.Abilities.TryOpenChoiceIfThresholdReached(_ctx);

            Assert.IsFalse(reopened);
            CollectionAssert.AreEqual(firstChoices, _controller.Abilities.CurrentChoices);
        }

        // ==================== pick ====================

        [UnityTest]
        public IEnumerator PickAbility_ClosesOverlayResumesRoundAndAppliesTier()
        {
            ForceScoreAboveCurrentThreshold();
            yield return new WaitForFixedUpdate();

            AbilityId picked = _controller.Abilities.CurrentChoices[0];
            int thresholdBefore = _ctx.State.NextAbilityScoreThreshold;

            _controller.PickAbility(picked);

            Assert.IsFalse(_controller.IsPaused, "picking must resume the round.");
            Assert.IsFalse(_controller.Abilities.IsChoosingAbility);
            Assert.IsFalse(_controller.AbilityOverlay.IsVisible, "the overlay must hide once a pick resolves.");
            Assert.AreEqual(1, AbilityChoiceSystem.GetTier(_ctx.State, picked));
            Assert.Greater(_ctx.State.NextAbilityScoreThreshold, thresholdBefore, "picking must advance the threshold.");
        }

        [UnityTest]
        public IEnumerator PickAbility_EmitsAbilityPickedTelemetryAndDemoReportPick()
        {
            ForceScoreAboveCurrentThreshold();
            yield return new WaitForFixedUpdate();

            AbilityId picked = _controller.Abilities.CurrentChoices[0];
            int picksBefore = DemoReport.GetCounter("ability_picks");
            int eventsBefore = DemoReport.GetCounter("ability_events");

            _controller.PickAbility(picked);

            Assert.AreEqual(picksBefore + 1, DemoReport.GetCounter("ability_picks"));
            Assert.AreEqual(eventsBefore + 1, DemoReport.GetCounter("ability_events"));
            StringAssert.Contains("event=ability_picked", CapyTestLog.LastFormattedLine);
            StringAssert.Contains($"ability_id={picked}", CapyTestLog.LastFormattedLine);
            StringAssert.Contains("source=threshold_overlay", CapyTestLog.LastFormattedLine);
        }

        [UnityTest]
        public IEnumerator PickAbility_WithoutAnOpenChoice_IsANoOpAndStaysPaused()
        {
            bool applied = _ctx != null && _controller.Abilities.PickAbility(_ctx, AbilityId.SnackToss);
            Assert.IsFalse(applied);
            Assert.IsFalse(_controller.IsPaused);
            yield break;
        }

        // ==================== deterministic auto-pick ====================

        [UnityTest]
        public IEnumerator AutoPick_AfterTwentyUnscaledSeconds_DeterministicallyPicksFirstCard()
        {
            ForceScoreAboveCurrentThreshold();
            yield return new WaitForFixedUpdate();

            AbilityId firstCard = _controller.AbilityOverlay.CurrentChoices[0];

            // Drive the overlay's unscaled clock directly (TickUnscaled is its own public seam
            // precisely so this test never waits 20 real seconds).
            _controller.AbilityOverlay.TickUnscaled(GameConstants.BattleAbilityAutoPickSeconds + 0.1f);

            Assert.IsFalse(_controller.AbilityOverlay.IsVisible, "auto-pick must hide the overlay.");
            Assert.IsFalse(_controller.IsPaused, "auto-pick must resume the round.");
            Assert.AreEqual(1, AbilityChoiceSystem.GetTier(_ctx.State, firstCard),
                "auto-pick must be deterministic (always the first rolled card).");
            yield break;
        }

        [UnityTest]
        public IEnumerator AutoPick_BeforeTheDeadline_DoesNotFire()
        {
            ForceScoreAboveCurrentThreshold();
            yield return new WaitForFixedUpdate();

            _controller.AbilityOverlay.TickUnscaled(GameConstants.BattleAbilityAutoPickSeconds - 1f);

            Assert.IsTrue(_controller.AbilityOverlay.IsVisible);
            Assert.IsTrue(_controller.IsPaused);
            yield break;
        }

        // ==================== reroll (dev path — DemoLab is the only production caller) ====================

        [UnityTest]
        public IEnumerator Reroll_WithDevOptionsOpen_UpdatesChoicesKeepsChoosingAndEmitsTelemetry()
        {
            // Reroll is only reachable while a choice is open with the dev options (DemoLab is
            // the only production caller that passes DevWithReroll — see
            // AbilitiesOrchestrator.CurrentOptions's doc comment); open one directly here rather than
            // driving it through DemoLab.
            ForceScoreAboveCurrentThreshold();
            bool opened = _controller.Abilities.TryOpenChoiceIfThresholdReached(_ctx, AbilityChoiceOverlayOptions.DevWithReroll);
            Assert.IsTrue(opened);
            // Calling the orchestrator directly (rather than waiting for a FixedUpdate threshold cross)
            // skips GameController's own SetPaused(true) — apply it explicitly, matching what
            // GameController.FixedUpdate does right after TryOpenChoiceIfThresholdReached returns true.
            _controller.SetPaused(true);
            _controller.AbilityOverlay.ShowChoices(_controller.Abilities.CurrentChoices, _ctx.State, _controller.Abilities.CurrentOptions);

            int eventsBefore = DemoReport.GetCounter("ability_events");
            AbilityRerollResult result = _controller.RequestAbilityReroll();

            Assert.IsTrue(_controller.Abilities.IsChoosingAbility, "a reroll must not close the choice.");
            Assert.IsTrue(_controller.IsPaused);
            if (result.Success)
            {
                Assert.AreEqual(eventsBefore + 1, DemoReport.GetCounter("ability_events"));
                StringAssert.Contains("event=ability_rerolled", CapyTestLog.LastFormattedLine);
                CollectionAssert.AreEqual(result.Choices, _controller.AbilityOverlay.CurrentChoices);
            }
            yield break;
        }

        // ==================== pause scaffold, end-to-end via the REAL trigger (not manual SetPaused) ====================

        [UnityTest]
        public IEnumerator ThresholdTriggeredChoice_FreezesAbilityCooldownAcrossOpenCloseCycle()
        {
            AbilityChoiceSystem.Apply(_ctx.State, AbilityId.SnackToss);
            _ctx.Abilities.ResetFromState(_ctx.State);
            Assert.IsTrue(_ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out _));

            ForceScoreAboveCurrentThreshold();
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(_controller.IsPaused, "the real threshold trigger must pause the round, not just SetPaused tests.");

            _ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeBefore);
            float cooldownBefore = runtimeBefore.CooldownRemaining;

            for (int i = 0; i < 10; i++)
                yield return null;

            _ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeDuringChoice);
            Assert.AreEqual(cooldownBefore, runtimeDuringChoice.CooldownRemaining,
                "ability cooldowns must not tick while an ability choice overlay is open.");

            AbilityId picked = _controller.Abilities.CurrentChoices[0];
            _controller.PickAbility(picked);
            for (int i = 0; i < 3; i++)
                yield return new WaitForFixedUpdate();

            _ctx.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeAfterResume);
            Assert.Less(runtimeAfterResume.CooldownRemaining, cooldownBefore,
                "cooldowns must resume ticking once the choice resolves and the round unpauses.");
        }

        // ==================== edge cases ====================

        /// <summary>Applies every catalog ability up to its MaxTier so RollChoices has nothing eligible
        /// left to offer — the "every ability maxed" edge case.</summary>
        private void MaxOutEveryAbility()
        {
            foreach (var kv in AbilityCatalog.Definitions)
            {
                for (int i = 0; i < kv.Value.MaxTier; i++)
                    AbilityChoiceSystem.Apply(_ctx.State, kv.Key);
            }
        }

        [UnityTest]
        public IEnumerator ThresholdCrossing_WithEveryAbilityMaxed_AdvancesThresholdShowsNoOverlayAndEmitsNoTelemetry()
        {
            // RollChoices returns empty once every ability is at MaxTier — the
            // overlay is never shown, so NEITHER ability_choice_opened NOR ability_choices_rolled
            // should fire (they used to fire unconditionally before the roll-empty check, polluting the
            // telemetry stream with a "choice_opened" for a choice nobody ever saw).
            MaxOutEveryAbility();
            int thresholdBefore = _ctx.State.NextAbilityScoreThreshold;
            int eventsBefore = DemoReport.GetCounter("ability_events");

            ForceScoreAboveCurrentThreshold();
            yield return new WaitForFixedUpdate();

            Assert.Greater(_ctx.State.NextAbilityScoreThreshold, thresholdBefore,
                "the threshold must still advance even when nothing was eligible to offer.");
            Assert.IsFalse(_controller.AbilityOverlay.IsVisible, "no overlay should show when there is nothing to offer.");
            Assert.IsFalse(_controller.IsPaused, "the round must not pause for an empty choice.");
            Assert.IsFalse(_controller.Abilities.IsChoosingAbility);
            Assert.AreEqual(eventsBefore, DemoReport.GetCounter("ability_events"),
                "an empty roll must emit NO ability_choice_opened/ability_choices_rolled telemetry.");
        }

        [UnityTest]
        public IEnumerator ThresholdCrossing_SameFrameAsGameOver_DoesNotOpenOverlay()
        {
            // CheckGameConditions (frame step 6) can set IsGameOver in the SAME
            // FixedUpdate the ability threshold is also crossed in (step 11b) — the top-of-frame guard
            // only catches the PREVIOUS frame's game-over, so without an explicit same-frame check the
            // overlay could open on top of the results screen. Reproduce the real race: set
            // LivesRemaining=0 (not IsGameOver directly) so CheckGameConditions is the one that flips
            // IsGameOver mid-frame, exactly like production.
            Assert.AreEqual(GameMode.Endless, _ctx.State.Mode, "test assumes the scene's default Endless round.");
            _ctx.State.LivesRemaining = 0;
            ForceScoreAboveCurrentThreshold();

            yield return new WaitForFixedUpdate();

            Assert.IsTrue(_ctx.State.IsGameOver, "test setup assumption: LivesRemaining=0 must end the round this frame.");
            Assert.IsFalse(_controller.AbilityOverlay.IsVisible, "the ability overlay must not open over the results screen.");
            Assert.IsFalse(_controller.Abilities.IsChoosingAbility);
        }

        [UnityTest]
        public IEnumerator ThresholdCrossing_InArcadeMode_DoesNotOpenOverlay()
        {
            _ctx.State.Mode = GameMode.Arcade;
            ForceScoreAboveCurrentThreshold();

            yield return new WaitForFixedUpdate();

            Assert.IsFalse(_controller.AbilityOverlay.IsVisible, "Arcade rounds must never open the ability choice overlay.");
            Assert.IsFalse(_controller.IsPaused);
            Assert.IsFalse(_controller.Abilities.IsChoosingAbility);
        }

        [UnityTest]
        public IEnumerator EscapeOrPauseButton_WhileChoosingAbility_DoesNotOpenPauseMenuOrUnpause()
        {
            var pauseMenu = Object.FindFirstObjectByType<PauseMenu>();
            Assert.IsNotNull(pauseMenu, "the scene must contain a PauseMenu.");

            ForceScoreAboveCurrentThreshold();
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(_controller.Abilities.IsChoosingAbility, "test setup assumption: a choice must be open.");
            Assert.IsTrue(_controller.IsPaused);

            pauseMenu.Toggle();

            Assert.IsFalse(pauseMenu.IsOpen, "the pause menu must not open over an active ability choice.");
            Assert.IsTrue(_controller.IsPaused, "the round must remain paused FOR THE ABILITY CHOICE, not toggled off.");
            Assert.IsTrue(_controller.Abilities.IsChoosingAbility, "the ability choice must still be in progress.");
            Assert.IsTrue(_controller.AbilityOverlay.IsVisible, "the ability overlay must still own the screen.");
        }
    }
}
