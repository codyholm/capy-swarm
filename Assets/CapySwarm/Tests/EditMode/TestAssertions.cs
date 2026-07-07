
using System;
using NUnit.Framework;
using UnityEngine;

namespace CapySwarm.Testing
{
    public static class Assertions
    {
        public static BoolAssert AssertBool(bool current) => new BoolAssert(current);
        public static NumberAssert<int> AssertInt(int current) => new NumberAssert<int>(current);
        public static NumberAssert<float> AssertFloat(float current) => new NumberAssert<float>(current);
        public static StringAssert AssertString(string current) => new StringAssert(current);
        public static ObjectAssert AssertThat(object current) => new ObjectAssert(current);
        public static Vector2Assert AssertVector2(Vector2 current) => new Vector2Assert(current);
        public static ExceptionAssert AssertThrown(Action action) => new ExceptionAssert(action);

        public static NumberAssert<int> AssertThat(int current) => new NumberAssert<int>(current);
        public static NumberAssert<float> AssertThat(float current) => new NumberAssert<float>(current);
        public static BoolAssert AssertThat(bool current) => new BoolAssert(current);

        public static Vector2Assert AssertThat(Vector2 current) => new Vector2Assert(current);

        public static CollectionAssert<T> AssertThat<T>(System.Collections.Generic.ICollection<T> current) => new CollectionAssert<T>(current);
    }

    /// <summary>Fluent assertions over a bool value.</summary>
    public readonly struct BoolAssert
    {
        private readonly bool _current;
        public BoolAssert(bool current) => _current = current;

        public BoolAssert IsTrue() { Assert.IsTrue(_current); return this; }
        public BoolAssert IsFalse() { Assert.IsFalse(_current); return this; }
        public BoolAssert IsEqual(bool expected) { Assert.AreEqual(expected, _current); return this; }
        public BoolAssert IsNotEqual(bool expected) { Assert.AreNotEqual(expected, _current); return this; }

        public BoolAssert OverrideFailureMessage(string message) => this;
    }

    /// <summary>Fluent assertions over a comparable number (int, float, ...).</summary>
    public readonly struct NumberAssert<T> where T : struct, IComparable<T>
    {
        private readonly T _current;
        public NumberAssert(T current) => _current = current;

        public NumberAssert<T> IsEqual(T expected) { Assert.AreEqual(expected, _current); return this; }
        public NumberAssert<T> IsNotEqual(T expected) { Assert.AreNotEqual(expected, _current); return this; }
        public NumberAssert<T> IsGreater(T expected) { Assert.That(_current, Is.GreaterThan(expected)); return this; }
        public NumberAssert<T> IsGreaterEqual(T expected) { Assert.That(_current, Is.GreaterThanOrEqualTo(expected)); return this; }
        public NumberAssert<T> IsLess(T expected) { Assert.That(_current, Is.LessThan(expected)); return this; }
        public NumberAssert<T> IsLessEqual(T expected) { Assert.That(_current, Is.LessThanOrEqualTo(expected)); return this; }
        public NumberAssert<T> IsZero() { Assert.That(_current, Is.EqualTo(default(T))); return this; }

        public NumberAssert<T> IsBetween(T from, T to)
        {
            Assert.That(_current, Is.GreaterThanOrEqualTo(from).And.LessThanOrEqualTo(to));
            return this;
        }

        public NumberAssert<T> OverrideFailureMessage(string message) => this;
    }

    /// <summary>Fluent assertions over a string value.</summary>
    public readonly struct StringAssert
    {
        private readonly string _current;
        public StringAssert(string current) => _current = current;

        public StringAssert IsEqual(string expected) { Assert.AreEqual(expected, _current); return this; }
        public StringAssert IsNotEqual(string expected) { Assert.AreNotEqual(expected, _current); return this; }
        public StringAssert IsNull() { Assert.IsNull(_current); return this; }
        public StringAssert IsNotNull() { Assert.IsNotNull(_current); return this; }
        public StringAssert IsEmpty() { Assert.IsEmpty(_current); return this; }
        public StringAssert IsNotEmpty() { Assert.IsNotEmpty(_current); return this; }
        public StringAssert Contains(string expected) { NUnit.Framework.StringAssert.Contains(expected, _current); return this; }
        public StringAssert StartsWith(string expected) { NUnit.Framework.StringAssert.StartsWith(expected, _current); return this; }
    }

    /// <summary>Fluent assertions over an arbitrary object reference.</summary>
    public readonly struct ObjectAssert
    {
        private readonly object _current;
        public ObjectAssert(object current) => _current = current;

        public ObjectAssert IsEqual(object expected) { Assert.AreEqual(expected, _current); return this; }
        public ObjectAssert IsNotEqual(object expected) { Assert.AreNotEqual(expected, _current); return this; }
        public ObjectAssert IsNull() { Assert.IsNull(_current); return this; }
        public ObjectAssert IsNotNull() { Assert.IsNotNull(_current); return this; }
        public ObjectAssert IsInstanceOf<T>() { Assert.IsInstanceOf<T>(_current); return this; }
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

    /// <summary>Fluent assertions over an arbitrary ICollection&lt;T&gt; collection.</summary>
    public readonly struct CollectionAssert<T>
    {
        private readonly System.Collections.Generic.ICollection<T> _current;
        public CollectionAssert(System.Collections.Generic.ICollection<T> current) => _current = current;

        public CollectionAssert<T> Contains(T expected)
        {
            Assert.IsTrue(System.Linq.Enumerable.Contains(_current, expected), $"Expected collection to contain {expected}.");
            return this;
        }

        public CollectionAssert<T> IsEmpty() { Assert.IsEmpty(_current); return this; }
        public CollectionAssert<T> IsNotEmpty() { Assert.IsNotEmpty(_current); return this; }
    }

    /// <summary>
    /// Fluent assertions over an exception thrown by an Action. The action is
    /// executed eagerly at construction; matchers inspect the captured exception.
    /// </summary>
    public readonly struct ExceptionAssert
    {
        private readonly Exception _thrown;

        public ExceptionAssert(Action action)
        {
            Exception caught = null;
            try { action?.Invoke(); }
            catch (Exception e) { caught = e; }
            _thrown = caught;
        }

        public ExceptionAssert IsNotNull() { Assert.IsNotNull(_thrown, "Expected an exception to be thrown."); return this; }

        public ExceptionAssert IsInstanceOf<T>()
        {
            Assert.IsNotNull(_thrown, "Expected an exception to be thrown.");
            Assert.IsInstanceOf<T>(_thrown);
            return this;
        }

        public ExceptionAssert HasMessage(string expected)
        {
            Assert.IsNotNull(_thrown, "Expected an exception to be thrown.");
            Assert.AreEqual(expected, _thrown.Message);
            return this;
        }
    }
}
