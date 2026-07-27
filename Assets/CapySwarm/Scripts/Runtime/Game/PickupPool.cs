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

        // These serialized seeds support isolated prefab smoke tests. Production round bootstrap
        // expands them to the complete authored bounds through PrepareForRound before initial Food.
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
        private int _nextAcquisitionId = 1;

        /// <summary>Every currently-active (acquired, not yet released) pickup.</summary>
        public IReadOnlyList<Pickup> Active => _active;

        // Deliberately NOT eager in Awake(): AddComponent<PickupPool>() calls Awake() synchronously
        // on an active GameObject, which would run BEFORE a same-frame Configure(...) call (the
        // test / bootstrap wiring path below) ever gets to assign the prefab fields — the prewarm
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
        /// Programmatic wiring for tests / the scene bootstrap (no scene authoring required):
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

        /// <summary>Read-only access to a pickup type's baked icon Sprite (SnackToss's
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

        /// <summary>Count of active pickups matching both visual/effect type and lifecycle source.</summary>
        public int ActiveCount(PickupType type, PickupSource source)
        {
            int n = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                Pickup pickup = _active[i];
                if (pickup.Type == type && pickup.Source == source)
                    n++;
            }
            return n;
        }

        /// <summary>Whether this exact instance is currently active in this pool.</summary>
        public bool IsActive(Pickup pickup)
        {
            if (pickup == null)
                return false;

            for (int i = 0; i < _active.Count; i++)
            {
                if (ReferenceEquals(_active[i], pickup))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Reserves the complete per-round pickup bound and prewarms every type to its maximum
        /// simultaneous count. Repeated calls only enlarge existing storage.
        /// </summary>
        public void PrepareForRound(
            int foodCap,
            int ambientCoinCap,
            int shieldCap,
            int energyCap,
            int rewardCap)
        {
            if (foodCap < 0) throw new ArgumentOutOfRangeException(nameof(foodCap));
            if (ambientCoinCap < 0) throw new ArgumentOutOfRangeException(nameof(ambientCoinCap));
            if (shieldCap < 0) throw new ArgumentOutOfRangeException(nameof(shieldCap));
            if (energyCap < 0) throw new ArgumentOutOfRangeException(nameof(energyCap));
            if (rewardCap < 0) throw new ArgumentOutOfRangeException(nameof(rewardCap));

            EnsureInitialized();

            int coinCap = checked(ambientCoinCap + rewardCap);
            int totalCap = checked(foodCap + coinCap + shieldCap + energyCap);
            if (_active.Capacity < totalCap)
                _active.Capacity = totalCap;

            EnsureAvailable(PickupType.Food, foodCap);
            EnsureAvailable(PickupType.Coin, coinCap);
            EnsureAvailable(PickupType.Shield, shieldCap);
            EnsureAvailable(PickupType.Energy, energyCap);
        }

        /// <summary>
        /// Acquire (rent-or-instantiate) a pickup of <paramref name="type"/> at a GAMEPLAY-PIXEL
        /// position (corner-origin, +Y down).
        /// </summary>
        public Pickup Acquire(PickupType type, PickupSource source, Vector2 positionPx)
        {
            EnsureInitialized();

            var pickup = Rent(type);
            Vector3 positionUnits = PxToUnits(positionPx);
            int acquisitionId = _nextAcquisitionId;
            _nextAcquisitionId = checked(_nextAcquisitionId + 1);
            pickup.OnAcquired(source, positionPx, positionUnits, acquisitionId);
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
            _nextAcquisitionId = 1;
        }

        /// <summary>
        /// Hides every active pickup's renderers (round-start guidance gate). Pool bookkeeping,
        /// identities, positions, ages and active membership are all untouched — only presentation.
        /// </summary>
        public void HideAllPickups() => SetActivePickupsVisible(false);

        /// <summary>
        /// Reveals every active pickup's renderers. Pickups have no arrival animation (unlike
        /// <c>BotManager.RevealAllBots</c>'s bots), so this is instant.
        /// </summary>
        public void RevealAllPickups() => SetActivePickupsVisible(true);

        // Deliberately does NOT call EnsureInitialized(): like ActiveCount/IsActive, this only reads
        // _active, and a presentation call must not trigger prewarm instantiation.
        private void SetActivePickupsVisible(bool visible)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                Pickup pickup = _active[i];
                if (pickup != null)
                    pickup.Visible = visible;
            }
        }

        /// <summary>Finds the currently-active lifecycle with the given per-round identity.</summary>
        public bool TryGetActiveAcquisition(int acquisitionId, out Pickup pickup)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                Pickup candidate = _active[i];
                if (candidate != null && candidate.AcquisitionId == acquisitionId)
                {
                    pickup = candidate;
                    return true;
                }
            }

            pickup = null;
            return false;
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

        private void EnsureAvailable(PickupType type, int targetCount)
        {
            int activeOfType = ActiveCount(type);
            int missing = targetCount - activeOfType - _inactive[type].Count;
            if (missing > 0)
                Prewarm(type, missing);
        }

        internal int ActiveCapacity => _active.Capacity;

        internal int AvailableCount(PickupType type)
        {
            EnsureInitialized();
            return ActiveCount(type) + _inactive[type].Count;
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

        // ==================== COORDINATE SEAM (CoordinateMap; WORLD space) ====================
        // Delegates to CoordinateMap, the canonical px<->units seam (this was a 4th/5th
        // live copy of the same formula).
        private Vector3 PxToUnits(Vector2 px)
            => (Vector3)CoordinateMap.PxToUnits(px, _boundsUnits, ViewScale.PixelsPerUnit);
    }
}
