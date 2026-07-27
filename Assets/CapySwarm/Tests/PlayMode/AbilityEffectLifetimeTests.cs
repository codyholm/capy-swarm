using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CapySwarm.Game.Abilities;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Frame-driven coverage for <see cref="AbilityEffectLifetime"/>. These tests stay in
    /// PlayMode because their assertions depend on yielded time and frame progression.
    /// </summary>
    [TestFixture]
    public sealed class AbilityEffectLifetimeTests
    {
        private GameObject _container;
        private GameObject _prefabA;

        [SetUp]
        public void SetUp()
        {
            _container = new GameObject("PoolTestContainer");
            _prefabA = new GameObject("PrefabA");
            _prefabA.SetActive(false);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_container);
            Object.Destroy(_prefabA);
        }

        [UnityTest]
        public IEnumerator AbilityEffectLifetime_SelfReleasesToPoolAfterConfiguredDuration()
        {
            var pool = new AbilityEffectPool();
            pool.SetContainer(_container.transform);

            GameObject instance = pool.Acquire(_prefabA, Vector3.zero, Quaternion.identity);
            var lifetime = instance.AddComponent<AbilityEffectLifetime>();
            lifetime.Begin(pool, 0.05f);

            Assert.AreEqual(1, pool.ActiveCount(_prefabA));

            yield return new WaitForSeconds(0.2f);

            Assert.IsFalse(instance.activeSelf, "AbilityEffectLifetime must self-release once its lifetime elapses.");
            Assert.AreEqual(0, pool.ActiveCount(_prefabA));
        }

        [UnityTest]
        public IEnumerator AbilityEffectLifetime_ReleaseNow_IsIdempotentAndPreemptsTheTimer()
        {
            var pool = new AbilityEffectPool();
            pool.SetContainer(_container.transform);

            GameObject instance = pool.Acquire(_prefabA, Vector3.zero, Quaternion.identity);
            var lifetime = instance.AddComponent<AbilityEffectLifetime>();
            lifetime.Begin(pool, 60f); // long enough that only ReleaseNow could free it during this test

            lifetime.ReleaseNow();
            Assert.IsFalse(instance.activeSelf);
            Assert.AreEqual(0, pool.ActiveCount(_prefabA));

            Assert.DoesNotThrow(() => lifetime.ReleaseNow()); // idempotent second call

            yield return null;
            Assert.IsFalse(instance.activeSelf, "a preempted release must not be reversed by the natural timeout tick.");
        }
    }
}
