namespace CapySwarm.Tests
{
    using System.Collections;
    using System.IO;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using UnityEngine.UI;
    using CapySwarm.Game;
    using CapySwarm.Services;
    using CapySwarm.UI;

    /// <summary>
    /// PlayMode scene-flow smoke: loads each of the four scenes and asserts no exceptions and key
    /// roots present (the UiScenesValidateRunner equivalent), covering the full
    /// Bootstrap → MainMenu → ArenaSelect → Game chain. Every individual hop already has its own
    /// focused PlayMode proof elsewhere (BootstrapPlayModeTests, MainMenuPlayModeTests,
    /// ArenaSelectPlayModeTests, SkinsShopPlayModeTests) — this suite is the previously-missing
    /// CONTINUOUS chain, proving the real cold-boot journey end-to-end in one flow, plus the
    /// "back through the loop" edges out of Results (Home/Change Arena) using the same minimal
    /// direct-load convention <see cref="ResultsAndOnboardingPlayModeTests"/> already established
    /// (no need to replay the whole forward chain 3 times just to prove 3 different exit buttons).
    ///
    /// SHOP FIX (this suite's own first run caught it): <c>ResultsOverlay.OnShopPressed</c> was
    /// still calling the old <c>RequestSceneChange("Shop")</c> stub (log + status text, no
    /// navigation) even though <c>SkinsShop.unity</c>/<c>SceneNames.SkinsShop</c> already existed —
    /// a real, confirmed hole in the "Menu → Select → Game → Results → Shop → Menu" loop, initially
    /// pinned as a known-gap test and held (not fixed inline) while <c>ResultsOverlay.cs</c> was
    /// being edited concurrently elsewhere. Now retargeted to real navigation, same pattern as
    /// Home/ChangeArena — see <see cref="ResultsShopButton_NavigatesToSkinsShop_ForReal"/>.
    ///
    /// Bounded-poll idiom throughout (project house rule, following
    /// <see cref="SceneTransitionPlayModeTests"/>) — never a fixed frame/time wait for a scene
    /// transition, since fade duration is constant but the TARGET scene's own load time is not
    /// (it already grew once with the arena background-fill assets).
    /// </summary>
    [TestFixture]
    public class SceneFlowSmokeTests
    {
        private const string BootstrapScenePath = "Assets/CapySwarm/Content/Scenes/Bootstrap.unity";
        private const string MainMenuScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";
        private const string ArenaSelectScenePath = "Assets/CapySwarm/Content/Scenes/ArenaSelect.unity";
        private const string GameScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const string SkinsShopScenePath = "Assets/CapySwarm/Content/Scenes/SkinsShop.unity";

        // Generous per-hop ceiling: fade (out+in) plus room for the target scene's own load time —
        // mirrors SceneTransitionPlayModeTests.MaxSceneLoadAllowanceSeconds exactly. Applied uniformly
        // even to the Bootstrap->MainMenu hop (BootstrapLoader has no fade of its own — see its class
        // doc — so that hop resolves well under this ceiling; the extra headroom costs nothing).
        private const float MaxSceneLoadAllowanceSeconds = 10f;
        private const float PerHopTimeoutSeconds =
            SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + MaxSceneLoadAllowanceSeconds;

        private string _tempDir;

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            // Redirect ALL save IO to a per-test temp dir BEFORE any scene loads — a fresh save file
            // guarantees Mall (ArenaOrder[0]) is unlocked regardless of whatever the real on-disk save
            // on this machine happens to contain, matching the established GlobalStatePlayModeTests
            // convention.
            _tempDir = Path.Combine(Path.GetTempPath(), "capy_sceneflow_smoke_tests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            SavePathProvider.SetOverrideDirectoryForTests(_tempDir);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            // Whichever scene from the chain is resident when a test ends (the target on success, or
            // an earlier one on failure) is the sole loaded scene — same "create a scratch scene
            // first" dance every other PlayMode navigation-proof test in this project uses (Unity
            // refuses to unload the very last loaded scene).
            Scene resident = default;
            foreach (string path in new[] { GameScenePath, ArenaSelectScenePath, MainMenuScenePath, BootstrapScenePath, SkinsShopScenePath })
            {
                resident = SceneManager.GetSceneByPath(path);
                if (resident.IsValid())
                    break;
            }

            if (resident.IsValid())
            {
                // Unity never lets the scratch scene itself be unloaded afterward (it becomes the
                // sole remaining loaded scene) — a FIXED name would collide the next time any test in
                // THIS fixture needs the same dance (e.g. after an earlier test's assertion failure
                // left one behind without a subsequent Single-mode load to implicitly clear it). A
                // unique name per invocation avoids that entirely.
                Scene scratch = SceneManager.CreateScene("SceneFlowSmokeTests_Scratch_" + System.Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(scratch);
                yield return SceneManager.UnloadSceneAsync(resident);
            }

            // Under real Play Mode, Awake() successfully calls DontDestroyOnLoad, so unloading the
            // scene above does NOT remove GlobalState/AudioManager GameObjects a real Bootstrap.unity
            // load relocated out of it (only the forward-chain test below goes through Bootstrap) —
            // explicitly destroy them so nothing leaks into whatever PlayMode test runs next.
            if (GlobalState.Instance != null)
                Object.Destroy(GlobalState.Instance.gameObject);
            if (AudioManager.Instance != null)
                Object.Destroy(AudioManager.Instance.gameObject);
            yield return null; // let the deferred Destroy() calls above actually process
            GlobalState.ResetForTests();
            AudioManager.ResetForTests();

            SavePathProvider.ResetForTests();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        /// <summary>Waits for the active scene to become <paramref name="sceneName"/> AND for any
        /// in-flight <see cref="SceneTransition"/> fade to fully settle. The second half matters for
        /// multi-hop chains: <c>SceneTransition.TransitionTo</c> holds <c>IsTransitioning</c> true
        /// through its fade-IN (0.3s) even though the active scene already switched the moment its
        /// (synchronous) load fired — a second <c>TransitionTo</c> call reached too early (e.g.
        /// clicking a button in the just-loaded scene immediately) silently no-ops on the still-true
        /// flag (<c>SceneTransition.cs</c>'s own early-return guard), which is exactly the bug this
        /// suite's own first failed run caught: Play's click landed while MainMenu->ArenaSelect's
        /// fade-in was still finishing, so ArenaSelect->Game's TransitionTo never started.</summary>
        private static IEnumerator WaitForActiveScene(string sceneName)
        {
            float deadline = Time.realtimeSinceStartup + PerHopTimeoutSeconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                bool sceneMatches = SceneManager.GetActiveScene().name == sceneName;
                bool transitionSettled = SceneTransition.Instance == null || !SceneTransition.Instance.IsTransitioning;
                if (sceneMatches && transitionSettled)
                    yield break;
                yield return null;
            }

            // Without this, a genuine hang here would fall through silently —
            // the CALLER's own Assert.AreEqual would still catch it, but as a bare scene-name mismatch
            // with no hint that a timeout (vs an immediate wrong-scene navigation) was the cause.
            Assert.Fail($"timed out after {PerHopTimeoutSeconds:0.0}s waiting for scene '{sceneName}' to become active " +
                $"(was '{SceneManager.GetActiveScene().name}', SceneTransition.IsTransitioning={SceneTransition.Instance != null && SceneTransition.Instance.IsTransitioning}).");
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Private field '{fieldName}' not found on {target.GetType().Name} — rename/refactor?");
            return (T)field.GetValue(target);
        }

        // ==================== forward chain: cold boot all the way to a bootstrapped round ====================

        /// <summary>The continuous multi-hop chain — every hop already has its own isolated PlayMode
        /// proof elsewhere; this is the first test that runs all of them back-to-back from a real
        /// cold Bootstrap.unity load, exactly the player's actual first-launch journey.</summary>
        [UnityTest]
        public IEnumerator ForwardChain_BootstrapThroughMainMenuAndArenaSelect_LandsInABootstrappedGameRound()
        {
            Assert.IsTrue(File.Exists(BootstrapScenePath), $"Bootstrap scene missing at {BootstrapScenePath} (run BootstrapSceneBuilder.BuildAll).");

            // ---- Bootstrap -> MainMenu (BootstrapLoader's own abrupt cascade, no fade) ----
            yield return SceneManager.LoadSceneAsync(BootstrapScenePath, LoadSceneMode.Single);
            yield return WaitForActiveScene(SceneNames.MainMenu);
            Assert.AreEqual(SceneNames.MainMenu, SceneManager.GetActiveScene().name,
                "cold Bootstrap.unity load should cascade to MainMenu.unity.");

            // ---- MainMenu: tap-to-start -> ArenaSelect (real SceneTransition fade) ----
            var mainMenu = Object.FindFirstObjectByType<MainMenuController>();
            Assert.IsNotNull(mainMenu, "MainMenu.unity must contain a MainMenuController.");
            var tapArea = GetPrivateField<Button>(mainMenu, "_tapArea");
            Assert.IsNotNull(tapArea, "MainMenuController._tapArea must be wired.");

            tapArea.onClick.Invoke();
            yield return WaitForActiveScene(SceneNames.ArenaSelect);
            Assert.AreEqual(SceneNames.ArenaSelect, SceneManager.GetActiveScene().name,
                "tapping MainMenu's tap-to-start area should navigate to ArenaSelect.unity for real.");

            // ---- ArenaSelect: Play (Mall, unlocked by default on a fresh save) -> Game ----
            var arenaSelect = Object.FindFirstObjectByType<ArenaSelectController>();
            Assert.IsNotNull(arenaSelect, "ArenaSelect.unity must contain an ArenaSelectController.");
            var arenaCard = GetPrivateField<ArenaCard>(arenaSelect, "_arenaCard");
            Assert.IsNotNull(arenaCard, "ArenaSelectController._arenaCard must be wired.");
            var playButton = GetPrivateField<Button>(arenaCard, "_playButton");
            Assert.IsNotNull(playButton, "ArenaCard._playButton must be wired.");
            Assert.IsTrue(playButton.interactable, "Mall (the default index-0 card on a fresh save) must be unlocked/playable.");

            playButton.onClick.Invoke();
            yield return WaitForActiveScene(SceneNames.Game);
            Assert.AreEqual(SceneNames.Game, SceneManager.GetActiveScene().name,
                "pressing Play on the unlocked Mall card should navigate to Game.unity for real.");

            // ---- Game: a real round must have bootstrapped (key roots present) ----
            yield return null; // let GameController.Start() -> StartRound run
            var controller = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(controller, "the loaded Game scene must contain a GameController.");
            Assert.IsNotNull(controller.PlayerHerd, "the Game scene must contain a player HerdView.");
            Assert.GreaterOrEqual(controller.PlayerHerd.TotalSize, 1, "player herd must exist with size >= 1 after round bootstrap.");

            // Deliberately no LogAssert.NoUnexpectedReceived() here (unlike PlayModeSmokeTests'
            // deep gameplay smoke, which never touches Bootstrap.unity): Bootstrap.unity carries no
            // Camera/AudioListener of its own by design (AudioListenerGuardTests documents this — its
            // "exactly one enabled listener" invariant is checked against Bootstrap+MainMenu TOGETHER,
            // precisely because Bootstrap alone is expected to have zero), so Unity's own built-in
            // "no audio listeners in the scene" notice fires harmlessly the moment Bootstrap becomes
            // the sole loaded scene. None of this suite's sibling per-hop navigation tests
            // (MainMenuPlayModeTests/ArenaSelectPlayModeTests/BootstrapPlayModeTests/
            // SkinsShopPlayModeTests) assert a zero-log-noise contract either — a genuine unhandled
            // C# exception during this coroutine still fails the test on its own, independent of
            // LogAssert.
        }

        // ==================== back through the loop: Results' real exit buttons ====================
        // Minimal direct-load setup (mirrors ResultsAndOnboardingPlayModeTests exactly) rather than
        // replaying the whole forward chain per button — every other PlayMode suite in this project
        // already proves one edge per test this way.

        private IEnumerator LoadGameAndForceRoundOver()
        {
            Assert.IsTrue(File.Exists(GameScenePath), $"Game scene missing at {GameScenePath} (run GameSceneBuilder.BuildAll).");
            yield return SceneManager.LoadSceneAsync(GameScenePath, LoadSceneMode.Additive);
            yield return null; // let GameController.Start() -> StartRound run

            var controller = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(controller, "the loaded Game scene must contain a GameController.");
            var overlay = Object.FindFirstObjectByType<ResultsOverlay>();
            Assert.IsNotNull(overlay, "the loaded Game scene must contain a ResultsOverlay.");

            // Same "No GlobalState" precondition as ResultsAndOnboardingPlayModeTests (deliberately
            // isolated: this test loads Game.unity directly, not through Bootstrap) — whitelist the
            // same two expected log lines that produces.
            LogAssert.Expect(LogType.Warning, "[RoundFlow] No GlobalState — round results not persisted");
            LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(@"^\[RoundFlow\] Game Over"));

            controller.Context.State.LivesRemaining = 0;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(overlay.IsShown, "the results panel must be shown once the round ends.");
        }

        [UnityTest]
        public IEnumerator ResultsHomeButton_NavigatesToMainMenu_ForReal()
        {
            yield return LoadGameAndForceRoundOver();

            var overlay = Object.FindFirstObjectByType<ResultsOverlay>();
            var homeButton = GetPrivateField<Button>(overlay, "_homeButton");
            Assert.IsNotNull(homeButton, "ResultsOverlay._homeButton must be wired.");

            homeButton.onClick.Invoke();
            yield return WaitForActiveScene(SceneNames.MainMenu);

            Assert.AreEqual(SceneNames.MainMenu, SceneManager.GetActiveScene().name,
                "pressing Results' Home button should navigate to MainMenu.unity for real, closing the loop.");
        }

        [UnityTest]
        public IEnumerator ResultsChangeArenaButton_NavigatesToArenaSelect_ForReal()
        {
            yield return LoadGameAndForceRoundOver();

            var overlay = Object.FindFirstObjectByType<ResultsOverlay>();
            var changeArenaButton = GetPrivateField<Button>(overlay, "_changeArenaButton");
            Assert.IsNotNull(changeArenaButton, "ResultsOverlay._changeArenaButton must be wired.");

            changeArenaButton.onClick.Invoke();
            yield return WaitForActiveScene(SceneNames.ArenaSelect);

            Assert.AreEqual(SceneNames.ArenaSelect, SceneManager.GetActiveScene().name,
                "pressing Results' Change Arena button should navigate to ArenaSelect.unity for real.");
        }

        /// <summary><c>ResultsOverlay.OnShopPressed</c> routes through SceneTransition like
        /// Home/ChangeArena, so this asserts the real destination like its two siblings above
        /// rather than a stub's absence-of-navigation.</summary>
        [UnityTest]
        public IEnumerator ResultsShopButton_NavigatesToSkinsShop_ForReal()
        {
            yield return LoadGameAndForceRoundOver();

            var overlay = Object.FindFirstObjectByType<ResultsOverlay>();
            var shopButton = GetPrivateField<Button>(overlay, "_shopButton");
            Assert.IsNotNull(shopButton, "ResultsOverlay._shopButton must be wired.");

            shopButton.onClick.Invoke();
            yield return WaitForActiveScene(SceneNames.SkinsShop);

            Assert.AreEqual(SceneNames.SkinsShop, SceneManager.GetActiveScene().name,
                "pressing Results' Shop button should navigate to SkinsShop.unity for real, closing the loop.");
        }
    }
}
