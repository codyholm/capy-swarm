namespace CapySwarm.Tests
{
    using System;
    using System.Collections;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;
    using CapySwarm.UI;

    /// <summary>
    /// Scene-level proof that a real, builder-wired ability card renders the evolution
    /// treatment. <c>AbilityChoiceOverlayCardTests</c> (EditMode) already pins
    /// <c>ApplyCardContent</c>'s branch logic against hand-constructed views; this test additionally
    /// proves <c>GameSceneBuilder.BuildAbilityCard</c>'s Frame/Header wiring survives a real scene
    /// load, following the <c>AbilityChoiceOverlayFlowTests</c> load/threshold-cross pattern.
    ///
    /// NOTE: this test requires the <c>CapySwarm/Rebuild Game Scene</c> regen (GameSceneBuilder) to
    /// have run against the Frame/Header additions -- it fails against a pre-regen
    /// <c>Game.unity</c>, whose ability cards have no Frame/Header at all.
    ///
    /// [Timeout] guards against a specific failure mode:
    /// this test intentionally ends with the overlay still open, which leaked Time.timeScale=0 (see
    /// TearDown) into whatever PlayMode test loaded a scene next, hanging IT rather than this test.
    /// TearDown's reset is the actual fix; [Timeout] stays as a belt-and-suspenders bound in case a
    /// future change reopens a similar leak.
    /// </summary>
    [TestFixture]
    public sealed class AbilityChoiceOverlayEvolutionCardTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const int TimeoutMs = 30000;

        private GameController _controller;
        private GameContext _ctx;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Game scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;
            yield return null; // let GameController.Start() run (StartRound bootstraps the round).

            _controller = UnityEngine.Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(_controller, "the loaded Game scene must contain a GameController.");
            _ctx = _controller.Context;
            Assert.IsNotNull(_ctx?.State, "StartRound must have produced a live RoundState by Start().");
            Assert.IsNotNull(_controller.AbilityOverlay, "GameController._abilityOverlay must be wired.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // ROOT CAUSE of a cross-test hang:
            // this test deliberately ends with the ability overlay still OPEN (it asserts card content
            // without ever picking), so SetPaused(true) is still in effect and Time.timeScale is still
            // 0 when TearDown runs. Time.timeScale is a global ENGINE setting, not scene-scoped --
            // AbilityChoiceOverlayFlowTests' own TearDown carries the identical reset for the same
            // reason (an assertion failure mid-pause must not bleed timeScale=0 into the next test),
            // but that suite's tests all resolve their overlay via PickAbility before ending, so their
            // reset is defensive; this test's is REQUIRED every run. Left unset, timeScale=0 (and the
            // Time.time freeze that comes with it) survives this test's own scene unload -- Time.timeScale
            // is process-global, not tied to any one scene -- and the NEXT test's fresh Game.unity load
            // spins forever waiting on scaled time that will never move again. Confirmed NOT reachable
            // by a real player: PauseMenu.Update() blocks Escape/pause while IsChoosingAbility() is true
            // (see AbilityChoiceOverlayFlowTests.EscapeOrPauseButton_WhileChoosingAbility_...), so Quit
            // to Menu -- which itself resets Time.timeScale=1 post-fade, PauseMenu.cs:266 -- can never be
            // reached while an ability choice is open; the overlay's own auto-pick deadline always
            // resolves it (and resumes the round) before Pause becomes reachable again.
            Time.timeScale = 1f;

            // Same leak guard as AbilityChoiceOverlayFlowTests' TearDown: AbilitiesOrchestrator.BuildFor's
            // per-round effects container is a scene-less root GameObject, not destroyed by unloading
            // the additively-loaded Game scene below.
            var leftoverEffects = GameObject.Find("AbilityEffects");
            if (leftoverEffects != null)
                UnityEngine.Object.Destroy(leftoverEffects);

            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            if (gameScene.IsValid())
                yield return SceneManager.UnloadSceneAsync(gameScene);
        }

        [UnityTest]
        [Timeout(TimeoutMs)]
        public IEnumerator TwoToThreeTransition_RendersTheEvolutionCard_WithHeaderVisibleAndStageNameInTheLabel()
        {
            AbilityChoiceSystem.Apply(_ctx.State, AbilityId.SnackToss);
            AbilityChoiceSystem.Apply(_ctx.State, AbilityId.SnackToss);
            Assert.AreEqual(2, AbilityChoiceSystem.GetTier(_ctx.State, AbilityId.SnackToss));

            // Max out every OTHER ability so RollChoices' only eligible candidate -- and therefore the
            // overlay's first card -- is SnackToss (same determinism trick as AbilityEvolutionTests).
            foreach (AbilityId other in (AbilityId[])Enum.GetValues(typeof(AbilityId)))
            {
                if (other == AbilityId.SnackToss)
                    continue;
                for (int i = 0; i < 5; i++)
                    AbilityChoiceSystem.Apply(_ctx.State, other);
            }

            ForceScoreAboveCurrentThreshold();
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(_controller.AbilityOverlay.IsVisible, "setup sanity: the overlay must be open.");
            Assert.AreEqual(AbilityId.SnackToss, _controller.AbilityOverlay.CurrentChoices[0]);

            var card = GetCard(_controller.AbilityOverlay, 0);
            Assert.IsNotNull(card, "the scene's first ability card must be wired.");
            Assert.IsNotNull(card.Header, "the first ability card must have a wired Header (requires the Game.unity regen from GameSceneBuilder.BuildAbilityCard).");
            Assert.IsNotNull(card.Frame, "the first ability card must have a wired Frame.");
            Assert.IsTrue(card.Header.gameObject.activeSelf, "a 2->3 evolution pick must show the EVOLUTION header.");
            Assert.IsTrue(card.Frame.gameObject.activeSelf, "a 2->3 evolution pick must show the tinted frame.");
            StringAssert.StartsWith("Snack Volley\n", card.Label.text, "the evolution card must lead with the stage name.");
            StringAssert.Contains("EVOLVE: Snack Volley", card.Label.text);
        }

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

        private static AbilityCardView GetCard(AbilityChoiceOverlayController overlay, int index)
        {
            FieldInfo field = typeof(AbilityChoiceOverlayController).GetField("_cards", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, "AbilityChoiceOverlayController._cards field not found -- rename/refactor?");
            var cards = (AbilityCardView[])field.GetValue(overlay);
            Assert.Greater(cards.Length, index);
            return cards[index];
        }
    }
}
