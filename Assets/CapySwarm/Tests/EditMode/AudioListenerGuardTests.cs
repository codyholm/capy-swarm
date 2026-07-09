namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// builders use <c>NewSceneSetup.EmptyScene</c>, which omits Unity's default camera+listener, so
    /// every <c>AudioManager.PlaySFX</c>/<c>PlayBackgroundMusic</c> call was silent in any real build
    /// playback headlessly — see <see cref="AudioManagerTests"/>'s class doc). <c>GameSceneBuilder</c>
    /// now adds one to the FollowCamera GameObject. This guard catches both regressions: dropping it
    /// back to zero, AND a future duplicate (Unity logs "There are 2 audio listeners in the scene"
    /// and audio becomes undefined/flaky, which is just as broken as zero for players).
    /// </summary>
    [TestFixture]
    public sealed class AudioListenerGuardTests
    {
        private static readonly string[] ScenePaths =
        {
            "Assets/CapySwarm/Content/Scenes/Bootstrap.unity",
            "Assets/CapySwarm/Content/Scenes/Game.unity",
        };

        [Test]
        public void ExactlyOneEnabledAudioListener_AcrossBootstrapAndGameScenes()
        {
            var openedScenes = new List<Scene>();
            try
            {
                int enabledListenerCount = 0;
                foreach (string path in ScenePaths)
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

                Assert.AreEqual(1, enabledListenerCount,
                    "expected exactly one enabled AudioListener across Bootstrap.unity + Game.unity " +
                    "(zero = silent audio in every build; more than one = Unity's own duplicate-listener warning).");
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
