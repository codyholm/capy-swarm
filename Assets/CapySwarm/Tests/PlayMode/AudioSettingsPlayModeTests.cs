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
    /// This test proves CONVERGENCE
    /// under a REAL Bootstrap.unity scene load, NOT ordering — reversing the two singletons' root
    /// order would still leave this test green, because GlobalState's own PUSH
    /// (<c>EnsureInitialized</c>/<c>SetMusicEnabled</c>/<c>SetSoundEnabled</c>) covers
    /// the opposite order just as the PULL (<c>AudioManager.EnsureInitialized</c>'s
    /// <c>PullSettingsFromGlobalState</c>) covers the cold-boot order. The actual root-order
    /// guard is <c>BootstrapSceneTests.BootstrapScene_GlobalStateIsBeforeAudioManager_InRootOrder</c>
    /// (EditMode, reads the scene file directly).
    ///
    /// What this test IS valid for: it is a real regression guard against deleting the pull
    /// entirely. The EditMode <c>AudioSettingsBindingTests</c> all force lazy init via
    /// <c>AddComponent</c>+first-property-touch, which papers over a hypothetical regression in the
    /// real <c>Awake()</c>-driven cold-boot path — only genuine Play Mode guarantees <c>Awake()</c>
    /// fires synchronously on scene load, so this is the one place a broken/deleted pull would be
    /// caught against Bootstrap.unity's actual authored root order (mirrors
    /// <see cref="GlobalStatePlayModeTests"/>'s rationale for the same reason).
    /// </summary>
    [TestFixture]
    public class AudioSettingsPlayModeTests
    {
        private const string ScenePath = "Assets/CapySwarm/Content/Scenes/Bootstrap.unity";
        private const string MainMenuScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";
        private string _tempDir;

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "capy_audio_settings_playmode_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
            File.WriteAllText(SavePathProvider.SaveFilePath, "{ \"saveVersion\": 1, \"musicEnabled\": false, \"soundEnabled\": false }");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            // Same scene-cascade trap GlobalStatePlayModeTests documents: BootstrapLoader.Start()
            // cascades into SceneManager.LoadScene("MainMenu", Single) once Bootstrap.unity's real
            // Awake/Start pipeline runs (MainMenu, not Game, is the boot target) —
            // disabling it right after load (below) is best-effort, but clean up both scenes
            // defensively regardless of whether that cascade fired before we got to it, so nothing
            // leaks into whatever PlayMode test runs next in this session.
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
            AudioManager.ResetForTests();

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
        public IEnumerator SceneLoadedAudioManager_ConvergesToPersistedDisabledSettings()
        {
            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"Bootstrap scene must be in Build Settings to load additively: {ScenePath}");
            yield return load;

            // Best-effort: stop BootstrapLoader before its Start() cascades into loading MainMenu.unity
            // (irrelevant to this test). TearDown cleans up defensively regardless of whether this
            // wins the race.
            var loader = UnityEngine.Object.FindFirstObjectByType<BootstrapLoader>();
            if (loader != null) loader.enabled = false;

            // Both singletons must have registered via a real, synchronous Awake() — no lazy-getter
            // access on either side yet.
            Assert.IsNotNull(GlobalState.Instance, "a real Play Mode scene load should register GlobalState via Awake().");
            Assert.IsNotNull(AudioManager.Instance, "a real Play Mode scene load should register AudioManager via Awake().");

            // The regression check this test actually guards (see class doc — NOT an ordering
            // proof): AudioManager must have converged to the persisted disabled settings by the
            // time the scene has finished loading, via whichever of pull/push actually applied it.
            Assert.IsFalse(AudioManager.Instance.MusicEnabled,
                "AudioManager must converge to MusicEnabled=false from GlobalState's persisted state after a real Bootstrap.unity scene load — not stay at the true default.");
            Assert.IsFalse(AudioManager.Instance.SoundsEnabled,
                "AudioManager must converge to SoundEnabled=false from GlobalState's persisted state after a real Bootstrap.unity scene load — not stay at the true default.");
        }
    }
}
