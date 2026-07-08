namespace CapySwarm.Tests
{
    using System.Linq;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.UI;

    /// <summary>
    /// The Bootstrap.unity scene authored by <see cref="Editor.Build.BootstrapSceneBuilder"/>
    /// loads headless without exceptions, carries GlobalState/AudioManager/BootstrapLoader, and has no
    /// missing script references. Companion to <see cref="GameSceneTests"/> (both scenes get the same
    /// "refs non-null, no missing scripts" scene-load guard).
    /// </summary>
    [TestFixture]
    public sealed class BootstrapSceneTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Bootstrap.unity";

        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), $"Bootstrap scene missing at {ScenePath} (run BootstrapSceneBuilder.BuildAll).");
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
                EditorSceneManager.CloseScene(_scene, removeScene: true);

            // The scene's real GlobalState publishes itself into the process-global
            // ProgressionHelper.DevFlags seam on Awake — closing the scene alone does not clear
            // that static, so a later fixture could read through a torn-down instance.
            GlobalState.ResetForTests();
        }

        [Test]
        public void BootstrapScene_HasExpectedRootHierarchy()
        {
            var roots = _scene.GetRootGameObjects().Select(g => g.name).ToArray();
            CollectionAssert.Contains(roots, "GlobalState");
            CollectionAssert.Contains(roots, "AudioManager");
            CollectionAssert.Contains(roots, "BootstrapLoader");
        }

        [Test]
        public void BootstrapScene_HasGlobalStateAndAudioManagerAndLoader()
        {
            Assert.IsNotNull(FindInScene<GlobalState>(), "scene must contain a GlobalState.");
            Assert.IsNotNull(FindInScene<AudioManager>(), "scene must contain an AudioManager.");
            Assert.IsNotNull(FindInScene<BootstrapLoader>(), "scene must contain a BootstrapLoader.");
        }

        [Test]
        public void BootstrapScene_NoGameObjectHasAMissingScript()
        {
            GameSceneTests.AssertNoMissingScripts(_scene);
        }

        /// <summary>Pins the boot target at
        /// <see cref="SceneNames.MainMenu"/> — the temporary "boot into Game" bridge is retired now
        /// that the full MainMenu -&gt; ArenaSelect -&gt; Game chain is real. Reads the SAVED scene's
        /// serialized field (not just BootstrapLoader.cs's own C# default) so a future
        /// BootstrapSceneBuilder change that stops relying on the default would still be caught.</summary>
        [Test]
        public void BootstrapScene_LoaderTargetsMainMenu()
        {
            var loader = FindInScene<BootstrapLoader>();
            Assert.IsNotNull(loader, "scene must contain a BootstrapLoader.");

            var so = new SerializedObject(loader);
            Assert.AreEqual(SceneNames.MainMenu, so.FindProperty("_nextSceneName").stringValue,
                "BootstrapLoader._nextSceneName must target MainMenu — cold launch should land on the menu, not straight into a round.");
        }

        /// <summary>The REAL order guard for the AudioManager↔GlobalState
        /// settings-binding split — GlobalState must be a root BEFORE AudioManager, since
        /// that's what makes AudioManager.Awake's pull the cold-boot path rather than a no-op (see
        /// AudioManager.cs's class doc and AudioSettingsPlayModeTests). Root sibling order is never
        /// otherwise asserted, and MonoManager has no execution-order entries for either script, so
        /// nothing else in the project would catch a future BootstrapSceneBuilder reorder.</summary>
        [Test]
        public void BootstrapScene_GlobalStateIsBeforeAudioManager_InRootOrder()
        {
            var roots = _scene.GetRootGameObjects().Select(g => g.name).ToArray();
            int globalStateIndex = System.Array.IndexOf(roots, "GlobalState");
            int audioManagerIndex = System.Array.IndexOf(roots, "AudioManager");

            Assert.GreaterOrEqual(globalStateIndex, 0, "GlobalState must be a scene root.");
            Assert.GreaterOrEqual(audioManagerIndex, 0, "AudioManager must be a scene root.");
            Assert.Less(globalStateIndex, audioManagerIndex,
                "GlobalState must precede AudioManager in root order — AudioManager.Awake's settings " +
                "pull relies on GlobalState already having loaded its persisted state by the " +
                "time AudioManager's own Awake runs.");
        }

        private T FindInScene<T>() where T : Component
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
