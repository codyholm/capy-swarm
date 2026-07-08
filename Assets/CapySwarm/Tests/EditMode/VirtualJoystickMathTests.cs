namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.UI;

    [TestFixture]
    public sealed class VirtualJoystickMathTests
    {
        private const float MaxDistance = 100f;
        private const float DeadZone = 0.1f;

        // ==================== IsInsideBase (Fixed mode gate) ====================

        [Test]
        public void IsInsideBase_FixedMode_PointInsideRadius_ReturnsTrue()
        {
            bool inside = VirtualJoystickMath.IsInsideBase(
                localPoint: new Vector2(30f, 0f), baseCenter: Vector2.zero, baseRadius: 50f,
                mode: VirtualJoystickMode.Fixed);

            Assert.IsTrue(inside);
        }

        [Test]
        public void IsInsideBase_FixedMode_PointOutsideRadius_ReturnsFalse()
        {
            bool inside = VirtualJoystickMath.IsInsideBase(
                localPoint: new Vector2(60f, 0f), baseCenter: Vector2.zero, baseRadius: 50f,
                mode: VirtualJoystickMode.Fixed);

            Assert.IsFalse(inside);
        }

        [Test]
        public void IsInsideBase_FixedMode_PointExactlyOnRadius_ReturnsTrue()
        {
            bool inside = VirtualJoystickMath.IsInsideBase(
                localPoint: new Vector2(50f, 0f), baseCenter: Vector2.zero, baseRadius: 50f,
                mode: VirtualJoystickMode.Fixed);

            Assert.IsTrue(inside);
        }

        [Test]
        public void IsInsideBase_DynamicMode_AlwaysTrue_EvenFarOutside()
        {
            bool inside = VirtualJoystickMath.IsInsideBase(
                localPoint: new Vector2(9999f, 9999f), baseCenter: Vector2.zero, baseRadius: 50f,
                mode: VirtualJoystickMode.Dynamic);

            Assert.IsTrue(inside);
        }

        [Test]
        public void IsInsideBase_FollowingMode_AlwaysTrue_EvenFarOutside()
        {
            bool inside = VirtualJoystickMath.IsInsideBase(
                localPoint: new Vector2(9999f, 9999f), baseCenter: Vector2.zero, baseRadius: 50f,
                mode: VirtualJoystickMode.Following);

            Assert.IsTrue(inside);
        }

        // ==================== ComputeUpdate: dead zone ====================

        [Test]
        public void ComputeUpdate_WithinDeadZone_DirectionIsZero()
        {
            // 5px offset over a 100px max distance = 0.05 magnitude, below the 0.1 dead zone.
            var result = VirtualJoystickMath.ComputeUpdate(
                localPoint: new Vector2(5f, 0f), center: Vector2.zero, maxDistance: MaxDistance,
                deadZone: DeadZone, mode: VirtualJoystickMode.Fixed);

            Assert.AreEqual(Vector2.zero, result.Direction);
        }

        [Test]
        public void ComputeUpdate_JustOutsideDeadZone_DirectionIsNonZero()
        {
            // 15px / 100px = 0.15 magnitude, above the 0.1 dead zone.
            var result = VirtualJoystickMath.ComputeUpdate(
                localPoint: new Vector2(15f, 0f), center: Vector2.zero, maxDistance: MaxDistance,
                deadZone: DeadZone, mode: VirtualJoystickMode.Fixed);

            Assert.AreNotEqual(Vector2.zero, result.Direction);
            Assert.AreEqual(0.15f, result.Direction.magnitude, 1e-4f);
        }

        // ==================== ComputeUpdate: normalization + direction correctness ====================

        [Test]
        public void ComputeUpdate_HalfwayToMaxDistance_DirectionMagnitudeIsHalf()
        {
            var result = VirtualJoystickMath.ComputeUpdate(
                localPoint: new Vector2(50f, 0f), center: Vector2.zero, maxDistance: MaxDistance,
                deadZone: DeadZone, mode: VirtualJoystickMode.Fixed);

            Assert.AreEqual(new Vector2(0.5f, 0f), result.Direction);
        }

        [Test]
        public void ComputeUpdate_NegativeAxis_DirectionSignMatchesInput()
        {
            var result = VirtualJoystickMath.ComputeUpdate(
                localPoint: new Vector2(0f, -70f), center: Vector2.zero, maxDistance: MaxDistance,
                deadZone: DeadZone, mode: VirtualJoystickMode.Fixed);

            Assert.AreEqual(new Vector2(0f, -0.7f), result.Direction);
        }

        // ==================== ComputeUpdate: max-distance clamp (Fixed/Dynamic — no base chase) ====================

        [Test]
        public void ComputeUpdate_FixedMode_BeyondMaxDistance_ClampsDirectionToUnitLength()
        {
            var result = VirtualJoystickMath.ComputeUpdate(
                localPoint: new Vector2(500f, 0f), center: Vector2.zero, maxDistance: MaxDistance,
                deadZone: DeadZone, mode: VirtualJoystickMode.Fixed);

            Assert.AreEqual(1f, result.Direction.magnitude, 1e-4f);
            Assert.AreEqual(Vector2.zero, result.BaseDelta, "Fixed mode never moves the base.");
        }

        [Test]
        public void ComputeUpdate_DynamicMode_BeyondMaxDistance_ClampsButNeverMovesBase()
        {
            var result = VirtualJoystickMath.ComputeUpdate(
                localPoint: new Vector2(500f, 0f), center: Vector2.zero, maxDistance: MaxDistance,
                deadZone: DeadZone, mode: VirtualJoystickMode.Dynamic);

            Assert.AreEqual(1f, result.Direction.magnitude, 1e-4f);
            Assert.AreEqual(Vector2.zero, result.BaseDelta, "Dynamic mode clamps, it doesn't chase.");
        }

        // ==================== ComputeUpdate: Following mode "chase" overflow ====================

        [Test]
        public void ComputeUpdate_FollowingMode_BeyondMaxDistance_BaseDeltaIsTheOverflow()
        {
            // 150px along +X, max 100 => clamped diff = (100,0), overflow (chase delta) = (50,0).
            var result = VirtualJoystickMath.ComputeUpdate(
                localPoint: new Vector2(150f, 0f), center: Vector2.zero, maxDistance: MaxDistance,
                deadZone: DeadZone, mode: VirtualJoystickMode.Following);

            Assert.AreEqual(new Vector2(50f, 0f), result.BaseDelta);
            Assert.AreEqual(1f, result.Direction.magnitude, 1e-4f);
            Assert.AreEqual(new Vector2(100f, 0f), result.KnobOffset);
        }

        [Test]
        public void ComputeUpdate_FollowingMode_WithinMaxDistance_NoChase()
        {
            var result = VirtualJoystickMath.ComputeUpdate(
                localPoint: new Vector2(40f, 0f), center: Vector2.zero, maxDistance: MaxDistance,
                deadZone: DeadZone, mode: VirtualJoystickMode.Following);

            Assert.AreEqual(Vector2.zero, result.BaseDelta);
            Assert.AreEqual(new Vector2(0.4f, 0f), result.Direction);
        }

        // ==================== ComputeUpdate: knob offset tracks the (possibly clamped) diff ====================

        [Test]
        public void ComputeUpdate_KnobOffset_MatchesClampedDiff_NotRawDiff()
        {
            var result = VirtualJoystickMath.ComputeUpdate(
                localPoint: new Vector2(300f, 0f), center: Vector2.zero, maxDistance: MaxDistance,
                deadZone: DeadZone, mode: VirtualJoystickMode.Fixed);

            Assert.AreEqual(new Vector2(MaxDistance, 0f), result.KnobOffset);
        }

        [Test]
        public void ComputeUpdate_OffsetCenter_DiffIsRelativeToCenter_NotOrigin()
        {
            // Center at (200,200); a touch at (250,200) is 50px right of center, not of the origin.
            var result = VirtualJoystickMath.ComputeUpdate(
                localPoint: new Vector2(250f, 200f), center: new Vector2(200f, 200f), maxDistance: MaxDistance,
                deadZone: DeadZone, mode: VirtualJoystickMode.Fixed);

            Assert.AreEqual(new Vector2(0.5f, 0f), result.Direction);
        }
    }
}
