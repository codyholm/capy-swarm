using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using CapySwarm.Game;
using CapySwarm.Services;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Every EditMode <c>GlobalStateTests</c> case builds its GlobalState via
    /// <c>new GameObject().AddComponent&lt;GlobalState&gt;()</c> and immediately touches
    /// <see cref="GlobalState.State"/> to force lazy init (see that class's doc comment — Awake()
    /// dispatch for an ad-hoc AddComponent'd object is not reliably synchronous in the headless
    /// EditMode test harness). That means a hypothetical regression in the REAL Awake()-driven
    /// init path could go undetected there, since the lazy getter papers over it. This PlayMode
    /// test loads <c>Bootstrap.unity</c> for real (mirrors <see cref="PlayModeSmokeTests"/>'s
    /// SceneManager.LoadSceneAsync pattern) — genuine Play Mode, where Awake() firing synchronously
    /// on scene load is a normal Unity guarantee — and checks <see cref="GlobalState.Instance"/>
    /// BEFORE ever touching <c>.State</c>, so a broken real-Awake init would actually fail this
    /// test instead of being silently papered over by the lazy getter.
    /// </summary>
    [TestFixture]
    public class GlobalStatePlayModeTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Bootstrap.unity";
        private string _tempDir;

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "capy_globalstate_playmode_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"saveVersion\": 1, \"coins\": 4242 }");
            yield return null;
        }

        private const string MainMenuScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            // BootstrapLoader.Start() (Assets/CapySwarm/Scripts/Runtime/Game/BootstrapLoader.cs) cascades into
            // SceneManager.LoadScene("MainMenu", Single) once Bootstrap.unity's real Awake/Start
            // pipeline runs (MainMenu, not Game, is the boot target) — disabling it
            // right after load (below) is best-effort, but clean up both scenes defensively
            // regardless of whether that cascade fired before we got to it, so no scene state leaks
            // into whatever PlayMode test runs next in this session.
            yield return UnloadSceneIfLoaded(ScenePath);
            yield return UnloadSceneIfLoaded(MainMenuScenePath);

            // Under real Play Mode, Awake() successfully calls DontDestroyOnLoad, so unloading the
            // scenes above does NOT remove the GlobalState/AudioManager GameObjects (relocated out
            // of their origin scene) — explicitly destroy them so nothing leaks into whatever
            // PlayMode test runs next in this same session.
            if (GlobalState.Instance != null)
                UnityEngine.Object.Destroy(GlobalState.Instance.gameObject);
            if (AudioManager.Instance != null)
                UnityEngine.Object.Destroy(AudioManager.Instance.gameObject);
            yield return null; // let the deferred Destroy() calls above actually process
            GlobalState.ResetForTests();

            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        private static IEnumerator UnloadSceneIfLoaded(string path)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            if (scene.IsValid())
                yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest]
        public IEnumerator SceneLoadedGlobalState_RealAwake_SetsInstanceAndLoadsPersistedState()
        {
            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Bootstrap scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;

            // Best-effort: stop BootstrapLoader before its Start() cascades into loading MainMenu.unity
            // (irrelevant to this test, and Single mode would unload other active scenes). TearDown
            // cleans up defensively regardless of whether this wins the race.
            var loader = UnityEngine.Object.FindFirstObjectByType<BootstrapLoader>();
            if (loader != null) loader.enabled = false;

            // Deliberately check Instance BEFORE ever touching .State — under real Play Mode,
            // Awake() firing synchronously on scene load is a normal Unity guarantee (unlike the
            // ad-hoc AddComponent path EditMode tests use), so this must already be non-null with
            // no lazy-getter access involved.
            Assert.IsNotNull(GlobalState.Instance,
                "a real Play Mode scene load should register the singleton via Awake(), no lazy State access needed");

            // Only NOW read .State, to check the value a real Awake() should have already loaded.
            Assert.AreEqual(4242, GlobalState.Instance.State.Coins,
                "scene-loaded Awake() under Play Mode should have already loaded the persisted save file");
        }
    }
}
