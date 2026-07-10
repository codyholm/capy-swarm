namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Rendering;

    [TestFixture]
    public sealed class CoordinateMapTests
    {
        private const float Ppu = ViewScale.PixelsPerUnit; // 96
        private static readonly Rect Bounds = ArenaDefinition.DefaultWorldBoundsUnits; // (-50.625,-50.625,101.25,101.25)

        [Test]
        public void UnitsToPx_AtBoundsCenter_IsArenaCenterPx()
        {
            // (0,0) is the center of the centered, +Y-up bounds -> gameplay-pixel arena center.
            Vector2 px = CoordinateMap.UnitsToPx(Vector2.zero, Bounds, Ppu);
            Assert.AreEqual(4860f, px.x, 1e-2f);
            Assert.AreEqual(4860f, px.y, 1e-2f);
        }

        [Test]
        public void UnitsToPx_AtTopLeftCorner_IsPixelOrigin()
        {
            // Top-left in +Y-up/centered space is (xMin, yMax) -> gameplay-pixel (0,0) (corner-origin,
            // +Y down: the top edge maps to Y=0).
            var topLeft = new Vector2(Bounds.xMin, Bounds.yMax);
            Vector2 px = CoordinateMap.UnitsToPx(topLeft, Bounds, Ppu);
            Assert.AreEqual(0f, px.x, 1e-2f);
            Assert.AreEqual(0f, px.y, 1e-2f);
        }

        [Test]
        public void UnitsToPx_AtBottomRightCorner_IsWidthHeightPx()
        {
            var bottomRight = new Vector2(Bounds.xMax, Bounds.yMin);
            Vector2 px = CoordinateMap.UnitsToPx(bottomRight, Bounds, Ppu);
            Assert.AreEqual(Bounds.width * Ppu, px.x, 1e-1f);
            Assert.AreEqual(Bounds.height * Ppu, px.y, 1e-1f);
        }

        [Test]
        public void YAxis_IsFlippedBetweenSpaces()
        {
            // Increasing view-units Y (further "up") must DECREASE gameplay-pixel Y (closer to the
            // top, corner-origin +Y-down convention) -- the whole point of the affine map's Y term.
            Vector2 lower = CoordinateMap.UnitsToPx(new Vector2(0f, -10f), Bounds, Ppu);
            Vector2 higher = CoordinateMap.UnitsToPx(new Vector2(0f, 10f), Bounds, Ppu);
            Assert.Less(higher.y, lower.y,
                "A larger view-units Y (further up) must map to a SMALLER gameplay-pixel Y (corner-origin, +Y down).");
            // X is not flipped.
            Assert.AreEqual(lower.x, higher.x, 1e-4f);
        }

        [TestCase(0f, 0f)]
        [TestCase(25f, -15f)]
        [TestCase(-50.625f, 50.625f)]
        [TestCase(50.625f, -50.625f)]
        public void PxToUnits_IsInverseOfUnitsToPx(float unitsX, float unitsY)
        {
            var original = new Vector2(unitsX, unitsY);
            Vector2 px = CoordinateMap.UnitsToPx(original, Bounds, Ppu);
            Vector2 roundTripped = CoordinateMap.PxToUnits(px, Bounds, Ppu);

            // "Inverse" within float32 rounding slack, not bit-exact -- see class doc.
            Assert.AreEqual(original.x, roundTripped.x, 1e-4f, "X must round-trip (within float32 tolerance).");
            Assert.AreEqual(original.y, roundTripped.y, 1e-4f, "Y must round-trip (within float32 tolerance).");
        }

        [Test]
        public void UnitsToPx_ScalesWithPixelsPerUnitParameter()
        {
            // The helper is parameterized on pixelsPerUnit (not hard-coded to ViewScale.PixelsPerUnit)
            // -- callers pass ViewScale.PixelsPerUnit today, but the math itself must not assume it.
            Vector2 pxAt96 = CoordinateMap.UnitsToPx(new Vector2(1f, 1f), Bounds, 96f);
            Vector2 pxAt48 = CoordinateMap.UnitsToPx(new Vector2(1f, 1f), Bounds, 48f);
            Assert.AreEqual(pxAt96.x / 2f, pxAt48.x, 1e-3f);
            Assert.AreEqual(pxAt96.y / 2f, pxAt48.y, 1e-3f);
        }
    }
}
