using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CapySwarm.Game.Abilities;

namespace CapySwarm.Tests
{
    /// <summary>
    /// Acquire/Release/ReleaseAll/ActiveCount shape, keyed by prefab reference instead of a fixed
    /// enum — see the class doc) and <see cref="AbilityEffectLifetime"/> (the self-releasing timer
    /// that replaces AbilitySystem's now-implemented FreeProjectileVisual/FreeEffectVisual bodies).
    /// Exercised directly (no Game scene needed) since both are plain runtime objects.
    /// </summary>
    [TestFixture]
    public sealed class AbilityEffectPoolTests
    {
        private GameObject _container;
        private GameObject _prefabA;
        private GameObject _prefabB;

        [SetUp]
        public void SetUp()
        {
            _container = new GameObject("PoolTestContainer");
            _prefabA = new GameObject("PrefabA");
            _prefabA.SetActive(false);
            _prefabB = new GameObject("PrefabB");
            _prefabB.SetActive(false);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_container);
            Object.Destroy(_prefabA);
            Object.Destroy(_prefabB);
        }

        [Test]
        public void Acquire_InstantiatesActiveInstanceParentedUnderContainer()
        {
            var pool = new AbilityEffectPool();
            pool.SetContainer(_container.transform);

            GameObject instance = pool.Acquire(_prefabA, new Vector3(1f, 2f, 0f), Quaternion.identity);

            Assert.IsNotNull(instance);
            Assert.IsTrue(instance.activeSelf, "an acquired instance must be active.");
            Assert.AreEqual(_container.transform, instance.transform.parent);
            Assert.AreEqual(new Vector3(1f, 2f, 0f), instance.transform.position);
            Assert.AreEqual(1, pool.ActiveCount(_prefabA));
            Assert.AreEqual(0, pool.ActiveCount(_prefabB));
        }

        [Test]
        public void Release_DeactivatesAndMakesInstanceAvailableForReuse()
        {
            var pool = new AbilityEffectPool();
            pool.SetContainer(_container.transform);

            GameObject first = pool.Acquire(_prefabA, Vector3.zero, Quaternion.identity);
            pool.Release(first);

            Assert.IsFalse(first.activeSelf, "a released instance must be deactivated.");
            Assert.AreEqual(0, pool.ActiveCount(_prefabA));

            GameObject second = pool.Acquire(_prefabA, Vector3.zero, Quaternion.identity);

            Assert.AreSame(first, second, "a released instance must be RENTED again rather than re-instantiated.");
        }

        [Test]
        public void Release_IsNoOpForAnAlreadyReleasedOrForeignInstance()
        {
            var pool = new AbilityEffectPool();
            pool.SetContainer(_container.transform);

            GameObject instance = pool.Acquire(_prefabA, Vector3.zero, Quaternion.identity);
            pool.Release(instance);

            Assert.DoesNotThrow(() => pool.Release(instance)); // double release
            Assert.DoesNotThrow(() => pool.Release(null));

            var foreign = new GameObject("Foreign"); // never acquired from this pool
            Assert.DoesNotThrow(() => pool.Release(foreign));
            Object.Destroy(foreign);
        }

        [Test]
        public void ReleaseAll_ReleasesEveryActiveInstanceAcrossPrefabs()
        {
            var pool = new AbilityEffectPool();
            pool.SetContainer(_container.transform);

            GameObject a1 = pool.Acquire(_prefabA, Vector3.zero, Quaternion.identity);
            GameObject a2 = pool.Acquire(_prefabA, Vector3.zero, Quaternion.identity);
            GameObject b1 = pool.Acquire(_prefabB, Vector3.zero, Quaternion.identity);

            pool.ReleaseAll();

            Assert.AreEqual(0, pool.Active.Count);
            Assert.IsFalse(a1.activeSelf);
            Assert.IsFalse(a2.activeSelf);
            Assert.IsFalse(b1.activeSelf);
        }

        // ============================== ResetForNewRound (review fix cycle #1) ==============================

        [Test]
        public void ResetForNewRound_ClearsActiveAndInactiveTracking()
        {
            var pool = new AbilityEffectPool();
            pool.SetContainer(_container.transform);

            GameObject active = pool.Acquire(_prefabA, Vector3.zero, Quaternion.identity);
            GameObject released = pool.Acquire(_prefabA, Vector3.zero, Quaternion.identity);
            pool.Release(released); // now sitting in _inactive.

            pool.ResetForNewRound();

            Assert.AreEqual(0, pool.Active.Count, "ResetForNewRound must forget every active instance.");
            Assert.AreEqual(0, pool.ActiveCount(_prefabA), "ResetForNewRound must zero the per-prefab active count.");

            // Reset doesn't touch GameObjects itself -- these two are no longer tracked by the pool,
            // so this test (not the pool) is responsible for cleaning them up.
            Object.Destroy(active);
            Object.Destroy(released);
        }

        [Test]
        public void ContainerDestroyed_AfterASelfReleasedInstance_ThenAcquireOnAFreshContainer_ReturnsALiveInstance_NoThrow()
        {
            // The exact round-boundary repro from the review: a DefeatBurst-style instance
            // self-releases (Release simulates AbilityEffectLifetime's timeout) INTO _inactive, still
            // parented under the container. The FIXED order is ResetForNewRound (forget the pool's own
            // bookkeeping) BEFORE the container gets destroyed -- the OLD order (ReleaseAll AFTER
            // destroy) left that self-released instance's now-destroyed reference stuck in _inactive
            // forever, so the very next Acquire rented it out and threw MissingReferenceException on
            // SetPositionAndRotation. This pins the fixed order stays fixed.
            var pool = new AbilityEffectPool();
            pool.SetContainer(_container.transform);

            GameObject first = pool.Acquire(_prefabA, Vector3.zero, Quaternion.identity);
            pool.Release(first);

            pool.ResetForNewRound();
            Object.DestroyImmediate(_container);
            _container = new GameObject("PoolTestContainer");
            pool.SetContainer(_container.transform);

            GameObject second = null;
            Assert.DoesNotThrow(() => second = pool.Acquire(_prefabA, Vector3.zero, Quaternion.identity));
            Assert.IsNotNull(second);
            Assert.IsTrue(second.activeSelf);
            Assert.AreNotSame(first, second,
                "the destroyed instance must never be handed back out -- a fresh instance must be instantiated.");
        }

        [Test]
        public void Acquire_NullPrefab_Throws()
        {
            var pool = new AbilityEffectPool();
            Assert.Throws<System.ArgumentNullException>(() => pool.Acquire(null, Vector3.zero, Quaternion.identity));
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
