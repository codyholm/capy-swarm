using System;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;
using CapySwarm.Rendering;

namespace CapySwarm.Game
{
    [DisallowMultipleComponent]
    public sealed class PickupPool : MonoBehaviour
    {
        [Header("Prefabs (one per PickupType — CapySwarm/Rebuild Pickup Prefabs)")]
        [SerializeField] private Pickup _foodPrefab;
        [SerializeField] private Pickup _coinPrefab;
        [SerializeField] private Pickup _shieldPrefab;
        [SerializeField] private Pickup _energyPrefab;

        [SerializeField] private int _foodPrewarm = GameConstants.InitialFoodCount;
        [SerializeField] private int _coinPrewarm = 8;
        [SerializeField] private int _shieldPrewarm = GameConstants.ShieldMaxCount;
        [SerializeField] private int _energyPrewarm = GameConstants.EnergyMaxCount;

        private static readonly PickupType[] AllTypes =
            { PickupType.Food, PickupType.Coin, PickupType.Shield, PickupType.Energy };

        private readonly Dictionary<PickupType, Stack<Pickup>> _inactive = new Dictionary<PickupType, Stack<Pickup>>();
        private readonly List<Pickup> _active = new List<Pickup>();

        private Rect _boundsUnits = ArenaDefinition.DefaultWorldBoundsUnits;
        private bool _initialized;

        /// <summary>Every currently-active (acquired, not yet released) pickup.</summary>
        public IReadOnlyList<Pickup> Active => _active;

        // Deliberately NOT eager in Awake(): AddComponent<PickupPool>() calls Awake() synchronously
        // on an active GameObject, which would run BEFORE a same-frame Configure(...) call (the
        // would then silently see null prefabs and no-op forever. Initializing lazily on first real
        // use (Acquire/Release/ReleaseAll/ActiveCount all call EnsureInitialized()) sidesteps that
        // ordering footgun entirely; a scene-serialized pool (prefabs already assigned before Awake)
        // behaves identically either way since its first Acquire happens well after construction.
        private void EnsureInitialized()
        {
            if (_initialized)
                return;
            _initialized = true;

            foreach (PickupType type in AllTypes)
                _inactive[type] = new Stack<Pickup>();

            Prewarm(PickupType.Food, _foodPrewarm);
            Prewarm(PickupType.Coin, _coinPrewarm);
            Prewarm(PickupType.Shield, _shieldPrewarm);
            Prewarm(PickupType.Energy, _energyPrewarm);
        }

        /// <summary>
        /// assigns the four per-type prefabs before the pool lazily initializes/pre-warms on first
        /// Acquire (see the <see cref="EnsureInitialized"/> ordering note).
        /// </summary>
        public void Configure(Pickup foodPrefab, Pickup coinPrefab, Pickup shieldPrefab, Pickup energyPrefab)
        {
            _foodPrefab = foodPrefab;
            _coinPrefab = coinPrefab;
            _shieldPrefab = shieldPrefab;
            _energyPrefab = energyPrefab;
        }

        /// <summary>Arena bounds for px&lt;-&gt;unit placement, in VIEW UNITS (centered, +Y up) — same
        /// convention as <see cref="HerdView.SetBounds"/> / <see cref="ArenaLoader"/>.</summary>
        public void SetBounds(Rect boundsUnits) => _boundsUnits = boundsUnits;

        /// projectile visual reuses this SAME food icon rather than authoring new bespoke projectile
        /// art). Returns the prefab's DEFAULT icon (e.g. Food's tomato.png), not whichever food-variant
        /// a particular ACTIVE instance rolled — null if the type's prefab isn't wired.</summary>
        public Sprite GetIconSprite(PickupType type) => PrefabFor(type)?.Icon?.sprite;

        /// <summary>Count of active pickups of a given type (for spawn-cap checks, e.g. MaxFoodCount).</summary>
        public int ActiveCount(PickupType type)
        {
            int n = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Type == type)
                    n++;
            }
            return n;
        }

        /// <summary>
        /// Acquire (rent-or-instantiate) a pickup of <paramref name="type"/> at a GAMEPLAY-PIXEL
        /// position (corner-origin, +Y down).
        /// </summary>
        public Pickup Acquire(PickupType type, Vector2 positionPx)
        {
            EnsureInitialized();

            var pickup = Rent(type);
            Vector3 positionUnits = PxToUnits(positionPx);
            pickup.OnAcquired(positionPx, positionUnits);
            pickup.gameObject.SetActive(true);
            _active.Add(pickup);
            return pickup;
        }

        /// <summary>Deactivate and return a pickup to its type's inactive stack. No-op if not active
        /// (already released, or foreign to this pool).</summary>
        public void Release(Pickup pickup)
        {
            if (pickup == null)
                return;
            EnsureInitialized();
            if (!_active.Remove(pickup))
                return;

            pickup.gameObject.SetActive(false);
            _inactive[pickup.Type].Push(pickup);
        }

        /// <summary>Releases every active pickup (round reset).</summary>
        public void ReleaseAll()
        {
            EnsureInitialized();
            for (int i = _active.Count - 1; i >= 0; i--)
                Release(_active[i]);
        }

        private Pickup Rent(PickupType type)
        {
            var stack = _inactive[type];
            if (stack.Count > 0)
                return stack.Pop();

            return InstantiatePrefab(type);
        }

        private void Prewarm(PickupType type, int count)
        {
            var stack = _inactive[type];
            for (int i = 0; i < count; i++)
            {
                var prefab = PrefabFor(type);
                if (prefab == null)
                    return; // unwired (e.g. a partial test setup) — skip quietly, Rent() still lazily grows.

                var instance = InstantiatePrefab(type);
                instance.gameObject.SetActive(false);
                stack.Push(instance);
            }
        }

        private Pickup InstantiatePrefab(PickupType type)
        {
            var prefab = PrefabFor(type);
            if (prefab == null)
                throw new InvalidOperationException($"PickupPool has no prefab wired for '{type}'.");

            var instance = Instantiate(prefab, transform);
            instance.name = type.ToString();
            return instance;
        }

        private Pickup PrefabFor(PickupType type)
        {
            switch (type)
            {
                case PickupType.Food: return _foodPrefab;
                case PickupType.Coin: return _coinPrefab;
                case PickupType.Shield: return _shieldPrefab;
                case PickupType.Energy: return _energyPrefab;
                default: return null;
            }
        }

        // ==================== COORDINATE SEAM (identical to ArenaLoader / HerdView) ====================
        private Vector3 PxToUnits(Vector2 px)
        {
            float ppu = ViewScale.PixelsPerUnit;
            return new Vector3(
                px.x / ppu + _boundsUnits.xMin,
                _boundsUnits.yMax - px.y / ppu,
                0f);
        }
    }
}
