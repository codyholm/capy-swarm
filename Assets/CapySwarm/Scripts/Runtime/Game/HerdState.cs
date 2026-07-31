using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;
using CapySwarm.Config;

namespace CapySwarm.Game
{
    /// <summary>Mutable simulation state and formation movement for one capybara herd.</summary>
    public sealed class HerdState
    {
        public const int PathHistoryMax = 500;

        private static int _nextHerdId;

        private readonly bool _isPlayer;
        private readonly int _herdId;

        private EnemyType? _enemyType;
        private FormationProfile _formationProfile;

        // Leader (hero) truth in gameplay pixels; path[0] is the most recent (== leader) point.
        private Vector2 _leaderPosition;
        private Vector2 _targetDirection = new Vector2(0f, 1f);

        private readonly List<Vector2> _pathHistory = new List<Vector2>(PathHistoryMax);
        private readonly float[] _pathHistoryDistance = new float[PathHistoryMax];

        // Logical follower count (the GameObjects live on HerdView). Hero is implicit (never removed).
        private int _followerCount;

        // Three-pass per-tick buffers (reused; may be larger than _followerCount).
        private Vector2[] _followerBase = System.Array.Empty<Vector2>();
        private Vector2[] _followerNudge = System.Array.Empty<Vector2>();
        private Vector2[] _followerTargets = System.Array.Empty<Vector2>();
        private int[] _followerRowBuffer = System.Array.Empty<int>();
        private int[] _followerColBuffer = System.Array.Empty<int>();
        private readonly Dictionary<int, int> _followerIndexByGridKey = new Dictionary<int, int>();

        // Scratch buffer for ComputeOverlapMetrics, reused across calls the same way the three-pass
        // buffers above are (demo/autotest diagnostics only, called once per bot per snapshot -- not a
        // hot path, but no reason to allocate every call).
        private readonly List<Vector2> _overlapMetricsScratch = new List<Vector2>();

        // Size layers (shared by herd simulation and presentation): Layer 2 category scales + Layer 3 multiplier.
        private float _leaderCategoryScale = 1.0f;
        private float _followerCategoryScale = 1.0f;
        private float _sizeMultiplier = 1.0f;
        private float _collisionScale = 1.0f;

        private float _speedMultiplier = 1.0f;
        private float _baseMoveSpeedPx = GameConstants.PlayerSpeed;
        private float _foodPickupRadiusMultiplier = 1.0f;
        private float _coinPickupRadiusMultiplier = 1.0f;

        // Raw (unscaled) sprite footprints in px; rendered footprints are raw × visual scale.
        private float _heroSpriteFootprintPx;
        private float _followerSpriteFootprintPx;
        private float _leaderRenderedFootprintPx;
        private float _followerRenderedFootprintPx;

        public HerdState(bool isPlayer, int herdId, int initialFollowerCount = 0)
        {
            _isPlayer = isPlayer;
            _herdId = herdId;
            _followerCount = Mathf.Max(0, initialFollowerCount);
            RefreshFormationProfile();
            UpdateScales();
            ResetPathHistory(_leaderPosition);
            EnsureBuffers(_followerCount);
        }

        /// <summary>Next stable sequential herd id (deterministic within a session; used by HerdView).</summary>
        public static int NextHerdId() => _nextHerdId++;

        // ==================== IDENTITY / STATE ====================

        public int HerdId => _herdId;
        public bool IsPlayer => _isPlayer;
        public EnemyType? EnemyType => _enemyType;

        public Vector2 LeaderPosition => _leaderPosition;
        /// <summary>Gameplay-space heading: always exact zero or unit length, never an analog throttle.</summary>
        public Vector2 TargetDirection => _targetDirection;

        public int FollowerCount => _followerCount;
        public int TotalSize => 1 + _followerCount;

        public float LeaderRenderedFootprintPx => _leaderRenderedFootprintPx;
        public float FollowerRenderedFootprintPx => _followerRenderedFootprintPx;
        public float CollisionScale => _collisionScale;

        public float LeaderVisualScale
            => GameConstants.GetCharacterVisualScale(_isPlayer, _enemyType, _leaderCategoryScale) * _sizeMultiplier
               * HerdFormationMath.ComputeSkinNormalizationFactor(_isPlayer, _heroSpriteFootprintPx, _followerSpriteFootprintPx);

        public float FollowerVisualScale
            => GameConstants.GetCharacterVisualScale(_isPlayer, _enemyType, _followerCategoryScale) * _sizeMultiplier;

        // Effective radii in GAMEPLAY PIXELS (fed to the pickup/battle collision math via HerdView).
        public float EffectiveCollisionRadius => GameConstants.SegmentRadius * _collisionScale;

        public float GetEffectiveLeaderRadius()
            => GameConstants.LeaderDetectionRadius * _collisionScale;

        public float GetEffectiveFoodRadius()
            => (GameConstants.LeaderDetectionRadius + GameConstants.FoodCollisionRadius)
               * _collisionScale * _foodPickupRadiusMultiplier;

        public float GetEffectiveCoinRadius()
            => (GameConstants.LeaderDetectionRadius + GameConstants.CoinCollisionRadius)
               * _collisionScale * _coinPickupRadiusMultiplier;

        /// <summary>Effective per-step move speed in pixels/second (base × runtime multiplier).</summary>
        public float EffectiveMoveSpeedPx => _baseMoveSpeedPx * _speedMultiplier;

        /// <summary>Base per-step move speed (px/s) before the runtime multiplier — PlayerSpeed for the
        /// player; BotManager sets the fully-computed bot speed here.</summary>
        public float BaseMoveSpeedPx => _baseMoveSpeedPx;

        // ==================== PUBLIC API (mirrors HerdController) ====================

        /// <summary>
        /// Set the gameplay-space heading for player, keyboard, deterministic <c>--demo</c>, or bot
        /// callers. Exact zero remains zero; every finite exact-nonzero value becomes a unit heading.
        /// </summary>
        public void SetDirection(Vector2 direction)
        {
            if (direction.x == 0f && direction.y == 0f)
            {
                _targetDirection = Vector2.zero;
                return;
            }

            // Scale into [-1, 1] before squaring so finite nonzero inputs normalize without
            // underflow near float.Epsilon or overflow near float.MaxValue.
            float maxComponent = Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
            Vector2 scaled = direction / maxComponent;
            _targetDirection = scaled / Mathf.Sqrt(scaled.sqrMagnitude);
        }

        /// <summary>Teleport the leader and re-seed the whole trail to <paramref name="positionPx"/>.</summary>
        public void SetLeaderPosition(Vector2 positionPx)
        {
            _leaderPosition = positionPx;
            ResetPathHistory(positionPx);
            UpdateFollowerTargets();
        }

        public void NudgeLeaderTo(Vector2 positionPx)
        {
            Vector2 delta = positionPx - _leaderPosition;
            if (delta.sqrMagnitude < 0.001f)
                return;

            _leaderPosition = positionPx;
            for (int i = 0; i < _pathHistory.Count; i++)
                _pathHistory[i] += delta;
            for (int i = 0; i < _followerCount; i++)
            {
                _followerBase[i] += delta;
                _followerTargets[i] += delta;
            }
        }

        public void Grow(int amount = 1)
        {
            if (amount <= 0) return;
            int oldCount = _followerCount;
            _followerCount += amount;
            EnsureBuffers(_followerCount);

            for (int i = oldCount; i < _followerCount; i++)
            {
                Vector2 spawn = ComputeFollowerSpawnPosition(i);
                _followerBase[i] = spawn;
                _followerTargets[i] = spawn;
            }
        }

        /// <summary>Remove followers (obstacle/battle loss). Hero is NEVER removed (survives at size 1).</summary>
        public void Shrink(int amount)
        {
            for (int i = 0; i < amount && _followerCount > 0; i++)
                _followerCount--;
        }

        /// <summary>Fills <paramref name="buffer"/> with hero + follower positions in gameplay pixels.</summary>
        public void GetSegmentPositions(List<Vector2> buffer)
        {
            buffer.Clear();
            buffer.Add(_leaderPosition);
            for (int i = 0; i < _followerCount; i++)
                buffer.Add(_followerTargets[i]);
        }

        /// <summary>Fills <paramref name="buffer"/> with the follower target positions (gameplay pixels).</summary>
        public void GetFollowerTargets(List<Vector2> buffer)
        {
            buffer.Clear();
            for (int i = 0; i < _followerCount; i++)
                buffer.Add(_followerTargets[i]);
        }

        /// <summary>Current target position of follower <paramref name="index"/> (gameplay pixels).</summary>
        public Vector2 GetFollowerTarget(int index)
        {
            if (index < 0 || index >= _followerCount)
                return _leaderPosition;
            return _followerTargets[index];
        }

        public bool LeaderCollidesWith(Vector2 positionPx, float radiusPx)
            => Vector2.Distance(_leaderPosition, positionPx) < GetEffectiveLeaderRadius() + radiusPx;

        /// <summary>Result of <see cref="ComputeOverlapMetrics"/>. The four field names surface as
        /// <c>bot_metrics</c> row keys in demo telemetry via HerdView and DemoOrchestrator.</summary>
        public readonly struct OverlapMetrics
        {
            public readonly int SegmentCount;
            public readonly int OverlapPairs;
            public readonly float MinSeparationRatio;
            public readonly float MaxPenetrationPx;

            public OverlapMetrics(int segmentCount, int overlapPairs, float minSeparationRatio, float maxPenetrationPx)
            {
                SegmentCount = segmentCount;
                OverlapPairs = overlapPairs;
                MinSeparationRatio = minSeparationRatio;
                MaxPenetrationPx = maxPenetrationPx;
            }
        }

        public OverlapMetrics ComputeOverlapMetrics(float radiusMultiplier = 1.0f)
        {
            // If we don't know footprints yet, fall back to a neutral baseline rather than a zero radius.
            float followerWidth = HerdFormationMath.GetRenderedWidthPxOrFallback(_followerRenderedFootprintPx, _collisionScale);
            float leaderWidth = HerdFormationMath.GetRenderedWidthPxOrFallback(_leaderRenderedFootprintPx, _collisionScale);

            float followerRadius = (followerWidth * 0.5f) * GameConstants.FollowerSeparationMultiplier * radiusMultiplier;
            float leaderRadius = (leaderWidth * 0.5f) * GameConstants.HeroSeparationMultiplier * radiusMultiplier;

            int n = 1 + _followerCount;
            if (n <= 1)
                return new OverlapMetrics(n, 0, 1.0f, 0f);

            GetSegmentPositions(_overlapMetricsScratch); // index 0 = leader, rest = followers.

            int overlaps = 0;
            float minRatio = float.PositiveInfinity;
            float maxPenetration = 0f;

            for (int i = 0; i < n; i++)
            {
                float ri = (i == 0) ? leaderRadius : followerRadius;
                for (int j = i + 1; j < n; j++)
                {
                    float rj = followerRadius;
                    float required = ri + rj;

                    float dist = Vector2.Distance(_overlapMetricsScratch[i], _overlapMetricsScratch[j]);

                    if (required > 0.0001f)
                    {
                        float ratio = dist / required;
                        if (ratio < minRatio)
                            minRatio = ratio;
                    }

                    if (dist < required)
                    {
                        overlaps++;
                        float penetration = required - dist;
                        if (penetration > maxPenetration)
                            maxPenetration = penetration;
                    }
                }
            }

            if (!float.IsFinite(minRatio))
                minRatio = 1.0f;

            return new OverlapMetrics(n, overlaps, minRatio, maxPenetration);
        }

        // ==================== SIZE / SCALE SETTERS ====================

        public void SetEnemyType(EnemyType type)
        {
            _enemyType = type;
            RefreshFormationProfile();
            UpdateScales();
        }

        public void SetCategoryScale(float leaderScale, float followerScale)
        {
            _leaderCategoryScale = Mathf.Clamp(leaderScale, 0.1f, 10.0f);
            _followerCategoryScale = Mathf.Clamp(followerScale, 0.1f, 10.0f);
            UpdateScales();
        }

        public void SetSizeMultiplier(float multiplier)
        {
            _sizeMultiplier = Mathf.Clamp(multiplier, 0.1f, 10.0f);
            UpdateScales();
        }

        public void SetSpeedMultiplier(float multiplier)
            => _speedMultiplier = Mathf.Clamp(multiplier, 0.1f, 5.0f);

        public void SetBaseMoveSpeedPx(float pxPerSecond)
            => _baseMoveSpeedPx = Mathf.Max(0f, pxPerSecond);

        public void SetPickupRadiusMultipliers(float foodMultiplier, float coinMultiplier)
        {
            _foodPickupRadiusMultiplier = Mathf.Clamp(foodMultiplier, 0.5f, 6.0f);
            _coinPickupRadiusMultiplier = Mathf.Clamp(coinMultiplier, 0.5f, 6.0f);
        }

        /// <summary>
        /// Set the RAW (unscaled) sprite footprints in px (max over each character's frames, via
        /// <see cref="SpriteFootprintMath"/>). Rendered footprints (which drive formation spacing +
        /// separation radii) are derived here as raw × visual scale × size multiplier, then passed to
        /// UpdateRenderedFootprints.
        /// </summary>
        public void SetFootprints(float heroSpriteFootprintPx, float followerSpriteFootprintPx)
        {
            _heroSpriteFootprintPx = heroSpriteFootprintPx;
            _followerSpriteFootprintPx = followerSpriteFootprintPx;
            UpdateRenderedFootprints();
        }

        // ==================== TICK (three-pass) ====================

        /// <summary>
        /// One physics-frame update: record the (already-moved, already-clamped) leader position in
        /// pixels, then recompute all follower targets via the buffered three-pass. Called by HerdView
        /// after the Rigidbody2D hero has settled.
        /// </summary>
        public void Tick(Vector2 leaderPositionPx)
        {
            _leaderPosition = leaderPositionPx;

            _pathHistory.Insert(0, leaderPositionPx);
            if (_pathHistory.Count > PathHistoryMax)
                _pathHistory.RemoveAt(_pathHistory.Count - 1);

            UpdateFollowerTargets();
        }

        private void UpdateFollowerTargets()
        {
            EnsureBuffers(_followerCount);
            if (_followerCount == 0)
                return;

            int columns = GetFollowerColumns();
            float rowSpacingPx = GetRowSpacingPx();
            Vector2 forward = GetForwardDirection();
            Vector2 right = new Vector2(-forward.y, forward.x);

            BuildPathHistoryDistanceBuffer();

            // Pass 1: base positions from path history (pure arc-length sampling — no separation).
            for (int i = 0; i < _followerCount; i++)
                _followerBase[i] = ComputeFollowerPosition(i, columns, rowSpacingPx, forward, right);

            // Build the grid index (follower-index → cell) for O(1) neighbor lookup.
            BuildGridIndex(columns, _followerCount);

            // Pass 2: compute EVERY nudge from the pass-1 base snapshot (never interleaved).
            for (int i = 0; i < _followerCount; i++)
            {
                _followerNudge[i] = ComputeSeparationNudge(
                    i, _followerBase[i], _followerRowBuffer[i], _followerColBuffer[i], columns,
                    _followerBase, _leaderPosition);
            }

            // Pass 3: apply all nudges together.
            for (int i = 0; i < _followerCount; i++)
                _followerTargets[i] = _followerBase[i] + _followerNudge[i];
        }

        /// <summary>
        /// Position a freshly-grown follower immediately (before the next tick) at its formation slot,
        /// so HerdView can spawn the segment GameObject in place. Mirrors ComputeFollowerSpawnPosition.
        /// </summary>
        public Vector2 ComputeFollowerSpawnPosition(int followerIndex)
        {
            if (_pathHistory.Count == 0)
                return _leaderPosition;

            int columns = GetFollowerColumns();
            float rowSpacingPx = GetRowSpacingPx();
            Vector2 forward = GetForwardDirection();
            Vector2 right = new Vector2(-forward.y, forward.x);

            BuildPathHistoryDistanceBuffer();
            return ComputeFollowerPosition(followerIndex, columns, rowSpacingPx, forward, right);
        }

        // ==================== FORMATION / SEPARATION (px) ====================

        private Vector2 ComputeFollowerPosition(int followerIndex, int columns, float rowSpacingPx, Vector2 forward, Vector2 right)
        {
            if (_pathHistory.Count == 0)
                return _leaderPosition;

            columns = Mathf.Max(1, columns);
            rowSpacingPx = Mathf.Max(1f, rowSpacingPx);

            FormationTemplateId templateId = _formationProfile?.TemplateId ?? FormationTemplateId.Legacy3Flank;
            HerdFormationMath.ComputeFollowerGridPosition(templateId, followerIndex, columns, out int row, out int col);

            // Each row trails further back along the leader's trail by a world distance (pixels).
            float distanceBackPx = row * rowSpacingPx;

            // Light stagger so rows don't look perfectly rigid.
            distanceBackPx += (col & 1) * (rowSpacingPx * 0.12f);

            Vector2 basePos = SampleTrailDistanceBack(distanceBackPx);

            // Spread laterally around the current forward direction.
            float center = (columns - 1) / 2f;
            float lane = col - center;

            float lateralSpacing = GetLateralSpacing();

            float seed = (float)((followerIndex + 1) * 0.73f + _herdId * 0.000001f);
            float jitterLateral = Mathf.Sin(seed * 11.1f) * (lateralSpacing * 0.08f);
            if (Mathf.Approximately(lane, 0f))
                jitterLateral = 0f;
            float jitterBack = Mathf.Cos(seed * 9.7f) * 4f;

            Vector2 offset = (right * (lane * lateralSpacing + jitterLateral)) + (-forward * jitterBack);
            return basePos + offset;
        }

        private Vector2 ComputeSeparationNudge(int followerIndex, Vector2 basePosition, int row, int col, int columns,
            IReadOnlyList<Vector2> bases, Vector2 heroPos)
        {
            Vector2 nudge = Vector2.zero;

            float followerRenderedWidth = HerdFormationMath.GetRenderedWidthPxOrFallback(_followerRenderedFootprintPx, _collisionScale);
            float leaderRenderedWidth = HerdFormationMath.GetRenderedWidthPxOrFallback(_leaderRenderedFootprintPx, _collisionScale);

            float followerHalfWidth = followerRenderedWidth / 2f;
            float leaderHalfWidth = leaderRenderedWidth / 2f;

            float followerRadius = followerHalfWidth * GameConstants.FollowerSeparationMultiplier;
            float heroRadius = leaderHalfWidth * GameConstants.HeroSeparationMultiplier;
            float strength = GameConstants.SeparationNudgeStrength;

            // Priority 1: Hero separation (2× strength).
            {
                Vector2 awayFromHero = basePosition - heroPos;
                float distSq = awayFromHero.sqrMagnitude;
                float heroRadiusSq = heroRadius * heroRadius;
                if (distSq > 0.001f && distSq < heroRadiusSq)
                {
                    float dist = Mathf.Sqrt(distSq);
                    float overlap = heroRadius - dist;
                    nudge += awayFromHero.normalized * overlap * strength * 2f;
                }
            }

            // Priority 2: grid-adjacent followers only (max 8 neighbors) via O(1) dictionary lookup.
            float followerRadiusSq = followerRadius * followerRadius;
            for (int dr = -1; dr <= 1; dr++)
            {
                int nRow = row + dr;
                if (nRow < 0) continue;

                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0) continue;

                    int nCol = col + dc;
                    if (nCol < 0) continue;

                    int key = HerdFormationMath.MakeGridKey(nRow, nCol);
                    if (_followerIndexByGridKey.TryGetValue(key, out int neighborIndex)
                        && neighborIndex != followerIndex
                        && neighborIndex < bases.Count)
                    {
                        Vector2 awayFromNeighbor = basePosition - bases[neighborIndex];
                        float distSq = awayFromNeighbor.sqrMagnitude;
                        if (distSq > 0.001f && distSq < followerRadiusSq)
                        {
                            float dist = Mathf.Sqrt(distSq);
                            float overlap = followerRadius - dist;
                            nudge += awayFromNeighbor.normalized * overlap * strength;
                        }
                    }
                }
            }

            // Clamp total nudge to prevent compound neighbor blowout (size-aware).
            float formationScale = HerdFormationMath.GetFormationScaleOrFallback(_followerRenderedFootprintPx, _collisionScale);
            float maxNudge = HerdFormationMath.ComputeSizeAwareSeparationMaxNudge(GameConstants.SeparationMaxNudge, formationScale);
            if (nudge.sqrMagnitude > maxNudge * maxNudge)
                nudge = nudge.normalized * maxNudge;

            return nudge;
        }

        private void BuildGridIndex(int columns, int count)
        {
            _followerIndexByGridKey.Clear();
            FormationTemplateId templateId = _formationProfile?.TemplateId ?? FormationTemplateId.Legacy3Flank;
            for (int i = 0; i < count; i++)
            {
                HerdFormationMath.ComputeFollowerGridPosition(templateId, i, columns, out int row, out int col);
                _followerRowBuffer[i] = row;
                _followerColBuffer[i] = col;
                _followerIndexByGridKey[HerdFormationMath.MakeGridKey(row, col)] = i;
            }
        }

        // ==================== FORMATION HELPERS ====================

        private int GetFollowerColumns()
        {
            int? overrideCols = _formationProfile?.ColumnsOverride;
            if (overrideCols.HasValue && overrideCols.Value > 0)
                return overrideCols.Value;

            FormationTemplateId template = _formationProfile?.TemplateId ?? FormationTemplateId.Legacy3Flank;
            switch (template)
            {
                case FormationTemplateId.SingleFile: return 1;
                case FormationTemplateId.Wide5Trailing: return 5;
                default: return 3;
            }
        }

        private float GetRowSpacingPx()
        {
            float renderedWidth = HerdFormationMath.GetRenderedWidthPxOrFallback(_followerRenderedFootprintPx, _collisionScale);
            float mult = _formationProfile?.RowSpacingMult ?? FormationProfile.DefaultEnemy.RowSpacingMult;
            float spacing = renderedWidth * mult * GameConstants.InterimFormationSpacingFactor;
            return Mathf.Max(spacing, GameConstants.SegmentRadius);
        }

        private float GetLateralSpacing()
        {
            float renderedWidth = HerdFormationMath.GetRenderedWidthPxOrFallback(_followerRenderedFootprintPx, _collisionScale);
            float mult = _formationProfile?.LateralSpacingMult ?? FormationProfile.DefaultEnemy.LateralSpacingMult;
            float spacing = renderedWidth * GameConstants.LateralSpacingMultiplier * mult * GameConstants.InterimFormationSpacingFactor;
            return Mathf.Max(spacing, GameConstants.SegmentRadius);
        }

        private Vector2 GetForwardDirection()
        {
            if (_targetDirection.sqrMagnitude > 0.01f)
                return _targetDirection.normalized;

            // Stick released: infer heading from the two most recent trail points.
            if (_pathHistory.Count >= 2)
            {
                Vector2 d = _pathHistory[0] - _pathHistory[1];
                if (d.sqrMagnitude > 0.001f)
                    return d.normalized;
            }

            return new Vector2(0f, 1f); // gameplay-space "down"
        }

        private void BuildPathHistoryDistanceBuffer()
        {
            int count = _pathHistory.Count;
            if (count <= 0)
                return;
            TrailArcLength.BuildCumulativeDistances(_pathHistory, _pathHistoryDistance, count);
        }

        private Vector2 SampleTrailDistanceBack(float distanceBackPx)
        {
            int count = _pathHistory.Count;
            if (count <= 0)
                return _leaderPosition;
            return TrailArcLength.SampleAtDistance(_pathHistory, _pathHistoryDistance, count, distanceBackPx);
        }

        private void ResetPathHistory(Vector2 position)
        {
            _pathHistory.Clear();
            for (int i = 0; i < PathHistoryMax; i++)
                _pathHistory.Add(position);
        }

        // ==================== SCALE BOOKKEEPING ====================

        private void RefreshFormationProfile()
        {
            if (_isPlayer)
            {
                _formationProfile = FormationProfile.DefaultPlayer;
                return;
            }
            if (_enemyType.HasValue)
            {
                var config = EnemyTypes.GetConfig(_enemyType.Value);
                _formationProfile = config.Formation ?? FormationProfile.DefaultEnemy;
                return;
            }
            _formationProfile = FormationProfile.DefaultEnemy;
        }

        private void UpdateScales()
        {
            _collisionScale = GameConstants.GetCollisionScale(_isPlayer, _enemyType, _leaderCategoryScale) * _sizeMultiplier;
            UpdateRenderedFootprints();
        }

        private void UpdateRenderedFootprints()
        {
            float heroFootprintPx = _heroSpriteFootprintPx;
            float followerFootprintPx = _followerSpriteFootprintPx;

            if (heroFootprintPx <= 0f && followerFootprintPx <= 0f)
            {
                _leaderRenderedFootprintPx = 0f;
                _followerRenderedFootprintPx = 0f;
                return;
            }

            if (heroFootprintPx <= 0f) heroFootprintPx = followerFootprintPx;
            if (followerFootprintPx <= 0f) followerFootprintPx = heroFootprintPx;

            float leaderScale = GameConstants.GetCharacterVisualScale(_isPlayer, _enemyType, _leaderCategoryScale) * _sizeMultiplier;
            float followerScale = GameConstants.GetCharacterVisualScale(_isPlayer, _enemyType, _followerCategoryScale) * _sizeMultiplier;

            _leaderRenderedFootprintPx = heroFootprintPx * leaderScale;
            _followerRenderedFootprintPx = followerFootprintPx * followerScale;
        }

        private void EnsureBuffers(int count)
        {
            if (_followerBase.Length >= count)
                return;

            int newSize = Mathf.Max(count, Mathf.Max(4, _followerBase.Length * 2));
            System.Array.Resize(ref _followerBase, newSize);
            System.Array.Resize(ref _followerNudge, newSize);
            System.Array.Resize(ref _followerTargets, newSize);
            System.Array.Resize(ref _followerRowBuffer, newSize);
            System.Array.Resize(ref _followerColBuffer, newSize);
        }

        // ==================== TEST SEAMS (internal; InternalsVisibleTo tests) ====================

        internal int PathHistoryCount => _pathHistory.Count;
        internal Vector2 PathHistoryAt(int index) => _pathHistory[index];

        internal Vector2 FollowerBasePosition(int index) => _followerBase[index];
        internal Vector2 FollowerNudge(int index) => _followerNudge[index];

        /// <summary>
        /// Runs the exact production separation pass (grid build → per-follower nudge from the base
        /// snapshot → clamp) on caller-supplied bases/grid, so the buffered (non-interleaved)
        /// discipline can be asserted in isolation with hand-computed inputs.
        /// </summary>
        internal void RunSeparationForTest(Vector2[] bases, int[] rows, int[] cols, int columns, Vector2 heroPos, Vector2[] outNudges)
        {
            _followerIndexByGridKey.Clear();
            for (int i = 0; i < bases.Length; i++)
                _followerIndexByGridKey[HerdFormationMath.MakeGridKey(rows[i], cols[i])] = i;

            for (int i = 0; i < bases.Length; i++)
                outNudges[i] = ComputeSeparationNudge(i, bases[i], rows[i], cols[i], columns, bases, heroPos);
        }
    }
}
