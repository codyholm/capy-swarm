namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// The project had ZERO <see cref="AudioListener"/> anywhere — both scene
    /// builders use <c>NewSceneSetup.EmptyScene</c>, which omits Unity's default camera+listener, so
    /// every <c>AudioManager.PlaySFX</c>/<c>PlayBackgroundMusic</c> call was silent in any real build
    /// despite the audio pipeline passing its own tests (none of which exercise actual
    /// playback headlessly — see <see cref="AudioManagerTests"/>'s class doc). <c>GameSceneBuilder</c>
    /// now adds one to the FollowCamera GameObject. This guard catches both regressions: dropping it
    /// back to zero, AND a future duplicate (Unity logs "There are 2 audio listeners in the scene"
    /// and audio becomes undefined/flaky, which is just as broken as zero for players).
    ///
    /// The real boot-handoff pair is now Bootstrap.unity + MainMenu.unity (BootstrapLoader hands off
    /// into MainMenu.unity, briefly co-resident) — Bootstrap.unity itself carries no Camera/AudioListener
    /// at all (GlobalState/AudioManager/BootstrapLoader only), so it never has a meaningful "exactly
    /// one" count in isolation; the sum with whatever it hands off to is the real invariant. Game.unity
    /// is NO LONGER part of that handoff (previously the boot target) — it's now reached only via
    /// ArenaSelect's Play button, a standalone Single-mode destination like MainMenu/ArenaSelect
    /// themselves, so it gets its own isolated check instead of being folded into the Boot sum.
    /// Folding two DIFFERENT standalone destinations' scenes into one additive sum would be WRONG:
    /// their cameras would sum to 2, which reads as a real duplicate-listener bug even though the two
    /// scenes are never simultaneously loaded in an actual session (same reasoning originally
    /// established for MainMenu vs Game, now reapplied post-flip).
    /// </summary>
    [TestFixture]
    public sealed class AudioListenerGuardTests
    {
        private static readonly string[] BootAndMainMenuScenePaths =
        {
            "Assets/CapySwarm/Content/Scenes/Bootstrap.unity",
            "Assets/CapySwarm/Content/Scenes/MainMenu.unity",
        };

        private const string GameScenePath = "Assets/CapySwarm/Content/Scenes/Game.unity";
        private const string ArenaSelectScenePath = "Assets/CapySwarm/Content/Scenes/ArenaSelect.unity";

        /// <summary>MainMenu.unity replaces Game.unity as Bootstrap's real hand-off
        /// destination — see class doc.</summary>
        [Test]
        public void ExactlyOneEnabledAudioListener_AcrossBootstrapAndMainMenuScenes()
        {
            AssertExactlyOneEnabledListener(BootAndMainMenuScenePaths,
                "expected exactly one enabled AudioListener across Bootstrap.unity + MainMenu.unity " +
                "(zero = silent audio in every build; more than one = Unity's own duplicate-listener warning).");
        }

        /// <summary>Game.unity is no longer part of the boot hand-off (see class doc) — it's
        /// now a standalone Single-mode destination reached from ArenaSelect's Play button, the same
        /// kind of arrival MainMenu.unity/ArenaSelect.unity already get their own isolated check for.
        /// Without this, Game.unity's own listener invariant would have silently lost coverage when it
        /// dropped out of the Boot+Game sum.</summary>
        [Test]
        public void ExactlyOneEnabledAudioListener_InGameSceneAlone()
        {
            AssertExactlyOneEnabledListener(new[] { GameScenePath },
                "expected exactly one enabled AudioListener in Game.unity on its own " +
                "(zero = silent audio during a round; more than one = Unity's own duplicate-listener warning).");
        }

        /// <summary>MainMenu.unity is ALSO reached as a standalone Single-mode
        /// destination outside the boot chain (ArenaSelect's/SkinsShop's Home tab) — Single-mode
        /// loads fully replace whatever came before, so its own listener count must hold in isolation
        /// regardless of how the player arrived.</summary>
        [Test]
        public void ExactlyOneEnabledAudioListener_InMainMenuSceneAlone()
        {
            AssertExactlyOneEnabledListener(new[] { "Assets/CapySwarm/Content/Scenes/MainMenu.unity" },
                "expected exactly one enabled AudioListener in MainMenu.unity on its own " +
                "(zero = silent audio when the player is on the menu; more than one = Unity's own duplicate-listener warning).");
        }

        /// <summary>ArenaSelect.unity is the same kind of
        /// standalone Single-mode destination MainMenu.unity is (see class doc), reached via
        /// <c>SceneTransition.TransitionTo</c> and never co-resident with Bootstrap/Game/MainMenu in a
        /// real session, so it gets its own isolated check too.</summary>
        [Test]
        public void ExactlyOneEnabledAudioListener_InArenaSelectSceneAlone()
        {
            AssertExactlyOneEnabledListener(new[] { ArenaSelectScenePath },
                "expected exactly one enabled AudioListener in ArenaSelect.unity on its own " +
                "(zero = silent audio when the player is choosing an arena; more than one = Unity's own duplicate-listener warning).");
        }

        private static void AssertExactlyOneEnabledListener(string[] scenePaths, string message)
        {
            var openedScenes = new List<Scene>();
            try
            {
                int enabledListenerCount = 0;
                foreach (string path in scenePaths)
                {
                    Assert.IsTrue(System.IO.File.Exists(path), $"scene missing at {path}.");
                    Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    openedScenes.Add(scene);

                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
                        {
                            if (listener.enabled && listener.gameObject.activeInHierarchy)
                                enabledListenerCount++;
                        }
                    }
                }

                Assert.AreEqual(1, enabledListenerCount, message);
            }
            finally
            {
                for (int i = openedScenes.Count - 1; i >= 0; i--)
                {
                    if (openedScenes[i].IsValid())
                        EditorSceneManager.CloseScene(openedScenes[i], removeScene: true);
                }
            }
        }
    }
}
