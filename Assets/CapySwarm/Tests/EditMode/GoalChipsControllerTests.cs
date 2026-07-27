namespace CapySwarm.Tests
{
    using System;
    using System.IO;
    using System.Reflection;
    using NUnit.Framework;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;
    using CapySwarm.Config;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.Types;
    using CapySwarm.UI;

    /// <summary>
    /// EditMode coverage for <see cref="GoalChipsController"/>'s stateful
    /// per-chip-slot logic: activation/hiding, live text refresh, and the one-shot
    /// celebration-then-settle timing on completion (including the reduced-motion skip and the
    /// per-slot reset when a new round drops a different <see cref="RunGoal"/> instance into the same
    /// slot). <see cref="GoalChipFlowTests"/> already pins the pure title/progress/completed
    /// projection this class builds on. Follows the <c>AbilityChoiceOverlayCardTests</c> precedent:
    /// <c>AddComponent</c> + reflection wires the private <c>[SerializeField] _chips</c> array (no
    /// prod test-hook), then the real public <see cref="GoalChipsController.Tick"/> seam is driven
    /// directly with an explicit deltaTime -- no Update()/frame waiting needed.
    /// </summary>
    [TestFixture]
    public sealed class GoalChipsControllerTests
    {
        private GameObject _root;
        private GoalChipsController _controller;
        private string _tempSaveDir;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("GoalChipsControllerTestRoot");

            var controllerGo = new GameObject("Controller");
            controllerGo.transform.SetParent(_root.transform, false);
            _controller = controllerGo.AddComponent<GoalChipsController>();

            // Same isolation convention as AnimationSettingsFoundationTests: AnimationSettings.GetDuration
            // (called on every goal completion) reads GlobalState.Instance, which triggers a real
            // SaveService.Load() the moment a live GlobalState's .State getter runs -- must never touch
            // the real save file from a unit test, even though most tests here never flip reduced motion.
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _tempSaveDir = Path.Combine(Path.GetTempPath(), "capy_goalchips_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempSaveDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempSaveDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root);
            _root = null;
            _controller = null;

            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();
            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempSaveDir))
                Directory.Delete(_tempSaveDir, recursive: true);
        }

        private GoalChipView BuildChipView(string name)
        {
            var rootGo = new GameObject($"{name}_Root", typeof(RectTransform));
            rootGo.transform.SetParent(_root.transform, false);
            var background = rootGo.AddComponent<Image>();

            var labelGo = new GameObject($"{name}_Label", typeof(RectTransform));
            labelGo.transform.SetParent(rootGo.transform, false);
            var label = labelGo.AddComponent<TextMeshProUGUI>();

            return new GoalChipView { Root = rootGo, Label = label, Background = background };
        }

        private static RunGoal BuildGoal(string title, MissionType type, int target)
        {
            return new RunGoal(new Mission { Id = title, Title = title, Type = type, Target = target });
        }

        private void SetChips(GoalChipView[] chips)
        {
            FieldInfo field = typeof(GoalChipsController).GetField("_chips", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, "Private field '_chips' not found on GoalChipsController -- rename/refactor?");
            field.SetValue(_controller, chips);
        }

        // ==================== activation / hiding ====================

        [Test]
        public void Tick_ThreeGoals_ActivatesAllChipsWithTitleAndProgress()
        {
            GoalChipView[] chips = { BuildChipView("A"), BuildChipView("B"), BuildChipView("C") };
            SetChips(chips);

            var goals = new[]
            {
                BuildGoal("Supreme Champion", MissionType.Score, 500),
                BuildGoal("Capy Train", MissionType.HerdSize, 25),
                BuildGoal("Hunter", MissionType.BotsDefeated, 5),
            };
            var state = new RoundState { MaxHerdSize = 12, BotsDefeated = 2 };

            _controller.Tick(goals, state, 0f);

            for (int i = 0; i < chips.Length; i++)
                Assert.IsTrue(chips[i].Root.activeSelf, $"chip {i} must be activated when a goal is assigned.");

            StringAssert.StartsWith("Capy Train\n", chips[1].Label.text);
            StringAssert.Contains("12/25", chips[1].Label.text);
        }

        [Test]
        public void Tick_FewerGoalsThanChips_HidesUnusedChipSlots()
        {
            // The same mechanism that makes Arcade (0 active goals, per RunGoalsOrchestrator's own mode
            // guard) show zero chips -- exercised directly here at the controller level.
            GoalChipView[] chips = { BuildChipView("A"), BuildChipView("B"), BuildChipView("C") };
            SetChips(chips);

            var goals = new[] { BuildGoal("Hunter", MissionType.BotsDefeated, 5) };
            _controller.Tick(goals, new RoundState(), 0f);

            Assert.IsTrue(chips[0].Root.activeSelf);
            Assert.IsFalse(chips[1].Root.activeSelf, "a slot with no assigned goal must stay hidden.");
            Assert.IsFalse(chips[2].Root.activeSelf, "a slot with no assigned goal must stay hidden.");
        }

        [Test]
        public void Tick_ZeroGoals_HidesEveryChip()
        {
            GoalChipView[] chips = { BuildChipView("A"), BuildChipView("B"), BuildChipView("C") };
            SetChips(chips);

            _controller.Tick(Array.Empty<RunGoal>(), new RoundState(), 0f);

            foreach (var chip in chips)
                Assert.IsFalse(chip.Root.activeSelf, "Arcade's empty ActiveGoals list must hide every chip.");
        }

        // ==================== live progress text ====================

        [Test]
        public void Tick_ProgressAdvances_LabelTextUpdatesOnNextTick()
        {
            GoalChipView[] chips = { BuildChipView("A") };
            SetChips(chips);
            var goal = BuildGoal("Capy Train", MissionType.HerdSize, 25);

            _controller.Tick(new[] { goal }, new RoundState { MaxHerdSize = 5 }, 0f);
            StringAssert.Contains("5/25", chips[0].Label.text);

            _controller.Tick(new[] { goal }, new RoundState { MaxHerdSize = 20 }, 0f);
            StringAssert.Contains("20/25", chips[0].Label.text);
        }

        // ==================== completion celebration ====================

        [Test]
        public void Tick_GoalCompletes_ShowsABriefEmphasisTintThenSettlesToASteadyCompletedTint()
        {
            GoalChipView[] chips = { BuildChipView("A") };
            SetChips(chips);
            var goal = BuildGoal("Hunter", MissionType.BotsDefeated, 5);
            var state = new RoundState { BotsDefeated = 4 };

            _controller.Tick(new[] { goal }, state, 0f);
            Color normalColor = chips[0].Background.color;

            state.BotsDefeated = 5;
            RunGoals.EvaluateProgress(new[] { goal }, state); // mirrors RunGoalsOrchestrator.Tick's own latch call
            Assert.IsTrue(goal.Completed, "setup sanity.");

            _controller.Tick(new[] { goal }, state, 0f); // the exact tick completion is first observed
            Color justCompletedColor = chips[0].Background.color;
            Assert.AreNotEqual(normalColor, justCompletedColor, "completing a goal must change the chip's tint immediately.");

            _controller.Tick(new[] { goal }, state, 10f); // far more than the celebration duration
            Color settledColor = chips[0].Background.color;
            Assert.AreNotEqual(justCompletedColor, settledColor,
                "the brief emphasis tint must settle into a distinct steady completed tint once the celebration elapses.");

            StringAssert.StartsWith("Hunter\nDONE", chips[0].Label.text);
        }

        [Test]
        public void Tick_ReducedMotion_SkipsTheEmphasisTint_SnapsStraightToTheSteadyCompletedTint()
        {
            var go = new GameObject("GlobalStateHost");
            try
            {
                var globalState = go.AddComponent<GlobalState>();
                globalState.State.ReducedMotionMode = true; // touching .State forces lazy EnsureInitialized().

                GoalChipView[] chips = { BuildChipView("A") };
                SetChips(chips);
                var goal = BuildGoal("Hunter", MissionType.BotsDefeated, 5);
                var state = new RoundState { BotsDefeated = 4 };

                _controller.Tick(new[] { goal }, state, 0f);
                Color normalColor = chips[0].Background.color;

                state.BotsDefeated = 5;
                RunGoals.EvaluateProgress(new[] { goal }, state);

                _controller.Tick(new[] { goal }, state, 0f);
                Color justCompletedColor = chips[0].Background.color;
                Assert.AreNotEqual(normalColor, justCompletedColor, "completion must still visibly mark the chip under reduced motion.");

                _controller.Tick(new[] { goal }, state, 10f);
                Color afterMoreTimeColor = chips[0].Background.color;
                Assert.AreEqual(justCompletedColor, afterMoreTimeColor,
                    "reduced motion must eliminate the emphasis tint entirely (never halve it) -- the chip is already at its steady tint from the first completed frame.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ==================== per-round reset ====================

        [Test]
        public void Tick_DifferentGoalInstanceLandsInTheSameSlot_ResetsCelebrationState()
        {
            GoalChipView[] chips = { BuildChipView("A") };
            SetChips(chips);

            var goalA = BuildGoal("Hunter", MissionType.BotsDefeated, 5);
            var stateA = new RoundState { BotsDefeated = 5 };
            RunGoals.EvaluateProgress(new[] { goalA }, stateA);
            _controller.Tick(new[] { goalA }, stateA, 0f);
            _controller.Tick(new[] { goalA }, stateA, 10f); // let goalA's celebration fully settle
            Color settledColorForGoalA = chips[0].Background.color;

            // A fresh round (RunGoalsOrchestrator.SelectFor rebuilds its list from scratch) drops a
            // brand-new, not-yet-completed RunGoal instance into the SAME chip slot.
            var goalB = BuildGoal("Capy Train", MissionType.HerdSize, 25);
            var stateB = new RoundState { MaxHerdSize = 3 };

            _controller.Tick(new[] { goalB }, stateB, 0f);

            StringAssert.StartsWith("Capy Train\n", chips[0].Label.text, "the slot must re-project the new goal, not the stale one.");
            Assert.AreNotEqual(settledColorForGoalA, chips[0].Background.color,
                "a fresh, not-yet-completed goal must not inherit the previous goal's settled completed tint.");

            // goalB completing must run through the FULL celebrate-then-settle cycle again -- proof the
            // per-slot _celebrated latch was actually reset, not left stuck true from goalA.
            stateB.MaxHerdSize = 25;
            RunGoals.EvaluateProgress(new[] { goalB }, stateB);
            _controller.Tick(new[] { goalB }, stateB, 0f);
            Color justCompletedColorForGoalB = chips[0].Background.color;

            _controller.Tick(new[] { goalB }, stateB, 10f);
            Color settledColorForGoalB = chips[0].Background.color;

            Assert.AreNotEqual(justCompletedColorForGoalB, settledColorForGoalB,
                "goalB's own completion must show the same brief-emphasis-then-settle transition, proving the latch reset.");
        }
    }
}
