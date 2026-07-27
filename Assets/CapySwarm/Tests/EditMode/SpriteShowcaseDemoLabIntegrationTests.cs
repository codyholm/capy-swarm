namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEditor.SceneManagement;
    using UnityEngine.SceneManagement;
    using CapySwarm.Game;
    using CapySwarm.Types;

    /// <summary>
    /// Real end-to-end verification that the SpriteShowcase dev arena is actually
    /// PLAYABLE (not just authored), using the same EditMode StartRound-direct pattern as
    /// <see cref="DemoLabControllerGlueTests"/> (load the real Game.unity scene, call
    /// <see cref="GameController.StartRound"/> against the real <see cref="ArenaRegistry"/>, assert
    /// observable effects) rather than a synthetic/ad-hoc harness.
    ///
    /// <see cref="StartRound_InSpriteShowcase_DoesNotThrow_AndHasZeroInitialBots"/> is the load-bearing
    /// regression guard here: SpriteShowcase originally had a <c>Arenas.BaseArenas</c> entry
    /// but NO <see cref="ArenaRegistry"/> prefab, so <c>ArenaLoader.Load</c> would have thrown
    /// <c>InvalidOperationException</c> the moment anything (DemoMode's <c>--arena sprite_showcase</c>
    /// flag, a future dev-menu entry point) tried to start a round there — the exact Backrooms
    /// crash class, just not yet caught by a test because nothing exercised this arena end-to-end.
    ///
    /// The remaining tests confirm DemoLab's spawn hooks (<see cref="UI.DemoLabPanelController"/>'s
    /// buttons, forwarded through <c>GameController.RequestDemo*</c>) work identically in this arena —
    /// this arena's whole purpose is to be the DemoLab spawn surface for the manual species/skin
    /// look-pass, so this is the most direct verification of that purpose the gate can run headlessly.
    /// </summary>
    [TestFixture]
    public sealed class SpriteShowcaseDemoLabIntegrationTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";

        private Scene _scene;
        private GameController _controller;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _controller = FindInScene<GameController>();
            Assert.IsNotNull(_controller, "scene root 'Game' must carry a GameController.");
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);
        }

        [Test]
        public void StartRound_InSpriteShowcase_DoesNotThrow_AndHasZeroInitialBots()
        {
            Assert.DoesNotThrow(() => _controller.StartRound(ArenaId.SpriteShowcase, GameMode.Endless),
                "starting a round in SpriteShowcase must not throw -- a missing ArenaRegistry entry for " +
                "a config-referenced arena is exactly the Backrooms crash class.");

            Assert.AreEqual(0, _controller.GetBotCount(),
                "SpriteShowcase must spawn zero default enemies (Tuning.EndlessMaxBotCountOverride=0 + " +
                "BotManager's hard special-case), so DemoLab starts from a clean slate for observation.");
        }

        [Test]
        public void ShouldShowDemoLabPanel_TrueInSpriteShowcase_WithoutDemoModeEnabled()
        {
            _controller.StartRound(ArenaId.SpriteShowcase, GameMode.Endless);

            // DemoLabVisibility.ShouldShow special-cases ArenaId.SpriteShowcase so the panel is visible
            // here even when --demo isn't passed -- this is what makes SpriteShowcase reachable as a
            // standing visual-QA surface rather than requiring the full demo harness every time.
            Assert.IsTrue(_controller.ShouldShowDemoLabPanel(),
                "DemoLab panel must be visible in SpriteShowcase without demo mode enabled.");
        }

        [Test]
        public void RequestDemoSpawnAllEnemies_InSpriteShowcase_SpawnsExactlyNineSpecies()
        {
            _controller.StartRound(ArenaId.SpriteShowcase, GameMode.Endless);

            Assert.IsTrue(_controller.RequestDemoSpawnAllEnemies());
            Assert.AreEqual(9, _controller.GetBotCount(),
                "SpawnAllEnemies spawns one bot per roster entry; SpriteShowcase's roster is all 9 species.");
        }

        [Test]
        public void RequestDemoSpawnEnemy_InSpriteShowcase_SpawnsEachOfTheNineSpecies()
        {
            _controller.StartRound(ArenaId.SpriteShowcase, GameMode.Endless);

            foreach (EnemyType type in System.Enum.GetValues(typeof(EnemyType)))
            {
                int before = _controller.GetBotCount();
                Assert.IsTrue(_controller.RequestDemoSpawnEnemy(type, 1), $"{type}: spawn request must succeed.");
                Assert.AreEqual(before + 1, _controller.GetBotCount(), $"{type}: bot count must increase by exactly 1.");
            }
        }

        [Test]
        public void RequestDemoSpawnCombatTargets_InSpriteShowcase_IncreasesBotCount()
        {
            _controller.StartRound(ArenaId.SpriteShowcase, GameMode.Endless);

            int before = _controller.GetBotCount();
            Assert.IsTrue(_controller.RequestDemoSpawnCombatTargets());
            Assert.Greater(_controller.GetBotCount(), before);
        }

        [Test]
        public void RequestDemoClearEnemies_InSpriteShowcase_RemovesAllBots()
        {
            _controller.StartRound(ArenaId.SpriteShowcase, GameMode.Endless);
            _controller.RequestDemoSpawnAllEnemies();
            Assert.Greater(_controller.GetBotCount(), 0, "test setup assumption.");

            Assert.IsTrue(_controller.RequestDemoClearEnemies());
            Assert.AreEqual(0, _controller.GetBotCount());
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
