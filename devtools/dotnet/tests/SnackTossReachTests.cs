namespace CapySwarm.Tests
{
    using System;
    using System.Collections.Generic;
    using NUnit.Framework;
    using CapySwarm.Game;
    using CapySwarm.Rendering;
    using CapySwarm.Types;

    /// <summary>
    /// Pins Snack Toss's authored throw reach (<see cref="AbilityCatalog.SnackTossReachPx"/>) to the
    /// camera framing it was derived from rather than to its literal value: every tier must throw the
    /// same distance, and that distance must clear the worst-case on-screen corner a centred player
    /// can see. The corner is recomputed here from the live framing constants
    /// (<see cref="ResponsiveZoomMath"/> plus the pixels-per-unit convention), so retuning the framing
    /// without revisiting the reach fails this suite instead of silently reintroducing the "snack
    /// vanishes partway to an enemy visible near the screen edge" defect.
    /// </summary>
    [TestFixture]
    public sealed class SnackTossReachTests
    {
        /// <summary>
        /// The value of <c>ViewScale.PixelsPerUnit</c>, restated here because <c>ViewScale</c> lives in
        /// the engine-coupled runtime assembly and is unreachable from this engine-free tier. It is the
        /// single gameplay-pixels-per-world-unit convention both the framing math and the authored
        /// reach are expressed against. Because it is a copy, this suite guards the reach against a
        /// change in the CAMERA framing, not against a change to the pixels-per-unit convention
        /// itself -- that one is fixed by sprite import settings and is not a tuning knob.
        /// </summary>
        private const float PixelsPerUnit = 96f;

        private const float TallPanelWidth = 1080f;
        private const float TallPanelHeight = 2640f;

        [Test]
        public void EverySnackTossTier_ThrowsTheSameAuthoredReach()
        {
            IReadOnlyList<AbilityTierDefinition> tiers = SnackTossTiers();

            Assert.AreEqual(5, tiers.Count, "Snack Toss must author a reach for all five tiers.");
            for (int i = 0; i < tiers.Count; i++)
            {
                Assert.AreEqual(
                    AbilityCatalog.SnackTossReachPx,
                    tiers[i].ProjectileRangePx,
                    $"tier {tiers[i].Tier} must throw the one authored reach -- no tier may fall short of another.");
            }
        }

        [Test]
        public void AuthoredReach_ClearsTheWorstCaseOnScreenCorner()
        {
            float tallCornerPx = OnScreenCornerPx(TallPanelWidth, TallPanelHeight);
            float designCornerPx = OnScreenCornerPx(ResponsiveZoomMath.DesignWidth, ResponsiveZoomMath.DesignHeight);

            Assert.Greater(
                tallCornerPx,
                designCornerPx,
                "the tall width-constrained panel must be the worst case -- if it is not, this test is measuring the wrong corner.");
            Assert.Greater(
                AbilityCatalog.SnackTossReachPx,
                tallCornerPx,
                "the authored reach must clear the furthest on-screen corner, so an enemy visible near the screen edge is reachable on every supported aspect.");
        }

        [Test]
        public void EverySnackTossTier_DerivesAPositiveFiniteFlightTime()
        {
            IReadOnlyList<AbilityTierDefinition> tiers = SnackTossTiers();
            float firstFlightSeconds = 0f;

            for (int i = 0; i < tiers.Count; i++)
            {
                AbilityTierDefinition tier = tiers[i];
                Assert.Greater(tier.ProjectileSpeed, 0f, $"tier {tier.Tier} must carry a positive projectile speed.");

                float flightSeconds = tier.ProjectileRangePx / tier.ProjectileSpeed;

                Assert.AreEqual(
                    AbilityCatalog.SnackTossReachPx / tier.ProjectileSpeed,
                    flightSeconds,
                    1e-4f,
                    $"tier {tier.Tier}'s flight time must derive from the authored reach and its own speed.");
                Assert.Greater(flightSeconds, 0f, $"tier {tier.Tier} must fly for a positive time.");
                Assert.IsFalse(float.IsNaN(flightSeconds) || float.IsInfinity(flightSeconds),
                    $"tier {tier.Tier}'s flight time must be finite.");

                if (i == 0)
                    firstFlightSeconds = flightSeconds;
                else
                    Assert.AreEqual(firstFlightSeconds, flightSeconds, 1e-4f,
                        $"tier {tier.Tier} must stay airborne as long as every other tier.");
            }
        }

        /// <summary>
        /// Distance in gameplay pixels from a centred player to the furthest visible screen corner on
        /// one panel size. Half-height comes from the camera formula the follow camera applies
        /// (reference size scaled by the stretch-normalized visible height, divided by the zoom clamp);
        /// half-width stays pinned to the design width by the "expand" fit, which is what keeps a
        /// phone's horizontal extent constant while its vertical extent grows with aspect.
        /// </summary>
        private static float OnScreenCornerPx(float screenWidth, float screenHeight)
        {
            ResponsiveZoomResult fit = ResponsiveZoomMath.Compute(screenWidth, screenHeight);

            float halfHeightUnits = ResponsiveZoomMath.ReferenceOrthographicSize
                * (fit.VisibleHeight / ResponsiveZoomMath.DesignHeight)
                / fit.Zoom;
            float halfWidthUnits = ResponsiveZoomMath.ReferenceOrthographicSize
                * (ResponsiveZoomMath.DesignWidth / ResponsiveZoomMath.DesignHeight);

            float halfHeightPx = halfHeightUnits * PixelsPerUnit;
            float halfWidthPx = halfWidthUnits * PixelsPerUnit;

            return MathF.Sqrt((halfWidthPx * halfWidthPx) + (halfHeightPx * halfHeightPx));
        }

        private static IReadOnlyList<AbilityTierDefinition> SnackTossTiers()
        {
            Assert.IsTrue(AbilityCatalog.Definitions.TryGetValue(AbilityId.SnackToss, out AbilityDefinition definition),
                "Snack Toss must be present in the ability catalog.");
            Assert.IsNotNull(definition.Tiers, "Snack Toss must author tiers.");
            return definition.Tiers;
        }
    }
}
