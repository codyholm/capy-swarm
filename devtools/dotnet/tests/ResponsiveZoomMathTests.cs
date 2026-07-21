namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using CapySwarm.Rendering;

    [TestFixture]
    public sealed class ResponsiveZoomMathTests
    {
        private const float Tolerance = 1e-3f;

        // Mirrors FollowCamera.ApplyResponsiveZoom's formula exactly, reading the single authored
        // baseline from ResponsiveZoomMath.ReferenceOrthographicSize (the same const FollowCamera's
        // serialized field defaults to), so this suite pins the actual on-screen consequence of
        // Compute()'s two fields without needing a live Camera/MonoBehaviour.
        private static float ComputeOrthographicSize(float screenWidth, float screenHeight)
        {
            ResponsiveZoomResult result = ResponsiveZoomMath.Compute(screenWidth, screenHeight);
            return ResponsiveZoomMath.ReferenceOrthographicSize * (result.VisibleHeight / ResponsiveZoomMath.DesignHeight) / result.Zoom;
        }

        // ==================== Zoom ====================

        [Test]
        public void Compute_DesignResolution_1080x1920_ZoomIsOne()
        {
            float zoom = ResponsiveZoomMath.Compute(1080f, 1920f).Zoom;
            Assert.AreEqual(1.0f, zoom, Tolerance);
        }

        [Test]
        public void Compute_TallerPanel_1440x3120_ZoomStaysAtOne()
        {
            // scale = min(1440/1080, 3120/1920) = min(1.3333, 1.625) = 1.3333 (width-constrained);
            // visible = (1080, 2340); minDim = 1080 -> zoom = 1080/1080 = 1.0.
            float zoom = ResponsiveZoomMath.Compute(1440f, 3120f).Zoom;
            Assert.AreEqual(1.0f, zoom, Tolerance);
        }

        [Test]
        public void Compute_IPhoneClassPanel_1170x2532_ZoomStaysAtOne()
        {
            // scale = min(1170/1080, 2532/1920) = min(1.0833, 1.31875) = 1.0833 (width-constrained);
            // visible = (1080, floor(2337.23)=2337); minDim = 1080 -> zoom = 1.0.
            float zoom = ResponsiveZoomMath.Compute(1170f, 2532f).Zoom;
            Assert.AreEqual(1.0f, zoom, Tolerance);
        }

        [Test]
        public void Compute_WiderThanDesignAspect_1536x2048_ZoomRisesAboveOne()
        {
            // Design aspect (W/H) is 1080/1920 = 0.5625 (9:16). This panel's aspect is 1536/2048 =
            // 0.75 -- wider than design, so height is the constrained axis:
            // scale = min(1536/1080, 2048/1920) = min(1.4222, 1.0667) = 1.0667;
            // visible = (1440, 1920); minDim = 1440 -> zoom = 1440/1080 = 4/3 (within the clamp range).
            float zoom = ResponsiveZoomMath.Compute(1536f, 2048f).Zoom;
            Assert.AreEqual(4f / 3f, zoom, Tolerance);
        }

        [Test]
        public void Compute_SquarePanel_1920x1920_ZoomClampsToCeiling()
        {
            // scale = min(1920/1080, 1920/1920) = 1.0 (height-constrained); visible = (1920, 1920);
            // minDim = 1920 -> raw zoom = 1920/1080 = 1.7778, clamped down to the 1.35 ceiling.
            float zoom = ResponsiveZoomMath.Compute(1920f, 1920f).Zoom;
            Assert.AreEqual(ResponsiveZoomMath.MaxZoom, zoom, Tolerance);
        }

        [Test]
        public void Compute_NeverDropsZoomBelowOne_AcrossExtremeAspectRatios()
        {
            Assert.GreaterOrEqual(ResponsiveZoomMath.Compute(1f, 1f).Zoom, 1.0f);
            Assert.GreaterOrEqual(ResponsiveZoomMath.Compute(100000f, 1f).Zoom, 1.0f);
            Assert.GreaterOrEqual(ResponsiveZoomMath.Compute(1f, 100000f).Zoom, 1.0f);
            Assert.GreaterOrEqual(ResponsiveZoomMath.Compute(800f, 600f).Zoom, 1.0f);
        }

        [Test]
        public void Compute_FractionalVisibleDimension_1333x2000_FloorsZoomBeforeClamp()
        {
            float zoom = ResponsiveZoomMath.Compute(1333f, 2000f).Zoom;
            Assert.AreEqual(1279f / 1080f, zoom, 1e-4f);
        }

        // ==================== VisibleHeight (a required input to the zoom calculation) ====================

        [Test]
        public void Compute_HeightConstrainedDevice_VisibleHeightEqualsDesignHeight()
        {
            // 1536x2048 is wider than 9:16 (aspect 0.75 vs design 0.5625) -> height is the
            // stretch-constrained axis -> VisibleHeight pins exactly to DesignHeight (1920). This is
            // the "coincidence regime" where the pre-PR32-fix-cycle formula (ReferenceOrthographicSize
            // / zoom, with no height term) happened to be correct.
            float visibleHeight = ResponsiveZoomMath.Compute(1536f, 2048f).VisibleHeight;
            Assert.AreEqual(ResponsiveZoomMath.DesignHeight, visibleHeight, Tolerance);
        }

        [Test]
        public void Compute_WidthConstrainedDevice_VisibleHeightExceedsDesignHeight()
        {
            // 1170x2532 (iPhone-class) is narrower/taller than 9:16 -> width is the stretch-constrained
            // axis -> VisibleHeight EXCEEDS DesignHeight (floor(2532*12/13) = 2337 > 1920), because
            // "expand" reveals extra vertical content instead of cropping. A camera that ignores this
            // and assumes VisibleHeight == 1920 under-shows exactly this excess -- the bug.
            float visibleHeight = ResponsiveZoomMath.Compute(1170f, 2532f).VisibleHeight;
            Assert.AreEqual(2337f, visibleHeight, Tolerance);
            Assert.Greater(visibleHeight, ResponsiveZoomMath.DesignHeight);
        }

        // ==================== Composed orthographicSize (the actual camera-framing regression) ====================

        [Test]
        public void OrthographicSize_DesignResolution_1080x1920_IsReferenceSize()
        {
            float orthographicSize = ComputeOrthographicSize(1080f, 1920f);
            Assert.AreEqual(7.5f, orthographicSize, Tolerance);
        }

        [Test]
        public void OrthographicSize_TallerPanel_1440x3120_ShowsMoreThanReferenceSize()
        {
            // VisibleHeight = 2340, zoom = 1.0 -> orthographicSize = 7.5 * (2340/1920) / 1.0 = 9.140625.
            // The pre-fix formula (7.5/zoom = 7.5/1.0 = 7.5) under-showed this device by 1.640625 units
            // (157.5px of design-space content) -- exactly the missing "expand" reveal.
            float orthographicSize = ComputeOrthographicSize(1440f, 3120f);
            Assert.AreEqual(9.140625f, orthographicSize, Tolerance);
        }

        [Test]
        public void OrthographicSize_IPhoneClassPanel_1170x2532_ShowsMoreThanReferenceSize()
        {
            // VisibleHeight = floor(2337.23) = 2337, zoom = 1.0 ->
            // orthographicSize = 7.5 * (2337/1920) / 1.0 = 9.12890625.
            float orthographicSize = ComputeOrthographicSize(1170f, 2532f);
            Assert.AreEqual(9.12890625f, orthographicSize, Tolerance);
        }

        [Test]
        public void OrthographicSize_WiderThanDesignAspect_1536x2048_MatchesPreFixFormula()
        {
            // Height-constrained "coincidence regime": VisibleHeight == DesignHeight, so the composed
            // formula reduces to the simpler ReferenceOrthographicSize/zoom = 7.5/1.3333 = 5.625 -- this
            // device's framing is UNCHANGED by the fix, confirming no regression there.
            float orthographicSize = ComputeOrthographicSize(1536f, 2048f);
            Assert.AreEqual(5.625f, orthographicSize, Tolerance);
        }

        [Test]
        public void OrthographicSize_SquarePanel_1920x1920_ClampedZoomStillReducesToSimpleForm()
        {
            // Height-constrained (VisibleHeight == DesignHeight == 1920) with the zoom ceiling-clamped
            // to 1.35 -> orthographicSize = 7.5 * 1 / 1.35 = 5.5556.
            float orthographicSize = ComputeOrthographicSize(1920f, 1920f);
            Assert.AreEqual(ResponsiveZoomMath.ReferenceOrthographicSize / 1.35f, orthographicSize, Tolerance);
        }
    }
}
