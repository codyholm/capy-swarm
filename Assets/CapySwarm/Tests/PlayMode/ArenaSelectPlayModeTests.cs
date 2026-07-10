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
    /// The real, unambiguous, Play-Mode-correct proof that ArenaSelect's two real navigation call
    /// sites actually navigate — the Play button (unlocked arena) to <c>Game.unity</c>, and the
    /// bottom nav's Home tab back to <c>MainMenu.unity</c>. Both reach
    /// <c>SceneTransition.EnsureInstance().TransitionTo(...)</c> -&gt; <c>SceneManager.LoadScene</c>,
    /// which throws outside real Play Mode — the same genuine EditMode/PlayMode incompatibility
    /// <see cref="MainMenuPlayModeTests"/> documents for <c>MainMenuController.OnTapToStart</c>; this
    /// suite sidesteps it the identical way, loading the REAL ArenaSelect.unity scene under REAL Play
    /// Mode. Loaded directly (not via Bootstrap.unity), so <c>GlobalState.Instance</c> is null here —
    /// <see cref="ArenaSelectController"/>'s own null-guards fall back to "Mall, index 0, always
    /// unlocked" in that case (see its OnEnable/RefreshCard), which is exactly what these tests rely
    /// on (Mall's Play button must be interactable with no GlobalState present).
    /// </summary>
    [TestFixture]
    public class ArenaSelectPlayModeTests
    {
        private const string ArenaSelectScenePath = "Assets/CapySwarm/Content/Scenes/ArenaSelect.unity";
        private const string GameScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const string MainMenuScenePath = "Assets/CapySwarm/Content/Scenes/MainMenu.unity";
        private const string SkinsShopScenePath = "Assets/CapySwarm/Content/Scenes/SkinsShop.unity";

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            if (SceneTransition.Instance != null)
                Object.Destroy(SceneTransition.Instance.gameObject);
            yield return null;
            SceneTransition.ResetForTests();

            // ArenaSelect/Game/MainMenu/SkinsShop are loaded Single below (each replaces the other) —
            // whichever is resident when this test ends is the sole loaded scene, so unloading it
            // needs the same "create a scratch scene first" dance MainMenuPlayModeTests/SceneTransitionPlayModeTests
            // use (Unity refuses to unload the very last loaded scene).
            Scene resident = SceneManager.GetSceneByPath(SkinsShopScenePath);
            if (!resident.IsValid())
                resident = SceneManager.GetSceneByPath(GameScenePath);
            if (!resident.IsValid())
                resident = SceneManager.GetSceneByPath(MainMenuScenePath);
            if (!resident.IsValid())
                resident = SceneManager.GetSceneByPath(ArenaSelectScenePath);

            if (resident.IsValid())
            {
                Scene scratch = SceneManager.CreateScene("ArenaSelectPlayModeTests_Scratch");
                SceneManager.SetActiveScene(scratch);
                yield return SceneManager.UnloadSceneAsync(resident);
            }
        }

        private IEnumerator LoadArenaSelect()
        {
            Assert.IsTrue(System.IO.File.Exists(ArenaSelectScenePath), $"ArenaSelect scene missing at {ArenaSelectScenePath} (run ArenaSelectSceneBuilder.BuildAll).");
            yield return SceneManager.LoadSceneAsync(ArenaSelectScenePath, LoadSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator PlayButton_OnUnlockedMallCard_NavigatesToGame_ForReal()
        {
            yield return LoadArenaSelect();

            var controller = Object.FindFirstObjectByType<ArenaSelectController>();
            Assert.IsNotNull(controller, "ArenaSelect.unity must contain an ArenaSelectController.");

            var card = (ArenaCard)typeof(ArenaSelectController)
                .GetField("_arenaCard", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(controller);
            Assert.IsNotNull(card, "ArenaSelectController._arenaCard must be wired.");

            var playButton = (Button)typeof(ArenaCard)
                .GetField("_playButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(card);
            Assert.IsNotNull(playButton, "ArenaCard._playButton must be wired.");
            Assert.IsTrue(playButton.interactable, "Mall (the default index-0 card with no GlobalState present) must be unlocked/playable.");

            var prevButton = (Button)typeof(ArenaSelectController)
                .GetField("_prevButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(controller);
            var nextButton = (Button)typeof(ArenaSelectController)
                .GetField("_nextButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(controller);
            Assert.IsNotNull(prevButton, "ArenaSelectController._prevButton must be wired.");
            Assert.IsNotNull(nextButton, "ArenaSelectController._nextButton must be wired.");
            Assert.IsTrue(prevButton.interactable && nextButton.interactable, "carousel arrows must start interactable.");

            playButton.onClick.Invoke();

            // clickable) for a moment after Play fires — the arrows must already be disabled by the
            // time this frame's click handler returns, closing the "fast Next/Prev + a second Play
            // during the fade overwrites GlobalState.SelectedArenaId" window BEFORE the fade even
            // starts, not just eventually.
            Assert.IsFalse(prevButton.interactable, "Play must disable the Prev arrow immediately, before the fade completes.");
            Assert.IsFalse(nextButton.interactable, "Play must disable the Next arrow immediately, before the fade completes.");

            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + 0.3f);

            Assert.AreEqual(SceneNames.Game, SceneManager.GetActiveScene().name,
                "clicking Play on the unlocked Mall card should have navigated to Game.unity for real.");
        }

        [UnityTest]
        public IEnumerator HomeTab_NavigatesBackToMainMenu_ForReal()
        {
            yield return LoadArenaSelect();

            var navBar = Object.FindFirstObjectByType<BottomNavBar>();
            Assert.IsNotNull(navBar, "ArenaSelect.unity must contain a BottomNavBar.");

            var homeButton = (Button)typeof(BottomNavBar)
                .GetField("_homeButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(navBar);
            Assert.IsNotNull(homeButton, "BottomNavBar._homeButton must be wired.");

            homeButton.onClick.Invoke();

            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + 0.3f);

            Assert.AreEqual(SceneNames.MainMenu, SceneManager.GetActiveScene().name,
                "tapping ArenaSelect's Home tab should have navigated back to MainMenu.unity for real (unlike MainMenu's own Home tab, which is a genuine no-op).");
        }

        /// own EditMode suite documents why the real proof has to live here instead).</summary>
        [UnityTest]
        public IEnumerator SkinsTab_NavigatesToSkinsShop_ForReal()
        {
            yield return LoadArenaSelect();

            var navBar = Object.FindFirstObjectByType<BottomNavBar>();
            Assert.IsNotNull(navBar, "ArenaSelect.unity must contain a BottomNavBar.");

            var skinsButton = (Button)typeof(BottomNavBar)
                .GetField("_skinsButton", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(navBar);
            Assert.IsNotNull(skinsButton, "BottomNavBar._skinsButton must be wired.");

            skinsButton.onClick.Invoke();

            yield return new WaitForSecondsRealtime(SceneTransition.FadeOutDuration + SceneTransition.FadeInDuration + 0.3f);

            Assert.AreEqual(SceneNames.SkinsShop, SceneManager.GetActiveScene().name,
                "tapping ArenaSelect's Skins tab should have navigated to SkinsShop.unity for real (earlier SkinsShop task), not stayed on ArenaSelect or shown a stub.");
        }
    }
}
