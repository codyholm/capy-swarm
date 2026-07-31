using UnityEngine;
using NUnit.Framework;

namespace CapySwarm.Testing
{
    /// <summary>UnityEngine-backed Vector2 assertion entry points.</summary>
    public static partial class Assertions
    {
        public static Vector2Assert AssertVector2(Vector2 current) => new Vector2Assert(current);

        // Keep Vector2 matching on the type-specific fluent assertion.
        public static Vector2Assert AssertThat(Vector2 current) => new Vector2Assert(current);
    }

    /// <summary>Fluent assertions over a Vector2 value.</summary>
    public readonly struct Vector2Assert
    {
        private readonly Vector2 _current;
        public Vector2Assert(Vector2 current) => _current = current;

        public Vector2Assert IsEqual(Vector2 expected) { Assert.AreEqual(expected, _current); return this; }
        public Vector2Assert IsNotEqual(Vector2 expected) { Assert.AreNotEqual(expected, _current); return this; }

        public Vector2Assert IsEqualApprox(Vector2 expected, float tolerance = 1e-4f)
        {
            Assert.AreEqual(expected.x, _current.x, tolerance);
            Assert.AreEqual(expected.y, _current.y, tolerance);
            return this;
        }
    }
}
