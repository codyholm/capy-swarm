namespace CapySwarm.Tests
{
    using System.Collections;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;
    using CapySwarm.UI;

    /// <summary>
    /// Scene-level proof that real, builder-wired goal chips render live
    /// <see cref="GameController.ActiveGoals"/> data. <c>GoalChipFlowTests</c> (EditMode) already pins
    /// the pure title/progress/completed projection; <c>GoalChipsControllerTests</c> (EditMode) pins
    /// the stateful celebration-timing layer against hand-constructed views. This suite additionally
    /// proves <c>GameSceneBuilder.BuildGoalChips</c>'s wiring survives a real scene load and reacts to
    /// a real round's <c>FixedUpdate</c> loop -- following the
    /// <c>AbilityChoiceOverlayEvolutionCardTests</c> load/threshold-cross pattern.
    ///
    /// NOTE: this test requires the <c>CapySwarm/Rebuild Game Scene</c> regen (GameSceneBuilder) to
    /// have run against the GoalChips/GoalChipsController additions -- it fails against the
    /// pre-regen <c>Game.unity</c>, which has no GoalChips row or GoalChipsController at all.
    ///
    /// [Timeout] is the same belt-and-suspenders bound AbilityChoiceOverlayEvolutionCardTests carries;
    /// TearDown's Time.timeScale reset is the actual fix for any leak into the next PlayMode test.
    /// </summary>
    [TestFixture]
    public sealed class GoalChipsSceneTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const int TimeoutMs = 30000;

        private GameController _controller;
        private GameContext _ctx;
        private GoalChipsController _chipsController;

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

            _chipsController = UnityEngine.Object.FindFirstObjectByType<GoalChipsController>();
            Assert.IsNotNull(_chipsController, "the loaded Game scene must contain a GoalChipsController "
                + "(requires the Game.unity regen from GameSceneBuilder.BuildGoalChips).");

            yield return null; // let GoalChipsController.Update() run at least once against the fresh round.
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Same leak guards as AbilityChoiceOverlayEvolutionCardTests' TearDown.
            Time.timeScale = 1f;

            var leftoverEffects = GameObject.Find("AbilityEffects");
            if (leftoverEffects != null)
                UnityEngine.Object.Destroy(leftoverEffects);

            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            if (gameScene.IsValid())
                yield return SceneManager.UnloadSceneAsync(gameScene);
        }

        [UnityTest]
        [Timeout(TimeoutMs)]
        public IEnumerator EndlessRound_RendersThreeGoalChipsWithTitlesAndTargets()
        {
            Assert.AreEqual(GameMode.Endless, _ctx.State.Mode, "setup sanity: Game.unity's default start mode is Endless.");
            Assert.AreEqual(3, _controller.ActiveGoals.Count, "setup sanity: a fresh Endless round selects 3 goals.");

            GoalChipView[] chips = GetChips();
            Assert.AreEqual(3, chips.Length, "the scene must be built with exactly 3 goal chips.");
            foreach (var chip in chips)
                Assert.IsTrue(chip.Root.activeSelf, "every chip must be active when 3 goals are selected.");

            for (int i = 0; i < _controller.ActiveGoals.Count; i++)
            {
                GoalChipViewModel expected = GoalChipFlow.Project(_controller.ActiveGoals[i], _ctx.State);
                Assert.AreEqual(GoalChipFlow.FormatLabel(expected), chips[i].Label.text,
                    $"chip slot {i} must render the active goal in the same slot.");
            }

            // The scene load lives in UnitySetUp, so this body is entirely synchronous -- an explicit
            // yield break is required for a [UnityTest]/IEnumerator method with no yield statements.
            yield break;
        }

        [UnityTest]
        [Timeout(TimeoutMs)]
        public IEnumerator GoalCompletesMidRun_ChipShowsDoneStyling()
        {
            RunGoal completingGoal = PrepareExactlyOneGoalForCompletion(out int completingGoalIndex);
            yield return new WaitForFixedUpdate(); // RunGoalsOrchestrator.Tick (frame step 3b) latches completion
            yield return null; // GoalChipsController.Update() reacts to the newly-completed goal

            GoalChipView[] chips = GetChips();
            Assert.IsTrue(completingGoal.Completed, "the intended selected goal must latch completion.");
            Assert.AreEqual(1, CountCompletedGoals(), "every other selected goal must remain incomplete.");
            StringAssert.StartsWith(completingGoal.Title, chips[completingGoalIndex].Label.text);
            StringAssert.Contains("DONE", chips[completingGoalIndex].Label.text);
        }

        [UnityTest]
        [Timeout(TimeoutMs)]
        public IEnumerator ArcadeMode_ShowsNoChips()
        {
            // A raw StartRound call, not RestartRound -- production's own mid-session round switch
            // (RestartRound) clears bots first via BotManager.ClearBots(), which this synthetic
            // mode-switch skips (Start()'s one-time initial call has nothing to clear yet, so it isn't
            // a counterexample either way). Safe here ONLY because this test's own TearDown unloads the
            // whole Game scene afterward regardless of what StartRound leaves behind (leftover
            // Endless-round bots, DefeatBursts container, etc.) -- not a claim that this mirrors any
            // production call path.
            _controller.StartRound(ArenaId.Mall, GameMode.Arcade);
            yield return null; // GoalChipsController.Update() reacts to the now-empty ActiveGoals list

            Assert.AreEqual(0, _controller.ActiveGoals.Count, "setup sanity: Arcade never selects run goals.");

            foreach (var chip in GetChips())
                Assert.IsFalse(chip.Root.activeSelf, "Arcade must show zero goal chips.");
        }

        private RunGoal PrepareExactlyOneGoalForCompletion(out int selectedIndex)
        {
            _ctx.State.MaxHerdSize = 0;
            _ctx.State.BotsDefeated = 0;
            _ctx.State.CoinPickupsCollected = 0;
            _ctx.State.CoinsCollected = 0;
            _ctx.State.ElapsedTime = 0f;

            RunGoal selected = null;
            selectedIndex = -1;
            var preference = new[]
            {
                MissionType.HerdSize,
                MissionType.BotsDefeated,
                MissionType.TimeSurvived,
            };
            foreach (MissionType preferredType in preference)
            {
                for (int i = 0; i < _controller.ActiveGoals.Count; i++)
                {
                    if (_controller.ActiveGoals[i].Type != preferredType)
                        continue;

                    selected = _controller.ActiveGoals[i];
                    selectedIndex = i;
                    break;
                }

                if (selected != null)
                    break;
            }

            Assert.IsNotNull(selected,
                "three distinct selections from five axes must include HerdSize, BotsDefeated, or TimeSurvived.");

            switch (selected.Type)
            {
                case MissionType.HerdSize:
                    _ctx.State.MaxHerdSize = selected.Target;
                    break;
                case MissionType.BotsDefeated:
                    _ctx.State.BotsDefeated = selected.Target;
                    break;
                case MissionType.TimeSurvived:
                    _ctx.State.ElapsedTime = selected.Target;
                    break;
            }

            Assert.IsTrue(selected.IsMet(_ctx.State), "the intended goal must cross its threshold.");
            foreach (RunGoal other in _controller.ActiveGoals)
            {
                if (ReferenceEquals(other, selected))
                    continue;

                Assert.Less(other.CurrentValue(_ctx.State), other.Target,
                    $"test setup must hold selected {other.Type} goal '{other.Id}' below threshold.");
            }

            return selected;
        }

        private int CountCompletedGoals()
        {
            int count = 0;
            foreach (RunGoal goal in _controller.ActiveGoals)
            {
                if (goal.Completed)
                    count++;
            }

            return count;
        }

        private GoalChipView[] GetChips()
        {
            FieldInfo field = typeof(GoalChipsController).GetField("_chips", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, "GoalChipsController._chips field not found -- rename/refactor?");
            return (GoalChipView[])field.GetValue(_chipsController);
        }
    }
}
