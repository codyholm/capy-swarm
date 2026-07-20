namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.UI;

    /// <summary>
    /// Pure geometry tests for <see cref="JoystickNudgeMath.ComputeNudge"/> (the Dynamic-mode
    /// edge-nudge helper). Needs no Canvas/EventSystem/GameObject: everything is plain Vector2/Rect
    /// math.
    /// </summary>
    [TestFixture]
    public sealed class JoystickNudgeMathTests
    {
        private static readonly Rect SafeRect = new Rect(0f, 0f, 1080f, 1920f);

        [Test]
        public void ComputeNudge_OriginWellInsideSafeRect_ReturnsZero()
        {
            Vector2 nudge = JoystickNudgeMath.ComputeNudge(new Vector2(540f, 300f), 64f, SafeRect);

            Assert.AreEqual(Vector2.zero, nudge);
        }

        [Test]
        public void ComputeNudge_OriginTouchingSafeRectBoundary_ReturnsZero()
        {
            // Base square exactly spans [0,128] on X -- boundary-inclusive, no nudge needed.
            Vector2 nudge = JoystickNudgeMath.ComputeNudge(new Vector2(64f, 300f), 64f, SafeRect);

            Assert.AreEqual(Vector2.zero, nudge);
        }

        [Test]
        public void ComputeNudge_OriginPastLeftEdge_NudgesPositiveX()
        {
            // Base square's left edge would sit at -20 (origin 44 - halfExtent 64); must nudge +20 to reach xMin=0.
            Vector2 nudge = JoystickNudgeMath.ComputeNudge(new Vector2(44f, 300f), 64f, SafeRect);

            Assert.AreEqual(20f, nudge.x, 1e-4f);
            Assert.AreEqual(0f, nudge.y);
        }

        [Test]
        public void ComputeNudge_OriginPastRightEdge_NudgesNegativeX()
        {
            // Base square's right edge would sit at 1090 (origin 1026 + halfExtent 64); must nudge -10 to reach xMax=1080.
            Vector2 nudge = JoystickNudgeMath.ComputeNudge(new Vector2(1026f, 300f), 64f, SafeRect);

            Assert.AreEqual(-10f, nudge.x, 1e-4f);
            Assert.AreEqual(0f, nudge.y);
        }

        [Test]
        public void ComputeNudge_OriginPastBottomEdge_NudgesPositiveY()
        {
            Vector2 nudge = JoystickNudgeMath.ComputeNudge(new Vector2(540f, 30f), 64f, SafeRect);

            Assert.AreEqual(0f, nudge.x);
            Assert.AreEqual(34f, nudge.y, 1e-4f);
        }

        [Test]
        public void ComputeNudge_OriginPastTopEdge_NudgesNegativeY()
        {
            Vector2 nudge = JoystickNudgeMath.ComputeNudge(new Vector2(540f, 1900f), 64f, SafeRect);

            Assert.AreEqual(0f, nudge.x);
            Assert.AreEqual(-44f, nudge.y, 1e-4f);
        }

        [Test]
        public void ComputeNudge_OriginPastBottomLeftCorner_NudgesBothAxes()
        {
            Vector2 nudge = JoystickNudgeMath.ComputeNudge(new Vector2(20f, 10f), 64f, SafeRect);

            Assert.AreEqual(44f, nudge.x, 1e-4f);
            Assert.AreEqual(54f, nudge.y, 1e-4f);
        }

        [Test]
        public void ComputeNudge_ZeroHalfExtent_NeverNudgesInsideRect()
        {
            Vector2 nudge = JoystickNudgeMath.ComputeNudge(new Vector2(540f, 300f), 0f, SafeRect);

            Assert.AreEqual(Vector2.zero, nudge);
        }
    }
}
