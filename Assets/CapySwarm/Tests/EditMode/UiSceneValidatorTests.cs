namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using CapySwarm.Validation;

    /// <summary>
    /// Pins UiSceneValidator.Validate() (the production logic behind
    /// validate_ui_scenes.sh's -executeMethod entry point) against the real, on-disk scene set.
    /// Deliberately does not hardcode the scene count -- that would make this test go stale every
    /// time a scene is added or removed; it asserts only that scenes were actually found (the sweep
    /// isn't silently checking zero scenes) and that none reported an error.
    /// </summary>
    [TestFixture]
    public sealed class UiSceneValidatorTests
    {
        [Test]
        public void Validate_AllScenesOnDisk_LoadWithoutErrors()
        {
            var result = UiSceneValidator.Validate();

            Assert.Greater(result.Scenes.Count, 0, "the sweep should find at least one scene under Assets/CapySwarm/Content/Scenes/.");
            Assert.AreEqual(0, result.ErrorCount,
                $"expected 0 scene errors, found {result.ErrorCount}: " +
                string.Join("; ", result.Scenes.FindAll(s => s.Error != null).ConvertAll(s => $"{s.ScenePath}: {s.Error}")));
        }
    }
}
