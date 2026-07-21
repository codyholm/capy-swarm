namespace CapySwarm.Tests
{
    using System.Collections;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using UnityEngine.UI;
    using CapySwarm.UI;

    /// <summary>
    /// The real, unambiguous, Play-Mode-correct proof that SkinsShop's two real navigation call sites
    /// actually navigate — the bottom nav's Home tab and the Back button, both back to
    /// <c>MainMenu.unity</c>. Both reach <c>SceneTransition.EnsureInstance().TransitionTo(...)</c> -&gt;
    /// <c>SceneManager.LoadScene</c>, which throws outside real Play Mode — the same genuine
    /// EditMode/PlayMode incompatibility <see cref="MainMenuPlayModeTests"/>/
    /// <see cref="ArenaSelectPlayModeTests"/> document for their own real navigation call sites; this
    /// suite sidesteps it the identical way, loading the REAL SkinsShop.unity scene under REAL Play
    /// Mode. Loaded directly (not via Bootstrap.unity), so <c>GlobalState.Instance</c> is null here —
    /// <see cref="SkinsShopController"/>'s own null-guards make card generation/coin display a no-op
    /// in that case (see its OnEnable), which this suite does not need to exercise since it only
    /// proves navigation.
    /// </summary>
    [TestFixture]
    public class SkinsShopPlayModeTests
    {
        private const string SkinsShopScenePath = "Assets/CapySwarm/Content/Scenes/SkinsShop.unity";
        private const string MainMenuScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            if (SceneTransition.Instance != null)
                Object.Destroy(SceneTransition.Instance.gameObject);
            yield return null;
            SceneTransition.ResetForTests();

            // SkinsShop/MainMenu are loaded Single below (each replaces the other) — whichever is
            // resident when this test ends is the sole loaded scene, so unloading it needs the same
            // "create a scratch scene first" dance MainMenuPlayModeTests/ArenaSelectPlayModeTests use
            // (Unity refuses to unload the very last loaded scene).
            Scene resident = SceneManager.GetSceneByPath(MainMenuScenePath);
            if (!resident.IsValid())
                resident = SceneManager.GetSceneByPath(SkinsShopScenePath);

            if (resident.IsValid())
            {
                Scene scratch = SceneManager.CreateScene("SkinsShopPlayModeTests_Scratch");
                SceneManager.SetActiveScene(scratch);
                yield return SceneManager.UnloadSceneAsync(resident);
            }
        }

        private IEnumerator LoadSkinsShop()
        {
            Assert.IsTrue(System.IO.File.Exists(SkinsShopScenePath), $"SkinsShop scene missing at {SkinsShopScenePath} (run SkinsShopSceneBuilder.BuildAll).");
            yield return SceneManager.LoadSceneAsync(SkinsShopScenePath, LoadSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator HomeTab_NavigatesBackToMainMenu_ForReal()
        {
            yield return LoadSkinsShop();

            var navBar = Object.FindFirstObjectByType<BottomNavBar>();
            Assert.IsNotNull(navBar, "SkinsShop.unity must contain a BottomNavBar.");

            var homeButton = (Button)typeof(BottomNavBar)
                .GetField("_homeButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(navBar);
            Assert.IsNotNull(homeButton, "BottomNavBar._homeButton must be wired.");

            homeButton.onClick.Invoke();

            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + 0.3f);

            Assert.AreEqual(SceneNames.MainMenu, SceneManager.GetActiveScene().name,
                "tapping SkinsShop's Home tab should have navigated back to MainMenu.unity for real.");
        }

        [UnityTest]
        public IEnumerator BackButton_NavigatesBackToMainMenu_ForReal()
        {
            yield return LoadSkinsShop();

            var controller = Object.FindFirstObjectByType<SkinsShopController>();
            Assert.IsNotNull(controller, "SkinsShop.unity must contain a SkinsShopController.");

            var backButton = (Button)typeof(SkinsShopController)
                .GetField("_backButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(controller);
            Assert.IsNotNull(backButton, "SkinsShopController._backButton must be wired.");

            backButton.onClick.Invoke();

            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + 0.3f);

            Assert.AreEqual(SceneNames.MainMenu, SceneManager.GetActiveScene().name,
                "tapping SkinsShop's Back button should have navigated back to MainMenu.unity for real.");
        }
    }
}
