namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEditor.SceneManagement;
    using UnityEngine.SceneManagement;
    using CapySwarm.Game;
    using CapySwarm.Game.Abilities;
    using CapySwarm.Types;
    using CapySwarm.UI;

    /// <summary>
    /// End-to-end coverage for <see cref="GameController"/>'s DemoLab glue methods
    /// (Offer/Reroll/Grant/Upgrade/MaxTier/ResetCooldowns/Spawn*) — the methods
    /// <see cref="CapySwarm.UI.DemoLabPanelController"/>'s buttons forward into. Uses the same
    /// EditMode StartRound-direct pattern as <see cref="DemoRuntimeCoreTests"/>/
    /// <see cref="DemoAbilityAutomationTests"/> (load the scene, call StartRound, assert observable
    /// effects) — no reflection-invoked FixedUpdate needed here since every glue method is a
    /// synchronous, immediately-observable state mutation.
    /// </summary>
    [TestFixture]
    public sealed class DemoLabControllerGlueTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private readonly System.Collections.Generic.List<string> _lines = new();
        private Scene _scene;
        private GameController _controller;

        [SetUp]
        public void SetUp()
        {
            _lines.Clear();
            DemoRng.SeedAction = _ => { };
            DemoRng.PrintAction = _ => { };
            DemoRng.WarnAction = _ => { };
            CapyTestLog.PrintAction = line => _lines.Add(line);
            DemoMode.ArgsProvider = new CapyDemoArgsProvider(() => "--demo --demo_seed=42 --demo_run_seconds=999");

            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _controller = FindInScene<GameController>();
            Assert.IsNotNull(_controller, "scene root 'Game' must carry a GameController.");
            _controller.StartRound(ArenaId.Mall, GameMode.Endless);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);

            DemoMode.ArgsProvider = null;
            DemoRng.Reset();
            DemoRng.ResetDelegates();
            CapyTestLog.Disable();
            CapyTestLog.PrintAction = null;
            DemoReport.Enable(null);
        }

        // ==================== Grant / Upgrade / Max Tier ====================

        [Test]
        public void RequestDemoAbilityGrant_SetsTheExactTier()
        {
            Assert.IsTrue(_controller.RequestDemoAbilityGrant(AbilityId.SnackToss, 3));
            Assert.AreEqual(3, AbilityChoiceSystem.GetTier(_controller.Context.State, AbilityId.SnackToss));
        }

        [Test]
        public void RequestDemoAbilityGrant_ClampsAboveMaxTierToMaxTier()
        {
            AbilityCatalog.Definitions.TryGetValue(AbilityId.SnackToss, out var def);
            Assert.IsTrue(_controller.RequestDemoAbilityGrant(AbilityId.SnackToss, def.MaxTier + 5));
            Assert.AreEqual(def.MaxTier, AbilityChoiceSystem.GetTier(_controller.Context.State, AbilityId.SnackToss));
        }

        [Test]
        public void RequestDemoAbilityUpgrade_IncrementsCurrentTierByOne()
        {
            _controller.RequestDemoAbilityGrant(AbilityId.MudPuddle, 2);
            Assert.IsTrue(_controller.RequestDemoAbilityUpgrade(AbilityId.MudPuddle));
            Assert.AreEqual(3, AbilityChoiceSystem.GetTier(_controller.Context.State, AbilityId.MudPuddle));
        }

        [Test]
        public void RequestDemoAbilityMaxTier_SetsToTheCatalogMaxTier()
        {
            AbilityCatalog.Definitions.TryGetValue(AbilityId.ThunderLash, out var def);
            Assert.IsTrue(_controller.RequestDemoAbilityMaxTier(AbilityId.ThunderLash));
            Assert.AreEqual(def.MaxTier, AbilityChoiceSystem.GetTier(_controller.Context.State, AbilityId.ThunderLash));
        }

        [Test]
        public void RequestDemoAbilityGrant_ArcadeMode_IsRejected()
        {
            _controller.StartRound(ArenaId.Mall, GameMode.Arcade);
            Assert.IsFalse(_controller.RequestDemoAbilityGrant(AbilityId.SnackToss, 2),
                "CanUseDemoLab must reject Arcade mode (authored: Mode == GameMode.Endless only).");
        }

        // ==================== Reset Cooldowns ====================

        [Test]
        public void RequestDemoResetCooldowns_ResetsAndEmitsTelemetryWithDemoLabSource()
        {
            _controller.RequestDemoAbilityGrant(AbilityId.SnackToss, 1);
            _controller.Context.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var beforeReset);
            Assert.Greater(beforeReset.CooldownRemaining, 0f, "test setup: a freshly-granted tier should start with a nonzero cooldown.");

            Assert.IsTrue(_controller.RequestDemoResetCooldowns());

            _controller.Context.Abilities.TryGetRuntimeState(AbilityId.SnackToss, out var afterReset);
            Assert.AreEqual(0f, afterReset.CooldownRemaining);

            string line = FindLine("event=ability_cooldowns_reset");
            Assert.IsNotNull(line);
            StringAssert.Contains("source=demo_lab", line);
        }

        // ==================== Spawn / Clear ====================

        [Test]
        public void RequestDemoSpawnAllEnemies_IncreasesBotCount()
        {
            int before = _controller.GetBotCount();
            Assert.IsTrue(_controller.RequestDemoSpawnAllEnemies());
            Assert.Greater(_controller.GetBotCount(), before);
        }

        [Test]
        public void RequestDemoSpawnEnemy_SpawnsTheRequestedCount()
        {
            int before = _controller.GetBotCount();
            Assert.IsTrue(_controller.RequestDemoSpawnEnemy(EnemyType.Hedgehog, 3));
            Assert.AreEqual(before + 3, _controller.GetBotCount());
        }

        [Test]
        public void RequestDemoClearEnemies_RemovesAllBots()
        {
            _controller.RequestDemoSpawnAllEnemies();
            Assert.Greater(_controller.GetBotCount(), 0, "test setup assumption.");

            Assert.IsTrue(_controller.RequestDemoClearEnemies());
            Assert.AreEqual(0, _controller.GetBotCount());
        }

        [Test]
        public void RequestDemoSpawnCombatTargets_IncreasesBotCount()
        {
            int before = _controller.GetBotCount();
            Assert.IsTrue(_controller.RequestDemoSpawnCombatTargets());
            Assert.Greater(_controller.GetBotCount(), before);
        }

        // ==================== Offer / Reroll ====================

        [Test]
        public void RequestDemoAbilityOffer_OpensAChoiceWithTheDevRerollButtonVisible()
        {
            bool opened = _controller.RequestDemoAbilityOffer();

            Assert.IsTrue(opened);
            Assert.IsTrue(_controller.Abilities.IsChoosingAbility);
            Assert.IsTrue(_controller.IsPaused, "opening a choice from DemoLab must pause the round, same as the threshold path.");
            Assert.IsTrue(_controller.Abilities.CurrentOptions.ShowRerollButton,
                "DemoLab's Offer button must open with DevWithReroll so the reroll button is reachable.");
        }

        [Test]
        public void RequestDemoAbilityOffer_WhileAlreadyChoosing_RerollsInsteadOfReopening()
        {
            _controller.RequestDemoAbilityOffer();
            int rerollCountBefore = CountLines("event=ability_rerolled");
            int openedCountBefore = CountLines("event=ability_choice_opened");

            bool secondCallSucceeded = _controller.RequestDemoAbilityOffer();

            Assert.IsTrue(secondCallSucceeded);
            Assert.IsTrue(_controller.Abilities.IsChoosingAbility, "must still be choosing (not closed).");
            Assert.AreEqual(rerollCountBefore + 1, CountLines("event=ability_rerolled"),
                "the second Offer press must reroll the ALREADY-open choice, not roll a brand new one.");
            Assert.AreEqual(openedCountBefore, CountLines("event=ability_choice_opened"),
                "the second Offer press must NOT emit a second ability_choice_opened — it's a reroll, not a reopen.");
        }

        [Test]
        public void RequestDemoAbilityReroll_WithNothingOpen_FailsWithGuidanceMessage()
        {
            AbilityRerollResult result = _controller.RequestDemoAbilityReroll();

            Assert.IsFalse(result.Success);
            Assert.AreEqual("Open an ability offer before rerolling.", result.FailureReason);
        }

        [Test]
        public void RequestDemoAbilityReroll_WithAChoiceOpen_Succeeds()
        {
            _controller.RequestDemoAbilityOffer();

            AbilityRerollResult result = _controller.RequestDemoAbilityReroll();

            Assert.IsTrue(result.Success);
            Assert.IsTrue(_controller.Abilities.IsChoosingAbility, "a reroll must not close the choice.");
        }

        // ==================== pause menu vs DemoLab Offer ====================

        [Test]
        public void RequestDemoAbilityOffer_WhilePauseMenuOpen_HidesPauseMenuAndKeepsRoundPaused()
        {
            var pauseMenu = FindInScene<PauseMenu>();
            Assert.IsNotNull(pauseMenu, "the scene must contain a PauseMenu.");
            pauseMenu.Open();
            Assert.IsTrue(pauseMenu.IsOpen, "test setup assumption: Open() opens the pause menu.");
            Assert.IsTrue(_controller.IsPaused, "test setup assumption: opening the pause menu pauses the round.");

            bool opened = _controller.RequestDemoAbilityOffer();

            Assert.IsTrue(opened, "the ability overlay must still be able to open over an active pause menu.");
            Assert.IsFalse(pauseMenu.IsOpen,
                "the pause menu must be hidden once the ability overlay takes over — two modals must never coexist.");
            Assert.IsTrue(_controller.IsPaused, "the round must remain paused (now for the ability choice, not the pause menu).");
            Assert.IsTrue(_controller.Abilities.IsChoosingAbility);
        }

        [Test]
        public void RequestDemoAbilityOffer_WhilePauseMenuOpen_ResolvingTheChoiceLeavesNoStalePauseMenu()
        {
            var pauseMenu = FindInScene<PauseMenu>();
            Assert.IsNotNull(pauseMenu);
            pauseMenu.Open();
            _controller.RequestDemoAbilityOffer();
            AbilityId picked = _controller.Abilities.CurrentChoices[0];

            _controller.PickAbility(picked);

            Assert.IsFalse(_controller.IsPaused, "picking must resume the round.");
            Assert.IsFalse(pauseMenu.IsOpen,
                "the pause menu must NOT reappear once the choice resolves — it was hidden, not merely covered.");
            Assert.IsFalse(_controller.Abilities.IsChoosingAbility);
        }

        [Test]
        public void RequestDemoAbilityOffer_WithoutAnOpenPauseMenu_DoesNotTouchIt()
        {
            var pauseMenu = FindInScene<PauseMenu>();
            Assert.IsNotNull(pauseMenu);
            Assert.IsFalse(pauseMenu.IsOpen, "test setup assumption: pause menu starts closed.");

            _controller.RequestDemoAbilityOffer();

            Assert.IsFalse(pauseMenu.IsOpen, "HideForOverlay on an already-closed pause menu must stay a no-op.");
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
