namespace CapySwarm.Tests
{
    using CapySwarm.Services;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    [TestSuite]
    public class SaveServiceTests
    {
        // --- SnapJoystickSize ---

        [TestCase]
        public void SnapJoystickSize_WellBelowSmall_ReturnsSmall()
        {
            AssertThat(SaveLogic.SnapJoystickSize(0.5f)).IsEqual(0.75f);
        }

        [TestCase]
        public void SnapJoystickSize_AtSmallValue_ReturnsSmall()
        {
            AssertThat(SaveLogic.SnapJoystickSize(0.75f)).IsEqual(0.75f);
        }

        [TestCase]
        public void SnapJoystickSize_AtSmallBoundary_ReturnsSmall()
        {
            // Boundary: <= 0.875 -> Small
            AssertThat(SaveLogic.SnapJoystickSize(0.875f)).IsEqual(0.75f);
        }

        [TestCase]
        public void SnapJoystickSize_JustAboveSmallBoundary_ReturnsMedium()
        {
            AssertThat(SaveLogic.SnapJoystickSize(0.876f)).IsEqual(1.0f);
        }

        [TestCase]
        public void SnapJoystickSize_AtMedium_ReturnsMedium()
        {
            AssertThat(SaveLogic.SnapJoystickSize(1.0f)).IsEqual(1.0f);
        }

        [TestCase]
        public void SnapJoystickSize_JustBelowLargeBoundary_ReturnsMedium()
        {
            AssertThat(SaveLogic.SnapJoystickSize(1.124f)).IsEqual(1.0f);
        }

        [TestCase]
        public void SnapJoystickSize_AtLargeBoundary_ReturnsLarge()
        {
            // Boundary: >= 1.125 -> Large
            AssertThat(SaveLogic.SnapJoystickSize(1.125f)).IsEqual(1.25f);
        }

        [TestCase]
        public void SnapJoystickSize_WellAboveLarge_ReturnsLarge()
        {
            AssertThat(SaveLogic.SnapJoystickSize(1.5f)).IsEqual(1.25f);
        }

        [TestCase]
        public void SnapJoystickSize_AtZero_ReturnsSmall()
        {
            AssertThat(SaveLogic.SnapJoystickSize(0f)).IsEqual(0.75f);
        }

        [TestCase]
        public void SnapJoystickSize_Negative_ReturnsSmall()
        {
            AssertThat(SaveLogic.SnapJoystickSize(-1f)).IsEqual(0.75f);
        }

        [TestCase]
        public void SnapJoystickSize_ExactSmallOutput_IsIdempotent()
        {
            // Snapping an already-snapped value should return the same value
            float snapped = SaveLogic.SnapJoystickSize(0.75f);
            float resnapped = SaveLogic.SnapJoystickSize(snapped);
            AssertThat(resnapped).IsEqual(snapped);
        }

        [TestCase]
        public void SnapJoystickSize_ExactLargeOutput_IsIdempotent()
        {
            float snapped = SaveLogic.SnapJoystickSize(1.25f);
            float resnapped = SaveLogic.SnapJoystickSize(snapped);
            AssertThat(resnapped).IsEqual(snapped);
        }

        [TestCase]
        public void SnapJoystickSize_ExactMediumOutput_IsIdempotent()
        {
            float snapped = SaveLogic.SnapJoystickSize(1.0f);
            float resnapped = SaveLogic.SnapJoystickSize(snapped);
            AssertThat(resnapped).IsEqual(snapped);
        }

        [TestCase]
        public void SnapJoystickSize_OnlyThreeDiscreteOutputs()
        {
            // Verify the full range maps to exactly 3 discrete values
            var outputs = new System.Collections.Generic.HashSet<float>();
            for (float v = 0f; v <= 2f; v += 0.01f)
                outputs.Add(SaveLogic.SnapJoystickSize(v));

            AssertThat(outputs.Count).IsEqual(3);
            AssertThat(outputs).Contains(0.75f);
            AssertThat(outputs).Contains(1.0f);
            AssertThat(outputs).Contains(1.25f);
        }

        // --- GamePersistentState.HighContrastMode retention: the High Contrast toggle is removed
        // from the Settings UI, but the persisted field must remain intact. The actual JSON
        // round-trip lives in SaveService (Runtime-only IO, not linked into this dotnet tier) and
        // is covered by the EditMode SaveServiceIOTests; this proves the engine-free half. ---

        [TestCase]
        public void GamePersistentState_HighContrastMode_DefaultsToFalse()
        {
            var state = new GamePersistentState();
            AssertBool(state.HighContrastMode).IsFalse();
        }

        [TestCase]
        public void GamePersistentState_HighContrastMode_RetainsAssignedValue_WithNoUIAttached()
        {
            var state = new GamePersistentState { HighContrastMode = true };
            AssertBool(state.HighContrastMode).IsTrue();
        }

        // --- NormalizeJoystickMode ---

        [TestCase]
        public void NormalizeJoystickMode_Fixed_PassesThrough()
        {
            AssertThat(SaveLogic.NormalizeJoystickMode(0)).IsEqual(0);
        }

        [TestCase]
        public void NormalizeJoystickMode_Dynamic_PassesThrough()
        {
            AssertThat(SaveLogic.NormalizeJoystickMode(1)).IsEqual(1);
        }

        [TestCase]
        public void NormalizeJoystickMode_RetiredThirdModeValue_NormalizesToDynamic()
        {
            AssertThat(SaveLogic.NormalizeJoystickMode(2)).IsEqual(1);
        }

        [TestCase]
        public void NormalizeJoystickMode_NegativeValue_NormalizesToDynamic()
        {
            AssertThat(SaveLogic.NormalizeJoystickMode(-1)).IsEqual(1);
        }

        [TestCase]
        public void NormalizeJoystickMode_LargeOutOfRangeValue_NormalizesToDynamic()
        {
            AssertThat(SaveLogic.NormalizeJoystickMode(99)).IsEqual(1);
        }
    }
}
