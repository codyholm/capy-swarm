namespace CapySwarm.Tests
{
    using NUnit.Framework;
    using UnityEngine;
    using CapySwarm.UI;

    /// <summary>
    /// <see cref="CircularHitFilter"/> pins the "rectangular raycast target behaves as a circle"
    /// contract without needing a live Canvas/EventSystem: an unparented, identity-transform
    /// RectTransform resolves screen points directly onto its own local space, matching the same
    /// technique <c>VirtualJoystickSettingsTests.SimulatePointerDown</c> uses.
    /// </summary>
    [TestFixture]
    public sealed class CircularHitFilterTests
    {
        private GameObject _go;
        private CircularHitFilter _filter;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("FixedSurface", typeof(RectTransform));
            var rt = (RectTransform)_go.transform;
            rt.sizeDelta = new Vector2(128f, 128f);
            _filter = _go.AddComponent<CircularHitFilter>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        [Test]
        public void Center_IsValid()
        {
            Assert.IsTrue(_filter.IsRaycastLocationValid(Vector2.zero, null));
        }

        [Test]
        public void PointInsideInscribedCircle_IsValid()
        {
            // 40px from center, well inside the 64px inscribed-circle radius.
            Assert.IsTrue(_filter.IsRaycastLocationValid(new Vector2(40f, 0f), null));
        }

        [Test]
        public void PointExactlyOnInscribedCircleRadius_IsValid()
        {
            // Boundary inclusive (CircularHitFilter's doc comment).
            Assert.IsTrue(_filter.IsRaycastLocationValid(new Vector2(64f, 0f), null));
        }

        [Test]
        public void PointJustOutsideInscribedCircle_IsRejected()
        {
            Assert.IsFalse(_filter.IsRaycastLocationValid(new Vector2(65f, 0f), null));
        }

        [Test]
        public void PointInsideRectCornerButOutsideInscribedCircle_IsRejected()
        {
            // (60,60) is inside the 128x128 rect (corner at 64,64) but outside the inscribed circle
            // -- exactly the case CircularHitFilter exists to reject (the old rectangular bounds).
            Assert.IsFalse(_filter.IsRaycastLocationValid(new Vector2(60f, 60f), null));
        }

        [Test]
        public void PointOnDiagonalWithinRadius_IsValid()
        {
            // (45.25, 45.25) has magnitude ~64 (just under), inside the inscribed circle.
            Assert.IsTrue(_filter.IsRaycastLocationValid(new Vector2(45.2f, 45.2f), null));
        }
    }
}
