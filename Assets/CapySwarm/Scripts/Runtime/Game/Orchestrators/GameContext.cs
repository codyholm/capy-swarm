using System;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;
using CapySwarm.Rendering;
using CapySwarm.Game.Abilities;

namespace CapySwarm.Game.Orchestrators
{
    internal struct PickupProofExpectation
    {
        public bool Enabled;
        public bool Observed;
        public int ProtectedAcquisitionId;
        public int EligibleAcquisitionId;
        public Vector2 ProtectedPosition;
    }

    /// <summary>
    /// The mutable per-round shared state the plain-C# orchestrators read/write, injected by
    /// <see cref="GameController"/> (the MonoBehaviour is a thin shell; the frame logic
    /// lives in orchestrators). Holding it in one plain object — rather than reaching back into the
    /// MonoBehaviour — is what makes <see cref="CollisionsOrchestrator"/> unit-testable headless
    /// (the frame-order test constructs a GameContext directly).
    ///
    /// COORDINATE CONVENTION: everything here is GAMEPLAY PIXELS (the space
    /// SpawnHelper/CollisionHelper/BattleHelper + HerdView's px API consume). <see cref="BoundsUnits"/>
    /// is the ONE view-units value (the arena's centered WorldBounds), used only to convert an
    /// obstacle collider's world position back to px for knockback via <see cref="UnitsToPx"/>.
    /// </summary>
    public sealed class GameContext
    {
        // ==================== scene objects ====================
        public HerdView PlayerHerd;
        public BotManager BotManager;
        public PickupPool Pickups;

        // ==================== per-round systems / state ====================
        public RoundState State;
        public readonly PickupStreamScheduler PickupStreams = new PickupStreamScheduler();
        private PickupStreamDefinition _foodStream;
        private PickupStreamDefinition _ambientCoinStream;
        private PickupStreamDefinition _shieldStream;
        private PickupStreamDefinition[] _energyStreams;
        private bool _pickupStreamsConfigured;
        public DifficultyManager Difficulty;
        public AbilitySystem Abilities;

        public int FoodEatenThisRound;
        public float ArenaBotSpeedMultiplier = 1f;
        public bool UsePhysicsObstacles;
        public bool DemoModeEnabled;

        /// <summary>Fired whenever <see cref="AbilitySystem"/> actually casts an ability (see
        /// AbilitiesOrchestrator's RecordAbilityCast) — unconditional, every round, not just demo runs,
        /// mirroring how CapyTestLog/DemoReport are always called and gate themselves internally on
        /// their own Enable() flag. GameController wires this to --demo_capture_on_ability
        /// — the handler itself is the no-op when that flag
        /// isn't set, so leaving this always-wired costs one cheap delegate check per cast.</summary>
        public Action<AbilityId, int, int> OnAbilityCast;
        public bool DemoHideUi;
        public int? DemoSeed;
        public int DemoRunSeconds;
        public float DemoSnapshotEverySeconds;
        public float DemoSnapshotTimer;
        public int DemoFrameCount;
        public bool DemoRunEnded;
        public float DemoElapsed;
        public string DemoReportPath;

        /// <summary>Arena bounds in VIEW UNITS (centered, +Y up) — same value ArenaDefinition,
        /// HerdView, and PickupPool use. The only non-pixel field.</summary>
        public Rect BoundsUnits = ArenaDefinition.DefaultWorldBoundsUnits;

        /// <summary>Obstacle rectangles (gameplay px) for geometry-based spawn validation (non-physics
        /// arenas). Precomputed once per round from ArenaConfig.</summary>
        public List<Rect> ObstacleRects = new List<Rect>();

        /// <summary>
        /// Bots hidden after defeat, with their scheduled respawn time (ElapsedTime + delay), IN
        /// INSERTION ORDER (the order they were defeated). This was a
        /// <c>Dictionary&lt;HerdView, float&gt;</c>, whose iteration order followed
        /// <c>UnityEngine.Object.GetHashCode()</c> (instance-ID) buckets — non-deterministic across
        /// runs (the exact class the codebase eliminated elsewhere via HerdState's stable HerdId). A
        /// List in insertion order makes <c>BotAIOrchestrator.ProcessPendingBotRespawns</c> process
        /// respawns deterministically and reproducibly (same defeat order → same respawn order).
        /// </summary>
        public readonly List<(HerdView view, float dueTime)> PendingBotRespawns = new List<(HerdView view, float dueTime)>();

        // ==================== reusable scratch (GC-free per-frame loops, mirrors GameController) ====================
        public readonly List<Vector2> PlayerSegments = new List<Vector2>();
        public readonly List<Vector2> BotSegments = new List<Vector2>();
        public readonly List<Vector2> FoodPositions = new List<Vector2>();
        public readonly List<Vector2> AvoidPoints = new List<Vector2>();
        public readonly List<(Vector2 pos, int size)> OtherBots = new List<(Vector2 pos, int size)>();
        public readonly List<Pickup> ActiveScratch = new List<Pickup>();

        /// <summary>Second pickup buffer, distinct from <see cref="ActiveScratch"/>: the bot-eats-food
        /// pass copies a food snapshot here and mutates it (nulls out consumed entries) across bots,
        /// so it can't share the buffer <see cref="SnapshotActive"/> hands back.</summary>
        public readonly List<Pickup> BotFoodScratch = new List<Pickup>();
        public readonly List<PickupReplacementCandidate> PickupCandidateScratch =
            new List<PickupReplacementCandidate>();
        public readonly int[] SelectedPickupCandidateIndices = new int[2];
        public readonly List<Pickup> SelectedPickupReferences = new List<Pickup>(2);

        internal int ReplacementPolicyInvocationCount;
        internal int PreparedPickupTotalBound { get; private set; }
        internal readonly PickupProofExpectation[] PickupProofExpectations =
            new PickupProofExpectation[4];
        internal bool PickupProofEnabled;
        internal int PickupProofRewardAcquisitionId;
        internal Vector2 PickupProofRewardPosition;

        internal bool TryGetPickupProofProtected(
            PickupStreamId stream,
            out int acquisitionId)
        {
            PickupProofExpectation expectation = PickupProofExpectations[(int)stream];
            acquisitionId = expectation.ProtectedAcquisitionId;
            return PickupProofEnabled && expectation.Enabled;
        }

        public void ConfigurePickupStreams()
        {
            ArenaConfig arena = State?.ArenaConfig;
            if (arena == null)
                throw new InvalidOperationException("A live arena is required to configure pickup streams.");

            _foodStream = new PickupStreamDefinition(
                PickupStreamId.Food,
                PickupType.Food,
                PickupSource.Ambient,
                true,
                arena.MaxFoodCount,
                SpawnController.GetFoodSpawnIntervalSeconds(
                    arena.FoodSpawnRatePerSecond,
                    arena.Tuning?.ResolveFoodSpawnRateMultiplier(State.Mode) ?? 1f),
                1,
                GameConstants.AmbientReplacementMinimumAgeSeconds,
                GameConstants.AmbientReplacementProtectedRangePx);
            _ambientCoinStream = new PickupStreamDefinition(
                PickupStreamId.AmbientCoin,
                PickupType.Coin,
                PickupSource.Ambient,
                true,
                GameConstants.AmbientCoinMaxCount,
                GameConstants.AmbientCoinSpawnIntervalSeconds,
                GameConstants.AmbientCoinRequestCount,
                GameConstants.AmbientReplacementMinimumAgeSeconds,
                GameConstants.AmbientReplacementProtectedRangePx);
            _shieldStream = new PickupStreamDefinition(
                PickupStreamId.Shield,
                PickupType.Shield,
                PickupSource.Ambient,
                true,
                GameConstants.ShieldMaxCount,
                GameConstants.ShieldSpawnInterval,
                1,
                GameConstants.AmbientReplacementMinimumAgeSeconds,
                GameConstants.AmbientReplacementProtectedRangePx);

            int energyLevelCount = (int)Math.Ceiling(
                (GameConstants.EndlessEnergySpawnIntervalBase -
                 GameConstants.EndlessEnergySpawnIntervalMin) /
                GameConstants.EndlessEnergySpawnIntervalReductionPerLevel) + 1;
            _energyStreams = new PickupStreamDefinition[energyLevelCount];
            for (int level = 0; level < _energyStreams.Length; level++)
            {
                _energyStreams[level] = new PickupStreamDefinition(
                    PickupStreamId.Energy,
                    PickupType.Energy,
                    PickupSource.Ambient,
                    State.Mode == GameMode.Endless,
                    GameConstants.EnergyMaxCount,
                    GameConstants.GetEndlessEnergySpawnInterval(level),
                    1,
                    GameConstants.AmbientReplacementMinimumAgeSeconds,
                    GameConstants.AmbientReplacementProtectedRangePx);
            }

            PickupStreams.Reset();
            ReplacementPolicyInvocationCount = 0;
            Array.Clear(PickupProofExpectations, 0, PickupProofExpectations.Length);
            PickupProofEnabled = false;
            PickupProofRewardAcquisitionId = 0;
            PickupProofRewardPosition = default;
            _pickupStreamsConfigured = true;
        }

        public PickupStreamDefinition GetPickupStreamDefinition(PickupStreamId stream)
        {
            if (!_pickupStreamsConfigured)
                throw new InvalidOperationException("Pickup streams must be configured before use.");

            switch (stream)
            {
                case PickupStreamId.Food:
                    return _foodStream;
                case PickupStreamId.AmbientCoin:
                    return _ambientCoinStream;
                case PickupStreamId.Shield:
                    return _shieldStream;
                case PickupStreamId.Energy:
                    int level = Math.Max(0, State?.EnergySpawnRateLevel ?? 0);
                    return _energyStreams[Math.Min(level, _energyStreams.Length - 1)];
                default:
                    throw new ArgumentOutOfRangeException(nameof(stream));
            }
        }

        public void PreparePickupScratch(
            int foodCap,
            int ambientCoinCap,
            int shieldCap,
            int energyCap,
            int rewardCap)
        {
            int coinCap = checked(ambientCoinCap + rewardCap);
            int totalCap = checked(foodCap + coinCap + shieldCap + energyCap);
            int maxTypeCount = Math.Max(foodCap, Math.Max(coinCap, Math.Max(shieldCap, energyCap)));

            EnsureCapacity(ActiveScratch, maxTypeCount);
            EnsureCapacity(BotFoodScratch, foodCap);
            EnsureCapacity(PickupCandidateScratch, totalCap);
            EnsureCapacity(SelectedPickupReferences, SelectedPickupCandidateIndices.Length);
            if (PreparedPickupTotalBound < totalCap)
                PreparedPickupTotalBound = totalCap;
        }

        /// <summary>The whole arena bounds in gameplay pixels (corner-origin 0..Width/Height).</summary>
        public Rect ArenaBoundsPx => State?.ArenaConfig != null
            ? new Rect(0f, 0f, State.ArenaConfig.Width, State.ArenaConfig.Height)
            : new Rect(0f, 0f, 0f, 0f);

        // ==================== coordinate seam (CoordinateMap; WORLD space) ====================
        // Consolidated into CoordinateMap (see its doc comment for the identity-invariant
        // that makes this WORLD-space conversion agree with ArenaLoader's root-LOCAL-space one).

        /// <summary>View units (centered, +Y up) → gameplay pixels (corner-origin, +Y down).</summary>
        public Vector2 UnitsToPx(Vector2 units) => CoordinateMap.UnitsToPx(units, BoundsUnits, ViewScale.PixelsPerUnit);

        // ==================== helpers ====================

        /// <summary>Active pickups of a type collected into <see cref="ActiveScratch"/> (snapshot so
        /// a Release during the collection loop doesn't mutate the list we're iterating).</summary>
        public List<Pickup> SnapshotActive(PickupType type)
        {
            ActiveScratch.Clear();
            if (Pickups == null) return ActiveScratch;
            var active = Pickups.Active;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i] != null && active[i].Type == type)
                    ActiveScratch.Add(active[i]);
            }
            return ActiveScratch;
        }

        public int ActiveCount(PickupType type) => Pickups != null ? Pickups.ActiveCount(type) : 0;

        public int ActiveCount(PickupType type, PickupSource source)
            => Pickups != null ? Pickups.ActiveCount(type, source) : 0;

        private static void EnsureCapacity<T>(List<T> list, int capacity)
        {
            if (list.Capacity < capacity)
                list.Capacity = capacity;
        }
    }
}
