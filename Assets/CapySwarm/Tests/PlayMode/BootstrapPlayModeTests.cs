namespace CapySwarm.Tests
{
    using System.Collections;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.UI;

    /// <summary>
    /// The real, unambiguous, Play-Mode-correct proof
    /// that a cold Bootstrap.unity load actually cascades to MainMenu.unity now, not Game.unity. Every
    /// OTHER PlayMode test that loads Bootstrap.unity (GlobalStatePlayModeTests/
    /// AudioSettingsPlayModeTests) deliberately DISABLES <see cref="BootstrapLoader"/> right after load
    /// to avoid this exact cascade (it's irrelevant to what those tests check) — this is the one test
    /// that lets it fire for real, mirroring MainMenuPlayModeTests/ArenaSelectPlayModeTests/
    /// SkinsShopPlayModeTests' own "let the real navigation call site run under real Play Mode" proof
    /// for their own screens. NOT the multi-hop Bootstrap -&gt; MainMenu -&gt; ArenaSelect -&gt; Game
    /// scene-flow smoke (<c>SceneFlowSmokeTests</c> covers that) — just this one edge.
    /// </summary>
    [TestFixture]
    public class BootstrapPlayModeTests
    {
        private const string BootstrapScenePath = "Assets/CapySwarm/Content/Scenes/Bootstrap.unity";
        private const string MainMenuScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";

        // Generous ceiling for the poll below — mirrors SceneTransitionPlayModeTests.MaxSceneLoadAllowanceSeconds.
        private const float MaxCascadeAllowanceSeconds = 10f;

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            // MainMenu.unity is loaded Single below (replaces Bootstrap.unity entirely) — whichever is
            // resident when this test ends is the sole loaded scene, so unloading it needs the same
            // "create a scratch scene first" dance every other PlayMode navigation-proof test in this
            // project uses (Unity refuses to unload the very last loaded scene).
            Scene resident = SceneManager.GetSceneByPath(MainMenuScenePath);
            if (!resident.IsValid())
                resident = SceneManager.GetSceneByPath(BootstrapScenePath);

            if (resident.IsValid())
            {
                Scene scratch = SceneManager.CreateScene("BootstrapPlayModeTests_Scratch");
                SceneManager.SetActiveScene(scratch);
                yield return SceneManager.UnloadSceneAsync(resident);
            }

            if (GlobalState.Instance != null)
                UnityEngine.Object.Destroy(GlobalState.Instance.gameObject);
            if (AudioManager.Instance != null)
                UnityEngine.Object.Destroy(AudioManager.Instance.gameObject);
            yield return null; // let the deferred Destroy() calls above actually process
            GlobalState.ResetForTests();
            AudioManager.ResetForTests();
        }

        [UnityTest]
        public IEnumerator ColdBootstrapLoad_CascadesToMainMenu_ForReal()
        {
            Assert.IsTrue(System.IO.File.Exists(BootstrapScenePath), $"Bootstrap scene missing at {BootstrapScenePath} (run BootstrapSceneBuilder.BuildAll).");

            // Single mode (not Additive): the real cold-launch load Unity's own Player does.
            yield return SceneManager.LoadSceneAsync(BootstrapScenePath, LoadSceneMode.Single);

            // BootstrapLoader.Start() fires on the frame after load and immediately calls the
            // SYNCHRONOUS SceneManager.LoadScene(MainMenu, Single) — no fade/transition (class doc:
            // "abrupt cut is faithful, not a shortcut"). Poll instead of a fixed frame count
            // (the exact "how many frames is enough" gamble
            // SceneTransitionPlayModeTests.TransitionToStringOverload_ActuallyLoadsTheNamedScene
            // already taught this project to avoid: a fixed wait silently breaks the next time the
            // target scene's own load time grows), bounded by a generous ceiling so a
            // genuine hang still fails the test.
            float deadline = Time.realtimeSinceStartup + MaxCascadeAllowanceSeconds;
            while (SceneManager.GetActiveScene().name != SceneNames.MainMenu && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.AreEqual(SceneNames.MainMenu, SceneManager.GetActiveScene().name,
                "a cold Bootstrap.unity load should cascade to MainMenu.unity for real, not stay on Bootstrap or land on Game.");
        }
    }
}
