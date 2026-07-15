namespace CapySwarm.Tests
{
    using System.Linq;
    using NUnit.Framework;
    using UnityEditor;
    using CapySwarm.Editor.Build;

    /// <summary>
    /// Pins the FULL <c>EditorBuildSettings.scenes</c> list to the shipped flow
    /// (Bootstrap -&gt; MainMenu -&gt; ArenaSelect -&gt; SkinsShop -&gt; Game), not just each
    /// scene's individual presence. The per-scene <c>*SceneTests.IsRegisteredInBuildSettings</c> tests
    /// (Skins Shop/ArenaSelect) already assert PRESENCE; this fixture is the one place that asserts
    /// ORDER + COMPLETENESS against <see cref="BuildSceneList.CanonicalScenePaths"/>, the single source
    /// of truth <see cref="BuildScripts"/> resets the list to before every real build.
    /// </summary>
    [TestFixture]
    public sealed class BuildSceneListTests
    {
        [Test]
        public void EditorBuildSettings_MatchesCanonicalOrderExactly()
        {
            string[] actual = EditorBuildSettings.scenes.Select(s => s.path).ToArray();
            CollectionAssert.AreEqual(BuildSceneList.CanonicalScenePaths, actual,
                "EditorBuildSettings.scenes must match the shipped flow order exactly " +
                "(Bootstrap -> MainMenu -> ArenaSelect -> SkinsShop -> Game). " +
                "Run BuildSceneList.ApplyCanonicalOrder if it has drifted.");
        }

        [Test]
        public void EditorBuildSettings_EveryCanonicalSceneIsEnabled()
        {
            foreach (var scene in EditorBuildSettings.scenes)
                Assert.IsTrue(scene.enabled, $"{scene.path} must be enabled in EditorBuildSettings.");
        }
    }
}
