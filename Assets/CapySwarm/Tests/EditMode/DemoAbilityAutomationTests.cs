namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEditor.SceneManagement;
    using UnityEngine.SceneManagement;
    using CapySwarm.Game;
    using CapySwarm.Types;

    /// <summary>
    /// End-to-end coverage for the five demo-flag ability-automation flags
    /// (--demo_force_ability/--demo_force_ability_tier/--demo_ability_plan/
    /// --demo_open_ability_choice_at/--demo_reroll_before_pick), driven the SAME way
    /// <see cref="DemoRuntimeCoreTests"/> drives them: load the real Game scene once (additive,
    /// EditMode — no PlayMode coroutine needed), call <c>StartRound</c> directly, and invoke the
    /// private <c>FixedUpdate</c> via reflection for however many ticks a test needs. Verifies the
    /// OBSERVABLE effect (tier granted, threshold advanced, telemetry emitted) — the same "silent
    /// no-op" trap that every ability wiring has to avoid.
    /// </summary>
    [TestFixture]
    public sealed class DemoAbilityAutomationTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private readonly List<string> _lines = new List<string>();
        private readonly List<string> _tempFiles = new List<string>();
        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
            _lines.Clear();
            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            CapyTestLog.PrintAction = line => _lines.Add(line);

            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);

            for (int i = 0; i < _tempFiles.Count; i++)
            {
                if (File.Exists(_tempFiles[i]))
                    File.Delete(_tempFiles[i]);
            }
            _tempFiles.Clear();

            DemoMode.ArgsProvider = null;
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = null;
            DemoReport.Enable(null);
        }

        /// <summary><see cref="DemoReport"/>'s counters (ability_picks/ability_events) only accumulate
        /// when <see cref="DemoReport.IsEnabled"/> is true, which requires a non-empty
        /// <c>--demo_report_path</c> (<c>DemoReport.Enable(path)</c> — GameController.cs's
        /// <c>InitializeDemoAutotest</c>). Tests that assert on <c>DemoReport.GetCounter</c> must include
        /// this flag; tests that only assert on CapyTestLog lines don't need it
        /// (<c>CapyTestLog.Enable()</c> is unconditional whenever <c>--demo</c> is set).</summary>
        private string TempReportPath(string label)
        {
            string path = Path.Combine(Path.GetTempPath(), $"capy-demo-ability-report-{label}-{Guid.NewGuid():N}.json");
            _tempFiles.Add(path);
            return path;
        }

        // ==================== --demo_force_ability / --demo_force_ability_tier ====================

        [Test]
        public void ForceAbility_GrantsTheTierOnceAtRoundStart_WithCooldownsResetAndPickedTelemetry()
        {
            string reportPath = TempReportPath("force-ability");
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => $"--demo --demo_seed=42 --demo_run_seconds=12 --demo_report_path={reportPath} " +
                      "--demo_force_ability=SnackToss --demo_force_ability_tier=3");

            var controller = FindInScene<GameController>();
            Assert.IsNotNull(controller, "scene root 'Game' must carry a GameController.");

            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            Assert.AreEqual(3, AbilityChoiceSystem.GetTier(controller.Context.State, AbilityId.SnackToss),
                "--demo_force_ability_tier must grant EXACTLY that tier, not increment-by-one.");
            Assert.IsTrue(controller.Context.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var runtimeState));
            Assert.AreEqual(0f, runtimeState.CooldownRemaining,
                "a forced ability must be immediately castable (cooldown reset), matching authored ApplyDemoAbilityTier.");

            string pickedLine = FindLine(" event=ability_picked ");
            Assert.IsNotNull(pickedLine, "forcing an ability must emit ability_picked telemetry.");
            StringAssert.Contains("ability_id=SnackToss", pickedLine);
            StringAssert.Contains("source=forced", pickedLine);

            Assert.IsNotNull(FindLine(" event=ability_cooldowns_reset "), "forcing an ability must reset cooldowns.");

            Assert.AreEqual(0, DemoReport.GetCounter("ability_picks"));
        }

        [Test]
        public void ForceAbility_IsIdempotentAcrossMultipleFixedUpdateTicks()
        {
            // ApplyForcedAbility only runs once at BootstrapDemo — later FixedUpdate ticks must not
            // re-grant/re-reset it (that would be a silent extra ability_picked/ability_cooldowns_reset
            // spam every frame).
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 --demo_force_ability=SnackToss --demo_force_ability_tier=2");

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            int pickedBefore = CountLines(" event=ability_picked ");
            for (int i = 0; i < 5; i++)
                InvokeFixedUpdate(controller);

            Assert.AreEqual(pickedBefore, CountLines(" event=ability_picked "),
                "the forced ability must only be granted ONCE per round, not every FixedUpdate tick.");
        }

        [Test]
        public void ForceAbility_UnknownAbilityName_RecordsDemoFailure()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 --demo_force_ability=NotARealAbility");

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            string failureLine = FindLine(" event=assertion_failed ");
            Assert.IsNotNull(failureLine, "an unknown --demo_force_ability value must record a demo failure.");
            StringAssert.Contains("id=invalid_demo_force_ability", failureLine);
        }

        // ==================== --demo_ability_plan ====================

        [Test]
        public void AbilityPlan_AppliesEachStepOnceItsScheduledTimeIsReached()
        {
            // AtSeconds=0 fires on the FIRST FixedUpdate tick (ElapsedTime becomes dt > 0 immediately,
            // which is already >= 0) — avoids any Time.fixedDeltaTime precision assumptions.
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 --demo_ability_plan=MudPuddle:2@0");

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            Assert.AreEqual(0, AbilityChoiceSystem.GetTier(controller.Context.State, AbilityId.MudPuddle),
                "a plan step must not apply before its scheduled time (round start is t=0, step is AFTER the first tick).");

            InvokeFixedUpdate(controller);

            Assert.AreEqual(2, AbilityChoiceSystem.GetTier(controller.Context.State, AbilityId.MudPuddle),
                "the plan step must apply once ElapsedTime reaches its AtSeconds.");
            StringAssert.Contains("source=plan", FindLine(" event=ability_picked "));

            int pickedAfterFirstTick = CountLines(" event=ability_picked ");
            InvokeFixedUpdate(controller);
            Assert.AreEqual(pickedAfterFirstTick, CountLines(" event=ability_picked "),
                "each plan step applies exactly once, never repeatedly on later ticks.");
        }

        [Test]
        public void AbilityPlan_MultipleSteps_ApplyIndependently()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 --demo_ability_plan=SnackToss:1@0,ThunderLash:2@0");

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);
            InvokeFixedUpdate(controller);

            Assert.AreEqual(1, AbilityChoiceSystem.GetTier(controller.Context.State, AbilityId.SnackToss));
            Assert.AreEqual(2, AbilityChoiceSystem.GetTier(controller.Context.State, AbilityId.ThunderLash));
        }

        [Test]
        public void AbilityPlan_MalformedEntry_RecordsDemoFailureAndAppliesNothing()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 --demo_ability_plan=NotAnEntry");

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);
            InvokeFixedUpdate(controller);

            Assert.IsNotNull(FindLine("id=invalid_demo_ability_plan"));
            Assert.AreEqual(0, AbilityChoiceSystem.GetTier(controller.Context.State, AbilityId.SnackToss));
        }

        // ==================== --demo_open_ability_choice_at / --demo_reroll_before_pick ====================

        [Test]
        public void OpenAbilityChoiceAt_RunsAHeadlessPickWithoutPausingOrOpeningTheOverlay()
        {
            string reportPath = TempReportPath("open-choice-at");
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => $"--demo --demo_seed=42 --demo_run_seconds=12 --demo_report_path={reportPath} --demo_open_ability_choice_at=0");

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            int abilitiesChosenBefore = controller.Context.State.AbilitiesChosen;
            InvokeFixedUpdate(controller);

            Assert.Greater(controller.Context.State.AbilitiesChosen, abilitiesChosenBefore,
                "--demo_open_ability_choice_at must actually apply a pick and advance the threshold.");
            Assert.IsFalse(controller.IsPaused, "the demo-flag pick path must never pause the round.");
            Assert.IsFalse(controller.AbilityOverlay.IsVisible, "the demo-flag pick path must never open the overlay.");
            Assert.IsFalse(controller.Abilities.IsChoosingAbility);
            StringAssert.Contains("source=demo_flag", FindLine(" event=ability_picked "));

            // countAsChoice=true here (an actual roll happened) — unlike the forced/plan direct-grant
            // paths, DemoReport's ability_picks counter DOES count this.
            Assert.AreEqual(1, DemoReport.GetCounter("ability_picks"));
        }

        [Test]
        public void OpenAbilityChoiceAt_OnlyFiresOnce()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 --demo_open_ability_choice_at=0");

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            InvokeFixedUpdate(controller);
            int abilitiesChosenAfterFirst = controller.Context.State.AbilitiesChosen;

            for (int i = 0; i < 5; i++)
                InvokeFixedUpdate(controller);

            Assert.AreEqual(abilitiesChosenAfterFirst, controller.Context.State.AbilitiesChosen,
                "--demo_open_ability_choice_at must trigger exactly once per round.");
        }

        [Test]
        public void RerollBeforePick_RerollsTheRequestedNumberOfTimesBeforePicking()
        {
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 --demo_open_ability_choice_at=0 --demo_reroll_before_pick=2");

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);
            InvokeFixedUpdate(controller);

            Assert.AreEqual(2, CountLines(" event=ability_rerolled "),
                "--demo_reroll_before_pick=2 must reroll exactly twice before the final pick.");
            Assert.AreEqual(1, CountLines(" event=ability_picked "));

            string rerollLine = FindLine(" reroll_count=2 ");
            Assert.IsNotNull(rerollLine, "the SECOND reroll must be tagged reroll_count=2.");
            StringAssert.Contains("source=demo_flag", rerollLine);
        }

        [Test]
        public void OpenAbilityChoiceAt_WithEveryAbilityMaxed_AdvancesThresholdButEmitsNoPhantomChoiceTelemetry()
        {
            // A --demo_ability_plan that maxes all 6 abilities before an
            // --demo_open_ability_choice_at fires makes RollChoices return empty. RunDemoAbilityChoice
            // must early-return WITHOUT emitting ability_choice_opened/ability_choices_rolled (a phantom
            // choice never shown) — the same protection OpenChoice was fixed to give the parser's
            // counter-match. Both the plan (@0) and the open-at (@0) resolve on the first FixedUpdate,
            // plan-loop before open-at, so by the time open-at rolls, every ability is at max tier.
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 " +
                      "--demo_ability_plan=SnackToss:5@0,MudPuddle:5@0,ThunderLash:5@0,PicnicPatch:5@0,BubbleGuard:5@0,HerdRoar:5@0 " +
                      "--demo_open_ability_choice_at=0");

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);
            InvokeFixedUpdate(controller);

            Assert.AreEqual(0, CountLines(" event=ability_choice_opened "),
                "an empty demo-flag roll (every ability maxed) must emit NO ability_choice_opened.");
            Assert.AreEqual(0, CountLines(" event=ability_choices_rolled "),
                "an empty demo-flag roll must emit NO ability_choices_rolled.");
            Assert.AreEqual(0, DemoReport.GetCounter("ability_picks"),
                "no pick happened, so the ability_picks counter must stay 0.");
        }

        [Test]
        public void DemoAbilityAutomation_IsDeferredWhileAChoiceIsOpen_ThenFiresOnceItCloses()
        {
            // GameController step 12b (_demoAbilities.Tick) is guarded on
            // !IsChoosingAbility (step 11b can open the threshold overlay on the SAME FixedUpdate), so a
            // scheduled demo pick must NOT double-fire on top of an open choice — and, crucially, must be
            // DEFERRED not dropped (nothing latches while a choice is open, so it fires on the first later
            // frame once the choice closes). Simulated by holding IsChoosingAbility open for one tick.
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(
                () => "--demo --demo_seed=42 --demo_run_seconds=12 --demo_open_ability_choice_at=0");

            var controller = FindInScene<GameController>();
            controller.StartRound(ArenaId.Mall, GameMode.Endless);

            int chosenBefore = controller.Context.State.AbilitiesChosen;
            SetChoosingAbility(controller, true);
            InvokeFixedUpdate(controller);
            Assert.AreEqual(chosenBefore, controller.Context.State.AbilitiesChosen,
                "while a choice is open the scheduled demo pick must be DEFERRED, not fire a second pick.");

            SetChoosingAbility(controller, false);
            InvokeFixedUpdate(controller);
            Assert.Greater(controller.Context.State.AbilitiesChosen, chosenBefore,
                "once the choice closes the deferred demo pick must still fire (deferred, never dropped).");
        }

        private static void SetChoosingAbility(GameController controller, bool value)
        {
            var abilitiesField = typeof(GameController).GetField("_abilities", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(abilitiesField, "GameController._abilities should exist.");
            object abilities = abilitiesField.GetValue(controller);
            var flag = abilities.GetType().GetField("_isChoosingAbility", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(flag, "AbilitiesOrchestrator._isChoosingAbility should exist.");
            flag.SetValue(abilities, value);
        }

        // ==================== helpers ====================

        private string FindLine(string marker)
        {
            for (int i = 0; i < _lines.Count; i++)
            {
                if (_lines[i].Contains(marker))
                    return _lines[i];
            }
            return null;
        }

        private int CountLines(string marker)
        {
            int count = 0;
            for (int i = 0; i < _lines.Count; i++)
            {
                if (_lines[i].Contains(marker))
                    count++;
            }
            return count;
        }

        private static void InvokeFixedUpdate(GameController controller)
        {
            var method = typeof(GameController).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "GameController.FixedUpdate should exist.");
            method.Invoke(controller, null);
        }

        private T FindInScene<T>() where T : UnityEngine.Component
        {
            foreach (var root in _scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            return null;
        }
    }
}
