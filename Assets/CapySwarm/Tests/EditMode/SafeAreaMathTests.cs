namespace CapySwarm.Tests
{
    using CapySwarm.Testing;
    using CapySwarm.UI;
    using UnityEngine;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;

    // SafeAreaMath stays independent of live Screen and RectTransform state so inset conversion can
    // be verified deterministically in EditMode.
    [TestSuite]
    public class SafeAreaMathTests
    {
        [TestCase]
        public void ComputeInsets_FullBleedSafeArea_IsAllZero()
        {
            var insets = SafeAreaMath.ComputeInsets(new Rect(0, 0, 1080, 1920), 1080, 1920, 1f);
            AssertFloat(insets.Left).IsEqual(0f);
            AssertFloat(insets.Right).IsEqual(0f);
            AssertFloat(insets.Top).IsEqual(0f);
            AssertFloat(insets.Bottom).IsEqual(0f);
        }

        [TestCase]
        public void ComputeInsets_CanvasScaleFactorOne_PreservesPixelInsets()
        {
            // Simulated notched-iPhone-style safe area: 60px cut off the top (notch), 34px off the
            // bottom (home indicator), full width available.
            var safeArea = new Rect(0, 34, 1080, 1920 - 60 - 34);
            var insets = SafeAreaMath.ComputeInsets(safeArea, 1080, 1920, 1f);

            AssertFloat(insets.Left).IsEqual(0f);
            AssertFloat(insets.Right).IsEqual(0f);
            AssertFloat(insets.Bottom).IsEqual(34f);
            AssertFloat(insets.Top).IsEqual(60f);
        }

        [TestCase]
        public void ComputeInsets_CanvasScaleFactorGreaterThanOne_ShrinksInsetsToCanvasUnits()
        {
            var safeArea = new Rect(20, 34, 1080 - 20 - 40, 1920 - 34 - 60);
            var insets = SafeAreaMath.ComputeInsets(safeArea, 1080, 1920, 2f);

            AssertFloat(insets.Left).IsEqual(10f);
            AssertFloat(insets.Right).IsEqual(20f);
            AssertFloat(insets.Bottom).IsEqual(17f);
            AssertFloat(insets.Top).IsEqual(30f);
        }

        [TestCase]
        public void ComputeInsets_FractionalCanvasScaleFactor_ExpandsInsetsToCanvasUnits()
        {
            var safeArea = new Rect(20, 34, 1080 - 20 - 40, 1920 - 34 - 60);
            var insets = SafeAreaMath.ComputeInsets(safeArea, 1080, 1920, 0.5f);

            AssertFloat(insets.Left).IsEqual(40f);
            AssertFloat(insets.Right).IsEqual(80f);
            AssertFloat(insets.Bottom).IsEqual(68f);
            AssertFloat(insets.Top).IsEqual(120f);
        }

        [TestCase]
        public void ComputeInsets_NeverGoesNegative_EvenWithAnOversizedSafeArea()
        {
            // Defensive: a safeArea rect that (incorrectly) exceeds the screen bounds must not produce
            // negative insets that would flip a RectTransform's offsetMin/Max past offsetMax/Min.
            var insets = SafeAreaMath.ComputeInsets(new Rect(-10, -10, 1200, 2000), 1080, 1920, 1f);
            AssertFloat(insets.Left).IsEqual(0f);
            AssertFloat(insets.Bottom).IsEqual(0f);
            AssertFloat(insets.Right).IsEqual(0f);
            AssertFloat(insets.Top).IsEqual(0f);
        }

        [TestCase]
        public void ApplyInsets_AddsOnTopOfExistingBasePadding_DoesNotReplaceIt()
        {
            var baseMin = new Vector2(20f, 10f);
            var baseMax = new Vector2(-20f, -10f);
            var insets = new SafeAreaMath.Insets { Left = 5f, Right = 5f, Top = 60f, Bottom = 34f };

            var (offsetMin, offsetMax) = SafeAreaMath.ApplyInsets(baseMin, baseMax, insets);

            AssertFloat(offsetMin.x).IsEqual(25f);
            AssertFloat(offsetMin.y).IsEqual(44f);
            AssertFloat(offsetMax.x).IsEqual(-25f);
            AssertFloat(offsetMax.y).IsEqual(-70f);
        }

        [TestCase]
        public void ApplyInsets_ZeroInsets_LeavesBasePaddingUnchanged()
        {
            var baseMin = new Vector2(20f, 10f);
            var baseMax = new Vector2(-20f, -10f);
            var (offsetMin, offsetMax) = SafeAreaMath.ApplyInsets(baseMin, baseMax, default);

            AssertFloat(offsetMin.x).IsEqual(baseMin.x);
            AssertFloat(offsetMin.y).IsEqual(baseMin.y);
            AssertFloat(offsetMax.x).IsEqual(baseMax.x);
            AssertFloat(offsetMax.y).IsEqual(baseMax.y);
        }
    }
}
