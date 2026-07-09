using System;
using System.Collections.Generic;
using UnityEngine;

namespace CapySwarm.Game.Abilities
{
    /// <summary>
    /// first consumer, renting real per-ability prefabs). Mirrors <see cref="CapySwarm.Game.PickupPool"/>'s
    /// shape (Dictionary&lt;key,Stack&gt; inactive + List active, lazy-safe Acquire/Release/ReleaseAll/
    /// a fixed <c>PickupType</c> enum with four authored prefabs; ability visuals are heterogeneous
    /// per-ability prefabs (sprite projectile, circle zone, line bolt) that don't exist yet, so this
    /// pool keys by the PREFAB REFERENCE itself — any number of distinct prefabs can share one pool
    /// instance without an enum needing to grow alongside them.
    ///
    /// Not a MonoBehaviour (unlike PickupPool): it owns no scene-serialized prefab fields, so it needs
    /// no scene wiring — <see cref="SetContainer"/> just points new rentals at whatever Transform the
    /// owner (AbilitiesOrchestrator) wants them parented under for the round.
    /// </summary>
    public sealed class AbilityEffectPool
    {
        private readonly Dictionary<GameObject, Stack<GameObject>> _inactive = new Dictionary<GameObject, Stack<GameObject>>();
        private readonly Dictionary<GameObject, GameObject> _instancePrefab = new Dictionary<GameObject, GameObject>();
        private readonly Dictionary<GameObject, int> _activeCountByPrefab = new Dictionary<GameObject, int>();
        private readonly List<GameObject> _active = new List<GameObject>();

        private Transform _container;

        /// <summary>Every currently-active (acquired, not yet released) effect instance.</summary>
        public IReadOnlyList<GameObject> Active => _active;

        /// <summary>Parent for newly-instantiated (non-pooled) rentals. Safe to change between rounds;
        /// already-active instances are not reparented retroactively.</summary>
        public void SetContainer(Transform container) => _container = container;

        /// <summary>Count of active instances rented from a given prefab (per-ability instance-cap
        /// maintained incrementally in <see cref="Acquire"/>/<see cref="Release"/>, rather than
        /// scanning every active instance on every call.</summary>
        public int ActiveCount(GameObject prefab)
            => prefab != null && _activeCountByPrefab.TryGetValue(prefab, out int count) ? count : 0;

        /// <summary>Acquire (rent-or-instantiate) a copy of <paramref name="prefab"/> at a world
        /// position/rotation (VIEW UNITS — whatever space the caller's container transform uses).</summary>
        public GameObject Acquire(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null)
                throw new ArgumentNullException(nameof(prefab));

            GameObject instance = Rent(prefab);
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.SetActive(true);
            _active.Add(instance);
            _instancePrefab[instance] = prefab;
            _activeCountByPrefab[prefab] = _activeCountByPrefab.TryGetValue(prefab, out int count) ? count + 1 : 1;
            return instance;
        }

        /// <summary>Deactivate and return an instance to its prefab's inactive stack. No-op if not
        /// active (already released, or foreign to this pool).</summary>
        public void Release(GameObject instance)
        {
            if (instance == null)
                return;
            if (!_active.Remove(instance))
                return;

            instance.SetActive(false);

            if (_instancePrefab.TryGetValue(instance, out var prefab))
            {
                if (!_inactive.TryGetValue(prefab, out var stack))
                {
                    stack = new Stack<GameObject>();
                    _inactive[prefab] = stack;
                }
                stack.Push(instance);

                if (_activeCountByPrefab.TryGetValue(prefab, out int count))
                    _activeCountByPrefab[prefab] = Mathf.Max(0, count - 1);
            }
        }

        /// <summary>Releases every active instance (round reset), mirroring PickupPool.ReleaseAll.</summary>
        public void ReleaseAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
                Release(_active[i]);
        }

        private GameObject Rent(GameObject prefab)
        {
            if (_inactive.TryGetValue(prefab, out var stack) && stack.Count > 0)
                return stack.Pop();

            return UnityEngine.Object.Instantiate(prefab, _container);
        }
    }
}
