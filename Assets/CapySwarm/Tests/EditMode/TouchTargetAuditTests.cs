namespace CapySwarm.Tests
{
    using System.Linq;
    using NUnit.Framework;
    using CapySwarm.Validation;

    /// <summary>
    /// Touch targets must be ≥44px at reference resolution, kept as a permanent audit: this
    /// pins TouchTargetAudit.Validate() (the production logic
    /// behind AssetAudit's own 6th check) against the real, on-disk scene/prefab set. Mirrors
    /// UiSceneValidatorTests' convention exactly: deliberately does not hardcode the checked-control
    /// count (that would go stale every time a Button/Toggle/Slider/TMP_Dropdown is added or removed),
    /// only that the sweep actually found controls to check and that none violate the minimum.
    /// </summary>
    [TestFixture]
    public sealed class TouchTargetAuditTests
    {
        [Test]
        public void Validate_AllScenesAndPrefabsOnDisk_HaveNoUndersizedTouchTargets()
        {
            var result = TouchTargetAudit.Validate();

            Assert.Greater(result.Checked, 0, "the sweep should find at least one interactive Selectable across scenes/prefabs.");
            Assert.AreEqual(0, result.Violations.Count,
                $"expected 0 undersized touch targets, found {result.Violations.Count}: " +
                string.Join("; ", result.Violations.Select(v => v.ToString())));
        }
    }
}
